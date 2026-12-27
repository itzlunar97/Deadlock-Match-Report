using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace DeadlockReport
{
    /// <summary>A surface that scrolls smoothly, with a thin scrollbar that widens under the mouse.</summary>
    abstract class ScrollBox : Control
    {
        float pos, goal, barHeat; int total, grab; bool barHot, dragging; readonly object glide = new object(), fade = new object();
        /// <summary>Raised whenever the position changes.</summary>
        public Action Scrolled;
        protected ScrollBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
        }
        /// <summary>Height of everything there is to see.</summary>
        public int Total { get { return total; } set { total = value; pos = Math.Min(pos, Most); goal = Math.Min(goal, Most); Moved(); } }
        public int Pos { get { return (int)Math.Round(pos); } }
        /// <summary>Where a running scroll will end up.</summary>
        public int Goal { get { return (int)Math.Round(goal); } }
        int Most { get { return Math.Max(0, total - ClientSize.Height); } }
        public bool Scrolls { get { return Most > 0; } }
        public void To(float y, bool smooth)
        {
            goal = Math.Max(0, Math.Min(Most, y));
            if (!smooth || !Motion.On) { Motion.Stop(glide); pos = goal; Moved(); return; }
            Motion.Run(glide, () => { if (IsDisposed) return false; bool more = Motion.Ease(ref pos, goal, .24f, .6f); Moved(); return more; });
        }
        /// <summary>Scrolls just far enough to show a stretch of the content.</summary>
        public void Reveal(int y, int h, int margin)
        {
            if (y - margin < Goal) To(y - margin, false); else if (y + h + margin > Goal + ClientSize.Height) To(y + h + margin - ClientSize.Height, false);
        }
        protected virtual void Moved() { if (Scrolled != null) Scrolled(); Invalidate(); }
        protected override void OnResize(EventArgs e) { pos = Math.Min(pos, Most); goal = Math.Min(goal, Most); base.OnResize(e); if (Scrolled != null) Scrolled(); }

        RectangleF Thumb
        {
            get
            {
                float h = ClientSize.Height - Ui.S(8), t = Math.Max(Ui.S(36), h * ClientSize.Height / Math.Max(1, total)), w = Ui.S(4 + 3 * barHeat);
                return new RectangleF(ClientSize.Width - Ui.S(4) - w, Ui.S(4) + (Most == 0 ? 0 : (h - t) * pos / Most), w, t);
            }
        }
        protected bool OnBar(Point p) { return Scrolls && p.X >= ClientSize.Width - Ui.S(14); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int lines = SystemInformation.MouseWheelScrollLines; float step = lines < 0 ? ClientSize.Height * .9f : lines * Ui.S(34);
            To(goal - e.Delta / 120f * step, true); base.OnMouseWheel(e);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (CanSelect) Focus();
            if (e.Button == MouseButtons.Left && OnBar(e.Location))
            {
                var t = Thumb; dragging = true;
                if (e.Y < t.Y || e.Y > t.Bottom) { grab = (int)(t.Height / 2); Drag(e.Y); } else grab = (int)(e.Y - t.Y);
                return;
            }
            base.OnMouseDown(e);
        }
        void Drag(int y) { float h = ClientSize.Height - Ui.S(8) - Thumb.Height; if (h > 0) To((y - grab - Ui.S(4)) / h * Most, false); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging) { Drag(e.Y); return; }
            Hot(OnBar(e.Location)); base.OnMouseMove(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { if (dragging) { dragging = false; Hot(OnBar(e.Location)); return; } base.OnMouseUp(e); }
        protected override void OnMouseLeave(EventArgs e) { if (!dragging) Hot(false); base.OnMouseLeave(e); }
        protected bool Dragging { get { return dragging; } }
        void Hot(bool on)
        {
            if (on == barHot) return; barHot = on;
            Motion.Run(fade, () => { if (IsDisposed) return false; bool more = Motion.Ease(ref barHeat, barHot || dragging ? 1 : 0, .3f, .03f); Invalidate(); return more; });
        }
        protected void PaintBar(Graphics g)
        {
            if (!Scrolls) return; var t = Thumb;
            Ui.Fill(g, t, t.Width / 2, Theme.Mix(BackColor, Theme.Ink, .2 + .2 * barHeat));
        }
    }

    /// <summary>Shows the drawn page: hover states on everything clickable, tooltips, messages and a soft fade when the page changes.</summary>
    class PageView : ScrollBox
    {
        Bitmap pic; public float Scale1 = 1; public List<Hit> Hits = new List<Hit>();
        Hit over, tipFor; float heat, tipHeat, veil, toastUp; Point mouse, tipAt; string toast = ""; Action after; RectangleF toastBox;
        readonly object a = new object(), b = new object(), c = new object(), d = new object(); readonly Timer wait = new Timer { Interval = 260 }, bye = new Timer();
        /// <summary>Shown when there is no page.</summary>
        public string Empty = "";
        public PageView()
        {
            wait.Tick += (o, e) => { wait.Stop(); if (over != null && over.Tip != null) { tipFor = over; tipAt = mouse; Run(b, () => Motion.Ease(ref tipHeat, 1, .35f, .03f)); } };
            bye.Tick += (o, e) => { bye.Stop(); Say("", false); };
            AccessibleRole = AccessibleRole.Document; AccessibleName = "Report";
        }
        void Run(object key, Func<bool> step) { Motion.Run(key, () => { if (IsDisposed) return false; bool more = step(); Invalidate(); return more; }); }
        public Bitmap Pic { get { return pic; } }
        /// <summary>Shows a page and disposes the one before. fresh: a different page, which starts at the top and fades in.</summary>
        public void Show(Bitmap p, bool fresh)
        {
            var old = pic; pic = p; if (old != null) old.Dispose();
            over = tipFor = null; tipHeat = heat = 0; wait.Stop();
            if (fresh) { To(0, false); veil = .85f; Run(c, () => Motion.Ease(ref veil, 0, .22f, .02f)); if (!Motion.On) veil = 0; }
            Total = p == null ? 0 : p.Height; if (IsHandleCreated) Aim(Mouse0()); Invalidate();
        }
        /// <summary>Draws one part of the page again, given in the page's own units.</summary>
        public void Patch(RectangleF area, Action<Canvas> draw)
        {
            if (pic == null) return; var r = Rectangle.FromLTRB((int)(area.X * Scale1) - 3, (int)(area.Y * Scale1) - 3, (int)(area.Right * Scale1) + 4, (int)(area.Bottom * Scale1) + 4);
            using (var g = Graphics.FromImage(pic)) { g.SetClip(r); g.ScaleTransform(Scale1, Scale1); draw(new Canvas(g)); }
            r.Offset(Left0, -Pos); Invalidate(r);
        }
        /// <summary>A short message at the bottom; clicking it does what it offers, or dismisses it.</summary>
        public void Say(string s, bool sticky, Action click = null)
        {
            bye.Stop(); after = click;
            if (s != "") { toast = s; Run(d, () => Motion.Ease(ref toastUp, 1, .3f, .01f)); if (!sticky) { bye.Interval = Math.Max(5000, Math.Min(20000, s.Length * 90)); bye.Start(); } }   // long messages stay longer
            else Run(d, () => { bool more = Motion.Ease(ref toastUp, 0, .3f, .01f); if (!more) toast = ""; return more; });
        }
        int Left0 { get { return pic == null ? 0 : Math.Max(0, (ClientSize.Width - pic.Width) / 2); } }
        Hit At(Point p) { float x = (p.X - Left0) / Scale1, y = (p.Y + Pos) / Scale1; return pic == null ? null : Hits.LastOrDefault(h => h.R.Contains(x, y)); }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        /// <summary>Where the pointer is, or nowhere while another window lies over that spot.</summary>
        Point Mouse0() { return WindowFromPoint(MousePosition) == Handle ? PointToClient(MousePosition) : new Point(-9999, -9999); }
        void Aim(Point p)
        {
            mouse = p; bool inside = ClientRectangle.Contains(p) && !OnBar(p) && !Dragging, onToast = toastUp > .5f && toastBox.Contains(p); var h = inside && !onToast ? At(p) : null;
            Cursor = onToast || h != null && h.Click != null ? Cursors.Hand : Cursors.Default;
            if (h == over) return;
            over = h; heat = 0; if (h != null && h.Click != null) Run(a, () => Motion.Ease(ref heat, 1, .4f, .03f)); else Invalidate();
            if (h == null || h.Tip == null) { wait.Stop(); if (tipFor != null) { tipFor = null; tipHeat = 0; Invalidate(); } return; }
            if (tipFor != null) { tipFor = h; tipAt = p; Invalidate(); } else { wait.Stop(); wait.Start(); }     // while one is showing, the next follows at once
        }
        protected override void Moved() { base.Moved(); if (tipFor != null) { tipFor = null; tipHeat = 0; } if (IsHandleCreated && !Dragging && over != null) Aim(Mouse0()); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Aim(e.Location); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Aim(new Point(-9999, -9999)); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool bar = Dragging; base.OnMouseUp(e); if (bar || e.Button != MouseButtons.Left) return;
            if (toastUp > .5f && toastBox.Contains(e.Location)) { var go = after; Say("", false); if (go != null) go(); return; }
            var h = At(e.Location); if (h != null && h.Click != null && !OnBar(e.Location)) h.Click();
        }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(BackColor);
            if (pic == null) { Ink.Line(g, Empty, Ui.Font(11), ClientRectangle, Theme.Dim, 0); PaintToast(g); return; }
            int x0 = Left0; g.CompositingMode = CompositingMode.SourceCopy; g.InterpolationMode = InterpolationMode.NearestNeighbor;
            var part = new Rectangle(0, Pos, pic.Width, Math.Min(pic.Height - Pos, ClientSize.Height)); g.DrawImage(pic, new Rectangle(x0, 0, part.Width, part.Height), part, GraphicsUnit.Pixel);
            g.CompositingMode = CompositingMode.SourceOver;
            if (over != null && over.Click != null && heat > 0)
            {
                var r = new RectangleF(x0 + over.R.X * Scale1, over.R.Y * Scale1 - Pos, over.R.Width * Scale1, over.R.Height * Scale1);
                Ui.Fill(g, r, Math.Min(over.Round < 0 ? Theme.Radius : Math.Min(over.Round, Theme.Radius), over.R.Height / 2) * Scale1, Color.FromArgb((int)((Theme.Dark ? 17 : 14) * heat), Theme.Ink));
            }
            if (veil > 0) using (var br = new SolidBrush(Color.FromArgb((int)(255 * veil), BackColor))) g.FillRectangle(br, ClientRectangle);
            PaintBar(g); PaintTip(g); PaintToast(g);
        }
        void PaintTip(Graphics g)
        {
            if (tipFor == null || tipHeat <= 0) return;
            // the first line is the heading when more follows it
            string t = tipFor.Tip; int nl = t.IndexOf('\n'); string head = nl > 0 ? t.Substring(0, nl) : "", body = nl > 0 ? t.Substring(nl + 1) : t; var hf = Ui.Font(9.5f, true); var bf = Ui.Font(9.25f); float max = Ui.S(340), pad = Ui.S(13);
            float hh = head == "" ? 0 : Ink.Tall(head, hf, max) + Ui.S(3), bh = Ink.Tall(body, bf, max), w = Math.Min(max, Math.Max(head == "" ? 0 : Ink.Width(head, hf), body.Split('\n').Max(l => Ink.Width(l, bf)))) + 3;
            var r = new RectangleF(tipAt.X + Ui.S(14), tipAt.Y + Ui.S(18), w + 2 * pad, hh + bh + 2 * pad - Ui.S(4));
            if (r.Right > ClientSize.Width - Ui.S(16)) r.X = Math.Max(Ui.S(6), tipAt.X - r.Width - Ui.S(10));
            if (r.Bottom > ClientSize.Height - Ui.S(6)) r.Y = Math.Max(Ui.S(6), tipAt.Y - r.Height - Ui.S(10));
            r.Y += (1 - tipHeat) * Ui.S(4); int al = (int)(255 * tipHeat);
            Ui.Shade(g, r, Ui.S(10), tipHeat); Ui.Fill(g, r, Ui.S(Math.Min(10, Theme.Radius)), Color.FromArgb(al, Theme.Raised)); Ui.Stroke(g, r, Ui.S(Math.Min(10, Theme.Radius)), Color.FromArgb(al, Theme.Axis), 1);
            if (head != "") Ink.Block(g, head, hf, new RectangleF(r.X + pad, r.Y + pad - Ui.S(2), max, hh), Color.FromArgb(al, Theme.Ink));
            Ink.Block(g, body, bf, new RectangleF(r.X + pad, r.Y + pad - Ui.S(2) + hh, w + 2, bh + 4), Color.FromArgb(al, head == "" ? Theme.Ink : Theme.Soft));
        }
        void PaintToast(Graphics g)
        {
            if (toast == "" || toastUp <= 0) return;
            var f = Ui.Font(10); float max = Math.Max(Ui.S(200), Math.Min(ClientSize.Width - Ui.S(100), Ui.S(620))), w = Math.Min(max, Ink.Width(toast, f) + 3), h = Ink.Tall(toast, f, w);
            var r = new RectangleF((ClientSize.Width - w - Ui.S(56)) / 2, ClientSize.Height - h - Ui.S(24) - Ui.S(22) * toastUp, w + Ui.S(56), h + Ui.S(24)); toastBox = r; int al = (int)(255 * toastUp);
            float rad = Ui.S(Math.Min(14, Theme.Radius)); Ui.Shade(g, r, Ui.S(14), toastUp); Ui.Fill(g, r, rad, Color.FromArgb(al, Theme.Ink));
            Ink.Block(g, toast, f, new RectangleF(r.X + Ui.S(18), r.Y + Ui.S(12), w + 2, h + 4), Color.FromArgb(al, Theme.Page)); Ink.Glyph(g, "\uE711", 7.5f, r.Right - Ui.S(18), r.Y + r.Height / 2, Color.FromArgb(al * 3 / 5, Theme.Page));
        }
        protected override void Dispose(bool on) { if (on) { wait.Dispose(); bye.Dispose(); if (pic != null) { pic.Dispose(); pic = null; } } base.Dispose(on); }
    }

    /// <summary>Your matches, newest first, under a heading for each day. In the slim sidebar only the hero shows.</summary>
    class MatchList : ScrollBox
    {
        class Line { public Match M; public string Day, Note; public int Y, H; }
        readonly List<Line> lines = new List<Line>(); List<Match> rows = new List<Match>(); Match on; int hot = -1; bool slim; readonly Func<Match, Player> me; readonly ToolTip tip;
        public Action<Match> Picked; public Action<Match, Point> Menu;
        public MatchList(Func<Match, Player> me, ToolTip tip) { this.me = me; this.tip = tip; AccessibleName = "Matches"; AccessibleRole = AccessibleRole.List; }
        public List<Match> Rows { get { return rows; } set { rows = value; Arrange(); } }
        public bool Slim { get { return slim; } set { if (slim != value) { slim = value; Arrange(); } } }
        /// <summary>The marked match, or null. Setting it doesn't raise Picked.</summary>
        public Match On
        {
            get { return on; }
            set { if (on == value) return; on = value; var l = lines.FirstOrDefault(q => q.M != null && q.M == on); if (l != null) Reveal(l.Y, l.H, Ui.S(34)); Invalidate(); }
        }
        public void Arrange()
        {
            lines.Clear(); int y = 0, rh = Ui.S(slim ? 56 : new[] { 50, 58, 66 }[Theme.Look.Density]); DateTime day = DateTime.MaxValue;
            foreach (var m in rows)
            {
                if (m.Start.Date != day)
                {
                    day = m.Start.Date; var same = rows.Where(q => q.Start.Date == day).ToList(); int w = same.Count(q => me(q) != null && q.Won(me(q).Team) == true), l = same.Count(q => me(q) != null && q.Won(me(q).Team) == false);
                    int ago = (DateTime.Today - day).Days; string name = ago == 0 ? "Today" : ago == 1 ? "Yesterday" : day.ToString(ago < 7 ? "dddd" : day.Year == DateTime.Today.Year ? "ddd d MMM" : "d MMM yyyy");
                    int hh = slim ? (y == 0 ? 0 : Ui.S(13)) : Ui.S(y == 0 ? 28 : 38); lines.Add(new Line { Day = name, Note = w + l == 0 ? "" : w + "–" + l, Y = y, H = hh }); y += hh;
                }
                lines.Add(new Line { M = m, Y = y, H = rh }); y += rh;
            }
            hot = -1; Total = y + Ui.S(8);
        }
        int At(Point p) { return OnBar(p) ? -1 : lines.FindIndex(l => l.M != null && p.Y + Pos >= l.Y && p.Y + Pos < l.Y + l.H); }
        void Hover(int i)
        {
            if (i == hot) return; hot = i; Cursor = i < 0 ? Cursors.Default : Cursors.Hand; Invalidate();
            string t = i < 0 || !slim && lines[i].M.Leavers.Count == 0 ? null : Describe(lines[i].M); if (tip.GetToolTip(this) != (t ?? "")) tip.SetToolTip(this, t);
        }
        string Describe(Match m)
        {
            var p = me(m); if (p == null) return "Match without you, " + m.Start.ToString("d MMM"); var w = m.Won(p.Team); var gone = m.Leavers; if (m.Empty) return Assets.Hero(p.Hero) + ", called off before it began, " + m.Start.ToString("d MMM HH:mm");
            return Assets.Hero(p.Hero) + ", " + (w == null ? "no result" : w.Value ? "won" : "lost") + ", " + p.K + " / " + p.D + " / " + p.A + ", grade " + Analysis.Grade(p.Score) + ", " + m.Start.ToString("d MMM HH:mm") + (gone.Count == 0 ? "" : gone[0] == p ? ". You left early" : ". " + (gone.Count > 1 ? gone.Count + " players" : Assets.Hero(gone[0].Hero)) + " left early");
        }
        protected override void Moved() { base.Moved(); if (IsHandleCreated && hot >= 0) Hover(At(PointToClient(MousePosition))); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Hover(Dragging ? -1 : At(e.Location)); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hover(-1); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool bar = Dragging; base.OnMouseUp(e); int i = At(e.Location); if (bar || i < 0) return;
            if (e.Button == MouseButtons.Left) Pick(lines[i].M); else if (e.Button == MouseButtons.Right && Menu != null) Menu(lines[i].M, e.Location);
        }
        void Pick(Match m) { On = m; if (Picked != null) Picked(m); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || k == Keys.Home || k == Keys.End || k == Keys.PageUp || k == Keys.PageDown || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e); if (e.Handled || rows.Count == 0) return;
            int i = rows.IndexOf(on), page = Math.Max(1, ClientSize.Height / Ui.S(58) - 1), to = e.KeyCode == Keys.Down ? i + 1 : e.KeyCode == Keys.Up ? Math.Max(0, i - 1) : e.KeyCode == Keys.Home ? 0 : e.KeyCode == Keys.End ? rows.Count - 1 : e.KeyCode == Keys.PageDown ? i + page : e.KeyCode == Keys.PageUp ? Math.Max(0, i - page) : e.KeyCode == Keys.Enter ? Math.Max(0, i) : -1;
            if (to < 0) { if (e.KeyCode == Keys.Apps && i >= 0 && Menu != null) { var l = lines.First(q => q.M == on); Menu(on, new Point(Ui.S(60), l.Y - Pos + l.H / 2)); } return; }
            Pick(rows[Math.Min(rows.Count - 1, to)]); e.Handled = true;
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; int w = ClientSize.Width;
            if (rows.Count == 0 && !slim) Ink.Line(g, Text, Ui.Font(9.5f), new RectangleF(Ui.S(20), Ui.S(8), w - Ui.S(40), Ui.S(40)), Theme.Dim);
            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i]; float y = l.Y - Pos; if (y + l.H < 0 || y > ClientSize.Height) continue;
                if (l.M == null)
                {
                    if (slim) { if (l.H > 0) Ui.Fill(g, new RectangleF(w / 2f - Ui.S(9), y + l.H / 2f - .5f, Ui.S(18), 1), 0, Theme.Axis); continue; }
                    var hr = new RectangleF(Ui.S(20), y + l.H - Ui.S(27), w - Ui.S(42), Ui.S(22)); Ink.Line(g, l.Day, Ui.Font(9, true), hr, Theme.Dim); Ink.Line(g, l.Note, Ui.Font(9), hr, Theme.Dim, 1); continue;
                }
                Row(g, l, y, w, i == hot);
            }
            PaintBar(g);
        }
        void Row(Graphics g, Line l, float y, int w, bool hover)
        {
            var m = l.M; var p = me(m); bool sel = m == on; var box = new RectangleF(Ui.S(10), y + Ui.S(1), w - Ui.S(20), l.H - Ui.S(2)); Color back = sel ? Theme.Selected : hover ? Theme.Mix(BackColor, Theme.Ink, .05) : BackColor;
            if (sel || hover) Ui.Fill(g, box, Ui.Rad, back);
            bool? won = p == null ? null : m.Won(p.Team); Color c = won == null ? Theme.Axis : won.Value ? Theme.Win : Theme.Loss; var shown = p ?? m.Players.OrderByDescending(q => q.Score).First();
            float ic = Ui.S(slim ? 40 : 38), ix = slim ? (w - ic) / 2 : box.X + Ui.S(8), iy = y + (l.H - ic) / 2; Ui.Tile(g, Assets.HeroIcon(shown.Hero), Assets.Hue(shown.Hero), new RectangleF(ix, iy, ic, ic), BackColor);
            if (slim) { Ui.Fill(g, new RectangleF(ix + ic - Ui.S(9), iy + ic - Ui.S(9), Ui.S(12), Ui.S(12)), Ui.S(6), sel || hover ? back : BackColor); Ui.Fill(g, new RectangleF(ix + ic - Ui.S(7), iy + ic - Ui.S(7), Ui.S(8), Ui.S(8)), Ui.S(4), c); }
            else
            {
                float x = ix + ic + Ui.S(11), right = box.Right - Ui.S(10), mid = y + l.H / 2f; float gw = 0;
                if (p != null && !m.Empty)
                {
                    string gr = Analysis.Grade(p.Score); var r = new RectangleF(right - Ui.S(26), mid - Ui.S(13), Ui.S(26), Ui.S(26)); Color gc = Canvas.GradeColor(p.Score);
                    Ui.Fill(g, r, Ui.S(Math.Min(8, Theme.Radius)), Theme.Mix(back, gc, .17)); Ink.Line(g, gr, Ui.Font(10, true), r, gc, 0); gw = Ui.S(36);
                }
                Ink.Line(g, p == null ? "Match without you" : Assets.Hero(p.Hero), Ui.Font(10.25f, true), new RectangleF(x, mid - Ui.S(20), right - gw - x, Ui.S(20)), Theme.Ink);
                string res = won == null ? "" : won.Value ? "Won" : "Lost"; var sf = Ui.Font(9); float rw = res == "" ? 0 : Ink.Width(res, Ui.Font(9, true)) + Ui.S(7);
                Ink.Line(g, res, Ui.Font(9, true), new RectangleF(x, mid + Ui.S(1), rw + 4, Ui.S(18)), c);
                string more = (m.Empty ? "Called off  " : p == null ? "" : p.K + "/" + p.D + "/" + p.A + "  ") + (m.Brawl ? "Brawl" : m.Mode == 1 ? "Standard" : "Other"); float room = right - gw - x - rw; bool left = m.Leavers.Count > 0; if (left) room -= Ui.S(18);
                Ink.Line(g, more, sf, new RectangleF(x + rw, mid + Ui.S(1), room, Ui.S(18)), Theme.Dim);
                if (left) { var r = new RectangleF(x + rw + Math.Min(room, Ink.Width(more, sf)) + Ui.S(5), mid + Ui.S(3), Ui.S(14), Ui.S(14)); Ui.Fill(g, r, r.Width / 2, Theme.Mix(back, Theme.Award, .25)); Ink.Line(g, "!", Ui.Font(8, true), r, Theme.Award, 0); }      // someone left: the same mark as in the report
            }
            if (sel && Focused && ShowFocusCues) Ui.Stroke(g, box, Ui.Rad, Theme.Accent, Ui.S(2));
        }

        // screen readers see one list item per match
        protected override AccessibleObject CreateAccessibilityInstance() { return new Reader(this); }
        class Reader : ControlAccessibleObject
        {
            readonly MatchList l; public Reader(MatchList l) : base(l) { this.l = l; }
            public override int GetChildCount() { return l.rows.Count; }
            public override AccessibleObject GetChild(int i) { return i >= 0 && i < l.rows.Count ? new Item(l, l.rows[i], this) : null; }
            public override AccessibleObject GetSelected() { return l.on == null || !l.rows.Contains(l.on) ? null : new Item(l, l.on, this); }
            public override AccessibleObject GetFocused() { return l.Focused ? GetSelected() ?? this : null; }
        }
        class Item : AccessibleObject
        {
            readonly MatchList l; readonly Match m; readonly AccessibleObject up; public Item(MatchList l, Match m, AccessibleObject up) { this.l = l; this.m = m; this.up = up; }
            public override string Name { get { return l.Describe(m); } set { } }
            public override AccessibleRole Role { get { return AccessibleRole.ListItem; } }
            public override AccessibleObject Parent { get { return up; } }
            public override AccessibleStates State { get { return AccessibleStates.Selectable | (l.on == m ? AccessibleStates.Selected | AccessibleStates.Focused : 0); } }
            public override Rectangle Bounds { get { var q = l.lines.FirstOrDefault(z => z.M == m); return q == null ? Rectangle.Empty : l.RectangleToScreen(new Rectangle(0, q.Y - l.Pos, l.Width, q.H)); } }
            public override string DefaultAction { get { return "Open"; } }
            public override void DoDefaultAction() { l.Pick(m); }
            public override void Select(AccessibleSelection f) { l.Pick(m); }
        }
    }

    /// <summary>A panel of controls that scrolls like the rest of the app.</summary>
    class ScrollPanel : ScrollBox
    {
        public readonly Panel Body = new Panel();
        public ScrollPanel()
        {
            TabStop = false; SetStyle(ControlStyles.Selectable, false); Controls.Add(Body); Scrolled = () => Body.Top = -Pos;
            Body.ControlAdded += (o, e) => { var c = e.Control; c.Enter += (a, b) => { if (MouseButtons == MouseButtons.None) Reveal(c.Top, c.Height, Ui.S(24)); }; c.MouseWheel += (a, b) => OnMouseWheel(b); };
        }
        protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(BackColor); PaintBar(e.Graphics); }
    }

    /// <summary>A rounded text field with an icon and, when it has text, a button to clear it.</summary>
    class Field : Control
    {
        public readonly TextBox Box = new TextBox { BorderStyle = BorderStyle.None }; readonly string glyph, hint; bool hot;
        public Field(string glyph, string hint)
        {
            this.glyph = glyph; this.hint = hint; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); TabStop = false;
            Controls.Add(Box); Cursor = Cursors.IBeam; Box.HandleCreated += (o, e) => Ui.Cue(Box, hint ?? ""); Box.GotFocus += (o, e) => Invalidate(); Box.LostFocus += (o, e) => Invalidate(); Box.TextChanged += (o, e) => { Place(); Invalidate(); };
        }
        bool Clears { get { return glyph != null && Box.Text != ""; } }
        void Place() { int l = Ui.S(glyph == null ? 12 : 36), r = Ui.S(Clears ? 32 : 12); Box.SetBounds(l, (Height - Box.PreferredHeight) / 2 + 1, Math.Max(10, Width - l - r), Box.PreferredHeight); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Place(); }
        public void Skin(Color back) { BackColor = back; Box.BackColor = Theme.Mix(back, Theme.Ink, .06); Box.ForeColor = Theme.Ink; Box.Font = Ui.Font(10); Place(); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { if (Clears && e.X > Width - Ui.S(32)) Box.Text = ""; Box.Focus(); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { bool h = Clears && e.X > Width - Ui.S(32); if (h != hot) { hot = h; Cursor = h ? Cursors.Hand : Cursors.IBeam; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(BackColor); g.PixelOffsetMode = PixelOffsetMode.HighQuality; var r = new RectangleF(0, 0, Width, Height); Ui.Fill(g, r, Ui.Rad, Box.BackColor);
            if (Box.Focused) Ui.Stroke(g, r, Ui.Rad, Theme.Mix(Box.BackColor, Theme.Accent, .7), Ui.S(1.5f));
            if (glyph != null) Ink.Glyph(g, glyph, 10, Ui.S(20), Height / 2f, Theme.Dim); if (Clears) Ink.Glyph(g, "\uE711", 7.5f, Width - Ui.S(17), Height / 2f, hot ? Theme.Ink : Theme.Dim);
        }
    }

    /// <summary>A themed menu with icons and shortcuts.</summary>
    class Popup : ContextMenuStrip
    {
        public Popup() { ShowImageMargin = false; ShowCheckMargin = false; Renderer = new Look1(); Font = Ui.Font(9.75f); Padding = new Padding(Ui.S(6)); BackColor = Theme.Raised; DropShadowEnabled = true; }
        public void Add(string glyph, string text, Action click, string keys = null, bool on = true, Font font = null)
        {
            var i = new ToolStripMenuItem(text) { AutoSize = false, Tag = glyph, Enabled = on, ShortcutKeyDisplayString = keys ?? "" }; if (font != null) i.Font = font; if (click != null) i.Click += (o, e) => click();
            Items.Add(i);
        }
        public void Rule() { Items.Add(new ToolStripSeparator { AutoSize = false, Height = Ui.S(13) }); }
        public void Open(Control at, int x, int y)
        {
            var rows = Items.OfType<ToolStripMenuItem>().ToList(); bool icons = rows.Any(i => i.Tag != null);
            int w = (int)rows.Max(i => Ink.Width(i.Text, i.Font) + (string.IsNullOrEmpty(i.ShortcutKeyDisplayString) ? 0 : Ink.Width(i.ShortcutKeyDisplayString, Ui.Font(9)) + Ui.S(28))) + Ui.S(icons ? 60 : 30); w = Math.Max(w, Ui.S(170));
            foreach (ToolStripItem i in Items) { i.Width = w; if (i is ToolStripMenuItem) i.Height = Ui.S(34); i.Margin = Padding.Empty; }
            Opened += (o, e) => { using (var p = Ui.Round(new RectangleF(0, 0, Width, Height), Ui.S(Math.Min(10, Theme.Radius)))) Region = new Region(p); };
            Closed += (o, e) => BeginInvoke((Action)Dispose); Show(at, x, y);
        }
        class Look1 : ToolStripRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Theme.Raised); }
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { Ui.Stroke(e.Graphics, new RectangleF(0, 0, e.ToolStrip.Width, e.ToolStrip.Height), Ui.S(Math.Min(10, Theme.Radius)), Theme.Axis, 1.5f); }
            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { using (var p = new Pen(Theme.Axis)) e.Graphics.DrawLine(p, Ui.S(10), e.Item.Height / 2, e.Item.Width - Ui.S(10), e.Item.Height / 2); }
            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) { if (e.Item.Selected && e.Item.Enabled) Ui.Fill(e.Graphics, new RectangleF(0, 0, e.Item.Width, e.Item.Height), Ui.Rad, Theme.Mix(Theme.Raised, Theme.Ink, .1)); }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                var i = e.Item as ToolStripMenuItem; if (i == null) return; var g = e.Graphics; string k = i.ShortcutKeyDisplayString;
                if (e.Text == k) return;                                            // the shortcut arrives as a second call; both are drawn below
                bool icons = i.Owner.Items.OfType<ToolStripMenuItem>().Any(q => q.Tag != null); int x = Ui.S(icons ? 40 : 12); Color c = i.Enabled ? Theme.Ink : Theme.Mix(Theme.Raised, Theme.Dim, .75);
                if (i.Tag != null) Ink.Glyph(g, (string)i.Tag, 10.5f, Ui.S(21), i.Height / 2f, i.Enabled ? Theme.Soft : c);
                Ink.Line(g, i.Text, i.Font, new RectangleF(x, 0, i.Width - x, i.Height), c); Ink.Line(g, k, Ui.Font(9), new RectangleF(x, 0, i.Width - x - Ui.S(12), i.Height), Theme.Dim, 1);
            }
        }
    }

    /// <summary>A line or paragraph of text in a panel or dialog.</summary>
    class Txt : Label
    {
        readonly float pt; readonly bool bold, quiet;
        public Txt(string s, float pt, bool bold = false, bool quiet = false) { Text = s; this.pt = pt; this.bold = bold; this.quiet = quiet; UseMnemonic = false; SetStyle(ControlStyles.OptimizedDoubleBuffer, true); }
        public Font Face { get { return Ui.Font(pt, bold); } }
        /// <summary>Text color when it isn't the usual one.</summary>
        public Color? Tone;
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor); Color c = Tone ?? (quiet ? Theme.Dim : bold ? Theme.Ink : Theme.Soft);
            if (TextAlign == ContentAlignment.MiddleLeft) Ink.Line(e.Graphics, Text, Face, ClientRectangle, c); else Ink.Block(e.Graphics, Text, Face, new RectangleF(0, 0, Width, Height), c);
        }
    }

    /// <summary>The app's dialogs. The window behind is dimmed while one is open.</summary>
    class Sheet : Form
    {
        readonly int wide; int y; readonly List<Btn> buttons = new List<Btn>(); static int S(float v) { return Ui.S(v); }
        Sheet(string title, int width)
        {
            wide = S(width); Text = title; AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Theme.Card; ForeColor = Theme.Ink; KeyPreview = true; DoubleBuffered = true;
            var t = Put(new Txt(title, 14, true) { TextAlign = ContentAlignment.MiddleLeft }, S(24), wide - S(100), S(30)); t.Top = S(20); y = S(60);
            Controls.Add(new Btn("", "\uE711", Kind.Ghost, () => DialogResult = DialogResult.Cancel) { AccessibleName = "Close", TabIndex = 99, Bounds = new Rectangle(wide - S(48), S(16), S(34), S(34)) });
            MouseDown += Grab; t.MouseDown += Grab;
        }
        Point from; void Grab(object o, MouseEventArgs e) { from = MousePosition; var at = Location; var c = (Control)o; MouseEventHandler mv = null, up = null; mv = (a, b) => Location = new Point(at.X + MousePosition.X - from.X, at.Y + MousePosition.Y - from.Y); up = (a, b) => { c.MouseMove -= mv; c.MouseUp -= up; }; c.MouseMove += mv; c.MouseUp += up; }
        Control Put(Control c, int x, int w, int h) { c.SetBounds(x, y, w, h); Controls.Add(c); y += h; return c; }
        void Body(string s, bool quiet = false) { var t = new Txt(s, 10, false, quiet); Put(t, S(24), wide - S(48), (int)Ink.Tall(s, t.Face, wide - S(48)) + S(4)); y += S(14); }
        Btn Button(string text, Kind k, DialogResult r) { var b = new Btn(text, null, k, null) { DialogResult = r, TabIndex = 10 + buttons.Count }; buttons.Add(b); return b; }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ClassStyle |= 0x20000; return p; } }      // a drop shadow
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Ui.RoundWindow(this); }
        protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(BackColor); Ui.Stroke(e.Graphics, ClientRectangle, 0, Theme.Axis, 1); }
        /// <summary>Lays the buttons out from the right, the main one first in tab order, and shows the dialog over its owner.</summary>
        DialogResult Run(Form owner)
        {
            y += S(8); int x = wide - S(24); foreach (var b in Enumerable.Reverse(buttons)) { b.Width = Math.Max(S(84), (int)Ink.Width(b.Text, Ui.Font(9.75f, true)) + S(36)); b.Height = S(38); x -= b.Width; b.Location = new Point(x, y); Controls.Add(b); x -= S(8); }
            AcceptButton = buttons.FirstOrDefault(b => b.Kind == Kind.Primary); CancelButton = buttons.FirstOrDefault(b => b.DialogResult == DialogResult.Cancel || b.DialogResult == DialogResult.No) ?? AcceptButton;
            Size = new Size(wide, y + S(38 + 22)); var o = owner.Bounds; var wa = Screen.FromControl(owner).WorkingArea;
            Location = new Point(Math.Max(wa.Left, Math.Min(wa.Right - Width, o.X + (o.Width - Width) / 2)), Math.Max(wa.Top, Math.Min(wa.Bottom - Height, o.Y + (o.Height - Height) * 2 / 5)));
            KeyDown += (a, b) => { if (b.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };
            using (var veil = new Veil(owner)) { veil.Show(owner); try { return ShowDialog(owner); } finally { veil.Hide(); owner.Activate(); } }
        }
        /// <summary>Darkens the main window without taking the focus.</summary>
        class Veil : Form
        {
            public Veil(Form o) { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.Black; Opacity = .5; Bounds = o.WindowState == FormWindowState.Maximized ? Screen.FromControl(o).WorkingArea : Ui.Frame(o); }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x20 | 0x80; return p; } }       // never active, clicks pass through, not in Alt+Tab
        }

        public static bool Confirm(Form owner, string title, string body, string yes, string no)
        {
            using (var f = new Sheet(title, 480)) { f.Body(body); f.Button(yes, Kind.Primary, DialogResult.Yes); f.Button(no, Kind.Normal, DialogResult.No); return f.Run(owner) == DialogResult.Yes; }
        }
        public static void Tell(Form owner, string title, string body) { using (var f = new Sheet(title, 440)) { f.Body(body); f.Button("OK", Kind.Primary, DialogResult.OK); f.Run(owner); } }
        public static string Ask(Form owner, string title, string body, string value, bool secret, string ok)
        {
            using (var f = new Sheet(title, 480))
            {
                f.Body(body); var t = new Field(null, null) { TabIndex = 0 }; t.Box.Text = value; t.Box.UseSystemPasswordChar = secret; t.Box.AccessibleName = title; f.Put(t, S(24), f.wide - S(48), S(40)); t.Skin(Theme.Card); f.y += S(12);
                f.Button(ok, Kind.Primary, DialogResult.OK); f.Button("Cancel", Kind.Normal, DialogResult.Cancel); f.Shown += (o, e) => { t.Box.Focus(); t.Box.SelectAll(); };
                return f.Run(owner) == DialogResult.OK ? t.Box.Text : null;
            }
        }
        /// <summary>
        /// The Discord settings: the channel, and what the app posts there by itself. on holds the three switches: new matches, the weekly recap,
        /// and getting new matches online. test sends a short message and reports back in words. Null when cancelled, otherwise the webhook.
        /// </summary>
        public static string Channel(Form owner, string hook, bool[] on, Action<string, Action<string>> test)
        {
            using (var f = new Sheet("Discord", 520))
            {
                f.Body("In Discord, open your channel's settings > Integrations > Webhooks > New Webhook > Copy Webhook URL, then paste it here. It's stored encrypted on this PC."); f.y -= S(4);
                var t = new Field(null, null) { TabIndex = 0 }; t.Box.Text = hook; t.Box.UseSystemPasswordChar = true; t.Box.AccessibleName = "Webhook"; f.Put(t, S(24), f.wide - S(48), S(40)); t.Skin(Theme.Card); f.y += S(6); int line = f.y;
                var say = new Txt("Leave it empty to remove it.", 9.5f, false, true) { TextAlign = ContentAlignment.MiddleLeft }; Action<string, bool> tell = (s, bad) => { if (say.IsDisposed) return; say.Tone = bad ? Theme.Award : Theme.Ink; say.Text = s; say.Invalidate(); };
                Func<string> check = () => { string s = t.Box.Text.Trim(); return s != "" && !Discord.IsWebhook(s) ? "That isn't a webhook address from Discord." : null; }; Btn send = null;
                send = new Btn("Send a test", null, Kind.Ghost, () => { string bad = t.Box.Text.Trim() == "" ? "Paste a webhook first." : check(); if (bad != null) { tell(bad, true); return; } send.Enabled = false; tell("Sending…", false); test(t.Box.Text.Trim(), r => { if (send.IsDisposed) return; send.Enabled = true; tell(r ?? "Sent. Have a look at your channel.", r != null); }); }) { TabIndex = 1 };
                send.Fit(); send.SetBounds(f.wide - S(20) - send.Width, line, send.Width, S(34)); f.Controls.Add(send); f.Put(say, S(26), f.wide - S(60) - send.Width, S(34)); f.y += S(14);
                f.Put(new Txt("What the app posts by itself while it's open", 10.5f, true) { TextAlign = ContentAlignment.MiddleLeft }, S(24), f.wide - S(48), S(26)); f.y += S(4);
                string[] names = { "Every new match", "A weekly recap", "Get new matches online for this" }, about = { "The picture and text of Post to Discord, once per match, from now on. The names of friends in the match can be on it.", "Last week in one picture, the first time the app is open in a new week.",
                    "Otherwise a match is posted once you've opened it in Deadlock's match history, because Steam has no file of it before. This gets it from deadlock-api.com, a community site not run by Valve, which receives the match number and sees your IP address. The app learns which matches you played from Deadlock's log, and the game only keeps one with -condebug in its launch options (in Steam: right-click Deadlock > Properties)." };
                for (int i = 0; i < 3; i++)
                {
                    int n = i; Btn b = null; b = new Btn(names[i], null, Kind.Toggle, () => { on[n] = b.On = !b.On; }) { TabIndex = 2 + i, On = on[i] }; f.Put(b, S(13), f.wide - S(26), S(34));
                    var q = new Txt(about[i], 9.5f, false, true); f.Put(q, S(24), f.wide - S(100), (int)Ink.Tall(about[i], q.Face, f.wide - S(100)) + S(4)); f.y += S(8);
                }
                var save = f.Button("Save", Kind.Primary, DialogResult.None); f.Button("Cancel", Kind.Normal, DialogResult.Cancel); f.Shown += (o, e) => { t.Box.Focus(); t.Box.SelectAll(); };
                save.Click += (o, e) => { string bad = check() ?? (t.Box.Text.Trim() == "" && (on[0] || on[1]) ? "Paste a webhook first, or switch both posts off." : null); if (bad != null) tell(bad, true); else f.DialogResult = DialogResult.OK; };
                return f.Run(owner) == DialogResult.OK ? t.Box.Text.Trim() : null;
            }
        }
        /// <summary>Keys as little keycaps, each with what it does.</summary>
        public static void Keys1(Form owner, string[][] rows)
        {
            using (var f = new Sheet("Keyboard shortcuts", 520))
            {
                f.Put(new Caps(rows), S(24), f.wide - S(48), rows.Length * S(36)); f.y += S(6); f.Button("Done", Kind.Primary, DialogResult.OK); f.Run(owner);
            }
        }
        class Caps : Control
        {
            readonly string[][] rows; public Caps(string[][] r) { rows = r; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); AccessibleName = string.Join(", ", r.Select(q => q[1] + ": " + q[0]).ToArray()); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.Clear(BackColor); g.PixelOffsetMode = PixelOffsetMode.HighQuality; int y0 = 0, h = S(36);
                foreach (var r in rows)
                {
                    Ink.Line(g, r[1], Ui.Font(10), new RectangleF(0, y0, Width, h), Theme.Soft); float x = Width;
                    foreach (var k in r[0].Split('+').Reverse()) { float w = Math.Max(S(28), Ink.Width(k, Ui.Font(9, true)) + S(16)); x -= w; var b = new RectangleF(x, y0 + S(5), w, S(25)); Ui.Fill(g, b, S(Math.Min(6, Theme.Radius)), Theme.Hover); Ink.Line(g, k, Ui.Font(9, true), b, Theme.Ink, 0); x -= S(5); }
                    using (var p = new Pen(Theme.Line)) if (r != rows[rows.Length - 1]) g.DrawLine(p, 0, y0 + h - 1, Width, y0 + h - 1); y0 += h;
                }
            }
        }
        /// <summary>Yes: update, No: skip this version, Cancel: later.</summary>
        public static DialogResult Offer(Form owner, string title, string body, string notes, Action page)
        {
            using (var f = new Sheet(title, 600))
            {
                f.Body(body); f.y += S(-2); var box = new Panel { BackColor = Theme.Mix(Theme.Card, Theme.Ink, .05), Padding = new Padding(S(14), S(12), S(4), S(12)) }; var n = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, Text = notes, BackColor = box.BackColor, ForeColor = Theme.Soft, Font = Ui.Font(9.75f), AccessibleName = "What's new", TabIndex = 50 }; box.Controls.Add(n);
                n.HandleCreated += (o, e) => Ui.Scrollbars(n); f.Put(box, S(24), f.wide - S(48), S(280)); f.y += S(10);
                f.Button("Update now", Kind.Primary, DialogResult.Yes); f.Button("Skip this version", Kind.Normal, DialogResult.No); f.Button("Later", Kind.Normal, DialogResult.Cancel);
                var link = new Btn("Open on GitHub", null, Kind.Ghost, page) { TabIndex = 60, Bounds = new Rectangle(S(16), f.y + S(8), S(140), S(38)) }; f.Controls.Add(link); f.Shown += (o, e) => { n.Select(0, 0); f.buttons[0].Focus(); };
                return f.Run(owner);
            }
        }
    }
}
