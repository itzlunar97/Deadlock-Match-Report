using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>The match timeline and the home page's Players and Personal bests pages.</summary>
    partial class Canvas
    {
        public static readonly string[] HomeNames = { "Overview", "Heroes", "Players", "Personal bests", "Weekly recap", "Guide" };

        /// <summary>Tabs on a hairline, the open one underlined. count adds a small number after one of them.</summary>
        float TabStrip(float y, string[] names, int on, Action<int> set, int counted = -1, int count = 0)
        {
            const float H = 46; float x = Pad + 4, px = 15, gap = 34; Func<float> wide = () => names.Sum(t => Width(t, px, true)) + (counted >= 0 ? 24 : 0) + gap * (names.Length - 1);
            while (wide() > W - 2 * Pad - 8 && gap > 20) gap--; while (wide() > W - 2 * Pad - 8 && px > 10) px -= .25f;     // wide letters move closer together first
            HLine(Pad, W - Pad, y + H - .5f, Theme.Dark ? Theme.Axis : Theme.Mix(Theme.Page, Theme.Ink, .16));
            for (int i = 0; i < names.Length; i++)
            {
                int n = i; string t = names[i]; float tw = Width(t, px, true), w = tw + (i == counted ? 24 : 0);
                Text(t, x, y + 20, px, true, i == on ? Theme.Ink : Theme.Dim); if (i == counted) Text(count.ToString(), x + tw + 7, y + 20, 13, true, i == on ? Theme.Award : Theme.Dim);
                if (i == on) Box(x - 2, y + H - 3, w + 4, 3, 1.5f, Theme.Accent); Hot(x - Math.Min(12, gap / 2), y + 2, w + Math.Min(24, gap), H - 8, null, () => set(n)); x += w + gap;
            }
            return y + H;
        }

        // ---- timeline tab ----
        float Timeline(SteamData s, Match m, Player p, float y, Action<Highlight> watch)
        {
            var lead = Story.Lead(m, p.Team); var marks = Story.Marks(m, p.Team); var rounds = Story.Rounds(m); var fights = Story.Fights(m, p);
            if (lead.Count < 2) { Card(y, 70); Text("This match has no kill times to draw.", Pad + 16, y + 35, 13.5f, false, Theme.Dim); return y + 70; }
            bool mine = p == s.Me(m); string who = mine ? "You" : s.NameOf(p) ?? Assets.Hero(p.Hero);

            // four headline numbers
            int won = fights.Count(f => f.Net > 0), lost = fights.Count(f => f.Net < 0), first = fights.Count(f => f.DiedFirst), top = lead.Max(z => z.Value), low = lead.Min(z => z.Value);
            var tiles = new[]
            {
                new[] { won + "–" + lost, "Fights won and lost", "Fights are three or more deaths close together. " + (fights.Count - won - lost) + " of " + fights.Count + " ended even." },
                new[] { fights.Count == 0 ? "–" : first + " of " + fights.Count, "Fights " + (mine ? "you" : "they") + " died first in", "The first death usually decides a fight, so a low number is good." },
                new[] { (top > 0 ? "+" : "") + top + " / " + low, "Best and worst kill lead", "The largest kill lead your team had, and the furthest it was behind." },
                new[] { marks.Count(k => k.For) + "–" + marks.Count(k => !k.For), "Objectives taken and lost", "Guardians, walkers, shrines, the Patron and the mid boss." }
            };
            if (rounds.Count > 0)
            {
                int clean = rounds.Count(r => !p.Deaths.Any(d => d.T >= r.A && d.T <= r.B + 5));
                tiles[3] = new[] { clean + " of " + rounds.Count, "Rounds without " + (mine ? "you" : "them") + " dying", "Rounds " + (mine ? "you" : "they") + " got through alive." };
            }
            float tw = (W - 2 * Pad) / 4f; const float TH = 88;
            Card(y, TH);
            for (int i = 0; i < 4; i++)
            {
                float x = Pad + i * tw;
                Text(tiles[i][0], x + 20, y + 32, 28, true, i == 0 ? (won > lost ? Theme.Win : won < lost ? Theme.Loss : Theme.Ink) : Theme.Ink);
                Text(tiles[i][1], x + 20, y + 60, Fit(tiles[i][1], 12.5f, false, tw - 32), false, Theme.Dim); Hot(x, y, tw, TH, tiles[i][1] + "\n" + tiles[i][2], null);
            }
            y += TH + Theme.Gap;

            // the chart: kill lead on top, then objectives, the player and their items on the same clock
            const float IS = 26, ph = 150, row = 34; float x0 = Pad + 104, x1 = W - Pad - 24;
            Func<double, float> X = t => x0 + (float)(Math.Min(t, m.Dur) / Math.Max(1, m.Dur)) * (x1 - x0);
            var place = new List<KeyValuePair<ItemBuy, int>>(); var ends = new List<float>();
            foreach (var b in p.Items.Where(i => i.Sold == 0 && Assets.IsItem(i.Id)).OrderBy(i => i.T))
            {
                float left = X(b.T) - IS / 2; int k = ends.FindIndex(e => e + 3 <= left);
                if (k < 0) { if (ends.Count < 4) { ends.Add(0); k = ends.Count - 1; } else k = ends.IndexOf(ends.Min()); }
                ends[k] = left + IS; place.Add(new KeyValuePair<ItemBuy, int>(b, k));
            }
            float h = 46 + 34 + ph + 28 + 2 * row + Math.Max(1, ends.Count) * (IS + 4) + 40;
            Card(y, h); Header(Pad, y, W - 2 * Pad, "How the match went", "Your team's kills minus theirs");
            float py1 = y + 80, py0 = py1 + ph; int span = Math.Max(4, Math.Max(top, -low) + 1), step = span <= 5 ? 2 : span <= 12 ? 5 : span <= 30 ? 10 : 20;
            int hi = Math.Max(2, top + 1), lo = Math.Min(-2, low - 1);
            Func<double, float> Y = v => py1 + (float)((hi - v) / (hi - lo)) * ph;
            for (int i = 0; i < rounds.Count; i++)
            {
                var r = rounds[i]; bool w = r.Winner == p.Team; Color c = w ? Theme.Win : Theme.Loss; float a = X(r.A), b = X(r.B);
                using (var br = new SolidBrush(Color.FromArgb(26, c))) g.FillRectangle(br, a, py1, b - a, ph);
                string full = "Round " + (i + 1) + (w ? " won" : " lost"), t = Width(full, 11.5f, true) + 6 < b - a ? full : (w ? "W" : "L");
                Text(t, (a + b) / 2, py1 - 13, 11.5f, true, c, 0);
                Hot(a, py1 - 24, b - a, 22, full + " after " + Analysis.Clock(m.Rounds[i].Dur) + ".\nRound times are worked out from when objectives fell and players shopped.", null);
            }
            for (int v = lo / step * step; v <= hi; v += step) { HLine(x0, x1, Y(v), v == 0 ? Theme.Axis : Theme.Line); Text((v > 0 ? "+" : "") + v, x0 - 10, Y(v), 11.5f, v == 0, Theme.Dim, 1); }
            var pts = new List<PointF>(); for (int i = 0; i < lead.Count; i++) { if (i > 0) pts.Add(new PointF(X(lead[i].Key), Y(lead[i - 1].Value))); pts.Add(new PointF(X(lead[i].Key), Y(lead[i].Value))); }
            pts.Add(new PointF(X(m.Dur), Y(lead[lead.Count - 1].Value)));
            for (int k = 0; k < 2; k++)                         // the same line twice: green above zero, red below
            {
                var st = g.Save(); g.SetClip(k == 0 ? new RectangleF(x0 - 2, py1 - 4, x1 - x0 + 4, Y(0) - py1 + 4) : new RectangleF(x0 - 2, Y(0), x1 - x0 + 4, py0 - Y(0) + 4), CombineMode.Intersect);
                Color c = k == 0 ? Theme.Win : Theme.Loss;
                using (var area = new GraphicsPath()) using (var br = new SolidBrush(Color.FromArgb(56, c))) { area.AddLines(pts.Concat(new[] { new PointF(X(m.Dur), Y(0)), new PointF(x0, Y(0)) }).ToArray()); area.CloseFigure(); g.FillPath(br, area); }
                using (var pen = new Pen(c, 2.2f) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts.ToArray());
                g.Restore(st);
            }
            foreach (var f in fights)
            {
                float a = X(f.A) - 4, b = X(f.B) + 4;
                Hot(a, py1, b - a, ph, FightTip(f, mine), null);
            }
            foreach (var q in m.Leavers)
            {
                float x = X(q.Left); string t = (q == s.Me(m) ? "You" : s.NameOf(q) ?? Assets.Hero(q.Hero)) + " left"; bool flip = x + 10 + Width(t, 11.5f, true) > x1; using (var pen = new Pen(Theme.Award, 1.5f) { DashStyle = DashStyle.Dash }) g.DrawLine(pen, x, py1, x, py0);
                Text(t, flip ? x - 6 : x + 6, py0 - 10, 11.5f, true, Theme.Award, flip ? 1 : -1, 160); Hot(x - 5, py1, 10, ph, t + " at " + Analysis.Clock(q.Left) + "\n" + (q.Team == p.Team ? "Your team was" : "The enemy team was") + " a player short from here on.", null);
            }
            int every = m.Dur > 1800 ? 600 : m.Dur > 900 ? 300 : 120;
            for (int t = 0; t <= m.Dur; t += every) Text(t / 60 + ":00", X(t), py0 + 14, 11.5f, false, Theme.Dim, 0);

            float ry = py0 + 28 + row / 2;
            Text("Objectives", Pad + 16, ry, 12.5f, true, Theme.Soft); HLine(x0, x1, ry, Theme.Line);
            foreach (var k in marks)
            {
                float x = X(k.T); Color c = k.For ? Theme.Win : Theme.Loss;
                VLine(x, py0 + 24, ry - 7, Theme.Line); Tri(x - 6, ry, 12, k.For, c);
                Hot(x - 8, ry - 14, 16, 28, Analysis.Clock(k.T) + "  " + (k.For ? "Your team took " : "Your team lost ") + (k.Name.StartsWith("Patron") || k.Name == "Mid boss" ? "the " : "a ").Replace("a Base", "Base") + k.Name, null);
            }
            ry += row;
            Text(who, Pad + 16, ry, 12.5f, true, Theme.Soft, -1, 78); HLine(x0, x1, ry, Theme.Line);
            foreach (var d in p.Deaths)
            {
                var by = m.Players.FirstOrDefault(q => q.Slot == d.Killer); float a = X(d.T), b = X(d.T + d.Dur);
                Box(a, ry - 5, Math.Max(4, b - a), 10, 2, Theme.Loss);
                Hot(a - 3, ry - 14, Math.Max(8, b - a + 6), 28, Analysis.Clock(d.T) + "  " + (by == null ? "Died" : "Killed by " + Assets.Hero(by.Hero)) + "\n" + Analysis.Clock(d.Dur) + " waiting to respawn", null);
            }
            foreach (var q in m.Players) foreach (var d in q.Deaths.Where(z => z.Killer == p.Slot && q != p))
            {
                float x = X(d.T); Box(x - 5, ry - 5, 10, 10, 5, Theme.Card); Box(x - 4, ry - 4, 8, 8, 4, Theme.Win);
                Hot(x - 7, ry - 14, 14, 28, Analysis.Clock(d.T) + "  Killed " + Assets.Hero(q.Hero), null);
            }
            ry += row / 2 + 4;
            Text("Items", Pad + 16, ry + IS / 2, 12.5f, true, Theme.Soft);
            foreach (var kv in place)
            {
                float x = X(kv.Key.T) - IS / 2, iy = ry + kv.Value * (IS + 4); string n = Assets.Item(kv.Key.Id);
                Icon(Assets.ItemIcon(kv.Key.Id), x, iy, IS, n); Hot(x, iy, IS, IS, n + "\n" + Items.Got(p, kv.Key), null);
            }
            // legend
            float lx = x0, ly = y + h - 18;
            Tri(lx, ly, 10, true, Theme.Win); lx = Legend1("Objective taken", lx + 15, ly); Tri(lx, ly, 10, false, Theme.Loss); lx = Legend1("Objective lost", lx + 15, ly);
            Box(lx, ly - 4, 8, 8, 4, Theme.Win); lx = Legend1("Your kill", lx + 13, ly); Box(lx, ly - 4, 16, 8, 2, Theme.Loss); Legend1("Your death, until you respawned", lx + 21, ly);
            return FightTable(fights, mine, HighTable(m, p, y + h + Theme.Gap, watch));
        }
        float Legend1(string t, float x, float y) { Text(t, x, y, 11.5f, false, Theme.Dim); return x + Width(t, 11.5f, false) + 18; }

        static string Part(Fight f, bool mine)
        {
            string k = f.MyKills == 0 ? "" : f.MyKills == 1 ? "1 kill" : f.MyKills + " kills", d = f.DiedFirst ? "died first" : f.Died ? "died" : "survived";
            string t = (mine ? "You " : "They ") + (k == "" ? d : "got " + k + " and " + d); return t;
        }
        static string FightTip(Fight f, bool mine)
        {
            return "Fight at " + Analysis.Clock(f.A) + (f.Net > 0 ? ", won " : f.Net < 0 ? ", lost " : ", even ") + f.Mine + "–" + f.Theirs + "\n" + Part(f, mine) + (f.Then == "" ? "" : "\n" + f.Then);
        }

        /// <summary>The fights that moved the match most, in the order they happened.</summary>
        float FightTable(List<Fight> all, bool mine, float y)
        {
            const float RowH = 42; float x0 = Pad + 16, x1 = W - Pad - 16;
            var l = all.OrderByDescending(f => Math.Abs(f.Net)).ThenByDescending(f => f.Mine + f.Theirs).Take(8).OrderBy(f => f.A).ToList();
            if (l.Count == 0) { Card(y, 90); Header(Pad, y, W - 2 * Pad, "Fights"); Text("No team fights: every death in this match was on its own or in a pair.", x0, y + 67, 13, false, Theme.Dim); return y + 90; }
            Fight up = l.Where(f => f.Net >= 2).OrderByDescending(f => f.Net).FirstOrDefault(), down = l.Where(f => f.Net <= -2).OrderBy(f => f.Net).FirstOrDefault();
            float h = 46 + l.Count * RowH + 8; Card(y, h);
            Header(Pad, y, W - 2 * Pad, all.Count > l.Count ? "The " + l.Count + " biggest fights" : "Fights", "Three or more deaths close together");
            float ry = y + 46;
            foreach (var f in l)
            {
                float mid = ry + RowH / 2; if (f != l[0]) HLine(x0, x1, ry, Theme.Line);
                Color c = f.Net > 0 ? Theme.Win : f.Net < 0 ? Theme.Loss : Theme.Dim;
                Text(Analysis.Clock(f.A), x0, mid, 13.5f, true, Theme.Soft);
                Pill((f.Net > 0 ? "Won " : f.Net < 0 ? "Lost " : "Even ") + f.Mine + "–" + f.Theirs, x0 + 64, mid, c, 11.5f);
                string part = Part(f, mine); Text(part, x0 + 170, mid, Fit(part, 13, false, 300), false, Theme.Ink);
                if (f.Then != "") Text(f.Then, x0 + 490, mid, Fit(f.Then, 13, false, 240), false, Theme.Dim);
                if (f == up || f == down) Pill(f == up ? "Biggest win" : "Biggest loss", x1, mid, c, 11, 1);
                ry += RowH;
            }
            return y + h;
        }

        // ---- personal bests ----
        /// <summary>The bests this match set, in a strip under the banner. Draws nothing when there are none.</summary>
        float BestStrip(SteamData s, Match m, Player p, float y)
        {
            if (p != s.Me(m)) return y;
            var l = Records.Set(s, m); if (l.Count == 0) return y;
            const float H = 46; Card(y, H);
            string nb = l.Count == 1 ? "New personal best" : "New personal bests"; Wash(new RectangleF(Pad, y, W - 2 * Pad, H), Theme.Award, 26); Text(nb, Pad + 16, y + H / 2, 14.5f, true, Legible(Theme.Award, Theme.Card)); float x = Pad + 16 + Width(nb, 14.5f, true) + 18; int shown = 0;
            foreach (var b in l)
            {
                string t = b.Label + " " + b.Show; float w = Width(t, 12.5f, true) + 18;
                if (x + w > W - Pad - (l.Count - shown > 1 ? 80 : 16)) break;
                Pill(t, x, y + H / 2, Theme.Award, 12.5f); Hot(x, y + 8, w, H - 16, b.Label + ": " + b.Show + (b.Was > 0 ? ", up from " + b.Fmt(b.Was) : "") + "\nYour best in " + ModeLabel(ModeKey(m)) + " when you played this match.", null);
                x += w + 8; shown++;
            }
            if (shown < l.Count) { Text("+" + (l.Count - shown) + " more", W - Pad - 16, y + H / 2, 12, false, Theme.Dim, 1); Hot(W - Pad - 80, y + 8, 70, H - 16, string.Join("\n", l.Skip(shown).Select(b => b.Label + ": " + b.Show).ToArray()), null); }
            return y + H + Theme.Gap;
        }

        float BestsPage(SteamData s, List<Match> ms, float y, Action<Match> open)
        {
            const int cols = 4; const float H = 128; float g0 = 12, cw = (W - 2 * Pad - (cols - 1) * g0) / cols;
            foreach (var q in ms.GroupBy(ModeKey).OrderByDescending(z => z.Count()))
            {
                var l = Records.All(s, q.ToList()); y += 8;
                Text(ModeLabel(q.Key), Pad + 2, y + 12, 20, true, Theme.Ink);
                Text("Best of " + q.Count() + (q.Count() == 1 ? " match" : " matches") + (open == null ? "" : ". Click one to open the match."), W - Pad - 4, y + 12, 12, false, Theme.Dim, 1);
                y += 38;
                for (int i = 0; i < l.Count; i++)
                {
                    var b = l[i]; var me = s.Me(b.M); float x = Pad + i % cols * (cw + g0), ty = y + i / cols * (H + g0); bool? won = b.M.Won(me.Team);
                    Panel(x, ty, cw, H);
                    Text(b.Label, x + 16, ty + 24, Fit(b.Label, 12.5f, false, cw - 32), false, Theme.Dim);
                    Text(b.Show, x + 16, ty + 58, 30, true, Theme.Ink);
                    Face(me.Hero, x + cw - 58, ty + 38, 42);
                    bool fresh = (DateTime.Now - b.M.Start).TotalDays < 7;
                    string when = (won == null ? "" : won.Value ? "Won · " : "Lost · ") + b.M.Start.ToString("d MMM"); Text(when, x + 16, ty + 86, 12, false, won == true ? Theme.Win : won == false ? Theme.Loss : Theme.Dim);
                    if (fresh) Pill("New", x + 24 + Width(when, 12, false), ty + 86, Theme.Award, 10.5f);
                    if (b.Was > 0) Text("Before that " + b.Fmt(b.Was), x + 16, ty + 107, 12, false, Theme.Dim, -1, cw - 32);
                    var m = b.M; Hot(x, ty, cw, H, b.Label + ": " + b.Show + " as " + Assets.Hero(me.Hero) + ", " + b.M.Start.ToString("d MMM yyyy") + (b.Help == null ? "" : "\n" + b.Help), open == null ? (Action)null : () => open(m), -1);
                }
                y += (l.Count + cols - 1) / cols * (H + g0) + 8;
            }
            return y - 8 - g0;
        }

        // ---- players ----
        float PlayersPage(SteamData s, List<Match> ms, float y)
        {
            const float RowH = 48; float x0 = Pad + 16, x1 = W - Pad - 16;
            var mates = People.Mates(s, ms); var solo = mates.FirstOrDefault(q => q.Name == null); var named = mates.Where(q => q.Name != null).ToList(); var shown = named.Take(10).ToList(); if (solo != null && named.Count > 0) shown.Add(solo);
            float h = named.Count == 0 ? 100 : 46 + 30 + shown.Count * RowH + 8;
            Card(y, h); Header(Pad, y, W - 2 * Pad, "Friends on your team", named.Count == 0 ? null : "Only Steam friends are listed");
            if (named.Count == 0) Text("You haven't played with a Steam friend in these matches yet.", x0, y + 72, 13, false, Theme.Dim);
            else
            {
                float[] cx = { x0 + 390, x0 + 480, x0 + 580, x0 + 690, x0 + 800, x1 }; string[] heads = { "Games", "Record", "Win rate", "Your grade", "Their grade", "Last played" };
                for (int i = 0; i < heads.Length; i++) Text(heads[i], cx[i], y + 62, 11.5f, false, Theme.Dim, 1);
                float ry = y + 76;
                foreach (var q in shown)
                {
                    float mid = ry + RowH / 2; HLine(x0, x1, ry, Theme.Line); bool alone = q.Name == null;
                    if (!alone) Face(q.Hero, x0, mid - 17, 34);
                    if (alone) Text("Without friends", x0 + 46, mid, 13.5f, false, Theme.Dim);
                    else { Text(q.Name, x0 + 46, mid - 8, 14, true, Theme.Ink, -1, 280); Text("Mostly " + Assets.Hero(q.Hero), x0 + 46, mid + 10, 11.5f, false, Theme.Dim, -1, 280); }
                    Text(q.Games.ToString(), cx[0], mid, 13, false, Theme.Soft, 1);
                    Text(q.W + "–" + q.L, cx[1], mid, 13, true, q.W > q.L ? Theme.Win : q.W < q.L ? Theme.Loss : Theme.Ink, 1);
                    Text(q.W + q.L == 0 ? "–" : Analysis.Pct(q.W / (double)(q.W + q.L)), cx[2], mid, 13, false, Theme.Soft, 1);
                    Pill(Analysis.Grade(q.Mine) + " " + q.Mine.ToString("0"), cx[3], mid, GradeColor(q.Mine), 11, 1);
                    if (alone) Text("–", cx[4], mid, 13, false, Theme.Dim, 1); else Pill(Analysis.Grade(q.Theirs) + " " + q.Theirs.ToString("0"), cx[4], mid, GradeColor(q.Theirs), 11, 1);
                    Text(Analysis.Ago(q.Last), cx[5], mid, 13, false, Theme.Dim, 1);
                    Hot(x0, ry, x1 - x0, RowH, alone ? "Your matches with no Steam friend on your team, to compare with." : "With " + q.Name + " you won " + q.W + " and lost " + q.L + ". Your average grade was " + Analysis.Grade(q.Mine) + " (" + q.Mine.ToString("0") + "), theirs " + Analysis.Grade(q.Theirs) + " (" + q.Theirs.ToString("0") + ").", null);
                    ry += RowH;
                }
            }
            y += h + Theme.Gap;

            return FoePanels(s, ms, y, "");
        }

        /// <summary>Enemy heroes, best and worst by kills on them against deaths to them. on: "on Graves" or nothing.</summary>
        float FoePanels(SteamData s, List<Match> ms, float y, string on)
        {
            const float RowH = 48;
            var foes = People.Foes(s, ms); var often = foes.Where(v => v.Games >= 2).ToList();
            var good = often.Where(v => v.Net > 0).OrderByDescending(v => v.Net).ThenByDescending(v => v.Games).Take(6).ToList(); var bad = often.Where(v => v.Net < 0).OrderBy(v => v.Net).ThenByDescending(v => v.Games).Take(6).ToList();
            float half = (W - 2 * Pad - Theme.Gap) / 2, ph = 46 + 30 + Math.Max(1, Math.Max(good.Count, bad.Count)) * RowH + 8;
            for (int side = 0; side < 2; side++)
            {
                var l = side == 0 ? good : bad; float x = Pad + side * (half + Theme.Gap), xr = x + half - 16;
                Panel(x, y, half, ph); Header(x, y, half, side == 0 ? "Enemy heroes you beat" : "Enemy heroes that beat you");
                float[] c = { xr - 216, xr - 100, xr }; string[] hd = { "Games", "Kills – deaths", "Record" };
                for (int i = 0; i < 3; i++) Text(hd[i], c[i], y + 62, 11.5f, false, Theme.Dim, 1);
                float ry = y + 76;
                if (l.Count == 0) Text("Nobody yet, among heroes you've met twice.", x + 16, ry + RowH / 2, 13, false, Theme.Dim);
                foreach (var v in l)
                {
                    float mid = ry + RowH / 2; HLine(x + 16, xr, ry, Theme.Line); string n = Assets.Hero(v.Hero);
                    Face(v.Hero, x + 16, mid - 17, 34); Text(n, x + 60, mid, 14, true, Theme.Ink, -1, half - 316);
                    Text(v.Games.ToString(), c[0], mid, 13, false, Theme.Soft, 1);
                    Text(v.Kills + " – " + v.Deaths, c[1], mid, 14, true, side == 0 ? Theme.Win : Theme.Loss, 1);
                    Text(v.W + "–" + v.L, c[2], mid, 13, false, Theme.Soft, 1);
                    Hot(x, ry, half, RowH, "Against " + n + " in " + v.Games + " matches:\nYou killed them " + v.Kills + "×, they killed you " + v.Deaths + "×\nDamage you dealt " + Analysis.N(v.To) + ", took " + Analysis.N(v.From) + "\nYour team won " + v.W + " and lost " + v.L, null);
                    ry += RowH;
                }
            }
            y += ph + 14;
            return y + Wrapped("Counts only your own kills on them and your deaths to them" + (on == "" ? "" : " " + on) + ", for heroes you've faced at least twice.", Pad + 4, y, W - 2 * Pad - 8, 12, Theme.Dim);
        }
    }
}
