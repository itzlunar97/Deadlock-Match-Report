using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;

namespace DeadlockReport
{
    class Hit { public RectangleF R; public string Tip; public Action Click; }

    /// <summary>What the overview page is showing: the page (see Canvas.HomeNames), the mode filter and how heroes are sorted.</summary>
    class OverviewState { public string Mode = "all", Sort = "net", Period = "all"; public int Page, Hero; public bool AllHeroes; }

    /// <summary>Draws reports in logical units (1000 wide). The window and the Discord image share this code.</summary>
    partial class Canvas
    {
        public const int W = 1000;
        const int Pad = 24;
        public static readonly string[] TabNames = { "Overview", "Scoreboard", "Tips", "Build & items", "Timeline" };
        readonly Graphics g;
        public readonly List<Hit> Hits = new List<Hit>();
        /// <summary>Set when drawing a picture to share: leaves out tabs and hover hints, which mean nothing there.</summary>
        public bool Still;
        /// <summary>For tests: when set, collects where each text was drawn, to catch text running into other text.</summary>
        public List<KeyValuePair<string, RectangleF>> Texts = null;
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        static float R { get { return Theme.Radius; } }

        public Canvas(Graphics gr)
        {
            g = gr;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;       // grid fitting pushes letters to whole pixels, which spaces small text unevenly
        }

        /// <summary>Renders to a bitmap of exactly the needed height.</summary>
        public static Bitmap ToBitmap(float scale, Func<Canvas, float> draw, List<Hit> hits)
        {
            float h;
            using (var t = new Bitmap(1, 1)) using (var tg = Graphics.FromImage(t)) h = draw(new Canvas(tg));
            var b = new Bitmap((int)(W * scale), Math.Max(1, (int)(h * scale)));
            using (var bg = Graphics.FromImage(b))
            {
                bg.Clear(Theme.Page);
                bg.ScaleTransform(scale, scale);
                var c = new Canvas(bg);
                draw(c);
                if (hits != null) { hits.Clear(); hits.AddRange(c.Hits); }
            }
            return b;
        }

