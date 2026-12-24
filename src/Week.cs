using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>One week of the player's matches, Monday to Sunday.</summary>
    class Week
    {
        public DateTime From; public List<Match> Ms; public List<Player> Ps; public int W, L; public double Score;
        /// <summary>The week directly before, or null when nothing was played in it.</summary>
        public Week Before;
        /// <summary>Personal bests that stood at the end of the week and were set in it.</summary>
        public List<Best> Bests = new List<Best>();

        public static DateTime Monday(DateTime t) { return t.Date.AddDays(-(((int)t.DayOfWeek + 6) % 7)); }
        /// <summary>The Mondays of the weeks with matches in them, newest first.</summary>
        public static List<DateTime> All(SteamData s) { return Canvas.Mine(s, new OverviewState()).Select(m => Monday(m.Start)).Distinct().OrderByDescending(d => d).ToList(); }
        /// <summary>The week that begins on that Monday, or null when nothing was played in it.</summary>
        public static Week For(SteamData s, DateTime from)
        {
            var all = Canvas.Mine(s, new OverviewState()); var w = Of(s, all, from); if (w == null) return null; w.Before = Of(s, all, from.AddDays(-7)); var end = from.AddDays(7);
            foreach (var mode in all.Where(m => m.Start < end).GroupBy(Canvas.ModeKey))      // like a single match's bests: only once there are five earlier matches to beat
                if (mode.Count(m => m.Start < from) >= 5) w.Bests.AddRange(Records.All(s, mode.ToList()).Where(b => b.M.Start >= from));
            return w;
        }
        static Week Of(SteamData s, List<Match> all, DateTime from)
        {
            var end = from.AddDays(7); var w = new Week { From = from, Ms = all.Where(m => m.Start >= from && m.Start < end).ToList() }; if (w.Ms.Count == 0) return null; w.Ps = w.Ms.Select(s.Me).ToList();
            w.W = w.Ms.Where((m, i) => m.Won(w.Ps[i].Team) == true).Count(); w.L = w.Ms.Where((m, i) => m.Won(w.Ps[i].Team) == false).Count(); w.Score = w.Ps.Average(p => p.Score); return w;
        }

        /// <summary>"14 – 20 December", or with both months when it runs over the end of one, and with the year when that isn't this one. All of it in the calendar of the player's region.</summary>
        public static string Dates(DateTime from, bool brief = false)
        {
            var to = from.AddDays(6); string m = brief ? "MMM" : "MMMM", year = to.ToString("yyyy"); return from.ToString(from.ToString(m) == to.ToString(m) ? "%d" : "%d " + m) + " – " + to.ToString("%d " + m) + (year == DateTime.Now.ToString("yyyy") ? "" : " " + year);
        }
        /// <summary>"This week", "Last week" or the dates.</summary>
        public static string Name(DateTime from, DateTime now) { int d = (int)Math.Round((Monday(now) - from).TotalDays); return d == 0 ? "This week" : d == 7 ? "Last week" : Dates(from, true); }
        /// <summary>Time in matches: "3 h 20 min".</summary>
        public string Time { get { int min = Ms.Sum(m => m.Dur) / 60; return (min >= 60 ? min / 60 + " h " : "") + min % 60 + " min"; } }
        public string Rate { get { return W + L == 0 ? "–" : Analysis.Pct(W / (double)(W + L)); } }
        public string Grade { get { return Analysis.Grade(Score) + " " + Score.ToString("0"); } }
        static string One(IEnumerable<int> v) { return v.Average().ToString("0.0"); }
        public string Kda { get { return One(Ps.Select(p => p.K)) + " / " + One(Ps.Select(p => p.D)) + " / " + One(Ps.Select(p => p.A)); } }
        /// <summary>The most played hero comes first, and the better one of two that are even.</summary>
        public List<IGrouping<int, int>> Heroes { get { return Enumerable.Range(0, Ms.Count).GroupBy(i => Ps[i].Hero).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Average(i => Ps[i].Score)).ToList(); } }
        public int Best { get { return Enumerable.Range(0, Ms.Count).OrderByDescending(i => Ps[i].Score).First(); } }
        public string Record(IEnumerable<int> on) { var l = on.ToList(); return l.Count(i => Ms[i].Won(Ps[i].Team) == true) + "–" + l.Count(i => Ms[i].Won(Ps[i].Team) == false); }
    }

    partial class Canvas
    {
        public const int WeekPageIndex = 4;
        /// <summary>Set by the window: opens the Discord settings, where the recap can be told to post itself.</summary>
        public Action OpenDiscord;
        /// <summary>Set by the window: whether it does.</summary>
        public bool RecapPosts;

        /// <summary>A week in one picture. Without changed it is the version for sharing, which starts with the banner.</summary>
        float WeekPage(SteamData s, float y, OverviewState st, Action changed, Action<Match> open)
        {
            var weeks = Week.All(s); int at = Math.Max(0, Math.Min(weeks.Count - 1, st.Week)); var w = Week.For(s, weeks[at]); bool live = changed != null;
            if (live)
            {
                y = WeekPicker(s, weeks, at, y, st, changed);
                y = LeftNote(Played(s).Where(m => m.Start >= w.From && m.Start < w.From.AddDays(7)).ToList(), w.Ms, y, () => { st.Week = Math.Max(0, Week.All(s).IndexOf(w.From)); changed(); });      // counting them can add a week
            }
            y = WeekBanner(s, w, y) + Theme.Gap; y = WeekDays(w, y, open) + Theme.Gap;
            float half = (W - 2 * Pad - Theme.Gap) / 2, h = Math.Max(WeekHeroes(w, y, 0), WeekBest(w, y, 0, open)); WeekHeroes(w, y, h); WeekBest(w, y, h, open); y += h + Theme.Gap;
            y = HighHome(s, w.Ms, y, live); y = WeekHabits(w, y) + Theme.Gap;
            if (w.Bests.Count > 0) y = WeekRecords(s, w, y) + Theme.Gap;
            return y - Theme.Gap;
        }

        /// <summary>Four weeks at a time, newest first, and whether the recap posts itself.</summary>
        float WeekPicker(SteamData s, List<DateTime> weeks, int at, float y, OverviewState st, Action changed)
        {
            const int page = 4; int from = at / page * page; var names = new List<string>(); var to = new List<int>(); Action<string, int> add = (t, i) => { names.Add(t); to.Add(i); };
            if (from > 0) add("Newer", from - 1); for (int i = from; i < Math.Min(weeks.Count, from + page); i++) add(Week.Name(weeks[i], DateTime.Now), i); if (from + page < weeks.Count) add("Older", from + page);
            float top = y; y = Pills(Pad, y, names, to.IndexOf(at), i => { st.Week = to[i]; changed(); }, 13);
            if (OpenDiscord != null)
            {
                string t = RecapPosts ? "Posts itself to Discord every week" : "Post it to Discord every week"; const string tip = "The first time the app is open in a new week, it can send last week's recap to your Discord channel.\nClick to change it.";
                float lw = Width(t, 13, true); bool fits = Pad + PillsW(names, 13) + 24 + lw <= W - Pad; if (fits) Link(t, W - Pad - 2, top + 17, OpenDiscord, tip, 1, 13); else { Link(t, Pad + 4, y + 18, OpenDiscord, tip, -1, 13); y += 30; }
            }
            return y + Theme.Gap;
        }

        float WeekBanner(SteamData s, Week w, float y)
        {
            float H = w.Before == null ? 196 : 218; int fav = w.Heroes[0].Key; Color hue = Assets.Hue(fav); var card = new RectangleF(Pad, y, W - 2 * Pad, H); float right = W - Pad - 34, tx = Pad + 28; string who = s.NameOf(w.Ps[0]), dates = Week.Dates(w.From);
            Card(y, H); Wash(card, hue, 44); Rays(card, right - 84, y + H * .55f, 350, hue, Theme.Dark ? 64 : 61); Bust(fav, 'c', right, y + H, H + 14);
            Text((who == null ? "Your" : who + "'s") + " week  ·  " + w.Ms.Count + (w.Ms.Count == 1 ? " match" : " matches") + "  ·  " + w.Time + " in matches", tx, y + 34, 13.5f, false, Theme.Soft, -1, 620); Text(dates, tx - 2, y + 78, Fit(dates, 46, true, 600), true, Theme.Ink);
            var b = w.Before; Func<double, double, int> move = (now, was) => now > was ? 1 : now < was ? -1 : 0; Func<Week, double> rate = q => q.W + q.L == 0 ? 0 : Math.Round(100.0 * q.W / (q.W + q.L));
            var big = new[] { new[] { w.W + "–" + w.L, "Record", b == null ? "" : b.W + "–" + b.L }, new[] { w.Rate, "Win rate", b == null ? "" : b.Rate }, new[] { w.Grade, "Average grade", b == null ? "" : b.Grade }, new[] { w.Kda, "Average K / D / A", b == null ? "" : b.Kda } };
            for (int i = 0; i < 4; i++)
            {
                float x = tx + i * 146, cw = i == 3 ? 210 : 136; Color c = i == 2 ? GradeColor(w.Score) : i == 1 && w.W + w.L > 0 ? (w.W >= w.L ? Theme.Win : Theme.Loss) : Theme.Ink; int d = b == null || b.Ms.Count < 3 ? 0 : i == 1 && w.W + w.L > 0 && b.W + b.L > 0 ? move(rate(w), rate(b)) : i == 2 ? move(Math.Round(w.Score), Math.Round(b.Score)) : 0;
                Text(big[i][0], x, y + 136, Fit(big[i][0], 30, true, cw), true, c); Text(big[i][1], x, y + 164, 13, false, Theme.Soft); if (b == null) continue;
                if (d != 0) Tri(x, y + 186, 9, d > 0, d > 0 ? Theme.Win : Theme.Loss); string was = i == 0 ? big[i][2] + " the week before" : "from " + big[i][2]; float dx = d == 0 ? 0 : 14; Text(was, x + dx, y + 186, Fit(was, 12.5f, false, cw - dx), false, Theme.Dim);
            }
            return y + H;
        }

        /// <summary>Every match in the order it was played, under its day.</summary>
        float WeekDays(Week w, float y, Action<Match> open)
        {
            const int most = 12; float cw = (W - 2 * Pad - 24) / 7f; var days = Enumerable.Range(0, 7).Select(d => Enumerable.Range(0, w.Ms.Count).Where(i => w.Ms[i].Start.Date == w.From.AddDays(d)).Reverse().ToList()).ToList();
            bool full = days.Max(d => d.Count) > 6; int across = full ? 4 : 3, rows = Math.Max(1, days.Max(d => (Math.Min(most, d.Count) + across - 1) / across)); float size = full ? 24 : 32, step = full ? 30 : 40, CH = size + 23; bool more = days.Any(d => d.Count > most); float H = 46 + 30 + rows * CH + (more ? 20 : 0) + 6; int busy = days.FindIndex(d => d.Count == days.Max(q => q.Count));
            Card(y, H); Header(Pad, y, W - 2 * Pad, "Day by day", w.Ms.Count < 4 ? null : "Most on " + w.From.AddDays(busy).ToString("dddd"));
            for (int d = 0; d < 7; d++)
            {
                float x = Pad + 16 + d * cw; var l = days[d]; if (d > 0) VLine(x - 8, y + 50, y + H - 12, Theme.Line); Text(w.From.AddDays(d).ToString("ddd d"), x, y + 60, 13, l.Count > 0, l.Count > 0 ? Theme.Ink : Theme.Dim); if (l.Count == 0) Text("–", x, y + 96, 13, false, Theme.Dim);
                for (int k = 0; k < Math.Min(most, l.Count); k++)
                {
                    var m = w.Ms[l[k]]; var p = w.Ps[l[k]]; bool? won = m.Won(p.Team); Color c = won == null ? Theme.Dim : won.Value ? Theme.Win : Theme.Loss; float fx = x + k % across * step, fy = y + 78 + k / across * CH; Face(p.Hero, fx, fy, size);
                    Text(won == null ? "–" : won.Value ? "W" : "L", fx + size / 2, fy + size + 9, 12, true, c, 0); Hot(fx - 2, fy - 3, size + 4, CH - 2, Assets.Hero(p.Hero) + ", " + (won == null ? "no result" : won.Value ? "won" : "lost") + "\n" + p.K + " / " + p.D + " / " + p.A + ", grade " + Analysis.Grade(p.Score) + " " + p.Score.ToString("0") + "\n" + m.Start.ToString("HH:mm") + ", " + m.ModeName, open == null ? (Action)null : () => open(m));
                }
                if (l.Count > most) Text("and " + (l.Count - most) + " more", x, y + 78 + rows * CH + 6, 12, false, Theme.Dim);
            }
            return y + H;
        }

        /// <summary>With h 0 only measures. It and the best match are drawn at the height of the taller one.</summary>
        float WeekHeroes(Week w, float y, float h)
        {
            const float RH = 46, LW = 560; const int most = 5; var l = w.Heroes; int n = Math.Min(most, l.Count); float need = 46 + 22 + n * RH + (l.Count > most ? 24 : 0) + 8; if (h == 0) return need; float x0 = Pad + 16, x1 = Pad + LW - 16; float[] cx = { x0 + 232, x0 + 306, x0 + 374, x1 }; string[] heads = { "Matches", "Record", "Grade", "Average K / D / A" };
            Panel(Pad, y, LW, h); Header(Pad, y, LW, "Heroes"); for (int i = 0; i < 4; i++) Text(heads[i], cx[i], y + 56, 12, false, Theme.Dim, 1);
            for (int i = 0; i < n; i++)
            {
                var g = l[i]; var ps = g.Select(k => w.Ps[k]).ToList(); float ry = y + 68 + i * RH, mid = ry + RH / 2; double score = ps.Average(p => p.Score); HLine(x0, x1, ry, Theme.Line); Face(g.Key, x0, mid - 16, 32); Text(Assets.Hero(g.Key), x0 + 44, mid, Fit(Assets.Hero(g.Key), 14, true, 134), true, Theme.Ink, -1, 134); string kda = ps.Average(p => p.K).ToString("0.0") + " / " + ps.Average(p => p.D).ToString("0.0") + " / " + ps.Average(p => p.A).ToString("0.0");
                Text(g.Count().ToString(), cx[0], mid, 14, false, Theme.Soft, 1); Text(w.Record(g), cx[1], mid, 14, true, Theme.Ink, 1); Text(Analysis.Grade(score) + " " + score.ToString("0"), cx[2], mid, 14, true, GradeColor(score), 1);
                Text(kda, cx[3], mid, Fit(kda, 14, false, cx[3] - cx[2] - 14), false, Theme.Soft, 1);
            }
            if (l.Count > most) Text("and " + (l.Count - most) + (l.Count == most + 1 ? " other hero" : " other heroes"), x0, y + 68 + n * RH + 14, 12.5f, false, Theme.Dim); return h;
        }

        float WeekBest(Week w, float y, float h, Action<Match> open)
        {
            const float LW = 560; float x = Pad + LW + Theme.Gap, wide = W - Pad - x, tx = x + 16, tw = wide - 32; int i = w.Best; var m = w.Ms[i]; var p = w.Ps[i]; bool? won = m.Won(p.Team); var top = Highlights.Top(Highlights.Of(m, p), 2); float need = 46 + 86 + (1 + top.Count) * 24 + (open == null ? 6 : 36); if (h == 0) return need;
            Panel(x, y, wide, h); Header(x, y, wide, "Best match", m.Start.ToString("dddd")); Face(p.Hero, tx, y + 54, 60); string kda = p.K + " / " + p.D + " / " + p.A, how = (won == null ? "No result" : won.Value ? "Won" : "Lost") + (m.Rounds.Count > 0 ? " " + m.RoundWins(p.Team) + "–" + m.RoundWins(1 - p.Team) : "") + "  ·  " + Analysis.Clock(m.Dur) + "  ·  " + m.ModeName;
            Text(Assets.Hero(p.Hero), tx + 74, y + 66, 16, true, Theme.Ink, -1, tw - 170); Text(kda, tx + 74, y + 88, 14, true, Theme.Soft); Text(how, tx + 74, y + 108, Fit(how, 12.5f, false, tw - 74), false, Theme.Dim, -1, tw - 74); Text(Analysis.Grade(p.Score) + " " + p.Score.ToString("0"), x + wide - 16, y + 76, 28, true, GradeColor(p.Score), 1);
            string did = Analysis.N(p.Cur(St.Damage)) + " hero damage, part of " + Analysis.Pct(Analysis.KillPart(m, p)) + " of the kills"; Text(did, tx, y + 140, Fit(did, 13, false, tw), false, Theme.Soft, -1, tw);
            for (int k = 0; k < top.Count; k++) { string t = top[k].Title + "  ·  " + top[k].Sub.Replace("  ·  ", ", "); float ty = y + 164 + k * 24; Box(tx, ty - 4, 8, 8, 4, Theme.Award); Text(t, tx + 18, ty, Math.Max(11.5f, Fit(t, 13, false, tw - 18)), false, Theme.Soft, -1, tw - 18); }
            if (open != null) Link("Open this match  →", tx, y + h - 22, () => open(m)); return h;
        }

        /// <summary>The week's habits, and for the ones to work on whether they came up less than the week before.</summary>
        float WeekHabits(Week w, float y)
        {
            var habits = Patterns.Find(w.Ms, w.Ps).OrderByDescending(q => q.Games).ToList(); var old = w.Before == null || w.Before.Ms.Count < 3 ? null : Patterns.Find(w.Before.Ms, w.Before.Ps); float half = (W - 2 * Pad - Theme.Gap) / 2; const int cap = 3; const float RH = 48;
            int most = Math.Max(1, Math.Max(Math.Min(cap, habits.Count(q => q.Good)), Math.Min(cap, habits.Count(q => !q.Good)))); float h = 46 + most * RH + 8;
            for (int side = 0; side < 2; side++)
            {
                bool good = side == 0; var top = habits.Where(q => q.Good == good).Take(cap).ToList(); float x = Pad + side * (half + Theme.Gap), tx = x + 16, tw = half - 32; Panel(x, y, half, h); Header(x, y, half, good ? "What went well" : "What to work on", old != null && top.Any(q => old.Any(z => z.Good == good && z.Key == q.Key)) ? "The mark is the week before" : null); if (top.Count == 0) Text(good ? "Nothing came up more than once." : "No mistake came up more than once. Well done.", tx, y + 70, 13, false, Theme.Dim, -1, tw);
                for (int i = 0; i < top.Count; i++)
                {
                    var q = top[i]; float ry = y + 46 + i * RH; string count = "in " + q.Games + " of " + q.Of + (q.Where == "games" ? (q.Of == 1 ? " match" : " matches") : " Standard matches"); var b = old == null ? null : old.FirstOrDefault(z => z.Good == good && z.Key == q.Key); if (i > 0) HLine(tx, tx + tw, ry, Theme.Line);
                    float cw = Width(count, 12.5f, false); Text(Label(q.Key, good), tx, ry + 16, 14, true, Theme.Ink, -1, tw - cw - 12); Text(count, tx + tw, ry + 16, 12.5f, false, Theme.Dim, 1); Box(tx, ry + 32, tw, 7, 3.5f, Theme.Raised); Box(tx, ry + 32, Math.Max(7, tw * q.Games / q.Of), 7, 3.5f, good ? Theme.Win : Theme.Award);
                    if (b != null) Box(tx + tw * b.Games / b.Of - 1, ry + 29, 2, 13, 1, Theme.Ink); var a = HeroReport.Advice(q.Key, good); Hot(x, ry, half, RH, a[0] + (a[1] == "" ? "" : "\nTry: " + a[1]) + (b == null ? "" : "\nThe week before: in " + b.Games + " of " + b.Of + ", where the mark is."), null);
                }
            }
            return y + h;
        }

        float WeekRecords(SteamData s, Week w, float y)
        {
            const int cols = 3, most = 6; const float CH = 60; var l = w.Bests.Take(most).ToList(); float cw = (W - 2 * Pad - 16) / (float)cols, h = 46 + (l.Count + cols - 1) / cols * CH + 4; bool mixed = w.Ms.Select(ModeKey).Distinct().Count() > 1;
            Card(y, h); Header(Pad, y, W - 2 * Pad, w.Bests.Count == 1 ? "A new personal best" : "New personal bests", w.Bests.Count > most ? "and " + (w.Bests.Count - most) + " more" : null);
            for (int i = 0; i < l.Count; i++)
            {
                var b = l[i]; float x = Pad + 16 + i % cols * cw, ty = y + 46 + i / cols * CH, tw = cw - 20, vw = Width(b.Show, 20, true); string on = Assets.Hero(s.Me(b.M).Hero) + ", " + b.M.Start.ToString("ddd") + (mixed ? ", " + b.M.ModeName : "");
                Text(b.Show, x, ty + 22, 20, true, Theme.Award); Text(b.Label, x + vw + 12, ty + 14, Fit(b.Label, 13.5f, true, tw - vw - 12), true, Theme.Ink, -1, tw - vw - 12); Text(on, x + vw + 12, ty + 33, 12, false, Theme.Dim, -1, tw - vw - 12);
                Hot(x - 8, ty, cw - 4, CH - 6, b.Label + ": " + b.Show + (b.Was > 0 ? ", before that " + b.Fmt(b.Was) : "") + (b.Help == null ? "" : "\n" + b.Help), null);
            }
            return y + h;
        }
    }
}
