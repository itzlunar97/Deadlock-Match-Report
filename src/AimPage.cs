using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>The Aim &amp; range tab: how well shots land, at what distance the damage happens, and parries.</summary>
    partial class Canvas
    {
        /// <summary>One number of the aim strip. Tone: 1 better than the lobby, -1 worse, 0 not judged.</summary>
        class AimCell { public string Label, Show, Under, Tip; public int Tone; public bool More; }
        static string Whole(double v) { return Analysis.Pct(v); }
        static string Metres(double v) { return v.ToString("0") + " m"; }
        static readonly string[] aimHelp =
        {
            "Of the shots you fired at enemy heroes, the share that hit one.",
            "Of your hits on heroes, the share that were headshots.",
            "Of all your shots, the share that hit anything: heroes, troopers, camps or objectives.",
            "Of the enemy team's shots at you, the share that hit. Large heroes are hit more often, so it isn't judged.",
            "Melee attacks you parried, out of your tries. A parry stuns the attacker; after a missed one you can't parry for a few seconds.",
            "Average distance of the damage you did to heroes, bullets and abilities together. Not good or bad: it depends on the hero."
        };

        List<AimCell> AimCells(SteamData s, Match m, Player p)
        {
            var rest = m.Players.Where(q => q != p).ToList(); var mates = rest.Where(q => q.Team == p.Team).ToList(); var usual = Aim.Others(s, m, p); string hero = Assets.Hero(p.Hero); var r = new List<AimCell>();
            Func<Func<Player, double>, Func<double, string>, string> own = (f, fmt) => { var l = usual.Select(f).Where(v => v >= 0).ToList(); return l.Count < 3 ? "" : "\nYour usual on " + hero + ": " + fmt(l.Average()) + ", over " + l.Count + " other matches."; };
            Action<int, string, Func<Player, double>, Func<double, string>, int, List<Player>, string> add = (i, label, f, fmt, judged, them, whom) =>
            {
                double v = f(p), avg = Aim.Mean(them, f), d = v < 0 || avg <= 0 ? 0 : v / avg - 1;
                r.Add(new AimCell { Label = label, Show = v < 0 ? "–" : fmt(v), Under = v < 0 ? "not counted here" : avg < 0 ? "" : whom + " " + fmt(avg), Tone = judged == 0 || Math.Abs(d) < .1 ? 0 : d > 0 == judged > 0 ? 1 : -1, More = d > 0,
                    Tip = label + "\n" + aimHelp[i] + (v < 0 ? "\nThe game counted no shots, or too few, for " + hero + "." : own(f, fmt)) });
            };
            add(0, "Shots that hit heroes", Aim.OnHeroes, Whole, 1, rest, "lobby"); add(1, "Headshots", Aim.Heads, Whole, 1, rest, "lobby"); add(2, "Accuracy", Analysis.Accuracy, Whole, 1, rest, "lobby"); add(3, "Shots that hit you", Aim.Struck, Whole, 0, mates, "teammates");
            int n = Aim.Tries(p), hit = p.Aim == null ? 0 : (int)p.Aim.V[Aim.Parried]; var tried = rest.Where(q => q.Aim != null).ToList();
            r.Add(new AimCell { Label = "Parries landed", Show = p.Aim == null ? "–" : n == 0 ? "0" : hit + " of " + n, Under = tried.Count == 0 ? "" : "lobby " + tried.Average(q => (double)q.Aim.V[Aim.Parried]).ToString("0.#") + " of " + tried.Average(q => (double)Aim.Tries(q)).ToString("0.#"), Tip = "Parries landed\n" + aimHelp[4] });
            add(5, "Average distance", Aim.Distance, Metres, 0, rest, "lobby");
            return r;
        }

        /// <summary>Six numbers in one row, on the match overview (with a way into the tab) and at the top of the tab itself.</summary>
        float AimStrip(SteamData s, Match m, Player p, float y, Action open)
        {
            var cells = AimCells(s, m, p); return cells.All(c => c.Show == "–") ? y : Strip("Aim & range", "How well your shots land, and how far away you fight", cells, y, open, "Full aim breakdown  →", "Open the Aim & range tab");
        }
        /// <summary>Numbers next to the lobby's average, in one row under a title. open: the tab they come from, when this isn't it, with the words of the link to it.</summary>
        float Strip(string title, string about, List<AimCell> cells, float y, Action open, string link, string tip)
        {
            const float H = 128; float cw = (W - 2 * Pad) / (float)cells.Count; Card(y, H);
            Text(title, Pad + 16, y + 26, 15.5f, true, Theme.Ink); Text(about, Pad + 28 + Width(title, 15.5f, true), y + 27, 12.5f, false, Theme.Dim, -1, 420);
            if (open != null) Link(link, W - Pad - 16, y + 26, open, tip, 1); else Text("Lobby average below each number", W - Pad - 16, y + 27, 12, false, Theme.Dim, 1);
            for (int i = 0; i < cells.Count; i++)
            {
                var c = cells[i]; float x = Pad + i * cw, tx = x + 16; Color col = c.Tone > 0 ? Theme.Win : c.Tone < 0 ? Theme.Loss : Theme.Dim; bool mark = c.Tone != 0;
                Text(c.Label, tx, y + 60, Fit(c.Label, 12, false, cw - 20), false, Theme.Dim); Text(c.Show, tx, y + 82, Fit(c.Show, 22, true, cw - 24), true, c.Show == "–" ? Theme.Dim : Theme.Ink);
                if (mark) Tri(tx, y + 105, 8, c.More, col); Text(c.Under, tx + (mark ? 13 : 0), y + 105, Fit(c.Under, 12, mark, cw - (mark ? 36 : 22)), mark, col); Hot(x, y + 46, cw, 74, c.Tip, open);
            }
            return y + H;
        }

        float AimPage(SteamData s, Match m, Player p, float y, Action<Player> pick)
        {
            float was = y; y = AimStrip(s, m, p, y, null); if (y > was) y += Theme.Gap;
            if (m.Players.All(q => q.Aim == null)) { Card(y, 92); Header(Pad, y, W - 2 * Pad, "Distances"); Text("This match file has no shot statistics, so there is nothing more to show here.", Pad + 16, y + 62, 13.5f, false, Theme.Dim); return y + 92; }
            string who = p == s.Me(m) ? "You" : s.NameOf(p) ?? Assets.Hero(p.Hero);
            if (p.Aim != null && p.Aim.Fought) y = DistanceCard("Where the damage happens", Pad, y, W - 2 * Pad, who, new[] { Aim.Gun, Aim.Skill, Aim.InGun, Aim.InSkill }.Select(k => Enumerable.Range(0, 6).Select(i => p.Aim.At(k, i)).ToArray()).ToArray(), false, 0) + Theme.Gap;
            y = Math.Max(RangeCard(s, m, p, Pad, y, HalfW), ParryCard(p, Pad + HalfW + Theme.Gap, y, HalfW)) + Theme.Gap;
            y = AimBoard(s, m, p, y, pick) + 12;
            return y + Wrapped("The game counts every pellet of a shotgun as a hit of its own, and doesn't count the shots of some heroes; those show a dash. Guns differ a lot, so a number says more next to your other matches on the same hero than next to the lobby.", Pad + 4, y, W - 2 * Pad - 8, 12, Theme.Dim);
        }

        /// <summary>
        /// Damage at each distance, given on the left and taken on the right. v: bullets and abilities dealt, then bullets and abilities taken,
        /// with a number per row of Aim.Rows. many: how these are averages. With h 0 the card is as tall as it needs.
        /// </summary>
        float DistanceCard(string title, float x, float y, float w, string who, double[][] v, bool many, float h)
        {
            const float RowH = 34; var dealt = v[0].Zip(v[1], (a, b) => a + b).ToArray(); var taken = v[2].Zip(v[3], (a, b) => a + b).ToArray(); string say = Aim.Read(dealt, taken, many); float tw = w - 32, sh = Tall(say, tw, 13);
            float need = 46 + 30 + 6 * RowH + 12 + (say == "" ? 0 : sh + 12); if (h == 0) h = need; Panel(x, y, w, h); Header(x, y, w, title); float lx = x + w - 16;
            foreach (int k in new[] { 1, 0 }) { string t = k == 0 ? "Bullets" : "Abilities"; lx -= Width(t, 12, false); Text(t, lx, y + 27, 12, false, Theme.Dim); lx -= 14; Box(lx, y + 23, 9, 9, 2, DamageColors[k]); lx -= 16; }
            bool wide = w > 700; float end = x + w - 16, room = wide ? 96 : 70, mid = x + 16 + (tw - room) / 2, lab = 40, num = 52, len = (tw - room) / 2 - lab - num; double most = Math.Max(1, Math.Max(dealt.Max(), taken.Max())); string he = who == "You" ? "You" : "They";
            Text(he + " dealt", mid - lab, y + 62, 12, false, Theme.Dim, 1); Text(he + " took", mid + lab, y + 62, 12, false, Theme.Dim); Text("Difference", end, y + 62, 12, false, Theme.Dim, 1); float ry = y + 76;
            for (int i = 0; i < 6; i++, ry += RowH)
            {
                float c = ry + RowH / 2; HLine(x + 16, end, ry, Theme.Line); Text(Aim.Rows[i], mid, c, 12.5f, true, Theme.Soft, 0);
                for (int side = 0; side < 2; side++)
                {
                    double a = v[2 * side][i], b = v[2 * side + 1][i], sum = a + b; float full = (float)(len * sum / most), one = sum <= 0 ? 0 : (float)(full * a / sum), dir = side == 0 ? -1 : 1, from = mid + dir * lab;
                    if (sum > 0) { full = Math.Max(3, full); if (one > 1) Box(dir > 0 ? from : from - one, c - 6, one - (full - one > 3 ? 2 : 0), 12, 3, DamageColors[0]); if (full - one > 1) Box(dir > 0 ? from + one : from - full, c - 6, full - one, 12, 3, DamageColors[1]); }
                    Text(sum < .5 ? "0" : Analysis.N(sum), from + dir * (full + 8), c, 12.5f, sum > 0, sum > 0 ? Theme.Ink : Theme.Dim, side == 0 ? 1 : -1);
                }
                double d = dealt[i] - taken[i]; bool clear = Math.Abs(d) >= .1 * Math.Max(dealt[i], taken[i]) && dealt[i] + taken[i] > 0;
                Text((d > 0 ? "+" : d < 0 ? "−" : "") + Analysis.N(Math.Abs(d)), end, c, 13, true, !clear ? Theme.Dim : d > 0 ? Theme.Win : Theme.Loss, 1);
                Hot(x + 4, ry, w - 8, RowH, Aim.Rows[i] + (many ? ", average per match" : "") + "\n" + he + " dealt " + Analysis.N(dealt[i]) + ": " + Analysis.N(v[0][i]) + " with bullets, " + Analysis.N(v[1][i]) + " with abilities\n" + he + " took " + Analysis.N(taken[i]) + ": " + Analysis.N(v[2][i]) + " from bullets, " + Analysis.N(v[3][i]) + " from abilities", null);
            }
            HLine(x + 16, end, ry, Theme.Line); if (say != "") Wrapped(say, x + 16, ry + 12, tw, 13, Theme.Soft); return y + h;
        }

        const float AimHalf = 226;
        /// <summary>How many hits did full, reduced and the least damage, next to the same hero in other matches.</summary>
        float RangeCard(SteamData s, Match m, Player p, float x, float y, float w)
        {
            Func<IEnumerable<Player>, double[]> sum = l => { var r = new double[3]; foreach (var q in l.Where(z => z.Aim != null)) for (int i = 0; i < 3; i++) r[i] += q.Aim.V[Aim.Full + i]; return r; };
            string hero = Assets.Hero(p.Hero); Func<IEnumerable<Player>, List<Player>> counted = l => l.Where(q => sum(new[] { q }).Sum() > 0).ToList(); var usual = counted(Aim.Others(s, m, p)); var same = counted(s.Matches.Values.Where(z => ModeKey(z) == ModeKey(m)).SelectMany(z => z.Players.Where(q => q != p && q.Hero == p.Hero && q != s.Me(z))));
            var rows = new List<KeyValuePair<string, double[]>> { new KeyValuePair<string, double[]>("This match", sum(new[] { p })) };
            if (usual.Count >= 3 && sum(usual).Sum() >= 60) rows.Add(new KeyValuePair<string, double[]>("Your usual on " + hero, sum(usual))); if (same.Count >= 3 && sum(same).Sum() >= 60) rows.Add(new KeyValuePair<string, double[]>("Other " + hero + " players", sum(same)));
            Panel(x, y, w, AimHalf); Header(x, y, w, "Damage lost to distance"); float tw = w - 32; const string say = "Inside a gun's range a hit does full damage; past it, less and less. The range differs by gun, so compare with the same hero.";
            var cols = new[] { Theme.Win, Theme.Award, Theme.Loss }; string[] names = { "Full damage", "Reduced", "Least" };
            if (rows[0].Value.Sum() < 20) { Text("The game counted too few of " + hero + "'s hits to say.", x + 16, y + 74, 13.5f, false, Theme.Dim, -1, tw); Wrapped(say, x + 16, y + AimHalf - 14 - Tall(say, tw, 12.5f), tw, 12.5f, Theme.Soft); return y + AimHalf; }
            float ry = y + 50, step = rows.Count == 3 ? 36 : 42;
            foreach (var r in rows)
            {
                double t = r.Value.Sum(); Text(r.Key, x + 16, ry + 8, 12.5f, r.Key == rows[0].Key, r.Key == rows[0].Key ? Theme.Ink : Theme.Soft, -1, tw - 130); string v = string.Join(" / ", r.Value.Select(z => Analysis.Pct(z / t)).ToArray()); Text(v, x + w - 16, ry + 8, 12.5f, true, r.Key == rows[0].Key ? Theme.Ink : Theme.Soft, 1);
                Split(x + 16, ry + 19, tw, 9, r.Value, cols); Hot(x, ry, w, step - 2, r.Key + "\n" + string.Join("\n", names.Select((n, i) => n + ": " + Analysis.Pct(r.Value[i] / t) + " of the hits").ToArray()), null); ry += step;
            }
            float lx = x + 16, ly = ry + 6; for (int i = 0; i < 3; i++) { Box(lx, ly - 4, 8, 8, 2, cols[i]); Text(names[i], lx + 13, ly, 12, false, Theme.Dim); lx += 13 + Width(names[i], 12, false) + 16; }
            string fits = Lines(say, tw, 12.5f, y + AimHalf - ly - 22); Wrapped(fits, x + 16, y + AimHalf - 14 - Tall(fits, tw, 12.5f), tw, 12.5f, Theme.Soft); return y + AimHalf;
        }

        float ParryCard(Player p, float x, float y, float w)
        {
            Panel(x, y, w, AimHalf); Header(x, y, w, "Parries"); float tw = w - 32; const string say = "A parry stops a melee attack and stuns whoever threw it. After a missed one you can't parry for a few seconds, so wait until you see the attack coming.";
            float sy = y + AimHalf - 14 - Tall(say, tw, 12.5f); Wrapped(say, x + 16, sy, tw, 12.5f, Theme.Soft);
            int hit = p.Aim == null ? 0 : (int)Math.Min(100000, p.Aim.V[Aim.Parried]), miss = p.Aim == null ? 0 : (int)Math.Min(100000, p.Aim.V[Aim.Missed]), n = hit + miss;
            if (n == 0) { Text(p.Aim == null ? "Parries aren't in this file." : "No parries tried in this match.", x + 16, y + 74, 13.5f, false, Theme.Dim); return y + AimHalf; }
            string big = hit + " of " + n, word = " landed, " + Analysis.Pct(hit / (double)n); Text(big, x + 16, y + 72, 26, true, Theme.Ink); Text(word, x + 18 + Width(big, 26, true), y + 74, 13.5f, false, Theme.Soft);
            // one mark for each try, landed ones first; the order they came in isn't in the file
            int fit = (int)((tw + 6) / 28) - (n > (int)((tw + 6) / 28) ? 2 : 0), show = Math.Min(n, fit), good = n <= fit ? hit : (int)Math.Round(show * hit / (double)n); float dx = x + 16;
            for (int i = 0; i < show; i++, dx += 28) { bool ok = i < good; Color c = ok ? Theme.Win : Theme.Dim; Box(dx, y + 100, 22, 22, 11, Theme.Mix(Theme.Card, c, .25)); Mark(dx + 11, y + 111, ok, c); }
            if (n > show) Text("of " + n, dx + 2, y + 111, 12, false, Theme.Dim); return y + AimHalf;
        }

        float AimBoard(SteamData s, Match m, Player sel, float y, Action<Player> pick)
        {
            var l = m.Players.OrderByDescending(Aim.OnHeroes).ThenByDescending(q => q.Score).ToList(); float rh = Math.Max(38, Theme.Row - 2), H = 50 + 26 + l.Count * rh + 8; Card(y, H); Header(Pad, y, W - 2 * Pad, "Aim in this lobby", pick == null ? null : "Click a player for their numbers");
            string[] heads = { "Hit heroes", "Headshots", "Accuracy", "Got hit", "Distance", "Full damage", "Parries" }; string[] tips = { aimHelp[0], aimHelp[1], aimHelp[2], "Of the enemy shots at this player, the share that hit.", "Average distance of their damage to heroes.", "Share of their hits inside their gun's full range.", "Parries landed, out of the ones tried." };
            Func<Player, double> full = q => { if (q.Aim == null) return -1; double t = q.Aim.V[Aim.Full] + q.Aim.V[Aim.Full + 1] + q.Aim.V[Aim.Full + 2]; return t < 20 ? -1 : q.Aim.V[Aim.Full] / t; };
            Func<Player, double>[] f = { Aim.OnHeroes, Aim.Heads, Analysis.Accuracy, Aim.Struck, Aim.Distance, full }; float x0 = Pad + 16, x1 = W - Pad - 16, step = 92, first = x1 - 6 * step, hp = 11.5f; foreach (var h in heads) hp = Math.Min(hp, Fit(h, 11.5f, false, step - 8));
            var best = f.Select((g0, i) => i < 3 ? m.Players.Max(g0) : -1).ToArray();
            for (int i = 0; i < 7; i++) { Text(heads[i], first + i * step, y + 62, hp, false, Theme.Dim, 1); Hot(first + i * step - step + 6, y + 50, step - 4, 24, heads[i] + "\n" + tips[i], null); } float ry = y + 76;
            foreach (var q in l)
            {
                var who = q; float mid = ry + rh / 2; if (q == sel) Box(Pad + 6, ry + 1, W - 2 * Pad - 12, rh - 2, R * .6f, Theme.Selected); else HLine(x0, x1, ry, Theme.Line); bool ours = q.Team == sel.Team; Box(x0, mid - 13, 3, 26, 1.5f, ours ? Theme.Win : Theme.Loss); Face(q.Hero, x0 + 12, mid - 14, 28);
                string hero = Assets.Hero(q.Hero), nm = s.NameOf(q) ?? hero; Text(nm, x0 + 50, mid - 7, 13.5f, q == sel, Theme.Ink, -1, first - step - x0 - 50); Text((ours ? "Your team" : "Enemy") + (nm == hero ? "" : "  ·  " + hero), x0 + 50, mid + 9, 11, false, Theme.Dim, -1, first - step - x0 - 50);
                for (int i = 0; i < 7; i++)
                {
                    double v = i < 6 ? f[i](q) : 0; bool top = i < 3 && v > 0 && v == best[i]; string t = i == 6 ? (q.Aim == null ? "–" : Aim.Tries(q) == 0 ? "0" : q.Aim.V[Aim.Parried] + " of " + Aim.Tries(q)) : v < 0 ? "–" : i == 4 ? Metres(v) : Analysis.Pct(v);
                    Text(t, first + i * step, mid, Fit(t, 13, top, step - 6), top, t == "–" ? Theme.Dim : top ? Theme.Ink : Theme.Soft, 1); if (top) Box(first + i * step - Width(t, 13, true), mid + 9, Width(t, 13, true), 2, 1, Theme.Accent);
                }
                if (pick != null) Hot(Pad, ry, W - 2 * Pad, rh, nm + ": click to see this match from their side", () => { pick(who); if (ScrollTo != null) ScrollTo(0); }); ry += rh;
            }
            return y + H;
        }

        // ---- across matches ----
        /// <summary>Your aim and distances over several matches, for the home and hero pages. Needs two matches with shot statistics.</summary>
        float AimHome(List<Match> ms, List<Player> ps, float y, string on)
        {
            var ok = ps.Select((p, i) => new { M = ms[i], P = p }).Where(q => q.P.Aim != null && q.P.Aim.Fought).ToList(); int n = ok.Count; if (n < 2) return y; const float LW = 330; float rx = Pad + LW + Theme.Gap, rw = W - Pad - rx;
            var v = new[] { Aim.Gun, Aim.Skill, Aim.InGun, Aim.InSkill }.Select(k => Enumerable.Range(0, 6).Select(i => ok.Average(q => q.P.Aim.At(k, i))).ToArray()).ToArray(); string say = Aim.Read(v[0].Zip(v[1], (a, b) => a + b).ToArray(), v[2].Zip(v[3], (a, b) => a + b).ToArray(), true); float H = Math.Max(46 + 30 + 6 * 34 + 12 + Tall(say, rw - 32, 13) + 12, 336);
            DistanceCard("Where the damage happens" + on, rx, y, rw, "You", v, true, H); Panel(Pad, y, LW, H); Header(Pad, y, LW, "Your aim", "over " + n + " matches"); float ry = y + 50, step = (H - 50 - 8) / 4;
            var rows = new[] { new { T = "Shots that hit heroes", F = (Func<Player, double>)Aim.OnHeroes, Tip = aimHelp[0] }, new { T = "Headshots", F = (Func<Player, double>)Aim.Heads, Tip = aimHelp[1] }, new { T = "Accuracy", F = (Func<Player, double>)Analysis.Accuracy, Tip = aimHelp[2] } };
            for (int k = 0; k < 4; k++, ry += step)
            {
                float mid = ry + step / 2, x1 = Pad + LW - 16; if (k > 0) HLine(Pad + 16, x1, ry, Theme.Line);
                if (k == 3)
                {
                    long hit = ok.Sum(q => q.P.Aim.V[Aim.Parried]), tries = ok.Sum(q => (long)Aim.Tries(q.P)); Text("Parries landed", Pad + 16, mid - 20, 12.5f, false, Theme.Dim); Text(tries == 0 ? "–" : Analysis.Pct(hit / (double)tries), Pad + 16, mid + 2, 22, true, Theme.Ink);
                    string t = tries == 0 ? "none tried" : hit + " of " + tries + " tries"; Text(t, Pad + 16, mid + 24, 12, false, Theme.Dim); Hot(Pad, ry, LW, step, "Parries landed\n" + aimHelp[4], null); continue;
                }
                var f = rows[k].F; var got = ok.Where(q => f(q.P) >= 0).ToList(); double avg = got.Count == 0 ? -1 : got.Average(q => f(q.P)), lob = got.Count == 0 ? -1 : got.Select(q => Aim.Mean(q.M.Players.Where(z => z != q.P), f)).Where(z => z >= 0).DefaultIfEmpty(-1).Average();
                Text(rows[k].T, Pad + 16, mid - 20, 12.5f, false, Theme.Dim); Text(avg < 0 ? "–" : Analysis.Pct(avg), Pad + 16, mid + 2, 22, true, avg < 0 ? Theme.Dim : Theme.Ink); Text(avg < 0 ? "not counted for this hero" : "lobby " + Analysis.Pct(lob), Pad + 16, mid + 24, 12, false, Theme.Dim, -1, 130);
                var line = got.Take(20).Select(q => f(q.P)).Reverse().ToList(); if (line.Count >= 3) Spark(line, lob, Pad + 164, mid - 22, x1 - Pad - 164, 44);
                Hot(Pad, ry, LW, step, rows[k].T + "\n" + rows[k].Tip + (got.Count < 2 ? "" : "\nCounted in " + got.Count + " of these matches: from " + Analysis.Pct(got.Min(q => f(q.P))) + " to " + Analysis.Pct(got.Max(q => f(q.P))) + (line.Count >= 3 ? ". The line runs from the oldest of the last " + line.Count + " to the newest; the dashes are the lobby average." : ".")), null);
            }
            return y + H;
        }
        /// <summary>A small line of values, oldest first, with a dashed line at the lobby's average.</summary>
        void Spark(List<double> v, double lobby, float x, float y, float w, float h)
        {
            double lo = Math.Min(v.Min(), lobby), hi = Math.Max(v.Max(), lobby); if (hi - lo < .02) { hi += .01; lo -= .01; } Func<double, float> Y = z => y + h - 4 - (float)((z - lo) / (hi - lo)) * (h - 8);
            using (var pen = new Pen(Theme.Axis, 1) { DashStyle = DashStyle.Dash }) g.DrawLine(pen, x, Y(lobby), x + w, Y(lobby)); var pts = v.Select((z, i) => new PointF(x + 4 + (w - 8) * i / Math.Max(1, v.Count - 1), Y(z))).ToArray();
            using (var pen = new Pen(Theme.Accent, 2) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts); var e = pts[pts.Length - 1]; Box(e.X - 5, e.Y - 5, 10, 10, 5, Theme.Card); Box(e.X - 3.5f, e.Y - 3.5f, 7, 7, 3.5f, Theme.Accent);
        }
    }
}
