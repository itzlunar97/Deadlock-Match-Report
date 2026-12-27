using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>What the Macro tab has open: the part of the match, the chosen moment, and the second its map stands at.</summary>
    class MacroView
    {
        public long Id; public int Slot, Part, Pick = -1, Ask = -1; public bool AskTop; public double At; public bool Playing; public float MapY;     // Ask: the time of a moment to open, AskTop: a highlight instead of a death or a chance; MapY: where the map is on the page
        /// <summary>Starts over when another match or another player is on the page.</summary>
        public MacroView For(Match m, Player p) { if (Id != m.Id || Slot != p.Slot) { Id = m.Id; Slot = p.Slot; Part = 0; Pick = Ask = -1; At = 0; Playing = false; } return this; }
        public void Open(List<Moment> all, int i) { Pick = i; At = all[i].Death || all[i].Top != null ? all[i].To : all[i].From; }
    }

    /// <summary>The one part of a page that can move: the map, while a moment plays. The window redraws just this area.</summary>
    class Film { public RectangleF Area; public double From, To; public Action<Canvas, double> Draw; }

    /// <summary>A window onto the map: what is in its middle and how far it reaches, in map units. Your own base is always at the bottom.</summary>
    class Lens
    {
        public RectangleF R; public double X, Y, Half; public int Turn = 1;             // -1 for the second team
        float K { get { return R.Width / (float)(2 * Half); } }
        public PointF At(double x, double y) { return new PointF(R.X + R.Width / 2 + (float)(Turn * x - X) * K, R.Y + R.Height / 2 - (float)(Turn * y - Y) * K); }
        public float Metres(double v) { return (float)(v * 39.37) * K; }
        public static Lens Of(RectangleF r, int team, double x, double y, double half) { int g = team == 0 ? 1 : -1; return new Lens { R = r, Turn = g, X = g * x, Y = g * y, Half = half }; }
    }

    /// <summary>The Macro tab: where you were, when, and what your team made of it.</summary>
    partial class Canvas
    {
        public static readonly MacroView Replay = new MacroView();
        /// <summary>Set by the window: scrolls to a height on the page.</summary>
        public Action<float> ScrollTo;
        /// <summary>Set by the window: plays the chosen moment, or stops it.</summary>
        public Action PlayMoment;
        /// <summary>Set by the window: shows the chosen moment at a second of the match.</summary>
        public Action<double> SeekMoment;
        /// <summary>Filled in while drawing when a moment is open.</summary>
        public Film Film;

        float MacroPage(SteamData s, Match m, Player p, float y, Action<Player> pick, Action redraw)
        {
            if (p.Macro == null)
            {
                string why = m.Moved ? "In this match the objectives fell in other places than this version of the app knows, so an update must have changed the map. The coach would be wrong about where you were, so it says nothing. A newer version of the app may know the new map: More > Check for updates."
                    : Macro.Teams(m) ? "This match file doesn't say enough about where everyone was and what they did, so there is nothing to coach from." : "Macro is about playing around your team, so there is nothing to coach in a match without teammates.";
                float w = W - 2 * Pad - 32, h = 74 + WrapH(why, w, 13.5f); Card(y, h); Header(Pad, y, W - 2 * Pad, "Macro"); Wrapped(why, Pad + 16, y + 53, w, 13.5f, Theme.Dim); return y + h;
            }
            var tracks = s.Movement(m); if (!m.Players.All(q => tracks.ContainsKey(q.Slot))) tracks = new Dictionary<int, Track>();
            var all = Highlights.With(Coach.Moments(m, p, tracks), m, p); var v = Replay.For(m, p); if (v.Pick >= all.Count) v.Pick = -1;
            if (v.Ask >= 0) { int k = all.FindIndex(q => q.T == v.Ask && (q.Top != null) == v.AskTop); if (k < 0) k = all.FindIndex(q => q.T == v.Ask); v.Ask = -1; if (k >= 0) { v.Open(all, k); if (v.Part > 0 && PartOf(m, all[k].T) != v.Part) v.Part = 0; } }
            y = MacroGrade(s, m, p, y) + Theme.Gap;
            y = CoachCard(m, p, all, y, Watcher(m, p, redraw == null ? (Action<int>)null : t => redraw())) + Theme.Gap;
            v.MapY = y; y = MapCard(m, p, tracks, all, v, y, redraw) + Theme.Gap;
            y = Math.Max(ByNumbers(s, m, p, y), TimeSpent(m, p, y)) + Theme.Gap;
            if (tracks.Count > 0) y = (m.Brawl ? RoundRows(s, m, p, tracks, y) : PlayersUp(m, p, tracks, y)) + Theme.Gap;
            if (m.Mode == 1 && p.Income.Sum() > 0) y = Income(m, p, y) + Theme.Gap;
            y = MacroBoard(s, m, p, y, pick) + 12;
            var gone = Uneven.Gone(m, p); string note = gone == null ? "" : " " + (s.NameOf(gone) ?? Assets.Hero(gone.Hero)) + " left at " + Analysis.Clock(gone.Left) + ", so your team was a player short from then on. The tips don't blame you for that, but the numbers and the grade include it.";
            return y + Wrapped(Macro.ScoreHelp + " Positions are recorded once a second, so a number can be a second or two off." + note, Pad + 4, y, W - 2 * Pad - 8, 12, Theme.Dim);
        }

        /// <summary>Opens a moment on the Macro tab and scrolls to its map. go switches tabs; null in a picture.</summary>
        Action<int> Watcher(Match m, Player p, Action<int> go)
        {
            if (go == null) return null; return t => { var v = Replay.For(m, p); v.Ask = t; v.AskTop = false; go(MacroTab); if (ScrollTo != null) ScrollTo(v.MapY - 10); };
        }
        Action<Highlight> TopWatcher(Match m, Player p, Action<int> go)
        {
            if (go == null) return null; return h => { var v = Replay.For(m, p); v.Ask = h.T; v.AskTop = true; go(MacroTab); if (ScrollTo != null) ScrollTo(v.MapY - 10); };
        }
        /// <summary>Moments to look at again, each a button that opens it on the map. Returns the height they take.</summary>
        float Again(List<int> ts, float x, float y, float w, Action<int> watch, bool draw)
        {
            if (watch == null || ts == null || ts.Count == 0) return 0; if (!draw) return 32;
            float mid = y + 19, px = x; Text("Watch again", px, mid, 12, false, Theme.Dim); px += Width("Watch again", 12, false) + 10;
            foreach (int t in ts.Distinct().OrderBy(q => q)) { int at = t; float cw = Width(Analysis.Clock(t), 12, true) + 18; if (px + cw > x + w) break; TimeChip(t, px, mid, cw, 24, 12); Hot(px, mid - 12, cw, 24, "See " + Analysis.Clock(t) + " on the map", () => watch(at), 8); px += cw + 6; }
            return 32;
        }
        void TimeChip(int t, float x, float mid, float w, float h, float px) { Box(x, mid - h / 2, w, h, Math.Min(8, R), Theme.Raised); Text(Analysis.Clock(t), x + w / 2, mid, px, true, Theme.Ink, 0); }

        // ---- the grade and its parts ----
        static string MacroWord(double s) { s = Math.Floor(s + .5); return s >= 72 ? "Outstanding" : s >= 60 ? "Strong" : s >= 48 ? "Solid" : s >= 38 ? "Below average" : "Costly choices"; }
        static int MacroRank(Match m, Player p) { return 1 + m.Players.Count(q => q.Macro != null && q.Macro.Score > p.Macro.Score); }

        float MacroGrade(SteamData s, Match m, Player p, float y)
        {
            const float GW = 270, H = 284, Row = 46; var parts = Coach.Parts(m, p); bool mine = p == s.Me(m); double sc = p.Macro.Score;
            Dial(Pad, y, GW, H, mine ? "Your macro" : (s.NameOf(p) ?? Assets.Hero(p.Hero)) + "'s macro", MacroRank(m, p), m.Players.Count, sc, "macro", MacroWord(sc), "Macro is where you are and when you fight, as opposed to how well you aim\n" + Macro.ScoreHelp);
            float x = Pad + GW + Theme.Gap, w = W - Pad - x, right = x + w - 16, bw = 128, bx = right - 112 - 18 - bw, mid = bx + bw / 2; Panel(x, y, w, H); Header(x, y, w, "What it's made of"); Text("Lobby average", mid, y + 27, 11.5f, false, Theme.Dim, 0); Text("You / lobby", right, y + 27, 11.5f, false, Theme.Dim, 1);
            VLine(mid, y + 44, y + 48 + 5 * Row - 4, Theme.Axis); float ry = y + 48;
            for (int i = 0; i < parts.Count; i++, ry += Row)
            {
                var q = parts[i]; float c = ry + Row / 2, tw = bx - 16 - x - 16; double d = Math.Max(-50, Math.Min(50, q.Score - 50));
                if (i > 0) HLine(x + 16, bx - 14, ry, Theme.Line);
                Text(q.Name, x + 16, c - 9, 14, true, Theme.Ink, -1, tw); Text(q.Means, x + 16, c + 10, Fit(q.Means, 11.5f, false, tw), false, Theme.Dim, -1, tw);
                float len = (float)(Math.Abs(d) / 50 * bw / 2); Color col = d >= 4 ? Theme.Win : d <= -4 ? Theme.Loss : Theme.Soft;
                if (len > 1) Box(d >= 0 ? mid + 1 : mid - len, c - 5, Math.Max(2, len - 1), 10, 3, col); else Box(mid - 1, c - 5, 3, 10, 1, col);
                Text(q.Mine, right, c - 9, Fit(q.Mine, 14.5f, true, 112), true, Theme.Ink, 1); Text(q.Lobby, right, c + 10, Fit(q.Lobby, 11.5f, false, 112), false, Theme.Dim, 1);
                Hot(x + 4, ry, w - 8, Row, q.Name + "\n" + q.Help + "\n" + q.Say, null);
            }
            return y + H;
        }

        /// <summary>
        /// The grade, its five parts and the main thing to work on, for the match overview and the shared image. tips: how many tips to work
        /// on are on the page already; the line at the bottom doesn't repeat one of those.
        /// </summary>
        float MacroStrip(Match m, Player p, float y, int tips, Action open)
        {
            if (p.Macro == null) return y;
            var said = Analysis.For(m, p).Where(i => !i.Good).Take(tips).Select(i => i.Key).ToList(); var parts = Coach.Parts(m, p); var n = Coach.Plan(m, p).FirstOrDefault(q => !said.Contains(q.Key)); float H = n == null ? 128 : 158, cw = (W - 2 * Pad) / 5f; Card(y, H); double sc = p.Macro.Score;
            Text("Macro", Pad + 16, y + 26, 15.5f, true, Theme.Ink); float px = Pad + 16 + Width("Macro", 15.5f, true) + 12; px += Pill(Analysis.Grade(sc) + " " + sc.ToString("0"), px, y + 26, GradeColor(sc), 12);
            Text("Where you were and when you fought", px + 12, y + 27, 12.5f, false, Theme.Dim); Hot(Pad, y + 8, 400, 36, "Macro grade\n" + Macro.ScoreHelp, null);
            if (open != null) Link("Full macro breakdown  →", W - Pad - 16, y + 26, open, "Open the Macro tab", 1); else Text("Lobby average below each number", W - Pad - 16, y + 27, 12, false, Theme.Dim, 1);
            for (int i = 0; i < 5; i++)
            {
                var q = parts[i]; float x = Pad + i * cw, tx = x + 16; double d = q.Score - 50; Color c = d >= 7 ? Theme.Win : d <= -7 ? Theme.Loss : Theme.Dim; string lob = "lobby " + q.Lobby;
                Text(q.Short, tx, y + 60, Fit(q.Short, 12, false, cw - 22), false, Theme.Dim); Text(q.Mine, tx, y + 82, Fit(q.Mine, 20, true, cw - 26), true, Theme.Ink);
                if (c != Theme.Dim) Tri(tx, y + 105, 8, d > 0 != q.Lower, c); Text(lob, tx + (c != Theme.Dim ? 13 : 0), y + 105, Fit(lob, 12, c != Theme.Dim, cw - 40), c != Theme.Dim, c);
                Hot(x, y + 46, cw, 74, q.Name + "\n" + q.Say, open);
            }
            if (n != null) { string what = n.Title.Substring(n.Title.IndexOf(": ") + (n.Title.Contains(": ") ? 2 : 1)), head = "Work on: " + char.ToLowerInvariant(what[0]) + what.Substring(1) + "."; float hw = Width(head, 13, true); Text(head, Pad + 16, y + H - 24, 13, true, Theme.Ink); Text(n.What, Pad + 24 + hw, y + H - 24, 12.5f, false, Theme.Soft, -1, W - 2 * Pad - 40 - hw); Hot(Pad, y + H - 38, W - 2 * Pad, 30, n.Title + "\n" + n.What + (n.Do == "" ? "" : "\nTry: " + n.Do), open); }
            return y + H;
        }

        // ---- the coach ----
        /// <summary>What to work on, the biggest chance the team let go, and one thing to keep. watch opens a moment on the map.</summary>
        float CoachCard(Match m, Player p, List<Moment> all, float y, Action<int> watch)
        {
            var plan = Coach.Plan(m, p); var good = Coach.Praise(m, p); var missed = Coach.Missed(m, p.Team); const float PW = 196; float tx = Pad + 56, tw = W - Pad - 16 - PW - 28 - tx;
            var rows = plan.Select(n => new { Kind = 0, N = n }).ToList();
            if (missed != null)
                rows.Add(new { Kind = 1, N = new Note { Title = "Your team's biggest missed chance", What = "From " + Analysis.Clock(missed.A) + " you had up to " + missed.Best + " more players alive than they did, for " + Long(missed.Len) + ", and took nothing. " + (missed.Pair < 2 ? "At no point were two of you at an objective together." : missed.Pair < missed.Len / 4 ? "Two of you were at an objective together for only " + Long(missed.Pair) + " of that." : "Two or more of you were at an objective for " + Long(missed.Pair) + " of it, but it held."),
                    Do = m.Brawl ? "Call the objective as soon as the second enemy falls, and have everyone hit it." : "Agree on the next objective before the fight starts, so everyone walks to it the moment the fight is won.", Times = new List<int> { missed.A } } });
            if (good != null) rows.Add(new { Kind = 2, N = good });
            Func<Note, List<int>> times = n => n.Times.Where(t => all.Any(q => q.T == t)).Distinct().OrderBy(t => t).Take(6).ToList();
            var hs = rows.Select(q => 26 + Tall(q.N.What, tw, 13) + (string.IsNullOrEmpty(q.N.Do) ? 0 : 5 + Tall("Try: " + q.N.Do, tw, 13)) + 18).ToList(); float h = 50 + Math.Max(40, hs.Sum()) + 2;
            Card(y, h); Header(Pad, y, W - 2 * Pad, "Your coach", "Judged against this lobby, not against a fixed target"); float ry = y + 50;
            if (rows.Count == 0) Text("Nothing stood out in this match, good or bad.", Pad + 16, ry + 14, 13, false, Theme.Dim);
            for (int i = 0; i < rows.Count; i++)
            {
                var n = rows[i].N; int kind = rows[i].Kind; Color c = kind == 2 ? Theme.Win : kind == 1 ? Theme.Loss : Theme.Award; if (i > 0) HLine(tx, W - Pad - 16, ry - 5, Theme.Line);
                Box(Pad + 16, ry, 28, 28, 14, Theme.Mix(Theme.Card, c, .2)); if (kind == 0) Text((i + 1).ToString(), Pad + 30, ry + 14, 14, true, Legible(c, Theme.Mix(Theme.Card, c, .2)), 0); else Mark(Pad + 30, ry + 14, kind == 2, c);
                Text(n.Title, tx, ry + 11, 15, true, Theme.Ink, -1, tw); float ty = ry + 24; ty += Wrapped(n.What, tx, ty, tw, 13, Theme.Soft); if (!string.IsNullOrEmpty(n.Do)) Wrapped("Try: " + n.Do, tx, ty + 5, tw, 13, Theme.Ink);
                var ts = times(n); float px = W - Pad - 16 - PW, py = ry + 10;
                if (ts.Count > 0)
                {
                    Text(watch == null ? "Look at" : "Watch on the map", px, py, 11.5f, false, Theme.Dim); py += 25; float x = px;
                    foreach (int t in ts)
                    {
                        int at = t; string lab = Analysis.Clock(t); float w = Width(lab, 12.5f, true) + 20; if (x + w > W - Pad - 16) { x = px; py += 31; }
                        TimeChip(t, x, py, w, 26, 12.5f); var mo = all.First(q => q.T == t); Hot(x, py - 13, w, 26, mo.Title + ", " + lab + "\n" + mo.Sub, watch == null ? (Action)null : () => watch(at), 8); x += w + 6;
                    }
                }
                ry += hs[i];
            }
            return y + h;
        }
        /// <summary>"24 seconds" or "2:12 minutes".</summary>
        static string Long(int s) { return s < 90 ? s + (s == 1 ? " second" : " seconds") : Analysis.Clock(s) + " minutes"; }

        // ---- the map ----
        /// <summary>The stretches the moments can be narrowed to, after "Whole match": each round, or early, middle and late.</summary>
        static List<Span> Stretches(Match m) { return m.Brawl ? m.Bouts.Select(b => b.S).ToList() : new[] { 0, 600, 1500 }.Where(t => t < m.Dur).Select(t => new Span { A = t, B = t == 0 ? 600 : t == 600 ? 1500 : m.Dur + 1 }).ToList(); }
        static int PartOf(Match m, int t) { var l = Stretches(m); return Math.Max(1, 1 + l.FindLastIndex(q => q.A <= t)); }
        static Color MomentColor(Moment q) { return q.Top != null ? Theme.Accent : !q.Death ? q.Good ? Theme.Win : Theme.Award : q.F.Macro ? Theme.Loss : Theme.Dim; }

        float MapCard(Match m, Player p, Dictionary<int, Track> tracks, List<Moment> all, MacroView v, float y, Action redraw)
        {
            const float MS = 440, RowH = 39; const int Most = 10; var parts = Stretches(m); if (v.Part > parts.Count) v.Part = 0; float x = Pad + 16, my = y + 50, lx = x + MS + 24, lw = W - Pad - 16 - lx;
            var inPart = Enumerable.Range(0, all.Count).Where(i => v.Part == 0 || PartOf(m, all[i].T) == v.Part).ToList(); var shown = inPart.OrderByDescending(i => i == v.Pick ? 9 : all[i].Weight).Take(Most).OrderBy(i => i).ToList();
            var cur = v.Pick >= 0 && v.Pick < all.Count && tracks.Count > 0 ? all[v.Pick] : null; if (cur != null) v.At = Math.Max(cur.From, Math.Min(cur.To, v.At));

            // what the chosen moment says, under the map
            string gap = Coach.Unseen(p.Macro), hint = all.Count == 0 ? (gap == "" ? "You didn't die" : gap) + ", and your team never had two players more than theirs for long. There's nothing to replay." : redraw == null ? "Numbers match the list. Red: a death that came down to position or timing. Grey: a fair fight. " + (all.Any(q => q.E != null && !q.Good) ? "Yellow: an advantage your team didn't use. " : "") + (all.Any(q => q.Top != null || q.Good) ? "The rest went your way." : "") : "Pick a moment, on the map or in the list, to see where everyone was in the seconds before it.";
            hint += all.Count == 0 ? "" : (m.Brawl ? " Diamonds are the objectives of each round." : " Diamonds are objectives; the dark ones had fallen by the end.") + (gap == "" ? "" : " " + gap + ", so " + (p.Macro.Unseen == 1 ? "it isn't" : "they aren't") + " here.");
            const string key = "Round faces are your team, square ones the enemy, and the ring marks you. The dashed circle is 45 m, the distance that counts as near you. A cross is where someone just fell.";
            float dw = W - 2 * Pad - 64, dh = cur == null ? Tall(hint, dw, 13) + 24 : 40 + Tall(cur.What, dw, 13) + (cur.Do == "" ? 0 : 5 + Tall("Try: " + cur.Do, dw, 13)) + 8 + Tall(key, dw, 12) + 12, H = 50 + MS + 46 + dh + 16; Card(y, H);
            Header(Pad, y, W - 2 * Pad, "What happened where", "Your base is at the bottom");

            var area = new RectangleF(x, my, MS, MS); var land = Assets.Land(tracks.Values);
            if (cur != null)
            {
                var film = new Film { Area = new RectangleF(x, my, MS, MS + 42), From = cur.From, To = cur.To, Draw = (c, t) => c.MomentMap(m, p, tracks, cur, area, land, t) }; Film = film; film.Draw(this, v.At);
                if (redraw != null)
                {
                    Hot(x, my + MS + 8, 34, 34, "Play or stop these seconds", PlayMoment, 17); float bx = x + 48, bw = MS - 48 - 8; int steps = Math.Min(30, cur.To - cur.From);
                    for (int i = 0; i <= steps; i++) { double at = cur.From + (cur.To - cur.From) * i / (double)Math.Max(1, steps); Hot(bx + bw * (i - .5f) / Math.Max(1, steps), my + MS + 8, bw / Math.Max(1, steps), 34, Ahead(cur, at), () => { v.At = at; if (SeekMoment != null) SeekMoment(at); else redraw(); }, 0); }
                }
                else Key(x, my + MS + 24, all);                             // nothing to play in a picture, so the colors of the list go there
            }
            else
            {
                var lens = m.Brawl && v.Part > 0 ? LaneLens(area, p.Team, m.Bouts[v.Part - 1]) : Lens.Of(area, p.Team, 0, 0, Ground.Half); Floor(lens, land, 170);
                Posts(m, p.Team, lens, -1, v.Part > 0 && m.Brawl ? m.Bouts[v.Part - 1] : null);
                string end = m.Brawl && v.Part > 0 ? " side" : " base"; float ew = Width("Their" + end, 11.5f, false) + 16; Chip(x + 8, my + 8, ew, 24); Text("Their" + end, x + 16, my + 20, 11.5f, false, Theme.Soft); Chip(x + 8, my + MS - 32, ew, 24); Text("Your" + end, x + 16, my + MS - 20, 11.5f, false, Theme.Soft);
                var at = Apart(shown.Select(i => lens.At(all[i].X, all[i].Y)).ToList(), area, 23);
                for (int k = 0; k < shown.Count; k++)
                {
                    int i = shown[k]; var q = all[i]; var from = Within(lens.At(q.X, q.Y), area, 4); if (q.X == 0 && q.Y == 0) continue; if (Math.Abs(from.X - at[k].X) + Math.Abs(from.Y - at[k].Y) > 14) using (var pen = new Pen(Theme.Soft, 1)) g.DrawLine(pen, from, at[k]);
                    Badge(k + 1, at[k].X, at[k].Y, MomentColor(q), q.Top != null); if (redraw != null) Hot(at[k].X - 12, at[k].Y - 12, 24, 24, q.Title + ", " + Analysis.Clock(q.T) + "\n" + q.Sub, Chosen(v, all, i, redraw), 12); else if (!Still) Hot(at[k].X - 12, at[k].Y - 12, 24, 24, q.Title + "\n" + q.Sub, null);
                }
                Key(x, my + MS + 24, all);
            }

            // the list
            float ry = my;
            if (parts.Count > 1 && inPart.Count + all.Count > 0 && redraw != null)
            {
                var names = new List<string> { "Whole match" }; names.AddRange(parts.Select((q, i) => m.Brawl ? "Round " + (i + 1) : i == 0 ? "0–10 min" : i == 1 ? "10–25 min" : "25+ min")); if (PillsW(names, 12) > lw) for (int i = 1; i < names.Count; i++) names[i] = m.Brawl ? "R" + i : names[i].Replace(" min", "'"); if (PillsW(names, 12) > lw) names[0] = "All";
                Pills(lx, ry, names, v.Part, i => { v.Part = i; v.Pick = -1; redraw(); }, 12, 32); ry += 44;
            }
            if (shown.Count == 0) Text(all.Count == 0 ? gap == "" ? "No deaths and no missed chances." : "No missed chances." : "Nothing in this part of the match.", lx, ry + 16, 13, false, Theme.Dim);
            for (int k = 0; k < shown.Count; k++, ry += RowH)
            {
                int i = shown[k]; var q = all[i]; bool on = cur == q; if (on) Box(lx - 6, ry, lw + 12, RowH - 1, Math.Min(9, R), Theme.Selected);
                Badge(k + 1, lx + 12, ry + RowH / 2, MomentColor(q), q.Top != null); Text(Analysis.Clock(q.T), lx + 34, ry + RowH / 2, Fit(Analysis.Clock(q.T), 13, true, 42), true, Theme.Soft); float tx = lx + 82, tw = lw - 82; Text(q.Title, tx, ry + 12, 13.5f, true, Theme.Ink, -1, tw); Text(q.Sub, tx, ry + 28, Fit(q.Sub, 11.5f, false, tw), false, Theme.Dim, -1, tw);
                if (redraw != null && tracks.Count > 0) Hot(lx - 6, ry, lw + 12, RowH - 1, null, on ? () => { v.Pick = -1; redraw(); } : Chosen(v, all, i, redraw));
            }
            if (inPart.Count > shown.Count) Text("+" + (inPart.Count - shown.Count) + (inPart.Count - shown.Count == 1 ? " smaller one" : " smaller ones") + (redraw == null || v.Part > 0 ? "" : ". Pick a part of the match to see them."), lx, ry + 13, 12, false, Theme.Dim, -1, lw);

            float dy = my + MS + 46; Box(x, dy, W - 2 * Pad - 32, dh, Math.Min(10, R), Theme.Raised);
            if (cur == null) Wrapped(hint, x + 16, dy + 12, dw, 13, Theme.Soft);
            else
            {
                Text(Analysis.Clock(cur.T), x + 16, dy + 22, 15, true, Theme.Soft); Text(cur.Title, x + 16 + Width(Analysis.Clock(cur.T), 15, true) + 12, dy + 22, 15, true, Theme.Ink); if (redraw != null) Link("Whole map", W - Pad - 32, dy + 22, () => { v.Pick = -1; redraw(); }, null, 1);
                float ty = dy + 38; ty += Wrapped(cur.What, x + 16, ty, dw, 13, Theme.Soft); if (cur.Do != "") ty += 5 + Wrapped("Try: " + cur.Do, x + 16, ty + 5, dw, 13, Theme.Ink); Wrapped(key, x + 16, ty + 8, dw, 12, Theme.Dim);
            }
            return y + H;
        }
        static Action Chosen(MacroView v, List<Moment> all, int i, Action redraw) { return () => { v.Open(all, i); redraw(); }; }
        static string Ahead(Moment q, double t) { int d = (int)Math.Round(q.To - t); return !q.Death ? Analysis.Clock((int)t) : d == 0 ? "When you died" : d + (d == 1 ? " second" : " seconds") + " before you died"; }

        /// <summary>A numbered mark. Highlights have a ring around theirs, so they stand out without their color too.</summary>
        void Badge(int n, float cx, float cy, Color c, bool ring = false)
        {
            Box(cx - 12, cy - 12, 24, 24, 12, Theme.Card); if (ring) using (var pen = new Pen(c, 1.6f)) g.DrawEllipse(pen, cx - 11.4f, cy - 11.4f, 22.8f, 22.8f);
            float r = ring ? 9 : 10.5f; Box(cx - r, cy - r, 2 * r, 2 * r, r, c); Text(n.ToString(), cx, cy, ring ? 11 : 11.5f, true, Theme.On(c), 0);
        }
        /// <summary>What the marks on the map mean.</summary>
        void Key(float x, float y, List<Moment> all)
        {
            // deaths on the first line, what the team made of its chances on the second
            var l = new[] { new { T = "Bad position or timing", C = Theme.Loss, Row = 0 }, new { T = "Fair fight", C = Theme.Dim, Row = 0 }, new { T = "Chance missed", C = Theme.Award, Row = 1 }, new { T = "Chance used", C = Theme.Win, Row = 1 }, new { T = "Highlight", C = Theme.Accent, Row = 1 } }.Where(q => q.C != Theme.Accent || q.T != "Highlight" || all.Any(z => z.Top != null)).ToList();
            float px = 11.5f; while (px > 8 && l.Where(q => q.Row == 1).Sum(q => Width(q.T, px, false) + 14) + 2 * 14 > 440) px -= .25f; float cx = x; int row = 0;
            foreach (var q in l) { if (q.Row != row) { cx = x; row = q.Row; } float cy = y - 9 + 19 * row; if (q.T != "Highlight") Box(cx, cy - 4.5f, 9, 9, 4.5f, q.C); else { using (var pen = new Pen(q.C, 1.4f)) g.DrawEllipse(pen, cx - .3f, cy - 4.8f, 9.6f, 9.6f); Box(cx + 2, cy - 2.5f, 5, 5, 2.5f, q.C); } Text(q.T, cx + 14, cy, px, false, Theme.Dim); cx += 14 + Width(q.T, px, false) + 14; }
        }
        /// <summary>The point itself, or the nearest one on the map for something that lies outside it.</summary>
        static PointF Within(PointF q, RectangleF r, float edge) { return new PointF(Math.Max(r.X + edge, Math.Min(r.Right - edge, q.X)), Math.Max(r.Y + edge, Math.Min(r.Bottom - edge, q.Y))); }
        /// <summary>Pushes marks that would cover each other apart, a little at a time.</summary>
        static List<PointF> Apart(List<PointF> l, RectangleF r, float gap)
        {
            var p = l.Select(q => Within(q, r, gap / 2 + 2)).ToArray();
            for (int k = 0; k < 120; k++)
            {
                bool moved = false;
                for (int i = 0; i < p.Length; i++) for (int j = i + 1; j < p.Length; j++)
                {
                    float dx = p[j].X - p[i].X, dy = p[j].Y - p[i].Y, d = (float)Math.Sqrt(dx * dx + dy * dy); if (d >= gap) continue; if (d < .5f) { dx = 1 + i; dy = j; d = (float)Math.Sqrt(dx * dx + dy * dy); }
                    float by = (gap - Math.Min(d, gap)) / 2 + .3f; moved = true; p[i].X -= dx / d * by; p[i].Y -= dy / d * by; p[j].X += dx / d * by; p[j].Y += dy / d * by;
                }
                for (int i = 0; i < p.Length; i++) p[i] = Within(p[i], r, gap / 2 + 2);
                if (!moved) break;
            }
            return p.ToList();
        }
        static Color Plate { get { return Theme.Dark ? Theme.Mix(Theme.Page, Color.Black, .25) : Theme.Mix(Theme.Card, Theme.Ink, .06); } }
        static Color Street { get { return Theme.Dark ? Theme.Mix(Theme.Page, Color.Black, .55) : Theme.Mix(Theme.Card, Theme.Ink, .2); } }
        static Color Built { get { return Theme.Mix(Theme.Card, Theme.Ink, Theme.Dark ? .14 : .05); } }
        /// <summary>The colors players know the lanes by, left to right from the first team's base.</summary>
        static readonly Color[] laneColors = { Color.FromArgb(255, 223, 64), Color.FromArgb(46, 199, 230), Color.FromArgb(107, 178, 71) };
        /// <summary>The ground, see Assets.Land, and the zip lines on it. lanes: how strong those are, 0 to 255; faint while people move over them.</summary>
        void Floor(Lens l, MapPic land, int lanes)
        {
            float rr = Math.Min(12, R); Color back = land.Real ? Theme.Mix(Theme.Card, Plate, .5) : Plate; Box(l.R.X, l.R.Y, l.R.Width, l.R.Height, rr, back);
            var pic = Assets.Map(land, back, Built, land.Real ? Street : Theme.Mix(Plate, Theme.Ink, Theme.Dark ? .4 : .34), Theme.Mix(Theme.Card, Theme.Ink, Theme.Dark ? .42 : .5), l.Turn < 0);
            float k = pic.Width / (float)(2 * Ground.Half), n = (float)(2 * l.Half) * k; var from = new RectangleF((float)(l.X - l.Half + Ground.Half) * k, (float)(Ground.Half - l.Y - l.Half) * k, n, n);
            var st = g.Save(); using (var clip = Ui.Round(l.R, rr)) g.SetClip(clip, CombineMode.Intersect); g.DrawImage(pic, l.R, from, GraphicsUnit.Pixel);
            for (int i = 0; i < 3; i++)
            {
                var way = Ground.Lines[i]; var pts = Enumerable.Range(0, way.Length / 2).Select(j => l.At(way[2 * j], way[2 * j + 1])).ToArray(); Color c = Theme.Dark ? laneColors[i] : Theme.Mix(laneColors[i], Theme.Ink, .25);
                using (var pen = new Pen(Color.FromArgb(lanes, c), 2.4f) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts);
            }
            g.Restore(st);
        }
        /// <summary>In Street Brawl a round only uses one lane, so the map shows just that. All but a few in a thousand deaths are inside it, and 19 in 20 advantages; the others began while the player was near a base.</summary>
        static Lens LaneLens(RectangleF r, int team, Bout b) { return Lens.Of(r, team, (b.Lane - 1) * 5000, 0, 6000); }

        /// <summary>Objectives: bright ones stand, dark ones have fallen. at: the second shown, or -1 for the whole match.</summary>
        void Posts(Match m, int team, Lens l, int at, Bout only)
        {
            var seen = new HashSet<int>(); var list = m.Brawl ? m.Bouts.Where(b => only == null || b == only).SelectMany(b => new[] { new Objective { Team = 0, Id = b.Id[0] }, new Objective { Team = 1, Id = b.Id[1] } }) : m.Objectives.Where(o => o.Team <= 1 && o.Team >= 0 && o.T != 1 && o.Id != 9 && Ground.Knows(o.Id));
            var st = g.Save(); g.SetClip(l.R, CombineMode.Intersect);
            foreach (var o in list)
            {
                if (!seen.Add(o.Team * 100 + o.Id)) continue; double x, y; Ground.Spot(o.Team, o.Id, out x, out y); var c = l.At(x, y); if (!l.R.Contains(c)) continue;
                bool fell = !m.Brawl && o.T > 1 && (at >= 0 ? o.T <= at : o.T <= m.Dur + 5); Symbol(c, o.Id, o.Team == team ? Theme.Win : Theme.Loss, fell, o.Team == team);
                if (!Still && at < 0) Hot(c.X - 9, c.Y - 9, 18, 18, (o.Team == team ? "Your " : "Their ") + Story.ObjectiveName(o.Id) + (m.Brawl ? "" : o.T > 1 && o.T <= m.Dur + 5 ? "\nFell at " + Analysis.Clock(o.T) : "\nStill standing at the end"), null);
            }
            g.Restore(st);
        }

        /// <summary>An objective in the game's own symbols: a diamond for Guardians, a double one for Walkers and shrines, half a ring for the Patron. Fallen ones are dark.</summary>
        void Symbol(PointF c, int id, Color q, bool fell, bool ours)
        {
            float r = id == 0 ? 9 : id <= 4 ? 7 : id <= 8 ? 9 : id <= 11 ? 7 : 5.5f; Color rim = Theme.Mix(Street, Color.Black, Theme.Dark ? .5 : 0); if (fell) q = Theme.Mix(Street, q, .7);
            Func<float, PointF[]> diamond = s => new[] { new PointF(c.X, c.Y - s), new PointF(c.X + s, c.Y), new PointF(c.X, c.Y + s), new PointF(c.X - s, c.Y) };
            if (id == 0)
            {
                using (var a = new Pen(rim, 7.5f)) g.DrawArc(a, c.X - r, c.Y - r, 2 * r, 2 * r, ours ? -8 : 172, 196); using (var a = new Pen(q, fell ? 1.5f : 4.5f)) g.DrawArc(a, c.X - r, c.Y - r, 2 * r, 2 * r, ours ? 0 : 180, 180); return;
            }
            using (var b = new SolidBrush(rim)) g.FillPolygon(b, diamond(r + 2.2f)); if (!fell) using (var b = new SolidBrush(q)) g.FillPolygon(b, diamond(r)); else using (var a = new Pen(q, 1.4f)) g.DrawPolygon(a, diamond(r - .7f));
            if (id > 4 && id <= 11) { using (var b = new SolidBrush(rim)) g.FillPolygon(b, diamond(r * .56f)); if (!fell) using (var b = new SolidBrush(q)) g.FillPolygon(b, diamond(r * .26f)); }
        }

        /// <summary>One second of a moment: the map around you, everyone on it, the numbers near you, and the bar to move through it.</summary>
        void MomentMap(Match m, Player p, Dictionary<int, Track> tracks, Moment q, RectangleF area, MapPic land, double t)
        {
            int s = Math.Max(0, Math.Min(m.Dur, (int)Math.Floor(t + 1e-6))); var mine = tracks[p.Slot]; var bout = m.Brawl ? m.Bouts.LastOrDefault(b => b.S.A <= q.T) : null; int face = Math.Max(0, Math.Min(m.Dur, q.Death ? q.T - 1 : q.Top != null ? q.T : q.From));
            double cx = q.X, cy = q.Y; if (q.Death && mine.Up(face)) { cx = mine.X[face]; cy = mine.Y[face]; } else if (q.Top != null && mine.Up(face)) { cx = (cx + mine.X[face]) / 2; cy = (cy + mine.Y[face]) / 2; }     // a kill: halfway to where it landed
            Lens whole = Lens.Of(area, p.Team, 0, 0, Ground.Half), lens = q.Death || q.Top != null ? Lens.Of(area, p.Team, cx, cy, 3300) : bout != null ? LaneLens(area, p.Team, bout) : whole; if (!q.Death && !area.Contains(lens.At(q.X, q.Y))) lens = whole;     // so that you are in the picture
            Box(area.X - 2, area.Y - 2, area.Width + 4, area.Height + 44, 0, Theme.Card); Floor(lens, land, 90); Posts(m, p.Team, lens, s, bout);
            var st = g.Save(); using (var clip = Ui.Round(area, Math.Min(12, R))) g.SetClip(clip, CombineMode.Intersect);
            // where people fell in the seconds before
            foreach (var o in m.Players) foreach (var d in o.Deaths.Where(z => z.T <= s && z.T >= (q.Top != null ? q.From : s - 12))) { var c = lens.At(d.X, d.Y); Color col = o == p ? Theme.Ink : o.Team == p.Team ? Theme.Win : Theme.Loss; using (var pen = new Pen(col, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { g.DrawLine(pen, c.X - 6, c.Y - 6, c.X + 6, c.Y + 6); g.DrawLine(pen, c.X - 6, c.Y + 6, c.X + 6, c.Y - 6); } }
            int last = Enumerable.Range(0, 13).Select(i => s - i).FirstOrDefault(mine.Up); bool up = mine.Up(s); PointF me = up ? Place(mine, t, lens) : lens.At(mine.X[Math.Max(0, last)], mine.Y[Math.Max(0, last)]);
            if (up || q.Death) using (var pen = new Pen(Color.FromArgb(150, Theme.Ink), 1.2f) { DashStyle = DashStyle.Dash }) { float rr = lens.Metres(Macro.Reach); g.DrawEllipse(pen, me.X - rr, me.Y - rr, 2 * rr, 2 * rr); }
            foreach (var o in m.Players.OrderBy(z => z == p ? 1 : 0))
            {
                var k = tracks[o.Slot]; if (!k.Up(s)) continue; Color col = o == p ? Theme.Ink : o.Team == p.Team ? Theme.Win : Theme.Loss;
                var here = Place(k, t, lens); float thick = o == p ? 3 : 2.2f; Action<PointF, PointF, int> trail = (a, b, dark) => { using (var pen = new Pen(Color.FromArgb(dark, col), thick) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, a, b); };
                for (int i = Math.Max(1, s - 7); i <= s; i++) if (k.Up(i) && k.Up(i - 1) && k.Far(i, k.X[i - 1], k.Y[i - 1]) < 45) trail(lens.At(k.X[i - 1], k.Y[i - 1]), lens.At(k.X[i], k.Y[i]), 40 + 24 * (i - s + 7));
                trail(lens.At(k.X[s], k.Y[s]), here, 210); Token(o, here, o == p ? 30 : 25, col, o.Team == p.Team, k.Hp[s]);
            }
            g.Restore(st);

            // time and numbers
            int us = 0, them = 0, ua = 0, ta = 0; foreach (var o in m.Players) { var k = tracks[o.Slot]; if (!k.Up(s)) continue; bool ours = o.Team == p.Team; if (ours) ua++; else ta++; if (up && k.Far(s, mine) <= Macro.Reach) { if (ours) us++; else them++; } }
            int got = q.Top == null ? 0 : Highlights.Count(m, p, q.Top.Since, s); string clock = Analysis.Clock(s), note = !q.Death ? got == 0 ? "" : got + (got == 1 ? " kill" : " kills") : s >= q.To ? "you died" : (q.To - s) + " s before"; float cw = Width(clock, 19, true), nw = note == "" ? 0 : Width(note, 12, false) + 10; Chip(area.X + 10, area.Y + 10, cw + nw + 22, 32); Text(clock, area.X + 21, area.Y + 26, 19, true, Theme.Ink); if (note != "") Text(note, area.X + 31 + cw, area.Y + 27, 12, false, Theme.Soft);
            string near = up ? us + " v " + them : "out", alive = ua + " v " + ta; float w1 = Math.Max(Width(near, 15, true), Width("near you", 11, false)), w2 = Math.Max(Width(alive, 15, true), Width("alive", 11, false)), bx = area.Right - 10 - w1 - w2 - 40; Chip(bx, area.Y + 10, w1 + w2 + 40, 44);
            Text(near, bx + 12 + w1 / 2, area.Y + 25, 15, true, !up || us == them ? Theme.Ink : us > them ? Theme.Win : Theme.Loss, 0); Text("near you", bx + 12 + w1 / 2, area.Y + 42, 11, false, Theme.Soft, 0); Text(alive, bx + 28 + w1 + w2 / 2, area.Y + 25, 15, true, Theme.Ink, 0); Text("alive", bx + 28 + w1 + w2 / 2, area.Y + 42, 11, false, Theme.Soft, 0);

            // the bar to move through it
            if (Still) return;
            float py = area.Bottom + 25, tx = area.X + 48, tw = area.Width - 56, done = (float)((t - q.From) / Math.Max(1, q.To - q.From)) * tw; Box(area.X, py - 17, 34, 34, 17, Theme.Accent); Color on = Theme.OnAccent;
            if (Replay.Playing) { Box(area.X + 11.5f, py - 6, 4, 12, 1, on); Box(area.X + 18.5f, py - 6, 4, 12, 1, on); } else using (var b = new SolidBrush(on)) g.FillPolygon(b, new[] { new PointF(area.X + 13, py - 7), new PointF(area.X + 25, py), new PointF(area.X + 13, py + 7) });
            Box(tx, py - 2.5f, tw, 5, 2.5f, Theme.Raised); Box(tx, py - 2.5f, Math.Max(5, done), 5, 2.5f, Theme.Accent); Box(tx + done - 7, py - 7, 14, 14, 7, Theme.Accent);
        }
        void Chip(float x, float y, float w, float h) { Box(x, y, w, h, Math.Min(9, R), Color.FromArgb(226, Theme.Card)); }
        /// <summary>Where someone was between two seconds. A teleport jumps instead of sliding.</summary>
        static PointF Place(Track k, double t, Lens l)
        {
            int s = Math.Max(0, Math.Min(k.Len - 1, (int)Math.Floor(t + 1e-6))); float f = (float)(t - s); double x = k.X[s], y = k.Y[s];
            if (f > .01f && k.Up(s + 1) && k.Far(s + 1, x, y) < 45) { x += (k.X[s + 1] - x) * f; y += (k.Y[s + 1] - y) * f; } return l.At(x, y);
        }
        /// <summary>A hero on the map: round for your team, square for the enemy, with their health underneath.</summary>
        void Token(Player o, PointF c, float s, Color ring, bool ours, int hp)
        {
            var r = new RectangleF(c.X - s / 2, c.Y - s / 2, s, s); float rr = ours ? s / 2 : 5; Ui.Fill(g, new RectangleF(r.X - 2.5f, r.Y - 2.5f, s + 5, s + 5), ours ? rr + 2.5f : 7, ring); Ui.Fill(g, r, rr, Theme.Mix(Color.FromArgb(30, 32, 38), Assets.Hue(o.Hero), .45));
            var i = Assets.HeroIcon(o.Hero); if (i != null) using (var b = new TextureBrush(i, WrapMode.Clamp)) using (var path = Ui.Round(r, rr)) { b.TranslateTransform(r.X, r.Y); b.ScaleTransform(s / i.Width, s / i.Height); g.FillPath(b, path); }
            Box(r.X - 2, r.Bottom + 4, s + 4, 4, 2, Color.FromArgb(210, Theme.Page)); Box(r.X - 2, r.Bottom + 4, Math.Max(2, (s + 4) * hp / 100f), 4, 2, ring);
        }

        // ---- fights by numbers, and where the time went ----
        /// <summary>Everyone's fights in the saved matches of a mode, by the numbers they began with: fights, then deaths.</summary>
        static int[][] Usual(SteamData s, bool brawl)
        {
            var r = new[] { new int[3], new int[3] }; foreach (var m in s.Matches.Values.Where(q => q.Brawl == brawl)) foreach (var p in m.Players) if (p.Macro != null) for (int i = 0; i < 3; i++) { r[0][i] += p.Macro.Began[i]; r[1][i] += p.Macro.Died[i]; } return r;
        }
        float HalfW { get { return (W - 2 * Pad - Theme.Gap) / 2; } }
        const float PairH = 300;

        float ByNumbers(SteamData s, Match m, Player p, float y)
        {
            var l = p.Macro; var all = Usual(s, m.Brawl); float x = Pad, w = HalfW, x0 = x + 16, x1 = x + w - 16; Panel(x, y, w, PairH); Header(x, y, w, "Your fights by the numbers"); Hot(x, y + 8, w, 36, "What counts as a fight\nEnemy heroes were hitting you, or one within " + Macro.Close.ToString("0") + " m of you was being hit. A fight that goes on counts as a new one every " + Macro.Stretch + " seconds. Every kill is in one of them, and every death" + (l.Unseen == 0 ? "" : " that the file shows") + ".", null); string[] names = { "More of you", "Even", "Outnumbered" }; Color[] cs = { Theme.Win, Theme.Soft, Theme.Loss };
            float[] cx = { x0 + 178, x0 + 250, x0 + 312, x1 }; string[] heads = { "Fights", "You died", "Kills", "Usual death rate" }; for (int i = 0; i < 4; i++) Text(heads[i], cx[i], y + 60, 11.5f, false, Theme.Dim, 1); float ry = y + 74;
            for (int i = 0; i < 3; i++, ry += 40)
            {
                float c = ry + 20; HLine(x0, x1, ry, Theme.Line); Box(x0, c - 5, 10, 10, 3, cs[i]); Text(names[i], x0 + 18, c, 13.5f, true, Theme.Ink); Text(l.Began[i].ToString(), cx[0], c, 13.5f, false, Theme.Soft, 1);
                double mine = l.Began[i] == 0 ? 0 : l.Died[i] / (double)l.Began[i], usual = all[0][i] == 0 ? 0 : all[1][i] / (double)all[0][i]; Text(l.Began[i] == 0 ? "–" : l.Died[i].ToString(), cx[1], c, 13.5f, true, l.Died[i] >= 2 && mine > usual * 1.5 + .05 ? Theme.Loss : Theme.Ink, 1); Text(l.Kills[i].ToString(), cx[2], c, 13.5f, false, Theme.Soft, 1); Text(all[0][i] == 0 ? "–" : Analysis.Pct(usual), cx[3], c, 13.5f, false, Theme.Soft, 1);
                Hot(x, ry, w, 40, (i == 0 ? "Fights that began with more of you than of them within 45 m" : i == 1 ? "Fights that began with equal numbers within 45 m" : "Fights that began with more of them than of you within 45 m") + "\nYou died in " + l.Died[i] + " of " + l.Began[i] + ". Everyone in your saved " + ModeLabel(ModeKey(m)) + " matches died in " + all[1][i] + " of " + all[0][i] + ".", null);
            }
            double even = 1 - l.StrongShare - l.ShortShare; Split(x0, ry + 14, w - 32, 10, new[] { l.StrongShare, Math.Max(0, even), l.ShortShare }, cs); Hot(x0, ry + 8, w - 32, 22, "Of your " + Analysis.Clock(l.Fought) + " spent fighting heroes:\n" + Analysis.Pct(l.StrongShare) + " with more of you, " + Analysis.Pct(Math.Max(0, even)) + " even, " + Analysis.Pct(l.ShortShare) + " outnumbered", null);
            double lo = all[0][0] == 0 ? 0 : all[1][0] / (double)all[0][0], hi = all[0][2] == 0 ? 0 : all[1][2] / (double)all[0][2];
            string say = "The bar is your fighting time. " + (lo > 0 && hi > lo ? "In your saved " + ModeLabel(ModeKey(m)) + " matches, starting a fight outnumbered is " + (hi / lo).ToString("0.#") + " times as deadly as starting it with more players." : ""); Wrapped(Lines(say, w - 32, 12.5f, PairH - (ry + 36 - y) - 8), x0, ry + 36, w - 32, 12.5f, Theme.Soft);
            return y + PairH;
        }

        float TimeSpent(Match m, Player p, float y)
        {
            float x = Pad + HalfW + Theme.Gap, w = HalfW, x0 = x + 16, x1 = x + w - 16; Panel(x, y, w, PairH); Header(x, y, w, "Where your time went", "The mark is the lobby's average"); var rest = m.Players.Where(q => q != p && q.Macro != null).Select(q => q.Macro).ToList(); var l = p.Macro;
            var order = new[] { MacroLine.Heroes, MacroLine.Push, MacroLine.Troopers, MacroLine.Camps, MacroLine.Rest, MacroLine.Zip, MacroLine.Home, MacroLine.Dead }.Where(k => !(m.Brawl && (k == MacroLine.Camps || k == MacroLine.Troopers))).ToList(); Func<MacroLine, int, double> part = (q, k) => q.Did[k] / (double)Math.Max(1, q.Play);
            double top = Math.Max(.1, order.Max(k => Math.Max(part(l, k), rest.Average(q => part(q, k))))); float rh = (PairH - 62) / order.Count, bx = x0 + 146, bw = x1 - 50 - bx, ry = y + 52;
            string[] help = { "Enemy heroes were hitting you, or one within " + Macro.Close.ToString("0") + " m of you was being hit.", "Close to an enemy objective that was still standing, outside fights with heroes.", "Troopers were hitting you, away from objectives. The file only shows who is being hit, so shooting them from a distance counts as moving.", "Neutral camps were hitting you.", "Riding the zip line.", "Near your own spawn.", "Waiting to respawn." + (l.Away ? " " + Coach.Away(l) : ""), "Everything else: walking, holding a position, looking around." };
            foreach (int k in order)
            {
                string kind = k == MacroLine.Dead && l.Away ? "Dead or gone" : MacroLine.Kinds[k]; double a = part(l, k), b = rest.Average(q => part(q, k)); float c = ry + rh / 2; Text(kind, x0, c, Fit(kind, 13, false, 138), false, Theme.Ink); Box(bx, c - 4, bw, 8, 4, Theme.Raised); if (a > 0) Box(bx, c - 4, Math.Max(3, (float)(bw * a / top)), 8, 4, Theme.Accent);
                float tick = bx + (float)(bw * b / top); Box(tick - 1, c - 8, 2, 16, 1, Theme.Ink); Text(Analysis.Pct(a), x1, c, 13, true, Theme.Ink, 1); Hot(x, ry, w, rh, kind + ": " + Analysis.Clock(l.Did[k]) + ", " + Analysis.Pct(a) + " of the match\nThe rest of the lobby averaged " + Analysis.Pct(b) + ".\n" + help[k], null); ry += rh;
            }
            return y + PairH;
        }

        // ---- players up ----
        /// <summary>Stretches with two or more players extra, and how many brought the team something.</summary>
        static string Turned(Match m, int team, string who)
        {
            int all, got = Coach.Chances(m, team, out all); return all == 0 ? who + " never had two more players up for long" : who + " took an objective in " + got + " of " + all + (all == 1 ? " chance" : " chances");
        }
        static string Chances(string ours, string theirs) { return ours + "; " + char.ToLowerInvariant(theirs[0]) + theirs.Substring(1) + "." + (ours.Contains(" in ") || theirs.Contains(" in ") ? " A chance is two or more players extra for a while." : ""); }
        /// <summary>The difference in living players as steps over time, green while it's yours and red while it's theirs.</summary>
        void Steps(int[][] up, int team, int a, int b, Func<double, float> X, float mid, float half, int most)
        {
            for (int s = a; s <= b; )
            {
                int d = up[team][s] - up[1 - team][s], e = s; while (e < b && up[team][e + 1] - up[1 - team][e + 1] == d) e++;
                float x0 = X(s), x1 = X(Math.Min(b, e + 1)), h = Math.Min(1, Math.Abs(d) / (float)most) * half; if (d != 0 && x1 > x0) { Color c = d > 0 ? Theme.Win : Theme.Loss; using (var br = new SolidBrush(Theme.Mix(Theme.Card, c, .55))) g.FillRectangle(br, x0, d > 0 ? mid - h : mid, Math.Max(1, x1 - x0), h); using (var br = new SolidBrush(c)) g.FillRectangle(br, x0, d > 0 ? mid - h : mid + h - 2, Math.Max(1, x1 - x0), 2); }
                s = e + 1;
            }
        }

        /// <summary>One row for each round: its lane, who had more players up and when, who fell first and what fell at the end.</summary>
        float RoundRows(SteamData s, Match m, Player p, Dictionary<int, Track> tracks, float y)
        {
            const float RowH = 66; var up = Macro.Alive(m, tracks); int n = m.Bouts.Count; if (n == 0) return y - Theme.Gap; int longest = Math.Max(1, m.Bouts.Max(b => b.S.B - b.S.A)), most = Math.Max(2, m.Team(0).Count);
            string a = Turned(m, p.Team, "Your team"), z = Turned(m, 1 - p.Team, "Theirs"); int all = 0, lost = 0; foreach (var q in s.Matches.Values.Where(q => q.Brawl)) foreach (var b in q.Bouts) if (b.FirstTeam >= 0 && (b.S.Winner == 0 || b.S.Winner == 1)) { all++; if (b.S.Winner != b.FirstTeam) lost++; }
            string say = Chances(a, z) + (all < 20 ? "" : " In your saved matches, the side that loses the first player loses " + Analysis.Pct(lost / (double)all) + " of the rounds."); double early, late; bool slow = Macro.LateWaits(m, out early, out late);
            if (slow) say += " The dashed line is three minutes in: from there it took about " + late.ToString("0") + " seconds to respawn instead of " + early.ToString("0") + "."; float tw = W - 2 * Pad - 32, H = 50 + 24 + n * RowH + 10 + Tall(say, tw, 13) + 16; Card(y, H); Header(Pad, y, W - 2 * Pad, "Round by round", "Green: more of your team alive. Red: more of theirs.");
            float x0 = Pad + 16, sx = x0 + 178, sw = 366, fx = sx + sw + 26, ex = W - Pad - 16, ry = y + 50; Text("Players up", sx, ry + 8, 11.5f, false, Theme.Dim); Text("First to fall", fx, ry + 8, 11.5f, false, Theme.Dim); Text("At the end", ex, ry + 8, 11.5f, false, Theme.Dim, 1); ry += 24;
            for (int i = 0; i < n; i++, ry += RowH)
            {
                var b = m.Bouts[i]; bool won = b.S.Winner == p.Team; int A = b.S.A, B = Math.Min(m.Dur, b.S.B), loser = won ? 1 - p.Team : p.Team; float mid = ry + RowH / 2; HLine(x0, ex, ry, Theme.Line); Func<double, float> X = t => sx + (float)((t - A) / longest) * sw;
                string lane = Ground.Lane(b.Lane, p.Team); Text("Round " + (i + 1), x0, mid - 11, 14, true, Theme.Ink); Pill(won ? "Won" : "Lost", x0 + Width("Round " + (i + 1), 14, true) + 10, mid - 11, won ? Theme.Win : Theme.Loss, 11); Text(char.ToUpper(lane[0]) + lane.Substring(1) + " lane, " + Analysis.Clock(B - A), x0, mid + 13, 12, false, Theme.Dim);
                float x1 = X(B); HLine(sx, x1, mid, Theme.Axis); Steps(up, p.Team, A, B, X, mid, 22, most);
                if (slow && B - A > Macro.LateAt) using (var pen = new Pen(Theme.Soft, 1) { DashStyle = DashStyle.Dash }) { float lx = X(A + Macro.LateAt); g.DrawLine(pen, lx, mid - 26, lx, mid + 26); }
                foreach (var d in p.Deaths.Where(q => q.T >= A && q.T <= B)) { float dx = X(d.T); using (var pen = new Pen(Theme.Ink, 2)) { g.DrawLine(pen, dx - 4, mid - 4, dx + 4, mid + 4); g.DrawLine(pen, dx - 4, mid + 4, dx + 4, mid - 4); } Hot(dx - 8, mid - 24, 16, 48, "You died here, " + Analysis.Clock(d.T - A) + " into the round", null); }
                Hot(sx, mid - 26, x1 - sx, 52, "Round " + (i + 1) + ", from " + Analysis.Clock(A) + " to " + Analysis.Clock(B) + "\nYour team had more players up for " + Analysis.Clock(Enumerable.Range(A, B - A).Count(t => up[p.Team][t] > up[1 - p.Team][t])) + ", theirs for " + Analysis.Clock(Enumerable.Range(A, B - A).Count(t => up[p.Team][t] < up[1 - p.Team][t])) + ".", null);
                var f = b.FirstTeam < 0 ? null : m.Players.FirstOrDefault(q => q.Slot == b.FirstSlot);
                if (f == null) Text("Nobody", fx, mid, 13, false, Theme.Dim);
                else { int when = f.Deaths.Where(q => q.T >= A && q.T <= B).Select(q => q.T).DefaultIfEmpty(A).Min() - A; Face(f.Hero, fx, mid - 15, 30); string who = f == p ? "You" : f.Team == p.Team ? "Your team" : "Theirs"; Text(who, fx + 40, mid - 8, 13, true, f == p ? Theme.Loss : Theme.Ink, -1, 88); Text(Analysis.Clock(when) + " in", fx + 40, mid + 10, 12, false, Theme.Dim); Hot(fx - 4, mid - 22, 130, 44, Assets.Hero(f.Hero) + " fell first, " + Analysis.Clock(when) + " into the round", null); }
                int e = Math.Max(A, B - 2); Text(up[p.Team][e] + " v " + up[1 - p.Team][e], ex, mid - 8, 14, true, up[p.Team][e] > up[1 - p.Team][e] ? Theme.Win : up[p.Team][e] < up[1 - p.Team][e] ? Theme.Loss : Theme.Ink, 1); string thing = (won ? "their " : "your ") + Story.ObjectiveName(b.Id[loser]), gone = thing + " fell" + (b.Alone ? ", no hero near" : ""); Text(gone, ex, mid + 10, Fit(gone, 12, false, 200), false, Theme.Dim, 1);
                Hot(ex - 200, mid - 22, 200, 44, "When " + thing + " fell, " + up[p.Team][e] + " of your team were alive against " + up[1 - p.Team][e] + " of theirs." + (b.Alone ? "\nNone of " + (won ? "your" : "their") + " heroes was within 60 m of it, so troopers most likely finished it." : ""), null);
            }
            HLine(x0, ex, ry, Theme.Line); Wrapped(say, x0, ry + 12, tw, 13, Theme.Soft); return y + H;
        }

        /// <summary>Standard: who had more players alive over the whole match, with what fell underneath.</summary>
        float PlayersUp(Match m, Player p, Dictionary<int, Track> tracks, float y)
        {
            var up = Macro.Alive(m, tracks); var marks = Story.Marks(m, p.Team); string z = Turned(m, 1 - p.Team, "Theirs"), say = Chances(Turned(m, p.Team, "Your team"), z); float tw = W - 2 * Pad - 32, ph = 120, H = 60 + ph + 26 + 32 + 8 + Tall(say, tw, 13) + 16; Card(y, H); Header(Pad, y, W - 2 * Pad, "Players up", "How many more of your team were alive");
            float x0 = Pad + 104, x1 = W - Pad - 24, top = y + 60, mid = top + ph / 2; int most = Math.Max(2, m.Team(0).Count); Func<double, float> X = t => x0 + (float)(Math.Min(t, m.Dur) / Math.Max(1, m.Dur)) * (x1 - x0);
            for (int v = -most; v <= most; v += most > 4 ? 3 : 2) { float vy = mid - v / (float)most * ph / 2; HLine(x0, x1, vy, v == 0 ? Theme.Axis : Theme.Line); Text((v > 0 ? "+" : "") + v, x0 - 10, vy, 11.5f, v == 0, Theme.Dim, 1); }
            Steps(up, p.Team, 0, m.Dur, X, mid, ph / 2, most); int every = m.Dur > 1800 ? 600 : m.Dur > 900 ? 300 : 120; for (int t = 0; t <= m.Dur; t += every) Text(t / 60 + ":00", X(t), top + ph + 14, 11.5f, false, Theme.Dim, 0);
            foreach (var e in m.Edges.Where(q => q.Best >= 2)) { bool ours = e.Team == p.Team; float a = X(e.A), b = X(e.B); Hot(a, top, Math.Max(6, b - a), ph, Analysis.Clock(e.A) + " to " + Analysis.Clock(e.B) + "\n" + (ours ? "Your team" : "Their team") + " had up to " + e.Best + " more players alive and " + (e.Got == null ? "took nothing." : "took " + Coach.Name(e.Got) + "."), null); }
            float ry = top + ph + 26 + 16; Text("Objectives", Pad + 16, ry, 12.5f, true, Theme.Soft); HLine(x0, x1, ry, Theme.Line); foreach (var k in marks) { float x = X(k.T); Tri(x - 6, ry, 12, k.For, k.For ? Theme.Win : Theme.Loss); Hot(x - 8, ry - 14, 16, 28, Analysis.Clock(k.T) + "  " + (k.For ? "Your team took " : "Your team lost ") + Coach.Name(k.Name), null); }
            Wrapped(say, Pad + 16, ry + 26, tw, 13, Theme.Soft); return y + H;
        }

        // ---- souls (Standard) ----
        static readonly string[] sources = { "Troopers", "Kills and assists", "Jungle camps", "Objectives and urn", "Boxes and statues", "Other" };
        static readonly int[][] sourceIds = { new[] { 2, 7 }, new[] { 1, 6 }, new[] { 3 }, new[] { 4, 5 }, new[] { 12 }, new[] { 0, 8, 9, 10, 11, 13, 14, 15, 16, 17 } };
        float Income(Match m, Player p, float y)
        {
            var rest = m.Players.Where(q => q != p && q.Income.Sum() > 0).ToList(); Func<Player, int, double> of = (q, k) => sourceIds[k].Sum(i => (double)q.Income[i]); const float RowH = 32; float H = 50 + 6 * RowH + 12, split = Pad + 590; Card(y, H); Header(Pad, y, 590, "Where your souls came from", "The mark is the lobby's average");
            double top = Math.Max(1, Enumerable.Range(0, 6).Max(k => Math.Max(of(p, k), rest.Count == 0 ? 0 : rest.Average(q => of(q, k))))); float x0 = Pad + 16, bx = x0 + 146, x1 = split - 16, bw = x1 - 60 - bx, ry = y + 50; string[] help = { "Killing enemy troopers, collecting their orbs and denying yours.", "Killing enemy heroes or helping to.", "Neutral camps between the lanes.", "Guardians, walkers and shrines, plus souls the whole team gets, such as the urn.", "Breakable boxes and the statues on the map.", "Team bonuses, and items that earn souls for you or your team." };
            for (int k = 0; k < 6; k++, ry += RowH)
            {
                double a = of(p, k), b = rest.Count == 0 ? 0 : rest.Average(q => of(q, k)); float c = ry + RowH / 2; Text(sources[k], x0, c, Fit(sources[k], 13, false, 138), false, Theme.Ink); Box(bx, c - 4, bw, 8, 4, Theme.Raised); if (a > 0) Box(bx, c - 4, Math.Max(3, (float)(bw * a / top)), 8, 4, Theme.Accent); if (b > 0) Box(bx + (float)(bw * b / top) - 1, c - 8, 2, 16, 1, Theme.Ink);
                Text(Analysis.N(a), x1, c, 13, true, Theme.Ink, 1); Hot(Pad, ry, 590, RowH, sources[k] + ": " + Analysis.N(a) + " souls, " + Analysis.Pct(a / Math.Max(1, p.Income.Sum())) + " of your income\nThe rest of the lobby averaged " + Analysis.N(b) + ".\n" + help[k], null);
            }
            VLine(split, y + 20, y + H - 20, Theme.Line); float sx = split + 20, sw = W - Pad - 16 - sx; Text("Souls you weren't using", sx, y + 26, 15.5f, true, Theme.Ink); var un = rest.Where(q => q.Macro != null && q.Macro.Unspent > 0).Select(q => (double)q.Macro.Unspent).ToList();
            float ty = y + 66; bool has = p.Macro.Unspent > 0 && un.Count > 0; Text(has ? Analysis.N(p.Macro.Unspent) : "–", sx, ty, 24, true, Theme.Ink); string u = has ? "carried unspent on average; lobby " + Analysis.N(un.Average()) : "unspent souls aren't in this file"; Text(u, sx, ty + 24, Fit(u, 12.5f, false, sw), false, Theme.Dim); ty += 66;
            double drop = p.Cur(St.DeathLoss); Text(Analysis.N(drop), sx, ty, 24, true, Theme.Ink); string dr = "dropped by dying; lobby " + Analysis.N(rest.Count == 0 ? 0 : rest.Average(q => (double)q.Cur(St.DeathLoss))); Text(dr, sx, ty + 24, Fit(dr, 12.5f, false, sw), false, Theme.Dim); Wrapped(Lines("Souls only help once they're items. Winners often carry more, because they earn more.", sw, 12.5f, y + H - ty - 50), sx, ty + 42, sw, 12.5f, Theme.Soft);
            return y + H;
        }

        // ---- across matches, for the home page ----
        /// <summary>Your macro over several matches: the five numbers against your lobbies, and what your deaths have in common. Needs two matches or more.</summary>
        float MacroHome(List<Match> ms, List<Player> ps, float y)
        {
            var ok = ms.Select((m, i) => new { M = m, P = ps[i] }).Where(q => q.M.Players.All(z => z.Macro != null)).ToList(); int n = ok.Count; if (n < 2) return y;
            var mine = ok.Select(q => q.P.Macro).ToList(); var rest = ok.SelectMany(q => q.M.Players.Where(z => z != q.P).Select(z => z.Macro)).ToList(); var named = ok.FirstOrDefault(q => q.P.Macro.Away) ?? ok[0]; var parts = Coach.Parts(named.M, named.P); double score = mine.Average(l => l.Score);     // parts only for the names: "dead or gone" if that goes for any of the matches
            // averages of each match's own numbers, like the grade, so that a bar never says the opposite of the numbers beside it
            Func<Func<MacroLine, double>, int, double[]> avg = (f, ahead) => { var l = ok.Where(q => q.P.Macro.Ahead >= ahead).ToList(); return l.Count == 0 ? null : new[] { l.Average(q => f(q.P.Macro)), l.Average(q => q.M.Players.Where(z => z != q.P).Average(z => f(z.Macro))) }; };
            double[] more = avg(q => q.StrongShare, 0), few = avg(q => q.ShortShare, 0), near = avg(q => q.NearShare, 0), bad = avg(q => q.Falls.Count(f => f.Macro), 0), fell = avg(q => q.Falls.Count, 0), dead = avg(q => q.DeadShare, 0), use = avg(q => q.UseShare, 15);     // the last only counts matches with an advantage to use
            Func<int, string[]> read = i => new[] { Analysis.Pct(more[i]) + " / " + Analysis.Pct(few[i]), Analysis.Pct(near[i]), bad[i].ToString("0.0") + " of " + fell[i].ToString("0.0"), use == null ? "–" : Analysis.Pct(use[i]), Analysis.Pct(dead[i]) };
            string[] me = read(0), them = read(1); double[] better = { more[0] - few[0] - more[1] + few[1], near[0] - near[1], bad[1] - bad[0], use == null ? 0 : use[0] - use[1], dead[1] - dead[0] };
            // why the deaths happened, next to everyone else's
            var all = mine.SelectMany(l => l.Falls).ToList(); var others = rest.SelectMany(l => l.Falls).ToList(); var why = all.GroupBy(f => f.Why).OrderByDescending(q => q.Count()).ThenBy(q => q.Key).ToList(); Func<string, double> usual = k => others.Count == 0 ? 0 : others.Count(f => f.Why == k) / (double)others.Count;
            var stands = why.Where(q => q.First().Macro && q.Count() >= 3).OrderByDescending(q => q.Count() / (double)all.Count - usual(q.Key)).FirstOrDefault(); int[] began = Enumerable.Range(0, 3).Select(i => mine.Sum(l => l.Began[i])).ToArray(), died = Enumerable.Range(0, 3).Select(i => mine.Sum(l => l.Died[i])).ToArray();
            string left = began[0] < 5 || began[2] < 5 ? "Open a match and choose Macro for the details." : "You die in " + Analysis.Pct(died[2] / (double)began[2]) + " of the fights you start outnumbered, and in " + Analysis.Pct(died[0] / (double)began[0]) + " of those you start with more players.";
            bool hidden = mine.Any(l => l.Unseen > 0); string right = all.Count == 0 ? hidden ? "The files of these matches don't show what led to your deaths." : "You haven't died in these matches." : stands == null ? "No bad habit stands out." : "Stands out most: " + char.ToLowerInvariant(Coach.Cause(stands.Key)[0]) + Coach.Cause(stands.Key).Substring(1) + ". " + Coach.Try(stands.Key);
            float half = HalfW, tw = half - 32, th = Math.Max(Tall(left, tw, 13), Tall(right, tw, 13)), body = Math.Max(5 * 38, why.Count * 26), H = 54 + body + 10 + th + 16, x = Pad; Panel(x, y, half, H); float bw = 84, x1 = x + half - 16, mid = x1 - 176 - bw / 2;
            Text("Your macro", x + 16, y + 26, 15.5f, true, Theme.Ink); Pill(Analysis.Grade(score) + " " + score.ToString("0"), x + 28 + Width("Your macro", 15.5f, true), y + 26, GradeColor(score), 12); Text("You / lobby", x1, y + 27, 12, false, Theme.Dim, 1); Hot(x, y + 8, half, 36, "Average macro grade over " + n + " matches\n" + Macro.ScoreHelp, null); float ry = y + 54;
            for (int i = 0; i < 5; i++, ry += 38)
            {
                float c = ry + 19; double d = Math.Max(-50, Math.Min(50, mine.Average(l => l.Parts[i]) - 50)); if (d > 0 != better[i] > 0) d = 0; Color col = d >= 2 ? Theme.Win : d <= -2 ? Theme.Loss : Theme.Soft; float len = Math.Max(2, (float)(Math.Abs(d) / 25 * bw / 2)); len = Math.Min(bw / 2, len); if (i > 0) HLine(x + 16, x1, ry, Theme.Line);
                Text(parts[i].Short, x + 16, c, Fit(parts[i].Short, 13.5f, false, mid - bw / 2 - x - 26), false, Theme.Ink); VLine(mid, c - 11, c + 11, Theme.Axis); Box(d >= 0 ? mid + 1 : mid - len, c - 4, len, 8, 3, col);
                string v = me[i], l0 = them[i]; float lp = Fit(l0, 12.5f, false, 78), vp = Fit(v, 14, true, 84); Text(v, x1 - 86, c, vp, true, Theme.Ink, 1); Text(l0, x1, c, lp, false, Theme.Dim, 1); Hot(x, ry, half, 38, parts[i].Name + "\n" + parts[i].Means + ": " + me[i] + ". The other players in these matches: " + them[i] + ".", null);
            }
            Wrapped(left, x + 16, y + H - 16 - th, tw, 13, Theme.Soft);

            x = Pad + half + Theme.Gap; x1 = x + half - 16; Panel(x, y, half, H); Header(x, y, half, "How you die", all.Count == 0 ? null : "Red: position or timing. Mark: everyone else"); ry = y + 54; float rh = why.Count == 0 ? 26 : Math.Min(38, body / why.Count), bx = x + 16 + 168, wide = x1 - 46 - bx; double most = Math.Max(.2, why.Select(q => Math.Max(q.Count() / (double)all.Count, usual(q.Key))).DefaultIfEmpty(0).Max());
            foreach (var q in why)
            {
                double part = q.Count() / (double)all.Count; float c = ry + rh / 2, tick = bx + (float)(wide * usual(q.Key) / most); string name = Coach.Cause(q.Key); Text(name, x + 16, c, Fit(name, 13, false, 160), false, Theme.Ink); Box(bx, c - 4, wide, 8, 4, Theme.Raised); Box(bx, c - 4, Math.Max(3, (float)(wide * part / most)), 8, 4, q.First().Macro ? Theme.Loss : Theme.Dim); Box(tick - 1, c - 8, 2, 16, 1, Theme.Ink);
                Text(Analysis.Pct(part), x1, c, 13, true, Theme.Ink, 1); Hot(x, ry, half, rh, name + ": " + q.Count() + " of " + (hidden ? "the " + all.Count + " deaths that the files show" : "your " + all.Count + " deaths") + "\n" + (q.First().Macro ? "It comes down to where or when you fought. " : "A fair fight, so not a macro mistake. ") + Coach.Try(q.Key) + " For everyone else in these matches it's " + Analysis.Pct(usual(q.Key)) + ".", null); ry += rh;
            }
            Wrapped(right, x + 16, y + H - 16 - th, tw, 13, Theme.Soft); return y + H;
        }

        // ---- everyone ----
        float MacroBoard(SteamData s, Match m, Player sel, float y, Action<Player> pick)
        {
            var l = m.Players.Where(q => q.Macro != null).OrderByDescending(q => q.Macro.Score).ToList(); float rh = Math.Max(38, Theme.Row - 2), H = 50 + 26 + l.Count * rh + 8; Card(y, H); Header(Pad, y, W - 2 * Pad, "Macro in this lobby", pick == null ? null : "Click a player for their breakdown"); float x0 = Pad + 16, x1 = W - Pad - 16; string[] heads = { "More of you", "Outnumbered", "Nearby", "Bad deaths", "When ahead", "Time dead" };
            string[] tips = { "Share of fighting time with more teammates than enemies near.", "Share of fighting time with fewer.", "Kills and deaths within 50 m.", "Deaths that came down to position or timing, of all deaths.", "Time at an enemy objective while the team had more players up.", "Share of the match spent waiting to respawn, or gone from it." }; float step = 92, first = x1 - 5 * step; float hp = 11.5f; foreach (var h in heads) hp = Math.Min(hp, Fit(h, 11.5f, false, step - 8));
            for (int i = 0; i < 6; i++) { Text(heads[i], first + i * step, y + 62, hp, false, Theme.Dim, 1); Hot(first + i * step - step + 6, y + 50, step - 4, 24, heads[i] + "\n" + tips[i], null); } float ry = y + 76;
            foreach (var q in l)
            {
                var who = q; var k = q.Macro; float mid = ry + rh / 2; if (q == sel) Box(Pad + 6, ry + 1, W - 2 * Pad - 12, rh - 2, R * .6f, Theme.Selected); else HLine(x0, x1, ry, Theme.Line); bool ours = q.Team == sel.Team; Box(x0, mid - 13, 3, 26, 1.5f, ours ? Theme.Win : Theme.Loss); Face(q.Hero, x0 + 12, mid - 14, 28);
                string nm = s.NameOf(q) ?? Assets.Hero(q.Hero); Text(nm, x0 + 50, mid - 7, 13.5f, q == sel, Theme.Ink, -1, 190); Text((ours ? "Your team" : "Enemy") + (nm == Assets.Hero(q.Hero) ? "" : "  ·  " + Assets.Hero(q.Hero)), x0 + 50, mid + 9, 11, false, Theme.Dim, -1, 190); Pill(Analysis.Grade(k.Score) + " " + k.Score.ToString("0"), x0 + 312, mid, GradeColor(k.Score), 12, 1);
                string[] v = { Analysis.Pct(k.StrongShare), Analysis.Pct(k.ShortShare), Analysis.Pct(k.NearShare), k.Blind ? "–" : k.Falls.Count(f => f.Macro) + " of " + k.Falls.Count, Analysis.Pct(k.UseShare), Analysis.Pct(k.DeadShare) }; for (int i = 0; i < 6; i++) Text(v[i], first + i * step, mid, 13, false, Theme.Soft, 1);
                if (pick != null) Hot(Pad, ry, W - 2 * Pad, rh, nm + ": click to see this match from their side", () => { pick(who); if (ScrollTo != null) ScrollTo(0); }); ry += rh;
            }
            return y + H;
        }
    }
}