        // ---- primitives ----
        static Font F(float px, bool bold)
        {
            px = Theme.Grow(px, 11, 22);
            string k = Theme.Look.Font + px + (bold ? "b" : ""); Font f;
            if (!fonts.TryGetValue(k, out f)) fonts[k] = f = new Font(Theme.Look.Font, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            return f;
        }
        /// <summary>Distance from the top of a line to the middle of its letters, so every font sits on the same centre.</summary>
        static float Middle(float px, bool bold) { var f = F(px, bold); return f.Size * ((float)f.FontFamily.GetCellAscent(f.Style) / f.FontFamily.GetEmHeight(f.Style) - .39f); }
        float Width(string s, float px, bool bold) { return g.MeasureString(s, F(px, bold), 5000, StringFormat.GenericTypographic).Width; }
        /// <summary>align: -1 left, 0 centre, 1 right of x. y is the vertical middle of the line.</summary>
        void Text(string s, float x, float y, float px, bool bold, Color c, int align = -1, float max = 0)
        {
            if (max > 0 && Width(s, px, bold) > max)
            {
                while (s.Length > 1 && Width(s + "…", px, bold) > max) s = s.Substring(0, s.Length - 1);
                s = s.TrimEnd() + "…";
            }
            float w = align < 0 ? 0 : Width(s, px, bold);
            if (Texts != null) { float tw = Width(s, px, bold), th = F(px, bold).Size * .7f; Texts.Add(new KeyValuePair<string, RectangleF>(s, new RectangleF(align < 0 ? x : align == 0 ? x - w / 2 : x - w, y - th / 2, tw, th))); }
            using (var b = new SolidBrush(c)) g.DrawString(s, F(px, bold), b, align < 0 ? x : align == 0 ? x - w / 2 : x - w, y - Middle(px, bold), StringFormat.GenericTypographic);
        }
        float Wrapped(string s, float x, float y, float w, float px, Color c)
        {
            var f = F(px, false);
            float h = g.MeasureString(s, f, new SizeF(w, 1000), StringFormat.GenericTypographic).Height;
            if (Texts != null) Texts.Add(new KeyValuePair<string, RectangleF>(s, new RectangleF(x, y + 2, Math.Min(w, g.MeasureString(s, f, new SizeF(w, 1000), StringFormat.GenericTypographic).Width), h - 4)));
            using (var b = new SolidBrush(c)) g.DrawString(s, f, b, new RectangleF(x, y, w, h + 4), StringFormat.GenericTypographic);
            return h;
        }
        /// <summary>Shortens text by whole words until it wraps into the given height.</summary>
        string Lines(string s, float w, float px, float h)
        {
            string t = s; var f = F(px, false);
            while (t.LastIndexOf(' ') > 0 && g.MeasureString(t, f, new SizeF(w, 1000), StringFormat.GenericTypographic).Height > h)
                t = t.Substring(0, t.TrimEnd('…').TrimEnd().LastIndexOf(' ')).TrimEnd(' ', ',', ';', '.', ':') + "…";
            return t;
        }
        void Box(float x, float y, float w, float h, float r, Color c)
        {
            if (w <= 0 || h <= 0) return;
            using (var b = new SolidBrush(c)) using (var p = Ui.Round(new RectangleF(x, y, w, h), r)) g.FillPath(b, p);
        }
        /// <summary>A card: panel colour with a faint edge, which keeps cards apart on near-black pages.</summary>
        void Panel(float x, float y, float w, float h)
        {
            if (w <= 0 || h <= 0) return;
            Box(x, y, w, h, R, Theme.Card);
            using (var p = Ui.Round(new RectangleF(x + .5f, y + .5f, w - 1, h - 1), R)) using (var pen = new Pen(Theme.Edge, 1)) g.DrawPath(pen, p);
        }
        void Card(float y, float h) { Panel(Pad, y, W - 2 * Pad, h); }
        void HLine(float x0, float x1, float y, Color c) { using (var p = new Pen(c, 1)) g.DrawLine(p, x0, y, x1, y); }
        void VLine(float x, float y0, float y1, Color c) { using (var p = new Pen(c, 1)) g.DrawLine(p, x, y0, x, y1); }
        void Tri(float x, float y, float s, bool up, Color c)
        {
            var pts = up ? new[] { new PointF(x, y + s * .5f), new PointF(x + s, y + s * .5f), new PointF(x + s / 2, y - s * .45f) }
                         : new[] { new PointF(x, y - s * .5f), new PointF(x + s, y - s * .5f), new PointF(x + s / 2, y + s * .45f) };
            using (var b = new SolidBrush(c)) g.FillPolygon(b, pts);
        }
        void Icon(Image i, float x, float y, float s, string fallback, bool tile = true)
        {
            float r = Math.Min(R * .6f, s * .25f);
            if (tile) Box(x, y, s, s, r, Theme.Raised);
            if (i == null) { Text(fallback.Substring(0, 1), x + s / 2, y + s / 2, s * .5f, true, Theme.Dim, 0); return; }
            g.DrawImage(i, x, y, s, s);
        }
        void Hot(float x, float y, float w, float h, string tip, Action click) { Hits.Add(new Hit { R = new RectangleF(x, y, w, h), Tip = tip, Click = click }); }
        static Color GradeColor(double s) { string l = Analysis.Grade(s); return l == "S" || l == "A" ? Theme.Win : l == "B" ? Theme.Accent : l == "C" ? Theme.Award : Theme.Loss; }
        /// <summary>Small rounded label such as Won, MVP or a grade.</summary>
        float Pill(string t, float x, float mid, Color c, float px = 11, int align = -1)
        {
            float w = Width(t, px, true) + 16; if (align == 1) x -= w; else if (align == 0) x -= w / 2;
            Box(x, mid - 9, w, 18, Math.Min(9, R), Theme.Mix(Theme.Card, c, .2)); Text(t, x + w / 2, mid, px, true, c == Theme.Win || c == Theme.Loss ? Theme.Ink : c, 0);
            return w;
        }

        // ---- match report ----
        /// <summary>
        /// With setTab, draws the window's tabbed page. Without it, draws the full report for sharing:
        /// every section the user left switched on, in their order.
        /// </summary>
        public float Report(SteamData s, Match m, Player p, Action<Player> pick, int tab = 0, Action<int> setTab = null)
        {
            var me = s.Me(m); var look = Theme.Look; if (setTab == null) Still = true;
            float y = Banner(m, p, Pad) + Theme.Gap;
            if (setTab == null) y = BestStrip(s, m, p, y);
            if (setTab != null)
            {
                if (!Still) y = Tabs(y, m, p, tab, setTab) + Theme.Gap;
                if (tab == 0) y = MatchOverview(s, m, p, me, y, pick, Still ? null : (Action)(() => setTab(2)), Still ? null : (Action)(() => setTab(3)));
                else if (tab == 1)
                {
                    y = Board(s, m, p.Team, p, me, y, pick) + Theme.Gap;
                    y = Board(s, m, 1 - p.Team, p, me, y, pick) + 10;
                    y += Wrapped(Analysis.ScoreHelp(m) + (Still ? "" : " Click a player to see the report from their side."), Pad + 4, y, W - 2 * Pad - 8, 12, Theme.Dim);
                }
                else if (tab == 2) y = TipCards(m, p, y, 8, null);
                else if (tab == 4) y = Timeline(s, m, p, y);
                else
                {
                    float was = y;
                    float mid = Chart(m, p, y), start = mid > was ? mid + Theme.Gap : mid, end = Impact(s, m, p, start);
                    if (end <= start) end = Build(p, start);
                    y = end > start ? end : mid;
                    if (y <= was) { y = was; Card(y, 70); Text("This match has no item or timeline data.", Pad + 18, y + 35, 13.5f, false, Theme.Dim); y += 70; }
                }
                return y + Pad;
            }
            string lastBoard = look.Order.LastOrDefault(k => (k == "mates" || k == "foes") && look.Shows(k));
            foreach (string k in look.Order.Where(look.Shows))
            {
                float was = y;
                if (k == "mates" || k == "foes")
                {
                    y = Board(s, m, k == "mates" ? p.Team : 1 - p.Team, p, me, y, pick);
                    if (k == lastBoard && !look.NoCols.Contains("impact")) { y += 10; y += Wrapped(Analysis.ScoreHelp(m), Pad + 4, y, W - 2 * Pad - 8, 12, Theme.Dim); }
                }
                else if (k == "summary") y = Summary(s, m, p, y);
                else if (k == "tips") y = TipCards(m, p, y, 4, null);
                else if (k == "chart") y = Chart(m, p, y);
                else if (k == "build") y = Build(p, y, pick != null);
                else if (k == "impact") { var r = Items.For(s, m, p); if (r.Items.Count > 0) y = BuildFit(r, y); }     // the item cards would make the picture too tall to read in Discord
                if (y > was) y += Theme.Gap;
            }
            return y - Theme.Gap + Pad;
        }

        float Banner(Match m, Player p, float y)
        {
            const float H = 108;
            bool? won = m.Won(p.Team);
            Color c = won == null ? Theme.Dim : won.Value ? Theme.Win : Theme.Loss;
            Card(y, H);
            if (Theme.Look.Tint)
            {
                var r = new RectangleF(Pad, y, W - 2 * Pad, H);
                using (var path = Ui.Round(r, R))
                using (var b = new LinearGradientBrush(new RectangleF(r.X - 1, r.Y, r.Width + 2, r.Height), Color.FromArgb(78, c), Color.FromArgb(4, c), 0f)) g.FillPath(b, path);
            }
            Icon(Assets.HeroIcon(p.Hero), Pad + 18, y + 12, 84, Assets.Hero(p.Hero), false);
            float tx = Pad + 120;
            Text(won == null ? (m.Outcome == 2 ? "Draw" : "No result") : won.Value ? "Victory" : "Defeat", tx, y + 41, 38, true, won == null ? Theme.Ink : c);
            Text(m.ModeName + (m.Rounds.Count > 0 ? "  ·  " + m.RoundWins(p.Team) + "–" + m.RoundWins(1 - p.Team) : "") + "  ·  " + Analysis.Clock(m.Dur) + "  ·  " + m.Start.ToString("ddd d MMM yyyy, HH:mm"), tx, y + 77, 14.5f, false, Theme.Soft);
            if (!Program.Demo) Text("Match " + m.Id, W - Pad - 20, y + 77, 12.5f, false, Theme.Dim, 1);
            float rx = W - Pad - 20 - m.Rounds.Count * 72 + 6;
            for (int i = 0; i < m.Rounds.Count; i++, rx += 72)
            {
                bool w = m.Rounds[i].Winner == p.Team; Color rc = w ? Theme.Win : Theme.Loss;
                Box(rx, y + 24, 66, 26, Math.Min(13, R), Theme.Mix(Theme.Card, rc, .22));
                Text((w ? "W  " : "L  ") + Analysis.Clock(m.Rounds[i].Dur), rx + 33, y + 37, 12, true, Theme.Ink, 0);
                Hot(rx, y + 24, 66, 26, "Round " + (i + 1) + (w ? " won" : " lost") + " in " + Analysis.Clock(m.Rounds[i].Dur), null);
            }
            return y + H;
        }

        float Tabs(float y, Match m, Player p, int tab, Action<int> set) { return TabStrip(y, TabNames, tab, set, 2, Analysis.For(m, p).Count); }

        // ---- overview tab ----
        class Stat { public string Key, Label; public int Better; public Func<Player, double> V; public Func<double, string> Fmt; }

        static List<Stat> Stats(Match m, Player p)
        {
            var l = new List<Stat>(); double mins = Math.Max(1, m.Dur) / 60.0;
            Action<string, string, int, Func<Player, double>, Func<double, string>> add = (k, lab, b, v, f) => l.Add(new Stat { Key = k, Label = lab, Better = b, V = v, Fmt = f });
            add("kda", "K / D / A", 1, q => (q.K + q.A) / (double)Math.Max(1, q.D), null);
            add("dpm", "Damage / min", 1, q => q.Cur(St.Damage) / mins, Analysis.N);
            add("kp", "Kill participation", 1, q => Analysis.KillPart(m, q), Analysis.Pct);
            add("objective", "Objective damage", 1, q => q.Cur(St.Boss), Analysis.N);
            add("dead", "Time dead", -1, q => Analysis.DeadTime(m, q), v => Analysis.Clock((int)v));
            if (!m.Brawl) { add("spm", "Souls / min", 1, q => q.Net / mins, Analysis.N); add("lh", "Last hits", 1, q => q.LastHits, Analysis.N); }
            if (Analysis.Accuracy(p) >= 0) add("accuracy", "Accuracy", 1, Analysis.Accuracy, Analysis.Pct);
            add("healing", "Healing done", 0, q => q.Cur(St.Healing), Analysis.N);
            add("tpm", "Damage taken / min", 0, q => q.Cur(St.Taken) / mins, Analysis.N);
            return l.Take(8).ToList();
        }

        /// <summary>"32% above avg" against the other players, coloured by whether that is good.</summary>
        void Delta(Stat st, Match m, Player p, float x, float y, bool brief = false)
        {
            var vals = m.Players.Where(q => q != p).Select(st.V).Where(v => v >= 0).ToList();
            if (vals.Count == 0) return;
            double avg = vals.Average(), v0 = st.V(p);
            if (avg <= 0) { Text(v0 <= 0 ? "Same as lobby" : "Lobby avg is 0", x, y, 12, false, Theme.Dim); return; }
            double d = v0 / avg - 1;
            if (Math.Abs(d) < .05) { Text(brief ? "avg" : "About average", x, y, 12, false, Theme.Dim); return; }
            string t = d >= 1 ? (v0 / avg).ToString("0.0") + "× avg" : Analysis.Pct(Math.Abs(d)) + (brief ? "" : d > 0 ? " above avg" : " below avg");
            Color c = st.Better == 0 ? Theme.Dim : (d > 0) == (st.Better > 0) ? Theme.Win : Theme.Loss;
            Tri(x, y, 8, d > 0, c); Text(t, x + 13, y, 12, true, c);
        }

        float MatchOverview(SteamData s, Match m, Player p, Player me, float y, Action<Player> pick, Action allTips, Action openBuild)
        {
            const float H = 220, GW = 300;
            y = FocusStrip(s, m, p, y); y = BestStrip(s, m, p, y);
            // grade
            Panel(Pad, y, GW, H);
            string nm = s.NameOf(p); Color gc = GradeColor(p.Score);
            Text(p == me ? "Your grade" : (nm ?? Assets.Hero(p.Hero)) + "'s grade", Pad + 20, y + 28, 13, true, Theme.Dim, -1, GW - 40);
            Box(Pad + 20, y + 50, 96, 96, 48, Theme.Mix(Theme.Card, gc, .16));
            using (var pen = new Pen(Theme.Mix(Theme.Card, gc, .55), 2)) g.DrawEllipse(pen, Pad + 21, y + 51, 94, 94);
            Text(Analysis.Grade(p.Score), Pad + 68, y + 98, 52, true, gc, 0);
            Text(Analysis.GradeWord(p.Score), Pad + 134, y + 78, 21, true, Theme.Ink, -1, GW - 150);
            Text("Impact " + p.Score.ToString("0"), Pad + 134, y + 104, 13.5f, false, Theme.Soft);
            Text("#" + (1 + m.Players.Count(o => o.Score > p.Score)) + " of " + m.Players.Count + " in the lobby", Pad + 134, y + 125, 13, false, Theme.Dim);
            float bx = Pad + 20, bw = GW - 40, by = y + 176;
            Box(bx, by, bw, 6, 3, Theme.Raised); Box(bx, by, (float)(bw * Math.Min(100, p.Score) / 100), 6, 3, gc);
            Box(bx + bw / 2 - 1, by - 4, 2, 14, 1, Theme.Axis);
            Text("0", bx, by + 22, 11, false, Theme.Dim); Text("lobby avg 50", bx + bw / 2, by + 22, 11, false, Theme.Dim, 0); Text("100", bx + bw, by + 22, 11, false, Theme.Dim, 1);
            Hot(Pad, y, GW, H, "Grade S ≥ 72, A ≥ 60, B ≥ 48, C ≥ 38, D below.\n" + Analysis.ScoreHelp(m), null);

            // stat tiles
            var st = Stats(m, p);
            float sx = Pad + GW + Theme.Gap, sw = W - Pad - sx; int cols = 4, rows = (st.Count + cols - 1) / cols;
            float cw = sw / cols, rh = H / Math.Max(1, rows);
            Panel(sx, y, sw, H);
            for (int r = 1; r < rows; r++) HLine(sx + 16, sx + sw - 16, y + r * rh, Theme.Line);
            for (int i = 0; i < st.Count; i++)
            {
                var t = st[i]; float x = sx + i % cols * cw, ty = y + i / cols * rh;
                if (i % cols > 0) VLine(x, ty + 18, ty + rh - 18, Theme.Line);
                float lx = x + 20, c = ty + rh / 2;
                Text(t.Label, lx, c - 27, Fit(t.Label, 12.5f, false, cw - 28), false, Theme.Dim, -1, cw - 28);
                Text(t.Key == "kda" ? p.K + " / " + p.D + " / " + p.A : t.Fmt(t.V(p)), lx, c - 2, 23, true, Theme.Ink, -1, cw - 28);
                if (t.Key == "kda") { Text(Analysis.Ratio(p) + " ratio", lx, c + 25, 12, false, Theme.Dim); Delta(t, m, p, lx + Width(Analysis.Ratio(p) + " ratio", 12, false) + 8, c + 25, true); }
                else Delta(t, m, p, lx, c + 25);
                Hot(x, ty, cw, rh, Analysis.Help(t.Key), null);
            }
            y += H + Theme.Gap;

            y = AgainstUsual(s, m, p, y);
            y = TipCards(m, p, y, 2, allTips) + Theme.Gap;
            float bp = BuildPeek(s, m, p, y, openBuild);
            if (bp > y) y = bp + Theme.Gap;
            return Glance(s, m, p, me, y, pick);
        }

        /// <summary>Both teams side by side, one line per player.</summary>
        float Glance(SteamData s, Match m, Player sel, Player me, float y, Action<Player> pick)
        {
            float half = (W - 2 * Pad - Theme.Gap) / 2, rh = Math.Max(34, Theme.Row), h = 0;
            for (int side = 0; side < 2; side++)
            {
                int team = side == 0 ? sel.Team : 1 - sel.Team;
                var list = m.Team(team).OrderByDescending(q => q.Score).ToList();
                float x = Pad + side * (half + Theme.Gap), ty = y;
                h = Math.Max(h, 46 + list.Count * rh + 8);
                Panel(x, y, half, 46 + list.Count * rh + 8);
                string title = me == null ? "Team " + (team + 1) : team == me.Team ? "Your team" : "Enemy team";
                Text(title, x + 16, ty + 24, 14, true, Theme.Ink);
                bool? won = m.Won(team);
                if (won != null) Pill(won.Value ? "Won" : "Lost", x + 26 + Width(title, 14, true), ty + 24, won.Value ? Theme.Win : Theme.Loss);
                Text("K / D / A", x + half - 74, ty + 24, 11.5f, false, Theme.Dim, 1); Text("Grade", x + half - 16, ty + 24, 11.5f, false, Theme.Dim, 1);
                ty += 46;
                foreach (var q in list)
                {
                    var player = q; float mid = ty + rh / 2;
                    if (q == sel) { Box(x + 6, ty + 1, half - 12, rh - 2, R * .7f, Theme.Selected); Box(x + 6, ty + rh * .28f, 3, rh * .44f, 1.5f, Theme.Accent); }
                    Icon(Assets.HeroIcon(q.Hero), x + 16, mid - 13, 26, Assets.Hero(q.Hero), false);
                    string nm = s.NameOf(q);
                    Text(nm ?? Assets.Hero(q.Hero), x + 52, mid, 13.5f, q == sel, Theme.Ink, -1, half - 200);
                    Text(q.K + " / " + q.D + " / " + q.A, x + half - 74, mid, 13, false, Theme.Soft, 1);
                    Pill(Analysis.Grade(q.Score) + " " + q.Score.ToString("0"), x + half - 16, mid, GradeColor(q.Score), 11, 1);
                    if (pick != null) Hot(x, ty, half, rh, (nm != null ? nm + ", " : "") + Assets.Hero(q.Hero) + ": click to see this match from their side", () => pick(player));
                    ty += rh;
                }
            }
            return y + h;
        }

        // ---- scoreboard ----
        class Col { public string Key, Head; public float Want, Right, Slot; public Func<Player, string> Val; public Func<Player, double> Sort; }

        List<Col> Columns(Match m, float left, float right)
        {
            var all = new List<Col>();
            Action<string, string, float, Func<Player, string>, Func<Player, double>> col = (k, h, w, v, o) => all.Add(new Col { Key = k, Head = h, Want = w, Val = v, Sort = o });
            Func<int, Func<Player, double>> st = f => q => q.Cur(f);
            Func<Player, double> self = q => q.Cur(St.Healing) - q.Cur(St.MateHeal);
            col("impact", "Impact", 58, q => q.Score.ToString("0"), q => q.Score);
            col("kda", "K / D / A", 98, q => q.K + " / " + q.D + " / " + q.A, null);
            col("kp", "Kill part.", 62, q => Analysis.Pct(Analysis.KillPart(m, q)), q => Analysis.KillPart(m, q));
            if (!m.Brawl)
            {
                col("souls", "Souls", 62, q => Analysis.N(q.Net), q => q.Net);
                col("spm", "/ min", 54, q => Analysis.N(q.Net * 60.0 / m.Dur), null);
                col("lh", "LH / DN", 78, q => q.LastHits + " / " + q.Denies, null);
            }
            col("damage", "Damage", 66, q => Analysis.N(q.Cur(St.Damage)), st(St.Damage));
            col("objective", "Objective", 68, q => Analysis.N(q.Cur(St.Boss)), st(St.Boss));
            col("allyheal", "Ally heal", 64, q => Analysis.N(Analysis.Support(q)), Analysis.Support);
            col("selfheal", "Self heal", 64, q => Analysis.N(self(q)), self);
            col("taken", "Taken", 60, q => Analysis.N(q.Cur(St.Taken)), null);
            var cols = all.Where(c => !Theme.Look.NoCols.Contains(c.Key)).ToList();
            // share the width in proportion, but don't spread a few columns across the whole card
            float total = cols.Sum(c => c.Want), scale = total == 0 ? 1 : Math.Min(1.45f, (right - left) / total), x = right - total * scale;
            foreach (var c in cols) { c.Slot = c.Want * scale; x += c.Slot; c.Right = x; }
            return cols;
        }

        float Board(SteamData s, Match m, int team, Player sel, Player me, float y, Action<Player> pick)
        {
            var list = m.Team(team).OrderByDescending(x => x.Score).ToList();
            var cols = Columns(m, Pad + 216, W - Pad - 18);
            float rh = Theme.Row, ic = Math.Min(34, rh - 8);
            Card(y, 40 + rh * list.Count + 8);
            bool? won = m.Won(team);
            string title = me == null ? "Team " + (team + 1) : team == me.Team ? "Your team" : "Enemy team";
            Text(title, Pad + 16, y + 21, 14, true, Theme.Ink);
            if (won != null) Pill(won.Value ? "Won" : "Lost", Pad + 26 + Width(title, 14, true), y + 21, won.Value ? Theme.Win : Theme.Loss);
            // wide fonts shrink just enough that no heading or value reaches its neighbour
            float hp = 11.5f, vp = 13.5f;
            foreach (var c in cols)
            {
                while (hp > 7 && Width(c.Head, hp, false) > c.Slot - 8) hp -= .25f;
                foreach (var q in m.Players) while (vp > 8 && Width(c.Val(q), vp, true) > c.Slot - 6) vp -= .25f;
            }
            foreach (var c in cols)
            {
                Text(c.Head, c.Right, y + 21, hp, false, Theme.Dim, 1);
                Hot(c.Right - c.Slot + 4, y + 8, c.Slot - 4, 26, c.Key == "impact" ? Analysis.ScoreHelp(m) : Analysis.Help(c.Key), null);
            }
            y += 40;
            bool afterSel = false;
            foreach (var q in list)
            {
                var player = q; float mid = y + rh / 2;
                if (q == sel) { Box(Pad + 6, y + 1, W - 2 * Pad - 12, rh - 2, R * .7f, Theme.Selected); Box(Pad + 6, y + rh * .28f, 3, rh * .44f, 1.5f, Theme.Accent); }
                else if (!afterSel) HLine(Pad + 16, W - Pad - 16, y, Theme.Line);
                afterSel = q == sel;
                Icon(Assets.HeroIcon(q.Hero), Pad + 16, mid - ic / 2, ic, Assets.Hero(q.Hero), false);
                string nm = s.NameOf(q), hero = Assets.Hero(q.Hero);
                float nx = Pad + 16 + ic + 10, award = q.Mvp >= 1 && q.Mvp <= 3 ? 38 : 0, edge = cols.Count == 0 ? W - Pad - 20 : cols[0].Right - Math.Max(Theme.Look.Bars ? 50 : 34, Width(cols[0].Val(q), 13.5f, true) + 12);
                float nameMax = edge - award - nx;
                if (nm == null) Text(hero, nx, mid, 14, q == me, Theme.Ink, -1, nameMax);
                else { Text(nm, nx, mid - 7, 13.5f, true, Theme.Ink, -1, nameMax); Text(hero, nx, mid + 8, 11, false, Theme.Dim, -1, nameMax); }
                if (award > 0)
                {
                    Box(edge - 34, mid - 9, 34, 18, Math.Min(9, R), Theme.Mix(Theme.Card, Theme.Award, .2));
                    Text(q.Mvp == 1 ? "MVP" : q.Mvp == 2 ? "2nd" : "3rd", edge - 17, mid, 11, true, Theme.Award, 0);
                }
                foreach (var c in cols)
                {
                    string v = c.Val(q);
                    bool best = c.Sort != null && c.Sort(q) > 0 && m.Players.All(o => c.Sort(o) <= c.Sort(q)), bar = Theme.Look.Bars && (c.Key == "impact" || c.Key == "damage");
                    float ty = bar ? mid - 4 : mid;
                    Text(v, c.Right, ty, vp, best, best ? Theme.Ink : Theme.Soft, 1);
                    if (bar)
                    {
                        double top = m.Players.Max(c.Sort);
                        Box(c.Right - 40, mid + 8, 40, 3, 1.5f, Theme.Line); Box(c.Right - 40, mid + 8, (float)(40 * c.Sort(q) / Math.Max(1, top)), 3, 1.5f, best ? Theme.Accent : Theme.Mix(Theme.Card, Theme.Accent, .55));
                    }
                    else if (best) Box(c.Right - Width(v, vp, true), mid + 9, Width(v, vp, true), 2, 1, Theme.Accent);
                }
                if (pick != null) Hot(Pad, y, W - 2 * Pad, rh, null, () => pick(player));
                y += rh;
            }
            return y + 8;
        }

        float Summary(SteamData s, Match m, Player p, float y)
        {
            const float H = 84;
            string nm = s.NameOf(p), hero = Assets.Hero(p.Hero);
            Card(y, H);
            Icon(Assets.HeroIcon(p.Hero), Pad + 16, y + 14, 56, hero);
            Text(nm ?? hero, Pad + 86, y + 33, 21, true, Theme.Ink, -1, 320);
            Text((nm == null ? "" : hero + "  ·  ") + "#" + (1 + m.Players.Count(o => o.Score > p.Score)) + " impact of " + m.Players.Count, Pad + 86, y + 57, 13, false, Theme.Dim);

            var t = new List<string[]>();
            t.Add(new[] { Analysis.Grade(p.Score) + "  " + p.Score.ToString("0"), "Grade · impact" });
            t.Add(new[] { Analysis.Ratio(p), "KDA ratio" });
            t.Add(new[] { Analysis.N(p.Cur(St.Damage) * 60.0 / m.Dur), "Damage / min" });
            t.Add(new[] { Analysis.Clock(Analysis.DeadTime(m, p)), "Time dead" });
            double acc = Analysis.Accuracy(p);
            if (acc >= 0) t.Add(new[] { Analysis.Pct(acc), "Accuracy" });
            float x = W - Pad - 18 - t.Count * 104;
            foreach (var v in t)
            {
                if (v != t[0]) Box(x + 16, y + 24, 1, H - 48, 0, Theme.Line);
                Text(v[0], x + 104, y + 33, 22, true, v == t[0] ? GradeColor(p.Score) : Theme.Ink, 1); Text(v[1], x + 104, y + 57, Fit(v[1], 12, false, 78), false, Theme.Dim, 1); x += 104;
            }
            return y + H;
        }

        float TipCards(Match m, Player p, float y, int take, Action more)
        {
            var all = Analysis.For(m, p);
            float half = (W - 2 * Pad - Theme.Gap) / 2, x2 = Pad + half + Theme.Gap;
            var good = all.Where(i => i.Good).ToList(); var bad = all.Where(i => !i.Good).ToList();
            bool extra = more != null && (good.Count > take || bad.Count > take);
            good = good.Take(take).ToList(); bad = bad.Take(take).ToList();
            float h = Math.Max(Tips(good, 0, 0, half, "Went well", true, false), Tips(bad, 0, 0, half, "Work on", false, false));
            Panel(Pad, y, half, h); Panel(x2, y, half, h);
            Tips(good, Pad, y, half, "Went well", true, true);
            Tips(bad, x2, y, half, "Work on", false, true);
            if (extra)
            {
                string t = "All " + all.Count + " tips  →"; float tw = Width(t, 12.5f, true);
                Text(t, x2 + half - 16, y + 22, 12.5f, true, Theme.Accent, 1);
                Hot(x2 + half - 24 - tw, y + 8, tw + 16, 28, null, more);
            }
            return y + h;
        }

        float Tips(List<Insight> l, float x, float y, float w, string head, bool good, bool draw)
        {
            float y0 = y, tx = x + 42, tw = w - 58;
            if (draw) Text(head, x + 16, y + 22, 14, true, Theme.Ink);
            y += 42;
            if (l.Count == 0) { if (draw) Text(good ? "Nothing stood out from the rest of the lobby." : "Nothing to flag: strong across the board.", x + 16, y + 8, 13, false, Theme.Dim); return y + 30 - y0; }
            foreach (var i in l)
            {
                if (draw)
                {
                    Color c = good ? Theme.Win : Theme.Award;
                    Box(x + 14, y, 20, 20, 10, Theme.Mix(Theme.Card, c, .2));
                    using (var pen = new Pen(c, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        g.DrawLines(pen, good ? new[] { new PointF(x + 20, y + 10.5f), new PointF(x + 23, y + 13.5f), new PointF(x + 28.5f, y + 7) }
                            : new[] { new PointF(x + 20, y + 12), new PointF(x + 24, y + 8), new PointF(x + 28, y + 12) });
                    Text(i.Title, tx, y + 9, 15, true, Theme.Ink, -1, tw);
                }
                y += 23;
                y += draw ? Wrapped(i.Detail, tx, y, tw, 13, Theme.Dim) : g.MeasureString(i.Detail, F(13, false), new SizeF(tw, 1000), StringFormat.GenericTypographic).Height;
                y += 13;
            }
            return y + 4 - y0;
        }

        /// <summary>Standard: souls against lane opponents. Street Brawl: damage against the lobby average.</summary>
        float Chart(Match m, Player p, float y)
        {
            var lane = m.Team(1 - p.Team).Where(q => q.Lane == p.Lane).ToList();
            bool souls = m.Mode == 1 && lane.Count > 0;
            var vs = souls ? lane : m.Players.Where(q => q != p).ToList();
            int field = souls ? St.Net : St.Damage;
            string title = souls ? "Souls over time" : "Hero damage over time", a = Assets.Hero(p.Hero), b = souls ? "Lane opponents (avg)" : "Rest of lobby (avg)";
            var ts = new List<int> { 0 }; ts.AddRange(p.Snaps.Select(q => q.T).Where(q => q > 0));
            if (ts.Count < 3) return y;
            var va = ts.Select(q => p.At(field, q)).ToList(); var vb = ts.Select(q => vs.Average(z => z.At(field, q))).ToList();
            const float H = 236;
            Card(y, H);
            Text(title, Pad + 16, y + 22, 14, true, Theme.Ink);
            float lx = W - Pad - 16 - Width(b, 12, false); Text(b, lx, y + 22, 12, false, Theme.Dim); Box(lx - 22, y + 21, 16, 2, 0, Theme.Compare);
            lx -= 44 + Width(a, 12, false); Text(a, lx, y + 22, 12, false, Theme.Dim); Box(lx - 22, y + 21, 16, 2, 0, Theme.Accent);

            double max = Math.Max(1, Math.Max(va.Max(), vb.Max())), step = Math.Pow(10, Math.Floor(Math.Log10(max / 3)));
            foreach (int k in new[] { 1, 2, 5, 10 }) if (max / (step * k) <= 4.2) { step *= k; break; }
            double top = Math.Ceiling(max / step) * step;
            float x0 = Pad + 66, x1 = W - Pad - 24, y0 = y + H - 34, y1 = y + 48;
            Func<double, float> X = t => x0 + (float)(t / m.Dur) * (x1 - x0), Y = v => y0 - (float)(v / top) * (y0 - y1);
            for (double v = 0; v <= top + 1e-6; v += step) { HLine(x0, x1, Y(v), v == 0 ? Theme.Axis : Theme.Line); Text(v == 0 ? "0" : v >= 1000 ? (v / 1000).ToString("0.#") + "k" : v.ToString("0"), x0 - 10, Y(v), 11.5f, false, Theme.Dim, 1); }
            int every = m.Dur > 1800 ? 600 : m.Dur > 900 ? 300 : 120;
            for (int t = 0; t <= m.Dur; t += every) Text(t / 60 + ":00", X(t), y0 + 16, 11.5f, false, Theme.Dim, 0);
            var line = ts.Select((t, i) => new PointF(X(Math.Min(t, m.Dur)), Y(va[i]))).ToList();
            using (var area = new GraphicsPath())
            using (var fade = new LinearGradientBrush(new RectangleF(x0, y1 - 2, x1 - x0, y0 - y1 + 4), Color.FromArgb(60, Theme.Accent), Color.FromArgb(0, Theme.Accent), 90f))
            {
                area.AddLines(line.Concat(new[] { new PointF(line[line.Count - 1].X, y0), new PointF(x0, y0) }).ToArray()); area.CloseFigure();
                g.FillPath(fade, area);
            }
            for (int k = 1; k >= 0; k--)
            {
                var v = k == 0 ? va : vb; Color c = k == 0 ? Theme.Accent : Theme.Compare;
                using (var pen = new Pen(c, 2.2f) { LineJoin = LineJoin.Round }) g.DrawLines(pen, ts.Select((t, i) => new PointF(X(Math.Min(t, m.Dur)), Y(v[i]))).ToArray());
                float ex = X(Math.Min(ts[ts.Count - 1], m.Dur)), ey = Y(v[v.Count - 1]);
                Box(ex - 6, ey - 6, 12, 12, 6, Theme.Card); Box(ex - 4, ey - 4, 8, 8, 4, c);
            }
            for (int i = 1; i < ts.Count; i++)
            {
                float l = (X(ts[i - 1]) + X(ts[i])) / 2, r = i + 1 < ts.Count ? (X(ts[i]) + X(ts[i + 1])) / 2 : x1 + 10;
                Hot(l, y1 - 8, r - l, y0 - y1 + 16, Analysis.Clock(ts[i]) + "\n" + a + ": " + Analysis.N(va[i]) + "\n" + b + ": " + Analysis.N(vb[i]), null);
            }
            return y + H;
        }

        float Build(Player p, float y, bool live = true)
        {
            var l = p.Items.Where(i => i.Sold == 0 && Assets.IsItem(i.Id)).OrderBy(i => i.T).ToList();
            if (l.Count == 0) return y;
            const float sz = 44, gap = 8;
            int per = (int)((W - 2 * Pad - 32 + gap) / (sz + gap)), rows = (l.Count + per - 1) / per;
            float h = 42 + rows * (sz + gap) + 8;
            Card(y, h);
            Text("Final build, in purchase order", Pad + 16, y + 22, 14, true, Theme.Ink);
            if (live && !Still) Text("Hover an item for when it was bought", W - Pad - 16, y + 22, 11.5f, false, Theme.Dim, 1);
            for (int i = 0; i < l.Count; i++)
            {
                float x = Pad + 16 + i % per * (sz + gap), iy = y + 42 + i / per * (sz + gap);
                string n = Assets.Item(l[i].Id);
                Icon(Assets.ItemIcon(l[i].Id), x, iy, sz, n);
                Hot(x, iy, sz, sz, n + "\nBought at " + Analysis.Clock(l[i].T), null);
            }
            return y + h;
        }

        // ---- item impact ----
        float WrapH(string s, float w, float px) { return g.MeasureString(s, F(px, false), new SizeF(w, 1000), StringFormat.GenericTypographic).Height; }
        static Color[] SlotColors { get { return new[] { Theme.Compare, Theme.Win, Theme.Accent }; } }
        static Color[] DamageColors { get { return new[] { Theme.Compare, Theme.Accent, Theme.Dim }; } }

        /// <summary>A bar split into parts, with a 2 px gap between parts.</summary>
        void Split(float x, float y, float w, float h, double[] v, Color[] c)
        {
            double t = v.Sum();
            if (t <= 0) { Box(x, y, w, h, h / 2, Theme.Raised); return; }
            float at = x; int last = Array.FindLastIndex(v, z => z > 0);
            for (int i = 0; i < v.Length; i++)
            {
                if (v[i] <= 0) continue;
                float sw = i == last ? x + w - at : (float)(w * v[i] / t);
                Box(at, y, Math.Max(2, sw - (i == last ? 0 : 2)), h, Math.Min(h / 2, 3), c[i]);
                at += sw;
            }
        }
        float Legend(float x, float y, string[] names, double[] v, Color[] c)
        {
            double t = v.Sum();
            for (int i = 0; i < names.Length; i++)
            {
                Box(x, y - 4, 8, 8, 2, c[i]);
                string s = names[i] + " " + (t > 0 ? Analysis.Pct(v[i] / t) : "–");
                Text(s, x + 13, y, 12, false, Theme.Soft);
                x += 13 + Width(s, 12, false) + 18;
            }
            return y + 10;
        }
        float Points(List<string> l, float x, float y, float w, bool good)
        {
            Color c = good ? Theme.Win : Theme.Loss;
            foreach (var s in l)
            {
                float mid = y + 1 + Middle(12.5f, false);
                Box(x, mid - 6, 12, 12, 6, Theme.Mix(Theme.Card, c, .22));
                Text(good ? "+" : "–", x + 6, mid - .5f, 11, true, c, 0);
                y += Wrapped(s, x + 20, y + 1, w - 20, 12.5f, Theme.Ink) + 8;
            }
            return y;
        }
        float PointsH(List<string> l, float w) { return l.Sum(s => WrapH(s, w - 20, 12.5f) + 8); }
        /// <summary>Two titled lists, good then bad; returns the bottom. With draw false only measures.</summary>
        float TwoLists(string good, List<string> pros, string bad, List<string> cons, float x, float y, float w, bool draw)
        {
            float y0 = y;
            for (int k = 0; k < 2; k++)
            {
                var l = k == 0 ? pros : cons;
                if (draw) Text(k == 0 ? good : bad, x, y + 8, 12.5f, true, Theme.Ink);
                y += 24;
                if (l.Count == 0) { if (draw) Text("Nothing stood out this match.", x, y + 8, 12.5f, false, Theme.Dim); y += 22; }
                else y = draw ? Points(l, x, y, w, k == 0) : y + PointsH(l, w);
                if (k == 0) y += 12;
            }
            return y;
        }

        /// <summary>Everything about the build: fit, power over time, enemy answers, then one card per item.</summary>
        float Impact(SteamData s, Match m, Player p, float y)
        {
            var r = Items.For(s, m, p);
            if (r.Items.Count == 0) return y;
            y = BuildFit(r, y) + Theme.Gap;
            if (r.Windows.Count >= 2) y = Power(r, m, y) + Theme.Gap;
            if (r.Matrix && r.Foes.Count > 0) y = Answers(r, y) + Theme.Gap;

            float cw = (W - 2 * Pad - Theme.Gap) / 2, tw = cw - 32;
            Text("Item by item", Pad + 4, y + 10, 14, true, Theme.Ink);
            if (!Still) Text("Hover an item or a number for details", W - Pad - 4, y + 10, 11.5f, false, Theme.Dim, 1);
            y += 30;
            for (int i = 0; i < r.Items.Count; i += 2)
            {
                float rowH = 0;
                for (int j = i; j < Math.Min(i + 2, r.Items.Count); j++) rowH = Math.Max(rowH, CardH(r.Items[j], tw, m));
                for (int j = i; j < Math.Min(i + 2, r.Items.Count); j++) ItemCard(r.Items[j], m, Pad + (j - i) * (cw + Theme.Gap), y, cw, rowH);
                y += rowH + Theme.Gap;
            }
            return y - Theme.Gap;
        }

        /// <summary>Where the souls went and what the damage came from, beside the build's pros and cons.</summary>
        float BuildFit(BuildReport r, float y)
        {
            float lx = Pad + 20, lw = 410, rx = lx + lw + 36, rw = W - Pad - 20 - rx;
            float lh = 52 + 96 + (r.Matrix ? 2 * 74 : 0);
            float rh = TwoLists(null, r.Pros, null, r.Cons, rx, y + 52, rw, false) - y;
            float h = Math.Max(lh, rh) + 6;
            Card(y, h);
            Header(Pad, y, W - 2 * Pad, "How your build played", r.Matrix ? "Measured from the match's damage and healing records" : null);
            float cy = y + 52;
            Text("Souls in your final build", lx, cy + 8, 12.5f, true, Theme.Ink);
            Text(Analysis.N(r.Souls.Sum()), lx + lw, cy + 8, 12.5f, false, Theme.Dim, 1);
            cy += 22;
            Text("You", lx, cy + 7, 11.5f, false, Theme.Dim); Split(lx + 48, cy, lw - 48, 14, r.Souls, SlotColors);
            Hot(lx, cy - 4, lw, 22, string.Join("\n", Items.SlotNames.Select((n, i) => n + ": " + Analysis.N(r.Souls[i]) + " souls").ToArray()), null);
            cy += 22;
            Text("Lobby", lx, cy + 4, 11.5f, false, Theme.Dim); Split(lx + 48, cy, lw - 48, 8, r.Lobby, SlotColors);
            Hot(lx, cy - 4, lw, 16, "Average split of everyone else's final build in this match:\n" + string.Join("\n", Items.SlotNames.Select((n, i) => n + ": " + Analysis.Pct(r.Lobby[i] / Math.Max(1e-9, r.Lobby.Sum()))).ToArray()), null);
            cy += 8 + 20;
            cy = Legend(lx + 48, cy, Items.SlotNames, r.Souls, SlotColors) + 14;
            if (r.Matrix)
                for (int k = 0; k < 2; k++)
                {
                    var v = k == 0 ? r.Dealt : r.Taken;
                    Text(k == 0 ? "Your hero damage came from" : "Damage you took from heroes", lx, cy + 8, 12.5f, true, Theme.Ink);
                    Text(Analysis.N(v.Sum()), lx + lw, cy + 8, 12.5f, false, Theme.Dim, 1);
                    cy += 22;
                    Split(lx + 48, cy, lw - 48, 14, v, DamageColors);
                    string tip = string.Join("\n", Items.DamageNames.Select((n, i) => n + ": " + Analysis.N(v[i])).ToArray());
                    if (k == 1) tip += "\n\nBlocked by your bullet resist: " + Analysis.N(r.BlockBullet) + "\nBlocked by your spirit resist: " + Analysis.N(r.BlockSpirit);
                    Hot(lx, cy - 4, lw, 22, tip, null);
                    cy += 14 + 22;
                    cy = Legend(lx + 48, cy - 8, Items.DamageNames, v, DamageColors) + 14;
                }
            TwoLists("What worked", r.Pros, "What held you back", r.Cons, rx, y + 52, rw, true);
            VLine(rx - 18, y + 62, y + h - 18, Theme.Line);
            return y + h;
        }

        /// <summary>Your damage in each stretch against the lobby, with every purchase placed on the same timeline.</summary>
        float Power(BuildReport r, Match m, float y)
        {
            float x0 = Pad + 64, x1 = W - Pad - 24, ph = 120;
            Func<double, float> X = t => x0 + (float)(t / Math.Max(1, m.Dur)) * (x1 - x0);
            // icons in rows so none overlap
            const float IS = 28;
            var rows = new List<float>(); var place = new List<KeyValuePair<ItemLine, int>>();
            foreach (var l in r.Items.OrderBy(z => z.Buy.T))
            {
                float left = X(l.Buy.T) - IS / 2; int row = rows.FindIndex(e => e + 3 <= left);
                if (row < 0) { if (rows.Count < 4) { rows.Add(0); row = rows.Count - 1; } else row = rows.IndexOf(rows.Min()); }
                rows[row] = left + IS; place.Add(new KeyValuePair<ItemLine, int>(l, row));
            }
            var spikeWin = r.BestSpike == null ? null : r.Windows.FirstOrDefault(w => w.Bought.Contains(r.BestSpike));
            float h = 60 + ph + 30 + rows.Count * (IS + 4) + 16 + (spikeWin != null ? 20 : 0);
            Card(y, h);
            Header(Pad, y, W - 2 * Pad, "Power over time", "Your hero damage in each stretch, against the lobby average");
            float py1 = y + 62, py0 = py1 + ph;
            double max = Math.Max(2, r.Windows.Max(w => w.Ratio) * 1.12), top = Math.Ceiling(max * 2) / 2;
            Func<double, float> Y = v => py0 - (float)(v / top) * ph;
            for (double v = 0; v <= top + 1e-6; v += top > 3 ? 1 : .5)
            {
                HLine(x0, x1, Y(v), v == 0 ? Theme.Axis : Theme.Line);
                Text(v.ToString("0.#") + "×" + (Math.Abs(v - 1) < 1e-6 ? " avg" : ""), x0 - 10, Y(v), 11.5f, Math.Abs(v - 1) < 1e-6, Math.Abs(v - 1) < 1e-6 ? Theme.Compare : Theme.Dim, 1);
            }
            foreach (var w in r.Windows)
            {
                float a = X(w.A) + 3, b = X(w.B) - 3, top2 = Y(w.Ratio);
                Color c = w == spikeWin ? Theme.Win : Theme.Accent;
                Box(a, top2, Math.Max(2, b - a), py0 - top2, Math.Min(4, (b - a) / 2), Theme.Mix(Theme.Card, c, .75));
                if (b - a >= 36) Text(w.Ratio.ToString("0.0") + "×", (a + b) / 2, top2 - 10, 11.5f, true, Theme.Soft, 0);
                string tip = Analysis.Clock(w.A) + " – " + Analysis.Clock(w.B) + "\nYour hero damage: " + Analysis.N(w.Mine) + "\nLobby average: " + Analysis.N(w.Lobby) + "\nThat is " + w.Ratio.ToString("0.00") + "× the lobby"
                    + (w.Bought.Count > 0 ? "\n\nFirst stretch with: " + string.Join(", ", w.Bought.Select(z => z.Info.Name).ToArray()) : "")
                    + (w == spikeWin ? "\n\nYour biggest power spike." : "");
                Hot(a, py1 - 10, b - a, ph + 10, tip, null);
            }
            using (var pen = new Pen(Theme.Compare, 1.5f) { DashStyle = DashStyle.Dash }) g.DrawLine(pen, x0, Y(1), x1, Y(1));
            int every = m.Dur > 1800 ? 600 : m.Dur > 900 ? 300 : 120;
            for (int t = 0; t <= m.Dur; t += every) Text(t / 60 + ":00", X(t), py0 + 14, 11.5f, false, Theme.Dim, 0);
            float iy = py0 + 30;
            foreach (var kv in place)
            {
                var l = kv.Key; float cx = X(l.Buy.T), ty = iy + kv.Value * (IS + 4);
                VLine(cx, py0 + 1, ty, Theme.Line);
                Icon(Assets.ItemIcon(l.Info.Id), cx - IS / 2, ty, IS, l.Info.Name);
                if (l == r.BestSpike) using (var pen = new Pen(Theme.Win, 2)) using (var path = Ui.Round(new RectangleF(cx - IS / 2 - 1, ty - 1, IS + 2, IS + 2), Math.Min(R * .6f, 7))) g.DrawPath(pen, path);
                Hot(cx - IS / 2, ty, IS, IS, l.Info.Name + " at " + Analysis.Clock(l.Buy.T) + (l.HasSpike ? "\nYour damage: " + l.Before.ToString("0.0") + "× the lobby before, " + l.After.ToString("0.0") + "× after" : ""), null);
            }
            if (spikeWin != null) Text("Green: the stretch after " + r.BestSpike.Info.Name + ", your biggest jump. Dashed line: the lobby average.", x0, y + h - 18, 11.5f, false, Theme.Dim);
            return y + h;
        }

        /// <summary>Each enemy: damage both ways, what their defences blocked and healing they cut, beside the counter advice.</summary>
        float Answers(BuildReport r, float y)
        {
            float tx = Pad + 16, tw = 560, rx = tx + tw + 30, rw = W - Pad - 20 - rx, rowH = 44;
            float th = 52 + 26 + r.Foes.Count * rowH;
            float rh = TwoLists(null, r.CounterPros, null, r.CounterCons, rx, y + 52, rw, false) - y;
            float h = Math.Max(th, rh) + 12;
            Card(y, h);
            Header(Pad, y, W - 2 * Pad, "How the enemies answered your build", Still ? null : "Hover a row for the breakdown");
            string[] heads = { "You dealt", "They dealt", "Blocked", "Cut heal", "Kills" };
            float[] cx = { tx + 250, tx + 330, tx + 410, tx + 480, tx + tw - 4 };
            string[] tips = { "Hero damage you did to them.", "Hero damage they did to you.", "Your damage their resist, barriers and abilities stopped.", "Your healing their healing reduction stopped.", "Your kills on them – their kills on you." };
            float hy = y + 64;
            for (int i = 0; i < heads.Length; i++) { Text(heads[i], cx[i], hy, 11.5f, false, Theme.Dim, 1); Hot(cx[i] - 70, hy - 10, 72, 20, tips[i], null); }
            double most = Math.Max(1, r.Foes.Max(f => Math.Max(f.To.Sum(), f.From.Sum())));
            float ry = y + 78;
            foreach (var f in r.Foes)
            {
                float mid = ry + rowH / 2;
                HLine(tx, tx + tw, ry, Theme.Line);
                Icon(Assets.HeroIcon(f.P.Hero), tx, mid - 15, 30, f.Name, false);
                Text(f.Name, tx + 40, mid, 13.5f, true, Theme.Ink, -1, 140);
                for (int k = 0; k < 2; k++)
                {
                    double v = k == 0 ? f.To.Sum() : f.From.Sum();
                    Text(Analysis.N(v), cx[k], mid - 5, 13, true, Theme.Ink, 1);
                    float bw = 60 * (float)(v / most);
                    Box(cx[k] - bw, mid + 8, Math.Max(2, bw), 4, 2, k == 0 ? Theme.Accent : Theme.Loss);
                }
                Text(f.Blocked > 0 ? Analysis.N(f.Blocked) : "–", cx[2], mid, 13, false, f.Blocked > 0 ? Theme.Ink : Theme.Dim, 1);
                Text(f.Cut >= 10 ? Analysis.N(f.Cut) : "–", cx[3], mid, 13, false, f.Cut >= 10 ? Theme.Ink : Theme.Dim, 1);
                Text(f.IKilled + " – " + f.KilledMe, cx[4], mid, 13, true, f.IKilled > f.KilledMe ? Theme.Win : f.IKilled < f.KilledMe ? Theme.Loss : Theme.Soft, 1);
                var t = new List<string> { f.Name + " (" + Assets.Hero(f.P.Hero) + ")" };
                t.Add("You dealt: " + string.Join(", ", Items.DamageNames.Select((n, i) => n.ToLowerInvariant() + " " + Analysis.N(f.To[i])).ToArray()));
                t.Add("They dealt: " + string.Join(", ", Items.DamageNames.Select((n, i) => n.ToLowerInvariant() + " " + Analysis.N(f.From[i])).ToArray()));
                if (f.Blocks.Count > 0) t.Add("Their defences stopped of your damage:\n" + string.Join("\n", f.Blocks.OrderByDescending(z => z.Value).Select(z => "  " + z.Key + ": " + Analysis.N(z.Value)).ToArray()));
                if (f.Cuts.Count > 0) t.Add("Your healing they cut:\n" + string.Join("\n", f.Cuts.OrderByDescending(z => z.Value).Select(z => "  " + z.Key + ": " + Analysis.N(z.Value)).ToArray()));
                t.Add("You killed them " + f.IKilled + "×, they killed you " + f.KilledMe + "×");
                Hot(tx, ry, tw, rowH, string.Join("\n", t.ToArray()), null);
                ry += rowH;
            }
            TwoLists("What worked against them", r.CounterPros, "What they did to you", r.CounterCons, rx, y + 52, rw, true);
            VLine(rx - 16, y + 62, y + h - 18, Theme.Line);
            return y + h;
        }

        float CardH(ItemLine l, float tw, Match m)
        {
            float h = 76 + 50;
            if (l.UsualN > 0) h += 30;
            if (l.Output > 0 && l.Curve.Count(v => v > 0) >= 2) h += 44;
            h += PointsH(l.Pros, tw) + PointsH(l.Cons, tw);
            if (l.Pros.Count + l.Cons.Count == 0) h += 22;
            return h + 8;
        }

        void ItemCard(ItemLine l, Match m, float x, float y, float w, float h)
        {
            var it = l.Info; int si = it.SlotIndex;
            Panel(x, y, w, h);
            if (si >= 0) Box(x + 1, y + 16, 3, 44, 1.5f, SlotColors[si]);
            Icon(Assets.ItemIcon(it.Id), x + 16, y + 16, 44, it.Name);
            Color tc = l.Verdict > 0 ? Theme.Win : l.Verdict < 0 ? Theme.Loss : l.Measured ? Theme.Accent : Theme.Dim;
            string tag = l.Tag.Length > 0 ? l.Tag : "Stats";
            float pw = Width(tag, 11, true) + 16;
            Text(it.Name, x + 72, y + 30, 15, true, Theme.Ink, -1, w - 72 - pw - 28);
            Pill(tag, x + w - 16, y + 30, tc, 11, 1);
            string sub = (si >= 0 ? Items.SlotNames[si] : "Item") + "  ·  tier " + it.Tier + (it.Special ? "" : "  ·  " + Analysis.N(it.Cost) + " souls") + "  ·  bought " + Analysis.Clock(l.Buy.T) + (it.Active ? "  ·  active" : "");
            Text(sub, x + 72, y + 52, 12, false, Theme.Dim, -1, w - 88);
            Hot(x, y, w, 70, Items.Tip(l), null);

            // four numbers
            float cy = y + 76, cellW = (w - 32) / 4;
            Box(x + 16, cy, w - 32, 42, Math.Min(R * .7f, 8), Theme.Raised);
            var cells = new[]
            {
                new[] { "Output", l.Output > 0 ? Analysis.N(l.Output) : "–", "Damage to heroes, healing, regen and enemy healing stopped by this item" + (l.Grew.Count > 0 ? " and the parts it grew from" : "") + "." },
                new[] { "Per 1k souls", l.PerK > 0 ? Analysis.N(l.PerK) : "–", l.PerK > 0 ? "Output for every 1,000 souls it cost. #" + l.Rank + " of " + l.Ranked + " measured items in your build." : "Not measured or not bought with souls." },
                new[] { "After buying", l.HasSpike ? (l.Spike >= 0 ? "+" : "") + l.Spike.ToString("0.0") + "×" : "–", l.HasSpike ? "Your hero damage against the lobby went from " + l.Before.ToString("0.00") + "× in the stretch before buying it to " + l.After.ToString("0.00") + "× in the stretch after" + (l.With.Count > 0 ? ", bought together with " + string.Join(", ", l.With.ToArray()) : "") + "." : "No full stretch before and after this purchase to compare." },
                new[] { "Your record", l.RecW + l.RecL > 0 ? l.RecW + "–" + l.RecL : "–", "Your wins and losses in saved matches where this item was in your final build." }
            };
            for (int i = 0; i < 4; i++)
            {
                float ccx = x + 16 + i * cellW;
                if (i > 0) VLine(ccx, cy + 9, cy + 33, Theme.Line);
                Text(cells[i][0], ccx + 12, cy + 13, 11, false, Theme.Dim);
                Color vc = Theme.Ink;
                if (i == 2 && l.HasSpike) vc = l.Spike >= .2 ? Theme.Win : l.Spike <= -.25 ? Theme.Loss : Theme.Ink;
                if (i == 3 && l.RecW + l.RecL > 0) vc = l.RecW > l.RecL ? Theme.Win : l.RecW < l.RecL ? Theme.Loss : Theme.Ink;
                Text(cells[i][1], ccx + 12, cy + 30, 14, true, vc, -1, cellW - 18);
                if (i == 1 && l.Rank > 0) Text("#" + l.Rank, ccx + cellW - 10, cy + 30, 11, true, Theme.Dim, 1);
                Hot(ccx, cy, cellW, 42, cells[i][2], null);
            }
            cy += 50;
            if (l.UsualN > 0)
            {
                // this match's output per minute against the usual for the item; the tick marks the usual
                float bx = x + 16, bw = w - 32 - 150; double top = Math.Max(l.PerMin, l.Usual) * 1.1;
                Box(bx, cy + 4, bw, 8, 4, Theme.Raised);
                Box(bx, cy + 4, Math.Max(4, (float)(bw * l.PerMin / top)), 8, 4, tc);
                float ux = bx + (float)(bw * l.Usual / top);
                Box(ux - 1, cy - 1, 2, 18, 1, Theme.Ink);
                string rate = Analysis.N(l.PerMin) + " / min", norm = "usual " + Analysis.N(l.Usual); float free = w - 16 - (bx + bw + 12 - x) - 8, nw = Width(norm, Fit(norm, 12, false, free * .46f), false);
                Text(rate, bx + bw + 12, cy + 8, Fit(rate, 12.5f, true, free - nw), true, Theme.Ink);
                Text(norm, x + w - 16, cy + 8, Fit(norm, 12, false, free * .46f), false, Theme.Dim, 1);
                Hot(bx, cy - 4, w - 32, 24, "Output while held: " + Analysis.N(l.PerMin) + " a minute.\nThe tick is the average for " + it.Name + " in " + l.UsualN + " other builds in your saved matches of this mode.", null);
                cy += 30;
            }
            if (l.Output > 0 && l.Curve.Count(v => v > 0) >= 2)
            {
                // output in each stretch of the match
                Text("Output by stretch", x + 16, cy + 22, 11, false, Theme.Dim);
                float bx = x + 130, bw = w - 146, bh = 28, by = cy + 34; double mx = Math.Max(1, l.Curve.Max());
                int n = l.Curve.Length; float slot = bw / n;
                for (int k = 0; k < n; k++)
                {
                    float hh = (float)(bh * l.Curve[k] / mx);
                    if (l.Curve[k] > 0) Box(bx + k * slot + 1, by - hh, Math.Max(2, slot - 3), Math.Max(2, hh), 2, Theme.Accent);
                    else Box(bx + k * slot + 1, by - 2, Math.Max(2, slot - 3), 2, 1, Theme.Line);
                    int a = k == 0 ? 0 : m.Samples[k - 1], b = m.Samples[k];
                    Hot(bx + k * slot, by - bh - 4, slot, bh + 8, Analysis.Clock(a) + " – " + Analysis.Clock(b) + ": " + Analysis.N(l.Curve[k]), null);
                }
                cy += 44;
            }
            if (l.Pros.Count + l.Cons.Count == 0) Text("No clear pros or cons this match.", x + 16, cy + 8, 12.5f, false, Theme.Dim);
            cy = Points(l.Pros, x + 16, cy, w - 32, true);
            Points(l.Cons, x + 16, cy, w - 32, false);
        }

        /// <summary>The build in brief on the match overview, with a way into the full breakdown.</summary>
        float BuildPeek(SteamData s, Match m, Player p, float y, Action open)
        {
            var r = Items.For(s, m, p);
            if (r.Items.Count == 0) return y;
            const float H = 142;
            Card(y, H);
            Header(Pad, y, W - 2 * Pad, "Your build", null);
            if (open != null)
            {
                string link = "See how every item played  →"; float lw = Width(link, 12.5f, true);
                Text(link, W - Pad - 16, y + 23, 12.5f, true, Theme.Accent, 1);
                Hot(W - Pad - 16 - lw - 6, y + 8, lw + 12, 30, "Open the Build & items tab", open);
            }
            float ix = Pad + 16, iy = y + 58; const float IS = 30;
            int fit = (int)((380 + 4) / (IS + 4));
            foreach (var l in r.Items.Take(fit)) { Icon(Assets.ItemIcon(l.Info.Id), ix, iy, IS, l.Info.Name); Hot(ix, iy, IS, IS, l.Info.Name + (l.Tag.Length > 0 ? " · " + l.Tag : ""), open); ix += IS + 4; }
            if (r.Items.Count > fit) Text("+" + (r.Items.Count - fit), ix + 4, iy + IS / 2, 12, true, Theme.Dim);
            Split(Pad + 16, iy + IS + 12, 380, 8, r.Souls, SlotColors);
            Hot(Pad + 16, iy + IS + 6, 380, 18, string.Join("\n", Items.SlotNames.Select((n, i) => n + ": " + Analysis.N(r.Souls[i]) + " souls").ToArray()), null);

            var best = r.Items.Where(l => l.Verdict == 1).OrderByDescending(l => l.PerMin / Math.Max(1, l.Usual)).FirstOrDefault() ?? r.Items.Where(l => l.PerK > 0).OrderBy(l => l.Rank).FirstOrDefault();
            string issue = r.Cons.Concat(r.CounterCons).FirstOrDefault();
            var call = new List<string[]>
            {
                new[] { "Best item", best == null ? "–" : best.Info.Name, best == null ? "" : best.Verdict == 1 ? "above its usual output" : Analysis.N(best.PerK) + " output per 1k souls" },
                new[] { "Biggest power spike", r.BestSpike == null ? "–" : r.BestSpike.Info.Name, r.BestSpike == null ? "no clear jump" : r.BestSpike.Before.ToString("0.0") + "× → " + r.BestSpike.After.ToString("0.0") + "× lobby damage" },
            };
            float cx = Pad + 430, cw = 150;
            for (int i = 0; i < call.Count; i++, cx += cw + 10)
            {
                Text(call[i][0], cx, y + 64, 11.5f, false, Theme.Dim);
                Text(call[i][1], cx, y + 84, 14, true, Theme.Ink, -1, cw);
                Text(call[i][2], cx, y + 104, 11.5f, false, Theme.Soft, -1, cw);
            }
            float qx = cx, qw = W - Pad - 16 - qx;
            Text("Main thing to fix", qx, y + 64, 11.5f, false, Theme.Dim);
            if (issue == null) Text("Nothing stood out", qx, y + 84, 14, true, Theme.Win, -1, qw);
            else { Wrapped(Lines(issue, qw, 12.5f, 58), qx, y + 76, qw, 12.5f, Theme.Ink); Hot(qx, y + 56, qw, H - 60, issue, open); }
            return y + H;
        }

        /// <summary>Your items across the selected matches: games, record, output and timing.</summary>
        float ItemTable(SteamData s, List<Match> ms, float y)
        {
            var set = new HashSet<long>(ms.Select(m => m.Id));
            var rec = Items.Record(s, m => set.Contains(m.Id)).Where(x => x.Info != null).Take(10).ToList();
            if (rec.Count == 0) return y;
            const float RowH = 44;
            float h = 46 + 30 + rec.Count * RowH + 10;
            Card(y, h);
            Header(Pad, y, W - 2 * Pad, "Items you build", "Final builds in these matches · output compared with everyone else's builds of the same item");
            float x0 = Pad + 16, x1 = W - Pad - 16;
            float[] cx = { x0 + 420, x0 + 500, x0 + 590, x0 + 690, x1 - 140, x1 };
            string[] heads = { "Games", "Record", "Win rate", "Bought at", "Output / min", "vs usual" };
            for (int i = 0; i < heads.Length; i++) Text(heads[i], cx[i], y + 62, 11.5f, false, Theme.Dim, 1);
            float ry = y + 76;
            foreach (var x in rec)
            {
                float mid = ry + RowH / 2;
                HLine(x0, x1, ry, Theme.Line);
                int si = x.Info.SlotIndex;
                if (si >= 0) Box(x0, mid - 13, 3, 26, 1.5f, SlotColors[si]);
                Icon(Assets.ItemIcon(x.Info.Id), x0 + 10, mid - 15, 30, x.Info.Name);
                Text(x.Info.Name, x0 + 52, mid, 13.5f, true, Theme.Ink, -1, 300);
                Text(x.Games.ToString(), cx[0], mid, 13, false, Theme.Soft, 1);
                Text(x.W + "–" + x.L, cx[1], mid, 13, true, x.W > x.L ? Theme.Win : x.W < x.L ? Theme.Loss : Theme.Ink, 1);
                Text(x.W + x.L == 0 ? "–" : Analysis.Pct(x.Rate), cx[2], mid, 13, false, Theme.Soft, 1);
                Text(Analysis.Clock((int)x.BuyT), cx[3], mid, 13, false, Theme.Soft, 1);
                Text(x.Measured > 0 && x.PerMin > 0 ? Analysis.N(x.PerMin) : "–", cx[4], mid, 13, false, Theme.Soft, 1);
                if (x.Measured > 0 && x.PerMin > 0 && x.Usual > 0)
                {
                    double d = x.PerMin / x.Usual - 1; Color c = d >= .15 ? Theme.Win : d <= -.15 ? Theme.Loss : Theme.Soft;
                    Tri(cx[5] - Width(Analysis.Pct(Math.Abs(d)), 13, true) - 14, mid, 8, d >= 0, c);
                    Text(Analysis.Pct(Math.Abs(d)), cx[5], mid, 13, true, c, 1);
                }
                else Text("–", cx[5], mid, 13, false, Theme.Dim, 1);
                Hot(x0, ry, x1 - x0, RowH, x.Info.Name + ": in your final build " + x.Games + "×, " + x.W + " won and " + x.L + " lost. Bought at " + Analysis.Clock((int)x.BuyT) + " on average."
                    + (x.Usual > 0 ? "\nOutput " + Analysis.N(x.PerMin) + " a minute against " + Analysis.N(x.Usual) + " for everyone else who built it." : x.PerMin > 0 ? "\nOutput " + Analysis.N(x.PerMin) + " a minute; not enough other builds to compare." : "\nIts effect isn't recorded on its own."), null);
                ry += RowH;
            }
            return y + h;
        }

        // ---- overview across matches ----
        public static string ModeKey(Match m) { return m.Brawl ? "brawl" : m.Mode == 1 ? "standard" : "other"; }
        public static string ModeLabel(string k) { return k == "brawl" ? "Street Brawl" : k == "standard" ? "Standard" : k == "other" ? "Other modes" : "All modes"; }

        static List<Match> InMode(SteamData s, OverviewState st)
        {
            var all = s.Matches.Values.Where(m => s.Me(m) != null).OrderByDescending(m => m.Start).ToList();
            return st.Mode == "all" || !all.Any(m => ModeKey(m) == st.Mode) ? all : all.Where(m => ModeKey(m) == st.Mode).ToList();
        }
        /// <summary>Your matches under the page's mode and time filters, newest first. A filter that leaves nothing is ignored.</summary>
        public static List<Match> Mine(SteamData s, OverviewState st) { var l = InMode(s, st); var p = InPeriod(l, st.Period); return p.Count > 0 ? p : l; }

        /// <summary>The home page: totals, playstyle, form, calendar, heroes, stat tables and habits.</summary>
        public float Overview(SteamData s, OverviewState st, Action changed, Action<Match> open)
        {
            float y = Pad;
            var all = s.Matches.Values.Where(m => s.Me(m) != null).OrderByDescending(m => m.Start).ToList();
            if (all.Count == 0)
            {
                Card(y, 120);
                Text("Your overview", Pad + 20, y + 38, 24, true, Theme.Ink);
                Text("No matches with you in them yet. Open a match in Deadlock's match history and it appears here.", Pad + 20, y + 80, 13.5f, false, Theme.Dim);
                return y + 120 + Pad;
            }
            var modes = all.GroupBy(ModeKey).OrderByDescending(q => q.Count()).Select(q => q.Key).ToList();
            string mode = st.Mode != "all" && !modes.Contains(st.Mode) ? "all" : st.Mode;
            var inMode = InMode(s, st); var ms = Mine(s, st); string period = ms.Count < inMode.Count ? st.Period : "all"; var ps = ms.Select(s.Me).ToList(); int n = ms.Count;
            int wins = ms.Where((m, i) => m.Won(ps[i].Team) == true).Count(), losses = ms.Where((m, i) => m.Won(ps[i].Team) == false).Count();
            double imp = ps.Average(p => p.Score);

            if (st.Page == HeroPageIndex && changed == null) return HeroPage(s, ms, y, st, null, open) + Pad;      // the picture starts with the hero
            // header
            const float H = 132;
            Card(y, H);
            var fav = ps.GroupBy(p => p.Hero).OrderByDescending(q => q.Count()).First().Key;
            Icon(Assets.HeroIcon(fav), Pad + 20, y + 20, 92, Assets.Hero(fav));
            Text(s.NameOf(ps[0]) ?? "Your overview", Pad + 132, y + 50, 28, true, Theme.Ink, -1, 330);
            Text(n + " match" + (n == 1 ? "" : "es") + "  ·  " + ModeLabel(mode) + "  ·  " + (period == "session" ? ms[n - 1].Start.ToString("ddd d MMM") : ms[n - 1].Start.ToString("d MMM") + " – " + ms[0].Start.ToString("d MMM yyyy")), Pad + 132, y + 86, 13.5f, false, Theme.Dim, -1, 330);
            var big = new[]
            {
                new[] { wins + "–" + losses, "Record", "Wins and losses" + (n - wins - losses > 0 ? ", plus " + (n - wins - losses) + " without a result" : "") + "." },
                new[] { wins + losses == 0 ? "–" : Analysis.Pct(wins / (double)(wins + losses)), "Win rate", null },
                new[] { Analysis.Grade(imp) + " " + imp.ToString("0"), "Avg grade", "Average impact across these matches. 50 is the lobby average." },
                new[] { (ps.Sum(p => p.K + p.A) / (double)Math.Max(1, ps.Sum(p => p.D))).ToString("0.0"), "KDA ratio", "(Kills + assists) ÷ deaths, over all these matches." }
            };
            float bx = W - Pad - 20 - big.Length * 118;
            for (int i = 0; i < big.Length; i++, bx += 118)
            {
                if (i > 0) VLine(bx + 14, y + 36, y + H - 36, Theme.Line);
                Color vc = i == 2 ? GradeColor(imp) : i == 1 && wins + losses > 0 ? (wins >= losses ? Theme.Win : Theme.Loss) : Theme.Ink;
                Text(big[i][0], bx + 118, y + 56, 27, true, vc, 1);
                Text(big[i][1], bx + 118, y + 86, 12.5f, false, Theme.Dim, 1);
                if (big[i][2] != null) Hot(bx + 20, y + 30, 98, H - 60, big[i][2], null);
            }
            y += H + Theme.Gap;

            if (changed != null) y = TabStrip(y, HomeNames, st.Page, i => { st.Page = i; changed(); }) + Theme.Gap;
            if (changed != null && st.Page == GuidePageIndex) return GuidePage(y) + Pad;
            // mode and time filters, on one line when they fit
            if (changed != null)
            {
                var keys = new[] { "all" }.Concat(modes).ToList(); var names = keys.Select(k => ModeLabel(k) + "  " + Mine(s, new OverviewState { Mode = k, Period = period }).Count).ToList();
                var times = periods.Where(k => { int c = InPeriod(inMode, k).Count; return k == "all" || c > 0 && c < inMode.Count; }).ToList(); var tn = times.Select(k => PeriodLabel(k)).ToList();
                Func<List<string>, float, float> wide = (l, px) => l.Sum(q => Width(q, px, true) + 28) + 8 * (l.Count - 1); bool both = modes.Count > 1 && times.Count > 1, line = both && wide(names, 13) + wide(tn, 13) + 24 <= W - 2 * Pad; float top = y;
                if (modes.Count > 1) y = Pills(Pad, y, names, keys.IndexOf(mode), i => { st.Mode = keys[i]; changed(); }, 13) + (both && !line ? 8 : Theme.Gap);
                if (times.Count > 1) y = Pills(Pad, line ? top : y, tn, Math.Max(0, times.IndexOf(period)), i => { st.Period = times[i]; changed(); }, 13, 34, line ? 1 : -1, W - Pad) + Theme.Gap;
            }

            if (changed != null && st.Page == 0) y = HomeCards(s, inMode, y, st, changed, open) + Theme.Gap;
            if (st.Page == HeroPageIndex) return HeroPage(s, ms, y, st, changed, open) + Pad;
            if (st.Page == 2) return PlayersPage(s, ms, y) + Pad;
            if (st.Page == 3) return BestsPage(s, ms, y, open) + Pad;

            // playstyle and net wins
            const float LW = 330, RH = 316;
            float rx = Pad + LW + Theme.Gap, rw = W - Pad - rx;
            Panel(Pad, y, LW, RH); Panel(rx, y, rw, RH);
            Radar(ms, ps, Pad, y, LW, RH);
            History(ms, ps, rx, y, rw, RH, open);
            y += RH + Theme.Gap;

            // calendar and heroes
            float ch = CalendarHeight(ms, LW), hh = ByHero(ms, ps, rx, y, rw, st, changed, false);
            float bh = Math.Max(ch, hh);
            Panel(Pad, y, LW, bh); Panel(rx, y, rw, bh);
            Calendar(ms, ps, Pad, y, LW);
            ByHero(ms, ps, rx, y, rw, st, changed, true);
            y += bh + Theme.Gap;

            y = Tables(ms, ps, y) + Theme.Gap;
            float it = ItemTable(s, ms, y);
            if (it > y) y = it + Theme.Gap;
            y = Form(ms, ps, y, open) + Theme.Gap;

            // what keeps coming up
            var habits = Patterns.Find(ms, ps).OrderByDescending(q => q.Games).ToList(); float half = (W - 2 * Pad - Theme.Gap) / 2; int most = Math.Max(1, Math.Max(Math.Min(6, habits.Count(q => q.Good)), Math.Min(6, habits.Count(q => !q.Good))));
            float h = 58 + most * 30;
            for (int side = 0; side < 2; side++)
            {
                bool good = side == 0; var top = habits.Where(q => q.Good == good).Take(6).ToList(); float bx2 = Pad + side * (half + Theme.Gap);
                Panel(bx2, y, half, h);
                Header(bx2, y, half, good ? "Strengths that keep showing up" : "Keeps coming up", good || changed == null ? null : "click one to make it your focus");
                float ty = y + 64;
                if (top.Count == 0) Text("No repeated pattern yet.", bx2 + 16, ty, 13, false, Theme.Dim);
                foreach (var q in top)
                {
                    string key = q.Key, count = q.Games + " of " + q.Of + (q.Where == "games" ? "" : " Standard"); var a = HeroReport.Advice(key, good);
                    Text(Label(key, good), bx2 + 16, ty, 13.5f, !good && key == Focus.Key && changed != null, Theme.Ink, -1, half - 260);
                    Box(bx2 + half - 226, ty - 4, 100, 8, 4, Theme.Raised); Box(bx2 + half - 226, ty - 4, Math.Max(8, 100f * q.Games / q.Of), 8, 4, good ? Theme.Win : Theme.Award);
                    Text(count, bx2 + half - 16, ty, Fit(count, 13, false, 104), false, Theme.Dim, 1);
                    Hot(bx2, ty - 14, half, 28, a[0] + (a[1] == "" ? "" : "\nTry: " + a[1]) + "\nRecord when it happened: " + q.W + "–" + q.L, good || changed == null ? (Action)null : () => { Focus.Set(key); changed(); });
                    ty += 30;
                }
            }
            return y + h + Pad;
        }

        /// <summary>The largest size up to px at which the text fits the width.</summary>
        float Fit(string s, float px, bool bold, float w) { while (px > 7 && Width(s, px, bold) > w) px -= .25f; return px; }
        float CapsW(string t, float px) { return t.ToUpperInvariant().Sum(ch => (ch == ' ' ? px * .45f : Width(ch.ToString(), px, true)) + 1.1f); }
        /// <summary>Spaced capitals for card titles. Returns the width drawn.</summary>
        float Caps(string t, float x, float y, float px, Color c, int align = -1)
        {
            t = t.ToUpperInvariant(); const float track = 1.1f;
            Func<char, float> cw = ch => ch == ' ' ? px * .45f : Width(ch.ToString(), px, true);   // typographic width of a space is 0
            float w = t.Sum(ch => cw(ch) + track) - track;
            if (align == 1) x -= w; else if (align == 0) x -= w / 2;
            foreach (char ch in t) { if (ch != ' ') Text(ch.ToString(), x, y, px, true, c); x += cw(ch) + track; }
            return w;
        }
        /// <summary>Card title with a hairline under it; content starts 46 below y.</summary>
        void Header(float x, float y, float w, string t, string note = null)
        {
            float tw = Caps(t, x + 16, y + 23, 11.5f, Theme.Soft);
            if (note != null) Text(note, x + w - 16, y + 23, Fit(note, 11, false, w - tw - 44), false, Theme.Dim, 1);
            HLine(x + 1, x + w - 1, y + 44, Theme.Line);
        }
        /// <summary>A row of rounded choices; the chosen one is filled with the accent.</summary>
        float Pills(float x, float y, List<string> names, int on, Action<int> pick, float px = 12, float h = 34, int align = -1, float right = 0)
        {
            float total = names.Sum(t => Width(t, px, true) + 28) + 8 * (names.Count - 1);
            if (align == 1) x = right - total;
            for (int i = 0; i < names.Count; i++)
            {
                int k = i; float w = Width(names[i], px, true) + 28; bool sel = i == on;
                Box(x, y, w, h, Math.Min(h / 2, R + 4), sel ? Theme.Accent : Theme.Card);
                if (!sel) using (var p = Ui.Round(new RectangleF(x + .5f, y + .5f, w - 1, h - 1), Math.Min(h / 2, R + 4))) using (var pen = new Pen(Theme.Axis, 1)) g.DrawPath(pen, p);
                Text(names[i], x + w / 2, y + h / 2, px, true, sel ? Theme.OnAccent : Theme.Soft, 0);
                if (pick != null) Hot(x, y, w, h, null, () => pick(k));
                x += w + 8;
            }
            return y + h;
        }

        // ---- playstyle ----
        /// <summary>Six roles, each your average against the rest of the lobby: the dashed ring is the lobby average.</summary>
        void Radar(List<Match> ms, List<Player> ps, float x, float y, float w, float h)
        {
            Header(x, y, w, "Playstyle", "dashed ring = lobby avg");
            Func<Match, Player, Func<Player, double>, double, double> rel = (m, p, get, k) =>
            {
                double avg = m.Players.Where(q => q != p).Select(get).DefaultIfEmpty(0).Average();
                return (get(p) + k) / (avg + k + 1e-9);
            };
            var names = new[] { "Damage", "Farming", "Frontline", "Support", "Objectives", "Early game" };
            var help = new[]
            {
                "Hero damage dealt, against the rest of the lobby.",
                "Souls and last hits, against the rest of the lobby. Street Brawl gives everyone the same souls, so it sits near average there.",
                "Damage taken: how much of the enemy's attention you soak up.",
                "Healing and barriers given to teammates.",
                "Damage to guardians, walkers, shrines, the mid boss and the Patron.",
                "Hero damage in the opening minutes (the first 10, or the first third of a short match)."
            };
            var f = new Func<Match, Player, double>[]
            {
                (m, p) => rel(m, p, q => q.Cur(St.Damage), 0),
                (m, p) => (rel(m, p, q => q.Net, 0) + rel(m, p, q => q.LastHits, 5)) / 2,
                (m, p) => rel(m, p, q => q.Cur(St.Taken), 0),
                (m, p) => rel(m, p, Analysis.Support, 1500),
                (m, p) => rel(m, p, q => q.Cur(St.Boss), 1000),
                (m, p) => { double t = Math.Min(600, m.Dur / 3.0); return rel(m, p, q => q.At(St.Damage, t), 200); }
            };
            var ratio = f.Select(fn => ms.Select((m, i) => Math.Min(2.5, fn(m, ps[i]))).Average()).ToArray();
            var v = ratio.Select(r => (float)Math.Max(.05, Math.Min(1, r / 2))).ToArray();
            int best = Array.IndexOf(ratio, ratio.Max());

            float cx = x + w / 2, cy = y + 46 + (h - 46) / 2 + 4, rad = Math.Min(w / 2 - 92, (h - 46) / 2 - 42);
            Func<int, float, PointF> P = (i, r) => { double a = -Math.PI / 2 + i * Math.PI / 3; return new PointF(cx + (float)Math.Cos(a) * rad * r, cy + (float)Math.Sin(a) * rad * r); };
            foreach (float ring in new[] { .25f, .5f, .75f, 1f })
                using (var pen = new Pen(ring == .5f ? Theme.Axis : Theme.Line, 1) { DashStyle = ring == .5f ? DashStyle.Dash : DashStyle.Solid })
                    g.DrawPolygon(pen, Enumerable.Range(0, 6).Select(i => P(i, ring)).ToArray());
            using (var pen = new Pen(Theme.Line, 1)) for (int i = 0; i < 6; i++) g.DrawLine(pen, cx, cy, P(i, 1).X, P(i, 1).Y);
            var shape = Enumerable.Range(0, 6).Select(i => P(i, v[i])).ToArray();
            using (var b = new SolidBrush(Color.FromArgb(80, Theme.Accent))) g.FillPolygon(b, shape);
            using (var pen = new Pen(Theme.Accent, 2) { LineJoin = LineJoin.Round }) g.DrawPolygon(pen, shape);
            foreach (var pt in shape) { Box(pt.X - 4, pt.Y - 4, 8, 8, 4, Theme.Card); Box(pt.X - 2.5f, pt.Y - 2.5f, 5, 5, 2.5f, Theme.Accent); }
            float cp = 10.5f;                                   // one size for all six labels, small enough for the longest
            foreach (int i in new[] { 1, 2, 4, 5 }) { float room = w / 2 - 8 - Math.Abs(P(i, 1.2f).X - cx); while (cp > 7 && CapsW(names[i], cp) > room) cp -= .25f; }
            for (int i = 0; i < 6; i++)
            {
                var at = P(i, 1.2f); int al = Math.Abs(at.X - cx) < 4 ? 0 : at.X < cx ? 1 : -1;
                float ly = at.Y + (i == 0 ? -8 : i == 3 ? 8 : 0);
                Caps(names[i], at.X, ly - 6, cp, i == best ? Theme.Accent : Theme.Soft, al);
                string val = ratio[i].ToString("0.0") + "×";
                Text(val, at.X, ly + 9, 11, false, Theme.Dim, al);
                float lw = Width(names[i].ToUpperInvariant(), 10.5f, true) + 12;
                Hot(al == 0 ? at.X - lw / 2 : al == 1 ? at.X - lw : at.X, ly - 16, lw, 34, names[i] + ": " + val + " the lobby average\n" + help[i], null);
            }
        }

        // ---- net wins ----
        void History(List<Match> ms, List<Player> ps, float x, float y, float w, float h, Action<Match> open)
        {
            Header(x, y, w, "Win / loss history");
            int n = ms.Count;
            var res = Enumerable.Range(0, n).Select(i => { var r = ms[n - 1 - i].Won(ps[n - 1 - i].Team); return r == null ? 0 : r.Value ? 1 : -1; }).ToList();   // oldest first
            var cum = new List<int> { 0 }; foreach (int r in res) cum.Add(cum[cum.Count - 1] + r);
            int net = cum[n];
            Func<int, int, int, Tuple<int, int>> streak = (want, a, b) => { int bestLen = 0, bestEnd = -1, run = 0; for (int i = 0; i < n; i++) { run = res[i] == want ? run + 1 : 0; if (run > bestLen) { bestLen = run; bestEnd = i; } } return Tuple.Create(bestLen, bestEnd); };
            var ws = streak(1, 0, 0); var ls = streak(-1, 0, 0);
            int lastN = Math.Min(10, n), recent = res.Skip(n - lastN).Sum();

            // figures
            Text((net > 0 ? "+" : "") + net, x + w - 18, y + 23, 22, true, net > 0 ? Theme.Win : net < 0 ? Theme.Loss : Theme.Ink, 1);
            Text("net wins", x + w - 26 - Width((net > 0 ? "+" : "") + net, 22, true), y + 24, 12, false, Theme.Dim, 1);
            float fx = x + 16, fy = y + 66;
            Action<string, string, Color, string> fig = (label, val, c, tip) =>
            {
                Text(label, fx, fy, 12, false, Theme.Dim); float lw = Width(label, 12, false);
                Text(val, fx + lw + 6, fy, 12.5f, true, c); float vw = Width(val, 12.5f, true);
                Hot(fx - 4, fy - 12, lw + vw + 14, 24, tip, null); fx += lw + vw + 26;
            };
            fig("Last " + lastN, (recent > 0 ? "+" : "") + recent, recent > 0 ? Theme.Win : recent < 0 ? Theme.Loss : Theme.Ink, "Net wins over your last " + lastN + " matches.");
            fig("Best win streak", ws.Item1 + "W", ws.Item1 > 0 ? Theme.Win : Theme.Ink, "Most wins in a row.");
            fig("Worst loss streak", ls.Item1 + "L", ls.Item1 > 0 ? Theme.Loss : Theme.Ink, "Most losses in a row.");

            // chart
            int lo = Math.Min(0, cum.Min()), hi = Math.Max(0, cum.Max());
            int step = Math.Max(1, (int)Math.Ceiling((hi - lo + 2) / 4.0)); foreach (int k in new[] { 1, 2, 5, 10, 20, 50 }) if (k >= step) { step = k; break; }
            int top = (int)Math.Ceiling((hi + .5) / step) * step, bot = (int)Math.Floor((lo - .5) / step) * step;
            float x0 = x + 44, x1 = x + w - 20, y0 = y + h - 38, y1 = y + 94;
            Func<int, float> X = i => x0 + (x1 - x0) * i / Math.Max(1, n);
            Func<double, float> Y = v => y0 - (float)((v - bot) / (double)(top - bot)) * (y0 - y1);
            foreach (var band in new[] { new { S = ws, C = Theme.Win, T = "W" }, new { S = ls, C = Theme.Loss, T = "L" } })
                if (band.S.Item1 >= 2)
                {
                    float bx0 = X(band.S.Item2 + 1 - band.S.Item1), bx1 = X(band.S.Item2 + 1);
                    Box(bx0, y1, bx1 - bx0, y0 - y1, 0, Color.FromArgb(34, band.C));
                    using (var pen = new Pen(Color.FromArgb(120, band.C), 1) { DashStyle = DashStyle.Dash }) { g.DrawLine(pen, bx0, y1, bx0, y0); g.DrawLine(pen, bx1, y1, bx1, y0); }
                    Text(band.S.Item1 + band.T, (bx0 + bx1) / 2, y1 + 10, 11, true, band.C, 0);
                }
            for (int v = bot; v <= top; v += step)
            {
                if (v == 0) HLine(x0, x1, Y(v), Theme.Axis); else using (var pen = new Pen(Theme.Line, 1) { DashStyle = DashStyle.Dash }) g.DrawLine(pen, x0, Y(v), x1, Y(v));
                Text((v > 0 ? "+" : "") + v, x0 - 10, Y(v), 11, false, Theme.Dim, 1);
            }
            var pts = cum.Select((c, i) => new PointF(X(i), Y(c))).ToArray();
            using (var pen = new Pen(Theme.Accent, 2.2f) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts);
            if (n <= 40) for (int i = 1; i <= n; i++) { Color c = res[i - 1] > 0 ? Theme.Win : res[i - 1] < 0 ? Theme.Loss : Theme.Dim; Box(pts[i].X - 3.5f, pts[i].Y - 3.5f, 7, 7, 3.5f, c); }
            int labels = Math.Min(n, 5);
            for (int k = 0; k < labels; k++)
            {
                int i = labels == 1 ? n - 1 : (int)Math.Round(k * (n - 1) / (double)(labels - 1));
                Text(ms[n - 1 - i].Start.ToString("d MMM"), X(i + 1), y0 + 18, 11, false, Theme.Dim, k == 0 && labels > 1 ? -1 : k == labels - 1 ? 1 : 0);
            }
            for (int i = 0; i < n; i++)
            {
                var m = ms[n - 1 - i]; var p = ps[n - 1 - i]; float sx = (X(i) + X(i + 1)) / 2, sw = X(i + 1) - X(i);
                string tip = m.Start.ToString("ddd d MMM, HH:mm") + "\n" + Assets.Hero(p.Hero) + "  ·  " + (res[i] > 0 ? "Won" : res[i] < 0 ? "Lost" : "No result") + "  ·  " + p.K + " / " + p.D + " / " + p.A
                    + "\nNet wins after: " + (cum[i + 1] > 0 ? "+" : "") + cum[i + 1] + (open != null ? "\nClick to open" : "");
                var mm = m;
                Hot(X(i + 1) - sw / 2, y1, sw, y0 - y1, tip, open == null ? (Action)null : () => open(mm));
            }
        }

        // ---- calendar ----
        static DateTime Monday(DateTime d) { d = d.Date; return d.AddDays(-(((int)d.DayOfWeek + 6) % 7)); }
        static int Weeks(List<Match> ms, float w) { int fit = (int)((w - 60) / 22); int span = (int)((Monday(ms[0].Start) - Monday(ms[ms.Count - 1].Start)).TotalDays / 7) + 1; return Math.Max(1, Math.Min(Math.Min(fit, 16), Math.Max(span, 8))); }
        static float Cell(List<Match> ms, float w) { return Math.Min(28, (w - 60) / Weeks(ms, w)); }
        float CalendarHeight(List<Match> ms, float w) { return 46 + 26 + 7 * Cell(ms, w) + 46; }

        /// <summary>One square per day for the last weeks; the dot grows with games played and shows how the day went.</summary>
        void Calendar(List<Match> ms, List<Player> ps, float x, float y, float w)
        {
            Header(x, y, w, "Activity calendar", "bigger dot = more games");
            int weeks = Weeks(ms, w); float cell = Cell(ms, w), gx = x + 48, gy = y + 46 + 26;
            var first = Monday(ms[0].Start).AddDays(-7 * (weeks - 1));
            var days = ms.Select((m, i) => new { D = m.Start.Date, R = m.Won(ps[i].Team) }).Where(q => q.D >= first).GroupBy(q => q.D).ToDictionary(q => q.Key, q => q.ToList());
            int most = days.Count == 0 ? 1 : days.Values.Max(l => l.Count);
            string[] dn = { "Mon", "", "Wed", "", "Fri", "", "Sun" };
            for (int r = 0; r < 7; r++) if (dn[r] != "") Text(dn[r], x + 16, gy + r * cell + cell / 2, 10.5f, false, Theme.Dim);
            int lastMonth = -1;
            for (int c = 0; c < weeks; c++)
            {
                var wk = first.AddDays(7 * c);
                if (wk.Month != lastMonth && c < weeks - 1) { Text(wk.ToString("MMM"), gx + c * cell + 2, gy - 12, 10.5f, false, Theme.Dim); lastMonth = wk.Month; }
                for (int r = 0; r < 7; r++)
                {
                    var d = wk.AddDays(r); float cx = gx + c * cell, cy = gy + r * cell;
                    if (d > DateTime.Today) continue;
                    Box(cx + 1.5f, cy + 1.5f, cell - 3, cell - 3, Math.Min(4, R / 2), Theme.Raised);
                    var got = days.ContainsKey(d) ? days[d] : null;
                    if (got == null) { Hot(cx, cy, cell, cell, d.ToString("ddd d MMM") + ": no matches", null); continue; }
                    int wn = got.Count(q => q.R == true), ln = got.Count(q => q.R == false);
                    Color col = wn > ln ? Theme.Win : ln > wn ? Theme.Loss : Theme.Award;
                    float dot = (cell - 6) * (.42f + .58f * got.Count / (float)most);
                    Box(cx + cell / 2 - dot / 2, cy + cell / 2 - dot / 2, dot, dot, dot / 2, col);
                    Hot(cx, cy, cell, cell, d.ToString("ddd d MMM") + ": " + got.Count + " match" + (got.Count == 1 ? "" : "es") + ", " + wn + " won, " + ln + " lost", null);
                }
            }
            float ly = gy + 7 * cell + 24, lx = x + 16;
            foreach (var e in new[] { new { T = "More wins", C = Theme.Win }, new { T = "Even", C = Theme.Award }, new { T = "More losses", C = Theme.Loss } })
            { Box(lx, ly - 5, 10, 10, 5, e.C); Text(e.T, lx + 15, ly, 11, false, Theme.Dim); lx += 15 + Width(e.T, 11, false) + 16; }
        }

        // ---- heroes ----
        static readonly string[] heroSorts = { "net", "winrate", "grade", "games" };
        float ByHero(List<Match> ms, List<Player> ps, float x, float y, float w, OverviewState st, Action changed, bool draw)
        {
            var hs = ms.Select((m, i) => new { M = m, P = ps[i] }).GroupBy(q => q.P.Hero).Select(q =>
            {
                int wn = q.Count(z => z.M.Won(z.P.Team) == true), ln = q.Count(z => z.M.Won(z.P.Team) == false);
                return new
                {
                    Hero = q.Key, Games = q.Count(), W = wn, L = ln, Rate = wn + ln == 0 ? 0 : wn / (double)(wn + ln), Grade = q.Average(z => z.P.Score),
                    Kda = q.Average(z => z.P.K).ToString("0.0") + " / " + q.Average(z => z.P.D).ToString("0.0") + " / " + q.Average(z => z.P.A).ToString("0.0"),
                    Dpm = q.Average(z => z.P.Cur(St.Damage) * 60.0 / z.M.Dur)
                };
            }).ToList();
            int sort = Math.Max(0, Array.IndexOf(heroSorts, st.Sort));
            var order = (sort == 0 ? hs.OrderByDescending(q => q.W - q.L).ThenByDescending(q => q.Games) : sort == 1 ? hs.OrderByDescending(q => q.Rate).ThenByDescending(q => q.Games)
                : sort == 2 ? hs.OrderByDescending(q => q.Grade) : hs.OrderByDescending(q => q.Games).ThenByDescending(q => q.W - q.L)).Take(6).ToList();
            const float RowH = 52;
            float h = 46 + 50 + order.Count * RowH + 8;
            if (!draw) return h;
            Header(x, y, w, "Results by hero", changed == null ? null : "click a hero for the breakdown");
            Pills(x + 16, y + 58, new List<string> { "Net wins", "Win rate", "Grade", "Games" }, sort, changed == null ? (Action<int>)null : i => { st.Sort = heroSorts[i]; changed(); }, 11.5f, 28);
            float ty = y + 96;
            for (int i = 0; i < order.Count; i++, ty += RowH)
            {
                var q = order[i]; float mid = ty + RowH / 2;
                if (i > 0) HLine(x + 16, x + w - 16, ty, Theme.Line);
                Text((i + 1).ToString(), x + 24, mid, 13, true, Theme.Dim, 0);
                Icon(Assets.HeroIcon(q.Hero), x + 40, mid - 17, 34, Assets.Hero(q.Hero));
                Text(Assets.Hero(q.Hero), x + 86, mid - 8, 14, true, Theme.Ink, -1, w - 360);
                Text(q.Kda + "  ·  " + Analysis.N(q.Dpm) + " dmg/min", x + 86, mid + 10, 11.5f, false, Theme.Dim, -1, w - 360);
                string net = (q.W - q.L > 0 ? "+" : "") + (q.W - q.L);
                Text(net, x + w - 18, mid, 20, true, q.W > q.L ? Theme.Win : q.W < q.L ? Theme.Loss : Theme.Ink, 1);
                Pill(Analysis.Grade(q.Grade) + " " + q.Grade.ToString("0"), x + w - 74, mid, GradeColor(q.Grade), 11, 1);
                Text(q.W + q.L == 0 ? "–" : Analysis.Pct(q.Rate), x + w - 146, mid, 13, true, q.W + q.L == 0 ? Theme.Dim : q.Rate >= .5 ? Theme.Win : Theme.Loss, 1);
                Text(q.Games + (q.Games == 1 ? " game" : " games"), x + w - 202, mid, 12.5f, false, Theme.Soft, 1);
                Hot(x, ty, w, RowH, Assets.Hero(q.Hero) + ": " + q.W + " won, " + q.L + " lost, average grade " + Analysis.Grade(q.Grade) + " (" + q.Grade.ToString("0") + ")" + (changed == null ? "" : "\nClick for a full breakdown"), changed == null ? (Action)null : () => { st.Hero = q.Hero; st.Page = HeroPageIndex; changed(); });
            }
            return h;
        }

        // ---- stat tables ----
        float Tables(List<Match> ms, List<Player> ps, float y)
        {
            int n = ms.Count;
            Func<Func<Match, Player, double>, double> avg = f => ms.Select((m, i) => f(m, ps[i])).Average();
            var std = ms.Select((m, i) => i).Where(i => ps[i].Cur(St.Possible) > 0).ToList();
            var acc = ps.Select(Analysis.Accuracy).Where(a => a >= 0).ToList();
            var groups = new[]
            {
                new { T = "Matches", Rows = new[]
                {
                    new[] { "Total matches", n.ToString(), null },
                    new[] { "Avg length", Analysis.Clock((int)ms.Average(m => m.Dur)), null },
                    new[] { "Most played", Assets.Hero(ps.GroupBy(p => p.Hero).OrderByDescending(q => q.Count()).First().Key), null },
                    new[] { "MVP awards", ps.Count(p => p.Mvp == 1).ToString(), "Valve's own MVP award for the match." },
                    new[] { "Top 3 finishes", ps.Count(p => p.Mvp >= 1 && p.Mvp <= 3).ToString(), "MVP, 2nd or 3rd in Valve's awards." }
                } },
                new { T = "Combat", Rows = new[]
                {
                    new[] { "Kill participation", Analysis.Pct(avg((m, p) => Analysis.KillPart(m, p))), Analysis.Help("kp") },
                    new[] { "Kills / match", avg((m, p) => p.K).ToString("0.0"), null },
                    new[] { "Damage / min", Analysis.N(avg((m, p) => p.Cur(St.Damage) * 60.0 / m.Dur)), Analysis.Help("dpm") },
                    new[] { "Damage / life", Analysis.N(ps.Sum(p => (double)p.Cur(St.Damage)) / ps.Sum(p => p.D + 1.0)), "Hero damage dealt per life: total damage ÷ (deaths + 1)." },
                    new[] { "Taken / min", Analysis.N(avg((m, p) => p.Cur(St.Taken) * 60.0 / m.Dur)), Analysis.Help("tpm") }
                } },
                new { T = "Economy", Rows = new[]
                {
                    new[] { "Souls / min", Analysis.N(avg((m, p) => p.Net * 60.0 / m.Dur)), Analysis.Help("spm") },
                    new[] { "Last hits / match", avg((m, p) => p.LastHits).ToString("0"), Analysis.Help("lh") },
                    new[] { "Denies / match", avg((m, p) => p.Denies).ToString("0.0"), Analysis.Help("lh") },
                    new[] { "Troopers secured", std.Count == 0 ? "–" : Analysis.Pct(std.Average(i => Math.Min(1, ps[i].Cur(St.Creeps) / (double)ps[i].Cur(St.Possible)))), "Share of the troopers available to you that you killed." },
                    new[] { "Souls lost to deaths", Analysis.N(avg((m, p) => p.Cur(St.DeathLoss))), "Average souls dropped by dying, per match." }
                } },
                new { T = "Misc", Rows = new[]
                {
                    new[] { "Accuracy", acc.Count == 0 ? "–" : Analysis.Pct(acc.Average()), Analysis.Help("accuracy") },
                    new[] { "Obj. damage / match", Analysis.N(avg((m, p) => p.Cur(St.Boss))), Analysis.Help("objective") },
                    new[] { "Obj. damage / min", Analysis.N(avg((m, p) => p.Cur(St.Boss) * 60.0 / m.Dur)), Analysis.Help("objective") },
                    new[] { "Healing / match", Analysis.N(avg((m, p) => p.Cur(St.Healing))), Analysis.Help("healing") },
                    new[] { "Time dead / match", Analysis.Clock((int)avg((m, p) => Analysis.DeadTime(m, p))), Analysis.Help("dead") }
                } }
            };
            float cw = (W - 2 * Pad - 3 * Theme.Gap) / 4, h = 46 + 5 * 30 + 12, x = Pad;
            foreach (var gr in groups)
            {
                Panel(x, y, cw, h);
                Caps(gr.T, x + 16, y + 23, 11.5f, Theme.Accent); HLine(x + 1, x + cw - 1, y + 44, Theme.Line);
                float ry = y + 46 + 6;
                foreach (var r in gr.Rows)
                {
                    Text(r[0], x + 16, ry + 15, Fit(r[0], 12, false, cw - 100), false, Theme.Dim);
                    Text(r[1], x + cw - 16, ry + 15, 12.5f, true, Theme.Ink, 1, 110);
                    if (r[2] != null) Hot(x, ry, cw, 30, r[2], null);
                    ry += 30;
                }
                x += cw + Theme.Gap;
            }
            return y + h;
        }

        /// <summary>Impact per match as bars, oldest on the left; a bar opens its match.</summary>
        float Form(List<Match> ms, List<Player> ps, float y, Action<Match> open)
        {
            int n = Math.Min(20, ms.Count); const float H = 258;
            Card(y, H);
            Text("Impact in your last " + (n == 1 ? "match" : n + " matches"), Pad + 16, y + 24, 14, true, Theme.Ink);
            Text(open != null ? "50 is the lobby average. Click a bar to open that match." : "50 is the lobby average.", Pad + 16, y + 46, 12, false, Theme.Dim);
            bool anyWin = false, anyLoss = false;
            for (int i = 0; i < n; i++) { var w = ms[i].Won(ps[i].Team); anyWin |= w == true; anyLoss |= w == false; }
            float lx = W - Pad - 16;
            foreach (var e in new[] { new { On = anyLoss, T = "Lost", C = Theme.Loss }, new { On = anyWin, T = "Won", C = Theme.Win } })
            {
                if (!e.On) continue;
                lx -= Width(e.T, 12, false); Text(e.T, lx, y + 24, 12, false, Theme.Dim); lx -= 18; Box(lx, y + 19, 10, 10, 2, e.C); lx -= 16;
            }
            float x0 = Pad + 50, x1 = W - Pad - 20, top = y + 70, base0 = y + H - 50;
            Func<double, float> Y = v => base0 - (float)(Math.Min(100, v) / 100) * (base0 - top);
            foreach (int v in new[] { 0, 25, 50, 75, 100 })
            {
                if (v == 50) using (var pen = new Pen(Theme.Axis, 1) { DashStyle = DashStyle.Dash }) g.DrawLine(pen, x0, Y(v), x1, Y(v));
                else HLine(x0, x1, Y(v), v == 0 ? Theme.Axis : Theme.Line);
                Text(v.ToString(), x0 - 10, Y(v), 11.5f, false, v == 50 ? Theme.Soft : Theme.Dim, 1);
            }
            float slot = (x1 - x0) / Math.Max(n, 8), bw = Math.Min(30, slot * .6f), ic = Math.Min(24, slot - 6);
            for (int k = 0; k < n; k++)
            {
                int i = n - 1 - k; var m = ms[i]; var p = ps[i]; bool? w = m.Won(p.Team);
                Color c = w == null ? Theme.Dim : w.Value ? Theme.Win : Theme.Loss;
                float cx = x0 + ((x1 - x0) - slot * n) / 2 + slot * (k + .5f), bt = Y(p.Score), r = Math.Min(4, bw / 2);
                Box(cx - bw / 2, bt, bw, base0 - bt, r, c); Box(cx - bw / 2, base0 - r, bw, r, 0, c);
                Text(p.Score.ToString("0"), cx, bt - 10, 11, true, Theme.Soft, 0);
                if (ic >= 12) Icon(Assets.HeroIcon(p.Hero), cx - ic / 2, base0 + 8, ic, Assets.Hero(p.Hero), false);
                string tip = m.Start.ToString("ddd d MMM, HH:mm") + "  ·  " + Analysis.Ago(m.Start) + "\n" + Assets.Hero(p.Hero) + "  ·  " + p.K + " / " + p.D + " / " + p.A + "  ·  " + (w == null ? "No result" : w.Value ? "Won" : "Lost")
                    + "\nGrade " + Analysis.Grade(p.Score) + ", impact " + p.Score.ToString("0") + (open != null ? "\nClick to open" : "");
                var mm = m;
                Hot(cx - slot / 2, top - 16, slot, base0 - top + 16 + 8 + ic, tip, open == null ? (Action)null : () => open(mm));
            }
            return y + H;
        }

        public static string Label(string key, bool good)
        {
            switch (key)
            {
                case "damage": return good ? "High hero damage" : "Low hero damage";
                case "kp": return good ? "High kill participation" : "Missing from kills";
                case "deaths": return good ? "Staying alive" : "Too many deaths";
                case "nemesis": return "Dying to the same enemy";
                case "burst": return "Getting burst down";
                case "objectives": return good ? "Objective pressure" : "Little objective damage";
                case "support": return "Healing the team";
                case "antiheal": return "No healing reduction";
                case "lane": return good ? "Winning lane" : "Behind out of lane";
                case "creeps": return "Troopers left behind";
                case "camps": return "Few jungle camps";
                case "souls": return good ? "Strong income" : "Low soul income";
                case "deathloss": return "Souls dropped on death";
                case "alone": return "Caught alone";
                case "quiet": return "Quiet stretches";
                case "gap-damage": return "Room to grow: hero damage";
                case "gap-kp": return "Room to grow: kill participation";
                case "gap-deaths": return "Room to grow: staying alive";
                case "gap-objectives": return "Room to grow: objective damage";
                case "deadobj": return "Dead when objectives fell";
            }
            return key;
        }
    }
}
