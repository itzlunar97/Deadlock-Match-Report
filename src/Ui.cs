using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DeadlockReport
{
    static class Ui
    {
        public static float Dpi = 1;
        public static int S(float v) { return (int)Math.Round(v * Dpi); }
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        public static Font Font(float size, bool bold = false, string family = null)
        {
            if (family == null) size = Theme.Grow(size, 8, 14);      // points; icon glyphs keep their size
            string k = (family ?? Theme.Look.Font) + size + bold; Font f;
            if (!fonts.TryGetValue(k, out f)) fonts[k] = f = Faces.Make(family ?? Theme.Look.Font, size, bold, GraphicsUnit.Point);
            return f;
        }
        public static Font Glyphs(float size) { return Font(size, false, "Segoe MDL2 Assets"); }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d < 1) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
        public static void Fill(Graphics g, RectangleF r, float rad, Color c)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Round(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }
        public static void Stroke(Graphics g, RectangleF r, float rad, Color c, float w)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            r.Inflate(-w / 2, -w / 2);
            using (var p = Round(r, rad)) using (var b = new Pen(c, w)) g.DrawPath(b, p);
        }
        /// <summary>
        /// An .ico file made from any picture: centre square, rounded corners, sizes 16 to 256.
        /// Entries are uncompressed bitmaps, which every part of Windows and .NET can read.
        /// </summary>
        public static byte[] IconFile(Image src)
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };
            int side = Math.Min(src.Width, src.Height); var from = new Rectangle((src.Width - side) / 2, (src.Height - side) / 2, side, side);
            var frames = new List<byte[]>();
            foreach (int s in sizes)
                using (var pic = new Bitmap(s, s, PixelFormat.Format32bppArgb))
                using (var b = new Bitmap(s, s, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(pic)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(src, new Rectangle(0, 0, s, s), from, GraphicsUnit.Pixel); }
                    using (var g = Graphics.FromImage(b))
                    using (var brush = new TextureBrush(pic))
                    using (var path = Round(new RectangleF(0, 0, s, s), s * .22f))
                    { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.Clear(Color.Transparent); g.FillPath(brush, path); }
                    var d = b.LockBits(new Rectangle(0, 0, s, s), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    var px = new byte[s * s * 4]; Marshal.Copy(d.Scan0, px, 0, px.Length); b.UnlockBits(d);
                    using (var o = new MemoryStream()) using (var w = new BinaryWriter(o))
                    {
                        int mask = (s + 31) / 32 * 4 * s;
                        w.Write(40); w.Write(s); w.Write(s * 2); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(s * s * 4 + mask); w.Write(0L); w.Write(0L);
                        for (int row = s - 1; row >= 0; row--) w.Write(px, row * s * 4, s * 4);     // bottom-up, BGRA
                        w.Write(new byte[mask]);                                                    // alpha does the masking
                        frames.Add(o.ToArray());
                    }
                }
            using (var o = new MemoryStream()) using (var w = new BinaryWriter(o))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int off = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    byte z = (byte)(sizes[i] >= 256 ? 0 : sizes[i]);
                    w.Write(z); w.Write(z); w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32); w.Write(frames[i].Length); w.Write(off);
                    off += frames[i].Length;
                }
                foreach (var f in frames) w.Write(f);
                return o.ToArray();
            }
        }

        /// <summary>Corner radius for small controls, following the chosen corner style.</summary>
        public static float Rad { get { return S(Theme.Radius * .62f); } }
        /// <summary>A soft shadow under a floating box.</summary>
        public static void Shade(Graphics g, RectangleF r, float size, float strength)
        {
            for (int i = 6; i >= 1; i--) { var q = r; q.Inflate(size * i / 7, size * i / 7); q.Offset(0, size * .35f); Fill(g, q, S(10) + size * i / 7, Color.FromArgb((int)((Theme.Dark ? 20 : 9) * strength), 0, 0, 0)); }
        }
        /// <summary>A hero on a tile in their own color.</summary>
        public static void Tile(Graphics g, Image i, Color hue, RectangleF r, Color back)
        {
            Fill(g, r, Math.Min(r.Width * .28f, Theme.Radius * Dpi), Theme.Mix(back, hue, Theme.Dark ? .34 : .26));
            if (i != null) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; float s = r.Width * .94f; g.DrawImage(i, r.X + (r.Width - s) / 2, r.Bottom - s, s, s); }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string ids);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);
        /// <summary>Grey hint shown in an empty text box.</summary>
        public static void Cue(TextBox t, string s) { SendMessage(t.Handle, 0x1501, (IntPtr)1, s); }
        /// <summary>Dark or light native scrollbars.</summary>
        public static void Scrollbars(Control c) { if (c.IsHandleCreated) SetWindowTheme(c.Handle, Theme.Dark ? "DarkMode_Explorer" : "Explorer", null); }
        /// <summary>Rounded corners on Windows 11; Windows 10 ignores this.</summary>
        public static void RoundWindow(Form f) { int two = 2; try { DwmSetWindowAttribute(f.Handle, 33, ref two, 4); } catch (DllNotFoundException) { } }
        [StructLayout(LayoutKind.Sequential)] struct Edges { public int L, T, R, B; }
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out Edges v, int size);
        /// <summary>The window as it looks, without the invisible borders Windows adds for resizing.</summary>
        public static Rectangle Frame(Form f)
        {
            Edges e; try { if (DwmGetWindowAttribute(f.Handle, 9, out e, 16) == 0 && e.R > e.L) return Rectangle.FromLTRB(e.L, e.T, e.R, e.B); } catch (DllNotFoundException) { }
            return f.Bounds;
        }
        /// <summary>Title bar: light or dark on Windows 10, the exact page colour on Windows 11.</summary>
        public static void TitleBar(Form f)
        {
            if (!f.IsHandleCreated) return;
            try
            {
                int dark = Theme.Dark ? 1 : 0, bg = ColorTranslator.ToWin32(Theme.Page), ink = ColorTranslator.ToWin32(Theme.Ink);
                DwmSetWindowAttribute(f.Handle, 20, ref dark, 4);
                DwmSetWindowAttribute(f.Handle, 35, ref bg, 4);
                DwmSetWindowAttribute(f.Handle, 36, ref ink, 4);
                if (!Equals(f.Tag, dark) && f.Visible)          // Windows 10 only repaints the caption when its active state flips
                {
                    bool active = Form.ActiveForm == f;
                    SendMessage(f.Handle, 0x86, (IntPtr)(active ? 0 : 1), IntPtr.Zero); SendMessage(f.Handle, 0x86, (IntPtr)(active ? 1 : 0), IntPtr.Zero);
                }
                f.Tag = dark;
            }
            catch (DllNotFoundException) { }
        }
    }

    enum Kind { Normal, Primary, Ghost, Toggle, Color, Preset, Nav, Seg }

    /// <summary>One themed control for buttons, navigation, switches, color rows and theme tiles.</summary>
    class Btn : Button
    {
        public Kind Kind; public string Glyph; public bool Leading, Drop; public Color Swatch; public Color[] Preview;
        /// <summary>Place in a row of choices: -1 first, 1 last, 0 between.</summary>
        public int Place;
        /// <summary>Only the icon is shown; the text stays for screen readers and the tooltip.</summary>
        public bool Bare { get { return bare; } set { if (bare != value) { bare = value; Invalidate(); } } }
        bool on, hot, down, bare; float heat, thumb;
        public bool On { get { return on; } set { if (on != value) { on = value; AccessibleDescription = value ? "On" : "Off"; Run(); } } }

        public Btn(string text, string glyph, Kind kind, Action click)
        {
            Text = text; Glyph = glyph; Kind = kind; UseMnemonic = false; Margin = Padding.Empty;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand; Height = Ui.S(36);
            if (kind == Kind.Toggle) { AccessibleRole = AccessibleRole.CheckButton; AccessibleDescription = "Off"; }
            if (click != null) Click += (o, e) => click();
        }
        Font Face { get { return Ui.Font(9.75f, Kind == Kind.Primary || Kind == Kind.Normal || on && Kind != Kind.Toggle); } }
        public Btn Fit() { Width = Bare || Text == "" ? Ui.S(36) : (int)Ink.Width(Text, Ui.Font(9.75f, true)) + Ui.S(Glyph == null ? 28 : 50); return this; }
        void Run()
        {
            if (!IsHandleCreated) { thumb = on ? 1 : 0; return; }
            Motion.Run(this, () => { if (IsDisposed) return false; bool a = Motion.Ease(ref heat, hot ? 1 : 0, .3f, .02f), b = Motion.Ease(ref thumb, on ? 1 : 0, .3f, .02f); Invalidate(); return a || b; });
        }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Run(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = down = false; Run(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; var r = new RectangleF(0, 0, Width, Height); Color back = Parent == null ? Theme.Card : Parent.BackColor;
            g.Clear(back); g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            if (Kind == Kind.Preset) { PaintPreset(g, r); return; }
            if (Kind == Kind.Seg) { PaintSeg(g, r, back); return; }
            Color rest = Kind == Kind.Primary ? Theme.Accent : Kind == Kind.Normal ? Theme.Mix(back, Theme.Ink, .085) : on && Kind != Kind.Toggle ? Theme.Mix(back, Kind == Kind.Nav ? Theme.Accent : Theme.Ink, .12) : back;
            Color fill = !Enabled ? Kind == Kind.Primary ? Theme.Mix(back, Theme.Accent, .4) : rest : Theme.Mix(rest, Kind == Kind.Primary ? Theme.Page : Theme.Ink, (Kind == Kind.Primary ? .14 : .07) * heat);
            if (Enabled && down) fill = Theme.Mix(fill, Theme.Page, .22);
            Color ink = !Enabled ? Theme.Mix(back, Theme.Dim, .6) : Kind == Kind.Primary ? Theme.OnAccent : on || Kind != Kind.Nav && Kind != Kind.Ghost ? Theme.Ink : Theme.Mix(Theme.Soft, Theme.Ink, heat);
            if (fill != back) Ui.Fill(g, r, Ui.Rad, fill);

            float pad = Ui.S(12), x = pad;
            if (Kind == Kind.Color)
            {
                var sw = new RectangleF(x, (Height - Ui.S(20)) / 2f, Ui.S(20), Ui.S(20));
                Ui.Fill(g, sw, Math.Min(Ui.Rad, Ui.S(10)), Swatch); Ui.Stroke(g, sw, Math.Min(Ui.Rad, Ui.S(10)), Theme.Axis, 1); x += Ui.S(32);
                Ink.Line(g, "#" + Look.Hex(Swatch), Ui.Font(9f), new RectangleF(0, 0, Width - pad, Height), Theme.Dim, 1);
            }
            if (Kind == Kind.Toggle)
            {
                float w = Ui.S(34), h = Ui.S(20), k = h - Ui.S(6); var t = new RectangleF(Width - pad - w, (Height - h) / 2, w, h);
                Ui.Fill(g, t, h / 2, Theme.Mix(Theme.Axis, Theme.Accent, thumb)); Ui.Fill(g, new RectangleF(t.X + Ui.S(3) + (w - k - Ui.S(6)) * thumb, t.Y + Ui.S(3), k, k), k / 2, Theme.Mix(Theme.Soft, Theme.OnAccent, thumb));
            }
            if (Kind == Kind.Nav && thumb > 0) { float bh = Height * .42f * thumb; Ui.Fill(g, new RectangleF(Ui.S(1), (Height - bh) / 2, Ui.S(3), bh), Ui.S(1.5f), Theme.Accent); }
            bool text = !Bare && Text != "", centre = !Leading && Kind != Kind.Toggle && Kind != Kind.Color && Kind != Kind.Nav || !text;
            float gw = Glyph == null || Drop ? 0 : text ? Ui.S(Kind == Kind.Nav ? 30 : 23) : Ui.S(16), tw = text ? Ink.Width(Text, Face) : 0; if (centre) x = (Width - gw - tw) / 2;
            if (Glyph != null) Ink.Glyph(g, Glyph, Kind == Kind.Nav ? 11.5f : 10.5f, Drop ? Width - Ui.S(18) : x + Ui.S(8), Height / 2f, Kind == Kind.Primary || !Enabled ? ink : on ? Theme.Accent : ink);
            if (text) Ink.Line(g, Text, Face, new RectangleF(x + gw, 0, Width - x - gw - (centre ? 0 : Ui.S(6)), Height), ink);
            Cue(g, r, Ui.Rad);
        }
        void Cue(Graphics g, RectangleF r, float rad) { if (Focused && ShowFocusCues) Ui.Stroke(g, r, rad, Kind == Kind.Primary ? Theme.Ink : Theme.Accent, Ui.S(2)); }

        /// <summary>One of several choices that share a track.</summary>
        void PaintSeg(Graphics g, RectangleF r, Color back)
        {
            float far = Ui.S(30); Color track = Theme.Mix(back, Theme.Ink, .06);
            Ui.Fill(g, new RectangleF(Place < 0 ? 0 : -far, 0, Width + (Place < 0 ? 0 : far) + (Place > 0 ? 0 : far), Height), Ui.Rad, track);
            var t = new RectangleF(Ui.S(3), Ui.S(3), Width - Ui.S(6), Height - Ui.S(6)); float rad = Math.Max(0, Ui.Rad - Ui.S(2));
            Color fill = Theme.Mix(track, Theme.Ink, .13 * thumb + .05 * heat * (1 - thumb)); if (fill != track) Ui.Fill(g, t, rad, fill);
            Ink.Line(g, Text, Ui.Font(9.25f, on), r, on ? Theme.Ink : Theme.Mix(Theme.Dim, Theme.Ink, heat * .6), 0); Cue(g, t, rad);
        }

        /// <summary>Miniature of a theme: a banner with a portrait shape, a card with text, and its result colors.</summary>
        void PaintPreset(Graphics g, RectangleF r)
        {
            var art = new RectangleF(0, 0, r.Width, r.Height - Ui.S(24)); var c = Preview; float rad = Ui.Rad;
            Ui.Fill(g, art, rad, c[0]);
            float p = Ui.S(8), q = Ui.S(6); var card = new RectangleF(p, p, art.Width - 2 * p, art.Height - 2 * p);
            Ui.Fill(g, card, rad * .6f, c[1]);
            Ui.Fill(g, new RectangleF(card.X + q, card.Y + q, card.Width * .46f, Ui.S(5)), Ui.S(2.5f), c[2]);
            Ui.Fill(g, new RectangleF(card.X + q, card.Y + q + Ui.S(9), card.Width * .3f, Ui.S(3)), Ui.S(1.5f), c[3]);
            Ui.Fill(g, new RectangleF(card.X + q, card.Bottom - Ui.S(12), card.Width * .3f, Ui.S(7)), Ui.S(3.5f), c[4]);
            for (int i = 0; i < 3; i++) { float bh = card.Height * new[] { .34f, .52f, .7f }[i]; Ui.Fill(g, new RectangleF(card.Right - Ui.S(7) - (3 - i) * Ui.S(9), card.Bottom - q - bh, Ui.S(6), bh), Ui.S(2), c[new[] { 7, 8, 6 }[i]]); }
            Ui.Stroke(g, art, rad, on ? Theme.Accent : Theme.Mix(Theme.Line, Theme.Soft, heat * .6), Ui.S(on ? 2 : 1));
            Ink.Line(g, Text, Ui.Font(9, on), new RectangleF(0, art.Bottom + Ui.S(3), Width, Ui.S(20)), on ? Theme.Ink : Theme.Dim, 0); Cue(g, art, rad);
        }
    }

    /// <summary>Saturation/brightness square with a hue strip below it.</summary>
    class Picker : Control
    {
        public event Action<Color> Picked; public event Action Started;
        double h, s, v; bool hue; Bitmap square; double squareHue = -1;
        public Picker() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); Cursor = Cursors.Cross; AccessibleName = "Color picker"; }
        Rectangle Sq { get { return new Rectangle(0, 0, Width, Height - Ui.S(26)); } }
        Rectangle Strip { get { return new Rectangle(0, Height - Ui.S(16), Width, Ui.S(12)); } }

        public Color Value
        {
            get { return Hsv(h, s, v); }
            set
            {
                if (Hsv(h, s, v).ToArgb() == value.ToArgb()) return;    // keeps the hue while dragging through greys
                double max = Math.Max(value.R, Math.Max(value.G, value.B)), min = Math.Min(value.R, Math.Min(value.G, value.B));
                if (max > min) h = value.GetHue();
                s = max == 0 ? 0 : 1 - min / max; v = max / 255;
                Invalidate();
            }
        }
        static Color Hsv(double h, double s, double v)
        {
            Func<double, int> f = n => { double k = (n + h / 60) % 6; return (int)Math.Round(255 * (v - v * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)))); };
            return Color.FromArgb(f(5), f(3), f(1));
        }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button != MouseButtons.Left) return; hue = e.Y > Sq.Bottom + Ui.S(4); if (Started != null) Started(); Drag(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left && Capture) Drag(e); }
        void Drag(MouseEventArgs e)
        {
            double x = Math.Max(0, Math.Min(1, e.X / (double)(Width - 1)));
            if (hue) h = Math.Min(359.9, x * 360); else { s = x; v = 1 - Math.Max(0, Math.Min(1, e.Y / (double)(Sq.Height - 1))); }
            Invalidate(); if (Picked != null) Picked(Value);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Parent.BackColor); Rectangle q = Sq, t = Strip;
            if (square == null || square.Size != q.Size || squareHue != h)
            {
                if (square != null) square.Dispose();
                square = new Bitmap(q.Width, q.Height); squareHue = h;
                using (var b = Graphics.FromImage(square))
                {
                    var full = new Rectangle(-1, -1, q.Width + 2, q.Height + 2);
                    using (var l = new LinearGradientBrush(full, Color.White, Hsv(h, 1, 1), 0f)) b.FillRectangle(l, full);
                    using (var l = new LinearGradientBrush(full, Color.FromArgb(0, 0, 0, 0), Color.Black, 90f)) b.FillRectangle(l, full);
                }
            }
            g.DrawImageUnscaled(square, q.Location);
            using (var l = new LinearGradientBrush(t, Color.Red, Color.Red, 0f))
            {
                l.InterpolationColors = new ColorBlend { Colors = Enumerable.Range(0, 7).Select(i => Hsv(i * 60 % 360, 1, 1)).ToArray(), Positions = Enumerable.Range(0, 7).Select(i => i / 6f).ToArray() };
                g.FillRectangle(l, t);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias; float r = Ui.S(6);
            foreach (var c in new[] { new PointF((float)(s * q.Width), (float)((1 - v) * q.Height)), new PointF((float)(h / 360 * t.Width), t.Y + t.Height / 2f) })
            {
                using (var p = new Pen(Color.Black, 4)) g.DrawEllipse(p, c.X - r, c.Y - r, 2 * r, 2 * r);
                using (var p = new Pen(Color.White, 2)) g.DrawEllipse(p, c.X - r, c.Y - r, 2 * r, 2 * r);
            }
        }
    }

    /// <summary>The panel on the right. Every control edits the current look, and the report redraws behind it.</summary>
    class CustomizePanel : Panel
    {
        readonly Func<Look> look; readonly Action changed, undo; readonly Action<bool> before; readonly Action<string> say;
        readonly ScrollPanel host = new ScrollPanel { Dock = DockStyle.Fill }; readonly Panel body; readonly Panel foot = new Panel { Dock = DockStyle.Bottom }; readonly Panel head = new Panel { Dock = DockStyle.Top };
        readonly List<Action> sync = new List<Action>(); readonly List<Txt> heads = new List<Txt>();
        readonly Picker picker = new Picker(); readonly Field hexBox = new Field(null, null); readonly TextBox hex; readonly Txt warn = new Txt("", 9) { TextAlign = ContentAlignment.MiddleLeft };
        readonly Btn[] colors = new Btn[Look.ColorKeys.Length]; int open = -1, colorsTop, tall; readonly List<Control> below = new List<Control>(); readonly List<int> belowTop = new List<int>(); Btn undoBtn; bool syncing;
        public bool CanUndo { set { undoBtn.Enabled = value; } }

        /// <param name="before">Called ahead of each edit so it can be undone; the flag is true when repeated edits count as one.</param>
        public CustomizePanel(Func<Look> look, Action<bool> before, Action changed, Action undo, Action reset, Action<Look> replace, Action close, Action<string> say)
        {
            body = host.Body; hex = hexBox.Box; hex.MaxLength = 7; this.look = look; this.before = before; this.changed = changed; this.undo = undo; this.say = say;
            int w = Ui.S(312), m = Ui.S(20), y = 0;
            Width = w + 2 * m;
            head.Height = Ui.S(58); foot.Height = Ui.S(62);
            var title = new Txt("Customize", 14, true) { Bounds = new Rectangle(m, 0, w - Ui.S(40), Ui.S(56)), TextAlign = ContentAlignment.MiddleLeft }; head.Controls.Add(title); heads.Add(title);
            var x = new Btn("", "", Kind.Ghost, close) { AccessibleName = "Close customize panel", Bounds = new Rectangle(m + w - Ui.S(30), Ui.S(11), Ui.S(34), Ui.S(34)) }; head.Controls.Add(x);

            // themes
            y = Head("Theme", y, m, w);
            int cols = 3, gap = Ui.S(10), tw = (w - gap * (cols - 1)) / cols, th = Ui.S(84);
            for (int i = 0; i < Look.Presets.Length; i++)
            {
                var p = Look.Presets[i];
                var b = new Btn(p.Name, null, Kind.Preset, () => Edit(l => l.C = (Color[])p.C.Clone())) { Preview = p.C, Bounds = new Rectangle(m + i % cols * (tw + gap), y + i / cols * (th + gap), tw, th) };
                body.Controls.Add(b); sync.Add(() => b.On = look().C.SequenceEqual(p.C));
            }
            y += (Look.Presets.Length + cols - 1) / cols * (th + gap) + Ui.S(4);

            // colours, with the picker unfolding under the chosen one
            y = Head("Colors", y, m, w); colorsTop = y;
            for (int i = 0; i < colors.Length; i++)
            {
                int n = i;
                colors[i] = new Btn(Look.ColorNames[i], null, Kind.Color, () => Open(open == n ? -1 : n)) { Bounds = new Rectangle(m - Ui.S(11), y, w + Ui.S(22), Ui.S(34)) };
                body.Controls.Add(colors[i]); y += Ui.S(36);
            }
            picker.SetBounds(m, 0, w, Ui.S(150)); hex.AccessibleName = "Hex color code"; hexBox.SetBounds(m, 0, Ui.S(110), Ui.S(32)); picker.Visible = hexBox.Visible = false;
            body.Controls.Add(picker); body.Controls.Add(hexBox);
            picker.Started += () => before(false);
            picker.Picked += c => { look().C[open] = c; changed(); };
            hex.TextChanged += (o, e) => { Color c; if (!syncing && open >= 0 && Look.TryHex(hex.Text, out c) && hex.Text.Trim().TrimStart('#').Length == 6) { before(true); look().C[open] = c; changed(); } };
            warn.SetBounds(m, y, w, Ui.S(34)); body.Controls.Add(warn); y += Ui.S(38);
            int mark = body.Controls.Count;
            sync.Add(() =>
            {
                for (int i = 0; i < colors.Length; i++) { colors[i].Swatch = look().C[i]; colors[i].On = open == i; colors[i].Invalidate(); }
                if (open >= 0) { picker.Value = look().C[open]; if (!hex.Focused) hex.Text = "#" + Look.Hex(look().C[open]); }
                warn.Text = look().Problem() ?? "All colors are readable"; warn.Tone = look().Problem() == null ? Theme.Dim : Theme.Award; warn.Invalidate();
            });

            // layout
            y = Head("Layout", y, m, w);
            y = Segment("Spacing", new[] { "Compact", "Cozy", "Roomy" }, l => l.Density, (l, v) => l.Density = v, y, m, w);
            y = Segment("Corners", new[] { "Square", "Soft", "Round" }, l => l.Corners, (l, v) => l.Corners = v, y, m, w);
            y = Segment("Sidebar", new[] { "Left", "Right", "Slim" }, l => l.SideHidden ? 2 : l.SideRight ? 1 : 0, (l, v) => { l.SideHidden = v == 2; if (v < 2) l.SideRight = v == 1; }, y, m, w);
            y = Segment("Text size", new[] { "Small", "Medium", "Large" }, l => l.Size, (l, v) => l.Size = v, y, m, w);
            var fonts = Look.Fonts();
            var lf = Small("Font", y, m); var fb = new Btn("", "", Kind.Normal, null) { Leading = true, Drop = true, Bounds = new Rectangle(m + Ui.S(82), y, w - Ui.S(82), Ui.S(34)), AccessibleName = "Font" };
            fb.Click += (o, e) =>
            {
                var menu = new Popup(); foreach (var f in fonts) { string n = f; menu.Add(look().Font == n ? "\uE73E" : "", n, () => Edit(l => l.Font = n), null, true, Ui.Font(10, false, n)); }
                menu.Open(fb, 0, fb.Height + Ui.S(4));
            };
            body.Controls.Add(fb); sync.Add(() => { fb.Text = look().Font; fb.Invalidate(); }); y += Ui.S(42);
            y = Switch("Tint header by result", l => l.Tint, (l, v) => l.Tint = v, y, m, w);
            y = Switch("Bars in the scoreboard", l => l.Bars, (l, v) => l.Bars = v, y, m, w) + Ui.S(6);

            // sections: rows are positions, so a moved section changes row
            y = Head("Sections in the shared image", y, m, w);
            var ups = new Btn[Look.SectionKeys.Length]; var downs = new Btn[ups.Length];
            for (int i = 0; i < ups.Length; i++)
            {
                int n = i; int bw = Ui.S(30);
                var t = new Btn("", null, Kind.Toggle, () => Edit(l => Flip(l.Hidden, l.Order[n]))) { Bounds = new Rectangle(m - Ui.S(11), y, w - 2 * bw + Ui.S(7), Ui.S(34)) };
                ups[i] = new Btn("", "", Kind.Ghost, () => MoveRow(n, -1, ups, downs)) { Bounds = new Rectangle(m + w - 2 * bw, y, bw, Ui.S(34)), Enabled = i > 0 };
                downs[i] = new Btn("", "", Kind.Ghost, () => MoveRow(n, 1, ups, downs)) { Bounds = new Rectangle(m + w - bw, y, bw, Ui.S(34)), Enabled = i < ups.Length - 1 };
                body.Controls.Add(t); body.Controls.Add(ups[i]); body.Controls.Add(downs[i]);
                sync.Add(() => { string nm = Look.NameOf(look().Order[n]); t.Text = nm; t.On = look().Shows(look().Order[n]); ups[n].AccessibleName = "Move " + nm + " up"; downs[n].AccessibleName = "Move " + nm + " down"; t.Invalidate(); });
                y += Ui.S(36);
            }
            y += Ui.S(6);

            // columns
            y = Head("Scoreboard columns", y, m, w);
            int cw = (w - Ui.S(8)) / 2;
            for (int i = 0; i < Look.ColumnKeys.Length; i++)
            {
                string k = Look.ColumnKeys[i];
                var t = new Btn(Look.ColumnNames[i], null, Kind.Toggle, () => Edit(l => Flip(l.NoCols, k))) { Bounds = new Rectangle(m - Ui.S(11) + i % 2 * (cw + Ui.S(19)), y + i / 2 * Ui.S(36), cw + Ui.S(11), Ui.S(34)) };
                body.Controls.Add(t); sync.Add(() => t.On = !look().NoCols.Contains(k));
            }
            y += (Look.ColumnKeys.Length + 1) / 2 * Ui.S(36);
            var note = new Txt("Soul and last-hit columns only appear in Standard matches.", 9, false, true) { Bounds = new Rectangle(m, y + Ui.S(6), w, Ui.S(36)) }; body.Controls.Add(note); heads.Add(note); y += Ui.S(42);

            // sharing
            y = Head("Share this look", y, m, w);
            body.Controls.Add(new Btn("Copy theme code", "", Kind.Normal, () =>
            {
                try { Clipboard.SetText(look().Encode()); say("Theme code copied. Friends can paste it into their Customize panel."); } catch (ExternalException) { say("The clipboard is busy, try again"); }
            }) { Bounds = new Rectangle(m, y, w, Ui.S(34)) }); y += Ui.S(40);
            body.Controls.Add(new Btn("Paste theme code", "", Kind.Normal, () =>
            {
                Look l = null; try { l = Look.Decode(Clipboard.GetText()); } catch (ExternalException) { }
                if (l == null) say("There is no theme code on the clipboard. Codes start with " + Look.Tag); else replace(l);
            }) { Bounds = new Rectangle(m, y, w, Ui.S(34)) }); y += Ui.S(40);
            tall = y + Ui.S(16); body.SetBounds(0, 0, Width - Ui.S(1), tall); host.Total = tall;

            for (int i = mark - 1; i < body.Controls.Count; i++) { below.Add(body.Controls[i]); belowTop.Add(body.Controls[i].Top); }
            int hw = (w - Ui.S(8)) / 2;
            undoBtn = new Btn("Undo", "", Kind.Normal, undo) { Bounds = new Rectangle(m, Ui.S(12), hw, Ui.S(34)), Enabled = false };
            foot.Controls.Add(undoBtn); foot.Controls.Add(new Btn("Reset all", "", Kind.Normal, reset) { Bounds = new Rectangle(m + hw + Ui.S(8), Ui.S(12), hw, Ui.S(34)) });
            Controls.Add(host); Controls.Add(foot); Controls.Add(head);
        }

        static void Flip(HashSet<string> s, string k) { if (!s.Remove(k)) s.Add(k); }
        void Edit(Action<Look> a) { before(false); a(look()); changed(); }
        void MoveRow(int i, int by, Btn[] ups, Btn[] downs)
        {
            Edit(l => { string t = l.Order[i]; l.Order[i] = l.Order[i + by]; l.Order[i + by] = t; });
            var next = (by < 0 ? ups : downs)[i + by];          // keep focus on the section that moved
            (next.Enabled ? next : (by < 0 ? downs : ups)[i + by]).Focus();
        }
        int Head(string t, int y, int m, int w)
        {
            if (y > 0) y += Ui.S(14); var l = new Txt(t, 10.5f, true) { Bounds = new Rectangle(m, y, w, Ui.S(34)), TextAlign = ContentAlignment.MiddleLeft };
            body.Controls.Add(l); heads.Add(l); return y + Ui.S(40);
        }
        Txt Small(string t, int y, int m)
        {
            var l = new Txt(t, 9.75f) { Bounds = new Rectangle(m, y, Ui.S(80), Ui.S(34)), TextAlign = ContentAlignment.MiddleLeft };
            body.Controls.Add(l); heads.Add(l); return l;
        }
        int Segment(string t, string[] names, Func<Look, int> get, Action<Look, int> set, int y, int m, int w)
        {
            Small(t, y, m); int x = m + Ui.S(82), bw = (w - Ui.S(82)) / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                int n = i;
                var b = new Btn(names[i], null, Kind.Seg, () => Edit(l => set(l, n))) { Place = i == 0 ? -1 : i == names.Length - 1 ? 1 : 0, Bounds = new Rectangle(x + i * bw, y, bw, Ui.S(34)), AccessibleName = t + ": " + names[i] };
                body.Controls.Add(b); sync.Add(() => b.On = get(look()) == n);
            }
            return y + Ui.S(42);
        }
        int Switch(string t, Func<Look, bool> get, Action<Look, bool> set, int y, int m, int w)
        {
            var b = new Btn(t, null, Kind.Toggle, () => Edit(l => set(l, !get(l)))) { Bounds = new Rectangle(m - Ui.S(11), y, w + Ui.S(22), Ui.S(34)) };
            body.Controls.Add(b); sync.Add(() => b.On = get(look())); return y + Ui.S(36);
        }

        /// <summary>Unfolds the picker under a colour and shifts everything below it.</summary>
        void Open(int i)
        {
            open = i;
            body.SuspendLayout();
            int off = 0, extra = i < 0 ? 0 : Ui.S(150 + 12 + 34), row = Ui.S(36);
            for (int k = 0; k < colors.Length; k++) colors[k].Top = off + colorsTop + k * row + (i >= 0 && k > i ? extra : 0);
            for (int k = 0; k < below.Count; k++) below[k].Top = off + belowTop[k] + extra;
            picker.Visible = hexBox.Visible = i >= 0;
            if (i >= 0) { picker.Top = off + colorsTop + (i + 1) * row + Ui.S(2); hexBox.Top = picker.Bottom + Ui.S(4); }
            body.Height = tall + extra; host.Total = tall + extra; body.ResumeLayout(); Sync();
        }
        /// <summary>Brings every control in line with the current look and theme.</summary>
        public void Sync()
        {
            syncing = true;
            BackColor = Theme.Line; Padding = new Padding(1, 0, 0, 0);   // hairline on the left edge
            head.BackColor = body.BackColor = foot.BackColor = host.BackColor = Theme.Side; hexBox.Skin(Theme.Side);
            foreach (var a in sync) a();
            Invalidate(true); syncing = false;
        }
    }
}
