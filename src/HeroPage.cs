using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>The home page's Heroes page: one hero in depth, with what each number means written beside it.</summary>
    partial class Canvas
    {
        public const int HeroPageIndex = 1;
        float Tall(string t, float w, float px) { return t == "" ? 0 : g.MeasureString(t, F(px, false), new SizeF(w, 1000), StringFormat.GenericTypographic).Height; }

        /// <summary>all: your matches under the mode filter. Without changed, draws the shorter version for sharing.</summary>
        float HeroPage(SteamData s, List<Match> all, float y, OverviewState st, Action changed, Action<Match> open)
        {
            var played = HeroReport.Played(s, all); bool share = changed == null;
            int hero = played.Any(q => q.Key == st.Hero) ? st.Hero : played[0].Key;
            if (!share) y = HeroPicker(played, hero, y, st, changed) + Theme.Gap;
            var r = HeroReport.For(s, all, hero);
            y = HeroBanner(s, r, y) + Theme.Gap;
            y = HeroShort(r, y) + Theme.Gap;
            y = HeroNumbers(r, y) + Theme.Gap;
            y = Form(r.Ms, r.Ps, y, open);
            if (share) return y;
            y += Theme.Gap;
            y = HeroHabits(r, false, y, open); y = HeroHabits(r, true, y, open);
            y = HeroMoments(r, y) + Theme.Gap;
            float b = HeroBuild(s, r, y); if (b > y) y = b + Theme.Gap;
            y = FoePanels(s, r.Ms, y, "on " + r.Name) + Theme.Gap;
            y = HeroMatches(r, y, open) + Theme.Gap;
            return HeroGuide(r, y);
        }

        float HeroPicker(List<KeyValuePair<int, int>> played, int hero, float y, OverviewState st, Action changed)
        {
            const float H = 44, gap = 8; const int cols = 5, max = 10; float w = (W - 2 * Pad - (cols - 1) * gap) / cols;
            var l = played; bool more = played.Count > max;
            if (more && !st.AllHeroes) { l = played.Take(max - 1).ToList(); if (!l.Any(q => q.Key == hero)) l[l.Count - 1] = played.First(q => q.Key == hero); }
            int cells = l.Count + (more ? 1 : 0);
            for (int i = 0; i < cells; i++)
            {
                float x = Pad + i % cols * (w + gap), cy = y + i / cols * (H + gap);
                if (i == l.Count)
                {
                    Panel(x, cy, w, H); Text(st.AllHeroes ? "Show fewer" : "+" + (played.Count - l.Count) + " more heroes", x + w / 2, cy + H / 2, 12.5f, true, Theme.Accent, 0);
                    Hot(x, cy, w, H, null, () => { st.AllHeroes = !st.AllHeroes; changed(); }); continue;
                }
                var q = l[i]; bool on = q.Key == hero; Panel(x, cy, w, H); if (on) { Box(x, cy, w, H, R, Theme.Selected); Box(x + 12, cy + H - 4, w - 24, 3, 1.5f, Theme.Accent); }
                Icon(Assets.HeroIcon(q.Key), x + 8, cy + 7, 30, Assets.Hero(q.Key), false);
                string c = q.Value.ToString(); Text(c, x + w - 12, cy + H / 2, 12.5f, true, on ? Theme.Ink : Theme.Dim, 1);
                Text(Assets.Hero(q.Key), x + 46, cy + H / 2, 13, true, on ? Theme.Ink : Theme.Soft, -1, w - 66 - Width(c, 12.5f, true));
                Hot(x, cy, w, H, Assets.Hero(q.Key) + ": " + q.Value + (q.Value == 1 ? " game" : " games"), () => { st.Hero = q.Key; changed(); });
            }
            return y + (cells + cols - 1) / cols * (H + gap) - gap;
        }

        float HeroBanner(SteamData s, HeroReport r, float y)
        {
            const float H = 116; Card(y, H);
            Icon(Assets.HeroIcon(r.Hero), Pad + 18, y + 14, 88, r.Name);
            string who = s.NameOf(r.Ps[0]);
            Text(who == null ? r.Name : who + " on " + r.Name, Pad + 124, y + 44, 26, true, Theme.Ink, -1, 330);
            Text(r.Games + (r.Games == 1 ? " game" : " games") + "  ·  last played " + Analysis.Ago(r.Ms[0].Start), Pad + 124, y + 78, 13, false, Theme.Dim, -1, 330);
            var big = new[]
            {
                new[] { r.W + "–" + r.L, "Record" }, new[] { r.W + r.L == 0 ? "–" : Analysis.Pct(r.W / (double)(r.W + r.L)), "Win rate" },
                new[] { Analysis.Grade(r.Score) + " " + r.Score.ToString("0"), "Avg grade" },
                new[] { r.Ps.Average(p => p.K).ToString("0.0") + " / " + r.Ps.Average(p => p.D).ToString("0.0") + " / " + r.Ps.Average(p => p.A).ToString("0.0"), "Average K / D / A" }
            };
            float[] right = { W - Pad - 392, W - Pad - 292, W - Pad - 192, W - Pad - 20 };
            for (int i = 0; i < 4; i++)
            {
                Color c = i == 1 && r.W + r.L > 0 ? (r.W >= r.L ? Theme.Win : Theme.Loss) : i == 2 ? GradeColor(r.Score) : Theme.Ink;
                Text(big[i][0], right[i], y + 46, Fit(big[i][0], 23, true, i == 3 ? 156 : 84), true, c, 1); Text(big[i][1], right[i], y + 76, Fit(big[i][1], 12, false, i == 3 ? 156 : 84), false, Theme.Dim, 1);
            }
            return y + H;
        }

        float HeroShort(HeroReport r, float y)
        {
            const float lx = Pad + 40, tx = Pad + 190, px = 13.5f; float tw = W - Pad - 20 - tx;
            var hs = r.Lines.Select(l => Math.Max(20, Tall(l.Text, tw, px)) + 12).ToList(); float h = 46 + 12 + hs.Sum() + 4;
            Card(y, h); Header(Pad, y, W - 2 * Pad, "In short");
            float pw = Pill(r.Trust, W - Pad - 16, y + 23, r.Games < 8 ? Theme.Award : Theme.Accent, 11.5f, 1); Hot(W - Pad - 16 - pw, y + 10, pw, 26, r.TrustHelp, null);
            float ry = y + 58;
            for (int i = 0; i < r.Lines.Count; i++)
            {
                var l = r.Lines[i]; float mid = ry + 7;
                if (l.Tone == 0) Box(Pad + 19, mid - 4, 8, 8, 4, Theme.Accent); else Tri(Pad + 17, mid, 12, l.Tone > 0, l.Tone > 0 ? Theme.Win : Theme.Award);
                Text(l.Label, lx, mid, Fit(l.Label, 13.5f, true, 140), true, Theme.Ink); Wrapped(l.Text, tx, ry, tw, px, Theme.Soft); ry += hs[i];
            }
            return y + h;
        }

        /// <summary>The numbers, each with its meaning, against the lobby, other players on the hero, and in wins and losses.</summary>
        float HeroNumbers(HeroReport r, float y)
        {
            float x0 = Pad + 16, x1 = W - Pad - 16, mw = 330;
            var hs = r.Stats.Select(x => 32 + Tall(x.Means, mw, 11.5f) + 8).ToList();
            string note = "Vs lobby compares you with everyone else in the same matches. " + (r.Others >= 3 ? "Others on hero does the same for the " + r.Others + " other people who played " + r.Name + " in your matches, so you can tell what's you and what's the hero." : "There aren't enough other " + r.Name + " players in your matches yet to compare with (" + r.Others + " of 3).")
                + (r.Mixed ? " These games mix Street Brawl and Standard; pick one mode above for a cleaner picture." : "");
            float nh = Tall(note, x1 - x0, 12), h = 46 + 30 + hs.Sum() + 14 + nh + 12;
            Card(y, h); Header(Pad, y, W - 2 * Pad, "Your numbers, and what they mean");
            float[] cx = { x0 + 396, x0 + 476, x0 + 590, x0 + 684, x0 + 782, x1 }; string[] heads = { "You", "Vs lobby", "Others on hero", "In wins (" + r.W + ")", "In losses (" + r.L + ")", "Reading" };
            for (int i = 0; i < 6; i++) Text(heads[i], cx[i], y + 62, Fit(heads[i], 11.5f, false, i == 2 ? 104 : i > 2 ? 86 : 70), false, Theme.Dim, 1);
            float ry = y + 76; int k = 0;
            foreach (var x in r.Stats)
            {
                float rh = hs[k++], mid = ry + rh / 2; HLine(x0, x1, ry, Theme.Line);
                Text(x.Name, x0, ry + 17, 13.5f, true, Theme.Ink, -1, mw); Wrapped(x.Means, x0, ry + 28, mw, 11.5f, Theme.Dim);
                Text(x.Fmt(x.Mine), cx[0], mid, 15, true, Theme.Ink, 1);
                bool good = x.Lower ? x.Rel <= .85 : x.Rel >= 1.15, bad = x.Verdict != 3 && (x.Lower ? x.Rel >= 1.15 : x.Rel <= .85); if (x.Verdict == 3) good = false;
                Text(Signed(x.Rel), cx[1], mid, 13, true, good ? Theme.Win : bad ? Theme.Loss : Theme.Soft, 1);
                Text(x.Theirs < 0 ? "–" : Signed(x.Theirs), cx[2], mid, 13, false, Theme.Soft, 1);
                Text(x.Wins < 0 ? "–" : x.Fmt(x.Wins), cx[3], mid, 13, false, Theme.Soft, 1); Text(x.Losses < 0 ? "–" : x.Fmt(x.Losses), cx[4], mid, 13, false, Theme.Soft, 1);
                string v = x.Verdict == 1 ? "Strength" : x.Verdict == -1 ? "Work on" : x.Verdict == 2 ? "Hero norm" : x.Verdict == 3 ? "By items" : x.Verdict == -2 ? "Too early" : "Average"; Color c = x.Verdict == 1 ? Theme.Win : x.Verdict == -1 ? Theme.Award : x.Verdict == 2 ? Theme.Accent : Theme.Dim;
                Pill(v, x1, mid, c, 11.5f, 1);
                Hot(x0, ry, x1 - x0, rh, x.Name + ": " + x.Fmt(x.Mine) + ", lobby average " + x.Fmt(x.Lobby) + ".\n" + (x.Verdict == 1 ? "At least 15% better than the lobby." : x.Verdict == -1 ? "At least 15% worse than the lobby." + (x.Theirs > 0 ? " Other " + r.Name + " players do better than this." : "")
                    : x.Verdict == 2 ? "Worse than the lobby, but usual for " + r.Name + " in your matches." : x.Verdict == 3 ? "Follows from what you buy, so it isn't judged." : x.Verdict == -2 ? "Needs three games on the hero." : "Within 15% of the lobby."), null);
                ry += rh;
            }
            HLine(x0, x1, ry, Theme.Line); Wrapped(note, x0, ry + 12, x1 - x0, 12, Theme.Dim);
            return y + h;
        }
        static string Signed(double rel) { if (rel >= 3) return rel.ToString("0.0") + "×"; double d = Math.Round((rel - 1) * 100); return (d > 0 ? "+" : d < 0 ? "−" : "") + Math.Abs(d).ToString("0") + "%"; }

        /// <summary>Patterns over several games: what it means, what to try, how those games went and a match to look at.</summary>
        float HeroHabits(HeroReport r, bool good, float y, Action<Match> open)
        {
            var l = r.Habits.Where(q => q.Good == good).Take(good ? 3 : 4).ToList();
            float x0 = Pad + 16, x1 = W - Pad - 16, tw = 560; string title = good ? "What you keep doing well" : "What keeps going wrong, and what to try";
            if (l.Count == 0)
            {
                Card(y, 86); Header(Pad, y, W - 2 * Pad, title); Text(r.Games < 3 ? "Play a few more games on " + r.Name + " to see patterns." : good ? "Nothing has shown up in two or more games yet." : "No mistake has shown up in two or more games. Good sign.", x0, y + 65, 13, false, Theme.Dim);
                return y + 86 + Theme.Gap;
            }
            Func<HeroHabit, string[]> say = q =>
            {
                var a = HeroReport.Advice(q.Key, q.Good); var norm = r.Stats.FirstOrDefault(z => z.Verdict == 2 && HeroReport.Same(z, q.Key));
                return new[] { a[0] + (norm != null && !good ? " Other " + r.Name + " players in your matches are much the same, so this may be the hero more than you." : !good && r.PartHero(q.Key) != null ? " Part of this is the hero: " + r.PartHero(q.Key) : ""), a[1] == "" ? "" : "Try: " + a[1], "Latest: " + q.Example };
            };
            var hs = l.Select(q => 34 + say(q).Sum(t => t == "" ? 0 : Tall(t, tw, 12.5f) + 4) + 10).Select(v => Math.Max(v, 98)).ToList(); float h = 46 + hs.Sum() + 4;
            Card(y, h); Header(Pad, y, W - 2 * Pad, title, good ? null : "Most frequent first");
            float ry = y + 46;
            for (int i = 0; i < l.Count; i++)
            {
                var q = l[i]; var t = say(q); if (i > 0) HLine(x0, x1, ry, Theme.Line); float ty = ry + 32;
                Text(Label(q.Key, good), x0, ry + 19, 14.5f, true, Theme.Ink, -1, tw);
                for (int k = 0; k < 3; k++) if (t[k] != "") ty += Wrapped(t[k], x0, ty, tw, 12.5f, k == 1 ? Theme.Ink : k == 0 ? Theme.Soft : Theme.Dim) + 4;
                float bx = x0 + tw + 40, bw = x1 - bx; Color c = good ? Theme.Win : Theme.Award;
                Text("In " + q.Games + " of " + q.Of + " " + q.Where, bx, ry + 19, 13, true, Theme.Ink); Box(bx, ry + 32, bw, 8, 4, Theme.Raised); Box(bx, ry + 32, Math.Max(8, bw * q.Games / q.Of), 8, 4, c);
                string rec = q.W + "–" + q.L + " when it happened" + (q.OtherW + q.OtherL > 0 ? ", " + q.OtherW + "–" + q.OtherL + " when not" : ""); Text(rec, bx, ry + 56, Fit(rec, 12, false, bw), false, Theme.Dim);
                if (open != null) { string lk = "Open the latest match  →"; float lw = Width(lk, 12.5f, true); Text(lk, bx, ry + 76, 12.5f, true, Theme.Accent); var m = q.Last; Hot(bx - 4, ry + 64, lw + 8, 24, m.Start.ToString("ddd d MMM, HH:mm"), () => open(m)); }
                ry += hs[i];
            }
            return y + h + Theme.Gap;
        }

        /// <summary>When you deal damage, and when and how you die.</summary>
        float HeroMoments(HeroReport r, float y)
        {
            float half = (W - 2 * Pad - Theme.Gap) / 2, px = 12.5f, tw = half - 32, bx = 104; string[] part = { "Early", "Middle", "Late" };
            int hi = Array.IndexOf(r.Power, r.Power.Max()), lo = Array.IndexOf(r.Power, r.Power.Min());
            string pow = r.Power.Any(v => v < 0) ? "No damage timeline in these matches." : "Each third of the match, next to the lobby average (the line at 1.0×). "
                + (r.Power[hi] - r.Power[lo] < .2 ? "You're about as strong throughout." : "You do most " + When(hi) + " and least " + When(lo) + ". " + (r.Power[hi] < .9 ? "You're under the lobby all match, so work on damage in general before timing." : hi == 2 ? "Avoid risky fights early and make the late ones count." : hi == 0 ? "Turn your early strength into objectives before the others catch up." : "Look for fights then, and take objectives with them."));
            int dh = Array.IndexOf(r.DeathsIn, r.DeathsIn.Max());
            string die = r.Deaths == 0 ? "You haven't died on " + r.Name + " in these matches." : (r.Deaths < 6 ? "Only " + r.Deaths + (r.Deaths == 1 ? " death" : " deaths") + " so far, so don't read much into this." : r.DeathsIn[dh] * 2 >= r.Deaths ? "Half or more of your deaths come " + When(dh) + "." + (dh == 2 ? " Respawns are longest then, so these cost the most." : "") : "Your deaths are spread over the match.")
                + (r.Fights >= 3 ? " You died first in " + r.FirstIn + " of " + r.Fights + " team fights, where an even share would be " + Math.Max(1, Math.Round(r.FirstFair)) + (r.FirstIn > r.FirstFair * 1.5 && r.FirstIn >= 3 ? ". Let someone else go in first." : ".") : "")
                + (r.Timed >= 4 ? " Of " + r.Timed + " timed deaths, " + r.Fast + " took under 7 seconds" + (r.Fast * 2 >= r.Timed ? ": you need more health or resists." : ", so you usually had time to react.") : "");
            float th = Math.Max(Tall(pow, tw, px), Tall(die, tw, px)), kh = 40, h = 46 + 14 + 3 * 30 + 8 + th + 10 + kh;
            for (int side = 0; side < 2; side++)
            {
                float x = Pad + side * (half + Theme.Gap), ry = y + 60, bw = half - bx - 76; Panel(x, y, half, h); Header(x, y, half, side == 0 ? "When you deal your damage" : "When and how you die");
                double max = side == 0 ? Math.Max(1.5, r.Power.Max()) : Math.Max(1, r.DeathsIn.Max());
                for (int k = 0; k < 3; k++, ry += 30)
                {
                    double v = side == 0 ? Math.Max(0, r.Power[k]) : r.DeathsIn[k]; float mid = ry + 13;
                    Text(part[k], x + 16, mid, 12.5f, false, Theme.Soft); Box(x + bx, mid - 6, bw, 12, 3, Theme.Raised); if (v > 0) Box(x + bx, mid - 6, Math.Max(4, (float)(bw * v / max)), 12, 3, side == 0 ? Theme.Accent : Theme.Loss);
                    Text(side == 0 ? r.Power[k] < 0 ? "–" : v.ToString("0.0") + "×" : v.ToString("0"), x + half - 16, mid, 13, true, Theme.Ink, 1);
                }
                if (side == 0) VLine(x + bx + (float)(bw / max), y + 62, ry - 4, Theme.Soft);
                Wrapped(side == 0 ? pow : die, x + 16, ry + 6, tw, px, Theme.Soft);
                if (side == 1 && r.Killers.Count > 0)
                {
                    float ky = y + h - 24, kx = x + 16; Text("Killed most by", kx, ky, 12, false, Theme.Dim); kx += Width("Killed most by", 12, false) + 12;
                    foreach (var q in r.Killers)
                    {
                        string t = q.Value + "×"; float w = 26 + 6 + Width(t, 12.5f, true) + 14; if (kx + w > x + half - 10) break;
                        Icon(Assets.HeroIcon(q.Key), kx, ky - 13, 26, Assets.Hero(q.Key)); Text(t, kx + 32, ky, 12.5f, true, Theme.Ink); Hot(kx, ky - 14, w, 28, Assets.Hero(q.Key) + " killed you " + q.Value + "×", null); kx += w;
                    }
                }
            }
            return y + h;
        }
        static string When(int third) { return third == 0 ? "early" : third == 1 ? "mid-match" : "late"; }

        /// <summary>The items you usually finish with in buying order, then the item table with how to read it.</summary>
        float HeroBuild(SteamData s, HeroReport r, float y)
        {
            var set = new HashSet<long>(r.Ms.Select(m => m.Id)); var all = Items.Record(s, m => set.Contains(m.Id)).Where(x => x.Info != null).ToList(); if (all.Count == 0) return y;
            var core = all.Where(x => x.Games * 5 >= r.Games * 2 && (x.Games >= 2 || r.Games == 1)).Take(15).OrderBy(x => x.BuyT).ToList();
            const int cols = 5; float h = core.Count == 0 ? 86 : 46 + 10 + (core.Count + cols - 1) / cols * 52 + 6; Card(y, h);
            Header(Pad, y, W - 2 * Pad, "Your usual build", core.Count == 0 ? null : "In at least 4 of every 10 games, in buying order");
            if (core.Count == 0) Text("No item is in 4 of every 10 games: you build " + r.Name + " differently each time.", Pad + 16, y + 65, 13, false, Theme.Dim);
            float slot = (W - 2 * Pad - 32) / (float)cols; int i = 0;
            foreach (var x in core)
            {
                float cx = Pad + 16 + slot * (i % cols), iy = y + 56 + i++ / cols * 52; Icon(Assets.ItemIcon(x.Info.Id), cx, iy + 6, 38, x.Info.Name);
                Text(x.Info.Name, cx + 48, iy + 16, 13, true, Theme.Ink, -1, slot - 58); Text(Analysis.Clock((int)x.BuyT) + "  ·  " + x.Games + " of " + r.Games, cx + 48, iy + 35, 11.5f, false, Theme.Dim, -1, slot - 58);
                Hot(cx, iy, slot, 50, x.Info.Name + "\nBought at " + Analysis.Clock((int)x.BuyT) + " on average, in " + x.Games + " of " + r.Games + " games", null);
            }
            y += h + Theme.Gap;
            y = ItemTable(s, r.Ms, y) + 10;
            return y + Wrapped("Output is the damage, healing and healing stopped that the game credits to the item. \"vs usual\" compares it with everyone else's builds of it, on any hero. A dash means its effect isn't recorded, which doesn't make it a bad item. "
                + "Win rates over a handful of games say more about the matches than the item.", Pad + 4, y, W - 2 * Pad - 8, 12, Theme.Dim);
        }

        float HeroMatches(HeroReport r, float y, Action<Match> open)
        {
            const float RowH = 42; int n = Math.Min(10, r.Games); float x0 = Pad + 16, x1 = W - Pad - 16, h = 46 + n * RowH + 6;
            Card(y, h); Header(Pad, y, W - 2 * Pad, n < r.Games ? "Last " + n + " games on " + r.Name : "Your games on " + r.Name, "The main lesson from each" + (open == null ? "" : " · click to open"));
            float ry = y + 46;
            for (int i = 0; i < n; i++, ry += RowH)
            {
                var m = r.Ms[i]; var p = r.Ps[i]; bool? w = m.Won(p.Team); float mid = ry + RowH / 2; if (i > 0) HLine(x0, x1, ry, Theme.Line);
                var tip = Analysis.For(m, p).FirstOrDefault(z => !z.Good) ?? Analysis.For(m, p).FirstOrDefault();
                Text(m.Start.ToString("d MMM"), x0, mid, 13, false, Theme.Soft); Text(w == null ? "–" : w.Value ? "Won" : "Lost", x0 + 70, mid, 13, true, w == true ? Theme.Win : w == false ? Theme.Loss : Theme.Dim);
                Pill(Analysis.Grade(p.Score) + " " + p.Score.ToString("0"), x0 + 126, mid, GradeColor(p.Score), 11.5f); Text(p.K + " / " + p.D + " / " + p.A, x0 + 200, mid, 13, false, Theme.Ink);
                Text(ModeLabel(ModeKey(m)), x0 + 300, mid, 12.5f, false, Theme.Dim, -1, 100); Text(Analysis.Clock(m.Dur), x0 + 456, mid, 12.5f, false, Theme.Dim, 1);
                if (tip != null) Text(tip.Title, x0 + 486, mid, 13, false, Theme.Soft, -1, x1 - x0 - 486);
                Hot(x0, ry, x1 - x0, RowH, tip == null ? null : tip.Title + ": " + tip.Detail, open == null ? (Action)null : () => open(m));
            }
            return y + h;
        }

        float HeroGuide(HeroReport r, float y)
        {
            var l = new[]
            {
                new[] { "Impact and grade", "One score for the whole match: damage, kills, staying alive, objectives, ally healing and, in Standard, souls. 50 is the average player in that lobby. S is 72 and up, A 60, B 48, C 38." },
                new[] { "The lobby", "The other players in the same match. Comparing with them is fairer than fixed targets, because every match runs at a different pace." },
                new[] { "Reading", "15% or more better than the lobby is a Strength, 15% or more worse is Work on. Hero norm means it's low for the lobby but usual for " + r.Name + ", such as a support's damage. By items means it follows from what you buy." },
                new[] { "Few games", "One match can swing an average a lot. Use this page to choose what to watch for next game, and check again after five more." }
            };
            float tx = Pad + 190, tw = W - Pad - 20 - tx; var hs = l.Select(q => Math.Max(20, Tall(q[1], tw, 12.5f)) + 12).ToList(); float h = 46 + 12 + hs.Sum() + 2, ry = y + 58;
            Card(y, h); Header(Pad, y, W - 2 * Pad, "How to read this page");
            for (int i = 0; i < l.Length; i++) { Text(l[i][0], Pad + 16, ry + 7, 13, true, Theme.Ink, -1, 160); Wrapped(l[i][1], tx, ry, tw, 12.5f, Theme.Soft); ry += hs[i]; }
            return y + h;
        }
    }
}
