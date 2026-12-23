using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>Kills in a stretch of fighting that began with more enemies near than teammates, or that the player got through on very little health.</summary>
    class Feat { public int A, B, Us, Them, Low; }

    /// <summary>One moment worth showing to friends. More is told next to the map only. T is the second it peaked, From and To the stretch the map plays, and Since when its first kill counts from.</summary>
    class Highlight { public string Title, Sub, What, More = ""; public int T, From, To, Since; public double X, Y, Weight; public Match M; }

    /// <summary>
    /// The best moments of one player in one match: several kills at once, long streaks, fights won against more players, a match turned
    /// around. All from kill times in the match file; the numbers near the player come from Macro, when movement was recorded.
    /// </summary>
    static class Highlights
    {
        /// <summary>Seconds from one kill to the next that still count as one go.</summary>
        public const int Gap = 12;
        /// <summary>Kills in a row without dying that make a streak.</summary>
        public const int Long = 5;

        class Kill { public int T; public Player Of; public Death D; }
        static List<Kill> Kills(Match m, Player p)
        {
            return m.Players.Where(q => q.Team != p.Team).SelectMany(q => q.Deaths.Where(d => d.Killer == p.Slot && d.T <= m.Dur + 5).Select(d => new Kill { T = Math.Min(d.T, m.Dur), Of = q, D = d })).OrderBy(k => k.T).ToList();
        }
        /// <summary>Kills with no more than Gap seconds from each to the next.</summary>
        static List<List<Kill>> Bursts(List<Kill> l)
        {
            var r = new List<List<Kill>>(); foreach (var k in l) if (r.Count > 0 && k.T - r[r.Count - 1].Last().T <= Gap) r[r.Count - 1].Add(k); else r.Add(new List<Kill> { k }); return r;
        }
        /// <summary>Kills between one death and the next. A kill in the second the player died still belongs to that life.</summary>
        static List<List<Kill>> Lives(List<Kill> l, Player p)
        {
            var ends = p.Deaths.Select(d => d.T).ToList(); return l.GroupBy(k => ends.Count(t => t < k.T)).Select(g => g.ToList()).ToList();
        }
        /// <summary>The most kills in one go.</summary>
        public static int AtOnce(Match m, Player p) { return Bursts(Kills(m, p)).Select(g => g.Count).DefaultIfEmpty(0).Max(); }
        /// <summary>The most kills without dying in between.</summary>
        public static int Streak(Match m, Player p) { return Lives(Kills(m, p), p).Select(g => g.Count).DefaultIfEmpty(0).Max(); }

        /// <summary>When the whole enemy team was down at once, and which of those kills were the player's. Someone who left the match isn't waited for.</summary>
        static List<List<Kill>> Wipes(Match m, Player p, List<Kill> mine)
        {
            var r = new List<List<Kill>>(); var foes = m.Team(1 - p.Team).ToList(); if (foes.Count < 3) return r;
            var rounds = m.Brawl ? Story.Rounds(m) : new List<Span>(); int last = -99;
            foreach (var d in foes.SelectMany(q => q.Deaths).OrderBy(z => z.T))
            {
                if (d.T - last < 30) continue; var round = rounds.LastOrDefault(z => z.A <= d.T); int from = round == null ? 0 : round.A;      // everyone is back when a new round begins
                var down = foes.Where(q => q.Left == 0 || q.Left > d.T).Select(q => q.Deaths.LastOrDefault(z => z.T >= from && z.T <= d.T && z.T + z.Dur > d.T)).ToList(); if (down.Count < 3 || down.Any(z => z == null)) continue;
                last = d.T; r.Add(mine.Where(k => down.Contains(k.D)).ToList());
            }
            return r;
        }

        static string Word(int n) { return n >= 0 && n <= 6 ? new[] { "None", "One", "Two", "Three", "Four", "Five", "Six" }[n] : n.ToString(); }
        static string Name(int kills) { return kills == 2 ? "Double kill" : kills == 3 ? "Triple kill" : Word(kills) + " kills at once"; }
        static string List(IEnumerable<Kill> l)
        {
            var n = l.GroupBy(k => k.Of).Select(g => Assets.Hero(g.Key.Hero) + (g.Count() > 1 ? " " + g.Count() + "×" : "")).ToList(); return n.Count < 2 ? string.Join("", n.ToArray()) : string.Join(", ", n.Take(n.Count - 1).ToArray()) + " and " + n[n.Count - 1];
        }

        /// <summary>Everything worth looking at again, in the order it happened.</summary>
        public static List<Highlight> Of(Match m, Player p)
        {
            var r = new List<Highlight>(); var kills = Kills(m, p); var feats = p.Macro == null ? new List<Feat>() : p.Macro.Feats.ToList(); var wipes = Wipes(m, p, kills);
            Func<int, int> died = t => p.Deaths.Select(d => d.T).Where(z => z >= t).DefaultIfEmpty(int.MaxValue).Min();
            Func<string, string, string, string, double, List<Kill>, int, Highlight> add = (title, sub, what, more, w, g, from) =>
            {
                var k = g[g.Count - 1]; var h = new Highlight { M = m, Title = title, Sub = sub, What = what, More = more, Weight = w, T = k.T, Since = g[0].T, From = Math.Max(0, Math.Max(from - 8, k.T - 40)), To = Math.Min(m.Dur, k.T + 3), X = k.D.X, Y = k.D.Y }; r.Add(h); return h;
            };

            foreach (var g in Bursts(kills).Where(z => z.Count > 1))
            {
                int a = g[0].T, b = g[g.Count - 1].T, end = died(a); var f = feats.Where(z => z.A <= b && z.B >= a).OrderByDescending(z => z.Them - z.Us).FirstOrDefault(); feats.RemoveAll(z => z.A <= b && z.B >= a); bool odds = f != null && f.Them > f.Us, lived = end > b + 8;
                add(Name(g.Count), List(g) + (odds ? "  ·  " + f.Us + " v " + f.Them : ""),
                    "You killed " + List(g) + (b == a ? " in the same second" : b - a == 1 ? " within a second" : " within " + (b - a) + " seconds") + (lived ? " and walked away from it." : end <= b ? ". It cost you your life." : ", and died " + (end - b == 1 ? "a second" : end - b + " seconds") + " later."),
                    (odds ? " It began " + f.Us + " against " + f.Them + "." : "") + (f != null && f.Low <= 15 ? " You were down to " + f.Low + "% health." : ""), g.Count * 1.4 - .8 + (odds ? .8 : 0) - (lived ? 0 : .4), g, a);
            }
            foreach (var f in feats)
            {
                // a player short in a big fight is nothing special; alone against two is, and so is getting two of them
                var g = kills.Where(k => k.T >= f.A && k.T <= f.B).ToList(); bool odds = f.Them > f.Us; if (g.Count == 0 || odds && f.Low > 10 && f.Us > 2 && f.Them - f.Us < 2 && g.Count < 2) continue; if (f.Us > 2 && f.Them - f.Us < 2 && g.Count < 2) odds = false;
                add(odds ? "Beat the odds" : "Survived on " + f.Low + "% health", (odds ? f.Us + " v " + f.Them + "  ·  " : "") + "killed " + List(g),
                    odds ? "It was " + (f.Us == 1 ? "you alone" : f.Us + " of you") + " against " + f.Them + ". You killed " + List(g) + " and walked away from it" + (f.Low <= 15 ? " on " + f.Low + "% health." : ".") : "You killed " + List(g) + " and got out of it with " + f.Low + "% health left.", "",
                    odds ? 1.2 + (f.Us == 1 ? .5 : 0) + (f.Them - f.Us) * .4 + g.Count * .3 + (f.Low <= 15 ? .3 : 0) : 1.5 + (10 - f.Low) * .06, g, f.A);
            }
            foreach (var w in wipes.Where(z => z.Count > 0))
            {
                // the same kills as a moment that's already there: say it there
                var same = r.FirstOrDefault(h => h.T == w[w.Count - 1].T); if (same != null) { same.Sub += "  ·  team wipe"; same.More += " That left nobody standing on their side."; same.Weight += .6; continue; }
                add("Team wipe", w.Count + " of the kills " + (w.Count == 1 ? "was" : "were") + " yours", "Their whole team was down at once. " + Word(w.Count) + " of those kills " + (w.Count == 1 ? "was" : "were") + " yours: " + List(w) + ".", "", 1.3 + w.Count * .4, w, w[0].T);
            }
            foreach (var g in Lives(kills, p).Where(z => z.Count >= Long))
            {
                int a = g[0].T, b = g[g.Count - 1].T, end = died(b); var by = end == int.MaxValue ? null : m.Players.FirstOrDefault(q => q.Team != p.Team && q.Slot == p.Deaths.First(d => d.T == end).Killer);
                add(g.Count + " kills without dying", Analysis.Clock(a) + " to " + Analysis.Clock(b), "You got " + g.Count + " kills between " + Analysis.Clock(a) + " and " + Analysis.Clock(b) + " and didn't die once." + (end == int.MaxValue ? " Nobody ended it." : by == null ? "" : " " + Assets.Hero(by.Hero) + " ended it at " + Analysis.Clock(end) + "."),
                    " This is the last of them, " + Assets.Hero(g[g.Count - 1].Of.Hero) + ".", 1.2 + g.Count * .25, g, b);
            }
            if (kills.Count > 0 && kills[0].T <= m.Players.SelectMany(q => q.Deaths).Min(d => d.T) && !r.Any(h => h.Since == kills[0].T && h.T - h.Since <= 60))
                add("First kill of the match", Assets.Hero(kills[0].Of.Hero), "You killed " + Assets.Hero(kills[0].Of.Hero) + " before anyone else had died.", "", .8, kills.Take(1).ToList(), kills[0].T);
            if (m.Brawl && m.Won(p.Team) == true && m.Rounds.Count > 3 && m.Rounds.Take(2).All(z => z.Winner == 1 - p.Team))
            {
                var h = new Highlight { M = m, Title = "Came back from 0–2", Sub = "won " + m.RoundWins(p.Team) + "–" + m.RoundWins(1 - p.Team), What = "Your team lost the first two rounds and still won the match.", More = " These are its last seconds.", Weight = 2.9, T = m.Dur, Since = m.Dur, From = Math.Max(0, m.Dur - 20), To = m.Dur };
                if (m.Bouts.Count > 0) Ground.Spot(1 - p.Team, m.Bouts[m.Bouts.Count - 1].Id[1 - p.Team], out h.X, out h.Y); r.Add(h);
            }
            return r.OrderBy(h => h.T).ThenByDescending(h => h.Weight).ToList();
        }
        /// <summary>The player's kills from the first that counts up to a second of the match.</summary>
        public static int Count(Match m, Player p, int from, int to) { return Kills(m, p).Count(k => k.T >= from && k.T <= to); }
        /// <summary>The best few, in the order they happened.</summary>
        public static List<Highlight> Top(List<Highlight> l, int most) { return l.OrderByDescending(h => h.Weight).Take(most).OrderBy(h => h.T).ToList(); }
        /// <summary>The coach's moments and the highlights in one list for the map. Of two in the same second, the coach's own comes first.</summary>
        public static List<Moment> With(List<Moment> coach, Match m, Player p)
        {
            return coach.Concat(Of(m, p).Select(h => new Moment { Top = h, T = h.T, From = h.From, To = h.To, Title = h.Title, Sub = h.Sub, What = h.What + h.More, Do = "", X = h.X, Y = h.Y, Weight = h.Weight })).OrderBy(q => q.T).ToList();
        }
        /// <summary>The best of several matches, best first, with no more than two from any one of them.</summary>
        public static List<Highlight> Best(SteamData s, List<Match> ms, int most)
        {
            return ms.SelectMany(m => Of(m, s.Me(m)).OrderByDescending(h => h.Weight).Take(2)).OrderByDescending(h => h.Weight).ThenByDescending(h => h.M.Start).Take(most).ToList();
        }
    }

    partial class Canvas
    {
        /// <summary>Set by the window: opens a match on one of the player's highlights.</summary>
        public Action<Highlight> OpenHighlight;

        /// <summary>A time on a small raised box, with a play mark when it can be watched.</summary>
        float PlayChip(int t, float x, float mid, bool play)
        {
            string c = Analysis.Clock(t); float w = Width(c, 12.5f, true) + (play ? 32 : 18); Box(x, mid - 13, w, 26, Math.Min(8, R), Theme.Raised); Text(c, x + w - 9, mid, 12.5f, true, Theme.Ink, 1); if (!play) return w;
            using (var b = new SolidBrush(Theme.Accent)) g.FillPolygon(b, new[] { new PointF(x + 9, mid - 5), new PointF(x + 17.5f, mid), new PointF(x + 9, mid + 5) }); return w;
        }
        /// <summary>The match's best moments side by side, under the grade and on the shared picture. watch opens one on the map.</summary>
        float HighStrip(Match m, Player p, float y, Action<Highlight> watch)
        {
            var all = Highlights.Of(m, p); if (all.Count == 0) return y; if (p.Macro == null) watch = null; var l = Highlights.Top(all, 4); float cw = (W - 2 * Pad - 16) / l.Count, chip = Width("00:00", 12.5f, true) + (watch != null ? 44 : 30), tw = cw - 16 - chip;
            var says = l.Select(h => Width(h.What, 12.5f, false) <= tw ? h.What : h.Sub).ToList(); float H = 88 + says.Max(t => Tall(t, tw, 12.5f));
            Card(y, H); Header(Pad, y, W - 2 * Pad, "Highlights", all.Count > l.Count ? "The best " + l.Count + " of " + all.Count + (watch == null ? "" : ". Click one to watch it on the map") : watch == null ? null : "Click one to watch it on the map");
            for (int i = 0; i < l.Count; i++)
            {
                var h = l[i]; float x = Pad + 16 + i * cw, tx = x + chip; PlayChip(h.T, x, y + 71, watch != null);
                Text(h.Title, tx, y + 62, Fit(h.Title, 14.5f, true, tw), true, Theme.Ink, -1, tw); Wrapped(says[i], tx, y + 74, tw, 12.5f, Theme.Dim);
                Hot(x - 8, y + 46, cw - 4, H - 54, h.Title + ", " + Analysis.Clock(h.T) + "\n" + h.What, watch == null ? (Action)null : () => watch(h));
            }
            return y + H;
        }
        /// <summary>All of them with their story, on the Timeline tab.</summary>
        float HighTable(Match m, Player p, float y, Action<Highlight> watch)
        {
            const float RowH = 42; var all = Highlights.Of(m, p); if (all.Count == 0) return y; if (p.Macro == null) watch = null; var l = Highlights.Top(all, 8); float x0 = Pad + 16, x1 = W - Pad - 16, h = 46 + l.Count * RowH + 8;
            Card(y, h); Header(Pad, y, W - 2 * Pad, "Highlights", watch == null ? null : "Click one to watch it on the map"); float ry = y + 46;
            foreach (var q in l)
            {
                var one = q; float mid = ry + RowH / 2; if (q != l[0]) HLine(x0, x1, ry, Theme.Line); PlayChip(q.T, x0, mid, watch != null);
                Text(q.Title, x0 + 84, mid, Fit(q.Title, 13.5f, true, 170), true, Theme.Ink, -1, 170); float tx = x0 + 268; string what = Width(q.What, 11.5f, false) <= x1 - tx ? q.What : q.Sub; Text(what, tx, mid, Fit(what, 13, false, x1 - tx), false, Theme.Soft, -1, x1 - tx);
                Hot(Pad + 6, ry, W - 2 * Pad - 12, RowH, what == q.What ? null : q.What, watch == null ? (Action)null : () => watch(one)); ry += RowH;
            }
            return y + h + Theme.Gap;
        }
        /// <summary>The best moments of the matches on the home page.</summary>
        float HighHome(SteamData s, List<Match> ms, float y, bool live)
        {
            const float CH = 78; const int cols = 3; var l = Highlights.Best(s, ms, 6); if (l.Count == 0) return y; float cw = (W - 2 * Pad - 16) / (float)cols, h = 46 + (l.Count + cols - 1) / cols * CH + 6; bool open = live && OpenHighlight != null;
            Card(y, h); Header(Pad, y, W - 2 * Pad, "Highlights", open ? "Click one to watch it on the map" : "Best of " + ms.Count + (ms.Count == 1 ? " match" : " matches"));
            for (int i = 0; i < l.Count; i++)
            {
                var q = l[i]; var me = s.Me(q.M); float x = Pad + 16 + i % cols * cw, ty = y + 46 + i / cols * CH, tx = x + 58, tw = cw - 58 - 16; bool? won = q.M.Won(me.Team); string when = (won == null ? "" : won.Value ? "Won  ·  " : "Lost  ·  ") + q.M.Start.ToString("ddd d MMM");
                Face(me.Hero, x, ty + 13, 46); Text(q.Title, tx, ty + 17, Fit(q.Title, 14.5f, true, tw), true, Theme.Ink, -1, tw); Text(q.Sub, tx, ty + 37, Math.Max(11.5f, Fit(q.Sub, 12.5f, false, tw)), false, Theme.Soft, -1, tw); Text(when, tx, ty + 56, 12, false, Theme.Dim, -1, tw);
                Hot(x - 8, ty + 2, cw - 4, CH - 6, q.Title + " as " + Assets.Hero(me.Hero) + "\n" + q.What, open ? () => OpenHighlight(q) : (Action)null);
            }
            return y + h + Theme.Gap;
        }
    }
}
