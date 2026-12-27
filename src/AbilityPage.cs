using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>The Abilities tab: what a player's four abilities did, what that was worth to the team, and what the enemies' abilities did back.</summary>
    partial class Canvas
    {
        static string Tenth(double v) { return v.ToString("0.0"); }
        static string Secs(double v) { return v.ToString(v < 9.95 ? "0.#" : "0") + " s"; }
        /// <summary>Abilities have the game's spirit color everywhere on the tab.</summary>
        static Color Own { get { return Theme.Slots[2]; } }
        static readonly string[] skillHelp =
        {
            "Damage your four abilities did to enemy heroes. What bullets, melee and items did isn't in it.",
            "How much of all your damage to heroes came from your abilities. Neither good nor bad: it follows from the hero and the build.",
            "Every enemy death is shared out by who did the damage in the fight that ended it. An ability that did a quarter of that damage gets a quarter of the kill.",
            "The part of your ability damage that enemies took off with spirit resist, barriers and abilities of their own. Lower is better.",
            "Health your abilities gave back, to you and to teammates, and damage they absorbed.",
            "Damage your abilities did to troopers, camps and objectives: everything that isn't a hero.",
            "Seconds enemies were stunned, rooted, put to sleep, silenced, disarmed, tethered or frightened, by your abilities and items together. Slows aren't in it. Two enemies at once count twice."
        };

        /// <summary>An ability's picture, white on a tile in its hero's color. Light colors are darkened until the picture stands out.</summary>
        void SkillIcon(AbilityInfo a, int hero, string name, float x, float y, float s)
        {
            Color c = Assets.Hue(a == null ? hero : a.Hero); for (int i = 0; i < 12 && Look.Contrast(Color.White, c) < 3.6; i++) c = Theme.Mix(c, Color.Black, .1); Box(x, y, s, s, Math.Min(R * .6f, s * .24f), c);
            var pic = a == null ? null : Assets.AbilityIcon(a.Id); float k = s * .78f; if (pic != null) g.DrawImage(pic, x + (s - k) / 2, y + (s - k) / 2, k, k); else Text(name.Substring(a == null ? name.Length - 1 : 0, 1), x + s / 2, y + s / 2, s * .45f, true, Color.White, 0);
        }
        /// <summary>What an ability does and what its upgrades add, in the game's own words.</summary>
        static string SkillTip(AbilityInfo a, string name)
        {
            if (a == null) return name + "\nThis hero is newer than the app's list, so its abilities have no names here yet.";
            if (a.New) return a.Name + "\nThis ability is newer than this version of the app, so its picture and what it does are missing here. An update of the app adds them." + (a.Proper || a.Class == "" ? "" : " Until then it goes by the name that the game's files use.");
            return a.Name + (a.Ult ? " (ultimate)" : "") + (a.Desc == "" ? "" : "\n" + a.Desc) + string.Concat(a.Tiers.Select((t, i) => t == "" ? "" : "\nUpgrade " + (i + 1) + ": " + t).ToArray());
        }

        List<AimCell> SkillCells(SteamData s, Match m, Player p)
        {
            var rest = m.Players.Where(q => q != p).ToList(); var mine = Skills.Mine(s, m, p); string hero = Assets.Hero(p.Hero); var r = new List<AimCell>(); int both = Skills.Share(p) >= .5 && Skills.Health(p) < Skills.Dealt(p) ? 1 : 2;     // who plays with the gun, or heals, isn't worse for doing less damage with abilities
            Action<string, int, Func<Match, Player, double>, Func<double, string>, int> add = (label, help, f, fmt, judged) =>
            {
                double v = f(m, p), avg = Aim.Mean(rest, q => f(m, q)), d = v < 0 || avg <= 0 ? 0 : v / avg - 1; var own = mine.Select(q => f(q.Key, q.Value)).Where(z => z >= 0).ToList(); int tone = judged == 0 || Math.Abs(d) < .15 ? 0 : d > 0 == judged > 0 ? 1 : -1;
                r.Add(new AimCell { Label = label, Show = v < 0 ? "–" : fmt(v), Under = avg < 0 ? "" : "lobby " + fmt(avg), Tone = judged == 2 ? Math.Max(0, tone) : tone, More = d > 0, Tip = label + "\n" + skillHelp[help] + (own.Count < 3 ? "" : "\nYour usual on " + hero + ": " + fmt(own.Average()) + ", over " + own.Count + " other matches.") });
            };
            add("Ability damage", 0, (z, q) => Skills.Dealt(q), Analysis.N, both); add("Of your damage", 1, (z, q) => Skills.Share(q), Whole, 0); add("Worth in kills", 2, Skills.Worth, Tenth, both); add("Stopped by enemies", 3, (z, q) => Skills.Stopped(q), Whole, -1);
            if (Skills.Health(p) > 0) add("Healed or absorbed", 4, (z, q) => Skills.Health(q), Analysis.N, 0); else add("To other targets", 5, (z, q) => Skills.Rest(q), Analysis.N, 0); add("Enemies held", 6, (z, q) => Skills.Holding(q, false), Secs, 2);
            return r;
        }

        float AbilityPage(SteamData s, Match m, Player p, float y, Action<Player> pick)
        {
            var r = Skills.For(s, m, p);
            if (r.Four.Length == 0) { Card(y, 92); Header(Pad, y, W - 2 * Pad, "Abilities"); Text("This match file only has totals, so it can't be said what each ability did.", Pad + 16, y + 62, 13.5f, false, Theme.Dim); return y + 92; }
            y = Strip("Abilities", "What your four abilities did, and what it was worth", SkillCells(s, m, p), y, null, null, null) + Theme.Gap;
            y = InShort(r.Lines, y) + Theme.Gap; y = SkillEffect(m, p, r, y) + Theme.Gap;
            Text("Ability by ability", Pad + 2, y + 12, 20, true, Theme.Ink); if (!Still) Text("Hover a name for what the ability does", W - Pad - 4, y + 13, 12.5f, false, Theme.Dim, 1); y += 38;
            for (int i = 0; i < 4; i += 2) { float h = Math.Max(SkillCard(m, p, r, r.Four[i], 0, 0, 0), SkillCard(m, p, r, r.Four[i + 1], 0, 0, 0)); SkillCard(m, p, r, r.Four[i], Pad, y, h); SkillCard(m, p, r, r.Four[i + 1], Pad + HalfW + Theme.Gap, y, h); y += h + Theme.Gap; }
            if (r.Total > 0) { y = SkillSources(m, r, y) + Theme.Gap; y = SkillFoes(m, p, r, y) + Theme.Gap; }
            float u = SkillUpgrades(m, p, r, y); if (u > y) y = u + Theme.Gap; float t = SkillThreats(p, r, y); if (t > y) y = t + Theme.Gap; float c = ControlCard(m, p, y); if (c > y) y = c + Theme.Gap;
            y = SkillBoard(s, m, p, y, pick) + 12;
            return y + Wrapped("The numbers are the game's own. It doesn't count casts or hits, so nobody can say how many of an ability's shots landed. A few abilities leave no trace in the file at all: teleports, walls and most buffs. \"Worth in kills\" is worked out here: it follows the damage in the fights that ended in a kill, "
                + "so an ability that only sets others up gets less than it deserves. \"Usual\" is the middle result of the same ability in your other saved matches, whoever played it, for a lobby that fought as much as this one.", Pad + 4, y, W - 2 * Pad - 8, 12, Theme.Dim);
        }

        // ---- on the overview and in pictures ----
        /// <summary>The four abilities in brief, with a way into the tab.</summary>
        float AbilityPeek(SteamData s, Match m, Player p, float y, Action open)
        {
            var r = Skills.For(s, m, p); if (r.Four.Length == 0 || r.Four.All(k => k.Output + k.Rest == 0)) return y;
            const float H = 158; float cw = (W - 2 * Pad) / 4f; double most = Math.Max(1, r.Four.Max(k => k.Output)); Card(y, H); Header(Pad, y, W - 2 * Pad, "Your abilities");
            string sum = Analysis.N(r.Dealt) + " damage to heroes, " + Analysis.Pct(r.Total <= 0 ? 0 : r.Dealt / r.Total) + " of yours, worth about " + Tenth(r.Worth) + " of your team's " + r.TeamKills + " kills"; float from = Pad + 28 + Width("Your abilities", 15.5f, true), room = W - Pad - 16 - from;
            if (open != null) room -= Link("Full ability breakdown  →", W - Pad - 16, y + 26, open, "Open the Abilities tab", 1) + 16; Text(sum, from, y + 27, Fit(sum, 12.5f, false, room), false, Theme.Dim, -1, room);
            for (int i = 0; i < 4; i++)
            {
                var k = r.Four[i]; float x = Pad + i * cw + 16, tw = cw - 32; bool none = k.Output + k.Rest == 0; string big = none ? "–" : Analysis.N(k.Damage > 0 ? k.Damage : k.Output > 0 ? k.Output : k.Rest), what = none ? (Skills.Silent(k) ? "not recorded" : "nothing recorded") : k.Damage > 0 ? "damage" : k.Output > 0 ? k.Also.ToLowerInvariant() : "to other targets";
                SkillIcon(k.Info, p.Hero, k.Name, x, y + 52, 40); Text(k.Name, x + 50, y + 62, Fit(k.Name, 13.5f, true, tw - 50), true, Theme.Ink, -1, tw - 50); float nw = Width(big, 16, true); Text(big, x + 50, y + 82, 16, true, none ? Theme.Dim : Theme.Ink); Text(what, x + 56 + nw, y + 83, Fit(what, 12, false, tw - 56 - nw), false, Theme.Dim, -1, tw - 56 - nw);
                Box(x, y + 105, tw, 7, 3.5f, Theme.Raised); if (k.Output > 0) Box(x, y + 105, Math.Max(7, (float)(tw * k.Output / most)), 7, 3.5f, Own);
                string under = none ? "" : k.Damage > 0 ? Analysis.Pct(k.Damage / Math.Max(1, r.Total)) + " of yours  ·  " + Tenth(k.Kills) + " kills" : ""; if (under != "") Text(under, x, y + 131, Fit(under, 12, false, tw - (k.Verdict == 0 ? 0 : 74)), false, Theme.Soft);
                if (k.Verdict != 0) { string v = k.Verdict > 0 ? "strong" : "low"; float vw = Width(v, 12, true); Text(v, x + tw, y + 131, 12, true, k.Verdict > 0 ? Theme.Win : Theme.Loss, 1); Tri(x + tw - vw - 13, y + 131, 8, k.Verdict > 0, k.Verdict > 0 ? Theme.Win : Theme.Loss); }
                Hot(Pad + i * cw, y + 46, cw, H - 50, k.Name + (none ? "\nThe match file has nothing for it here." : (k.Damage > 0 ? "\n" + Analysis.N(k.Damage) + " damage to heroes, worth about " + Tenth(k.Kills) + " kills" : "") + (k.AlsoN > 0 ? "\n" + k.Also + ": " + Analysis.N(k.AlsoN) : "") + (k.Usual > 0 ? "\n" + Analysis.N(k.PerMin) + " a minute, usually " + Analysis.N(k.Usual) : "")), open);
            }
            return y + H;
        }

        // ---- effect on the game ----
        class Slice { public string Label, Right, Tip; public double[] V; }
        /// <summary>The abilities' part in what the team did, and both teams' abilities next to each other.</summary>
        float SkillEffect(Match m, Player p, SkillReport r, float y)
        {
            var mates = m.Team(p.Team).Where(q => q != p).ToList(); var us = m.Team(p.Team); var them = m.Team(1 - p.Team); var l = new List<Slice>(); float w = HalfW, x = Pad, x2 = Pad + w + Theme.Gap, tw = w - 32; var kit = Enumerable.Range(4, Kit.Parts - 4).ToList(); var every = Enumerable.Range(0, Kit.Parts).ToList();
            var cols = new[] { Own, Theme.Mix(Theme.Card, Own, .45), Theme.Mix(Theme.Card, Theme.Ink, .32), Theme.Mix(Theme.Card, Theme.Ink, .14) }; string[] names = { "Your abilities", "The rest of your kit", "Teammates", "Not a player" };
            Action<string, string, Func<double, string>, double, double, double, double> add = (label, tip, fmt, own, other, team, none) =>
            {
                double t = own + other + team + none; if (t <= 0) return; var v = new[] { own, other, team, none };
                l.Add(new Slice { Label = label, Right = Analysis.Pct(own / t) + " of " + (label == "Enemy deaths" ? t.ToString("0") : Analysis.N(t)), V = v, Tip = label + "\n" + tip + "\n" + string.Join("\n", names.Select((n, i) => v[i] <= 0 ? null : n + ": " + fmt(v[i]) + " (" + Analysis.Pct(v[i] / t) + ")").Where(n => n != null).ToArray()) });
            };
            add("Damage to heroes", "What your team did to enemy heroes.", Analysis.N, r.Dealt, r.Total - r.Dealt, mates.Sum(q => (double)q.Cur(St.Damage)), 0);
            double gun = kit.Sum(k => Skills.Worth(m, p, k)), team2 = mates.Sum(q => every.Sum(k => Skills.Worth(m, q, k))), dead = them.Sum(q => q.Deaths.Count); add("Enemy deaths", "Each one shared out by who did the damage in the fight that ended it. Troopers and objectives do some of it.", Tenth, r.Worth, gun, team2, Math.Max(0, dead - r.Worth - gun - team2));
            add("Damage to troopers, camps and objectives", "Everything that isn't a hero.", Analysis.N, Skills.Rest(p), kit.Sum(k => (double)p.Rest[k]), mates.Sum(q => q.Rest.Sum(v => (double)v)), 0);
            Func<Player, IEnumerable<int>, double> heal = (q, ks) => ks.Sum(k => (double)q.Sum(Kit.Healed, k)); var first = Enumerable.Range(0, 4); if (heal(p, first) > 0) add("Healing", "Health restored to anyone. Regeneration isn't in it.", Analysis.N, heal(p, first), heal(p, kit), mates.Sum(q => heal(q, every)), 0);

            Func<List<Player>, Func<Player, double>, double> sum = (t, f) => t.Sum(f); Func<List<Player>, double> cut = t => { double b = t.Sum(q => first.Sum(k => (double)q.Sum(Kit.Blocked, k))), d = sum(t, Skills.Dealt); return b + d <= 0 ? 0 : b / (b + d); }, part = t => { double all = t.Sum(q => (double)q.Cur(St.Damage)); return all <= 0 ? 0 : Math.Min(1, sum(t, Skills.Dealt) / all); };
            var rows = new[]
            {
                new { T = "Ability damage to heroes", A = sum(us, Skills.Dealt), B = sum(them, Skills.Dealt), F = (Func<double, string>)Analysis.N, H = "All four abilities of everyone on the team." },
                new { T = "Worth in kills", A = sum(us, q => Skills.Worth(m, q)), B = sum(them, q => Skills.Worth(m, q)), F = (Func<double, string>)Tenth, H = "Enemy deaths that came down to abilities, by the damage in the fights that ended them." },
                new { T = "Stopped by the other side", A = cut(us), B = cut(them), F = (Func<double, string>)Whole, H = "The part of the team's ability damage that resists, barriers and abilities took off. Lower is better." },
                new { T = "Healed or absorbed", A = sum(us, Skills.Health), B = sum(them, Skills.Health), F = (Func<double, string>)Analysis.N, H = "Health that abilities gave back or saved." },
                new { T = "Enemies held", A = sum(us, q => Skills.Holding(q, false)), B = sum(them, q => Skills.Holding(q, false)), F = (Func<double, string>)Secs, H = "Seconds of stuns, roots and other control, from abilities and items. Several enemies at once add up." }
            }.Where(q => q.A + q.B > 0).ToList();
            string say = "Abilities did " + Analysis.Pct(part(us)) + " of your team's damage to heroes and " + Analysis.Pct(part(them)) + " of theirs."; const float RowL = 50, RowR = 42; float sh = Tall(say, tw, 12.5f), hl = 46 + 8 + l.Count * RowL + 34, hr = 46 + 8 + rows.Count * RowR + sh + 18, h = Math.Max(hl, hr);

            Panel(x, y, w, h); Header(x, y, w, "Your abilities in your team's total"); float ry = y + 54, step = (h - 54 - 34) / Math.Max(1, l.Count);
            foreach (var q in l) { float rw = Width(q.Right, 13, true); Text(q.Label, x + 16, ry + 9, Fit(q.Label, 13, false, tw - rw - 12), false, Theme.Soft); Text(q.Right, x + w - 16, ry + 9, 13, true, Theme.Ink, 1); Split(x + 16, ry + 23, tw, 12, q.V, cols); Hot(x + 4, ry - 4, w - 8, 48, q.Tip, null); ry += step; }
            var on = Enumerable.Range(0, 4).Where(i => l.Any(q => q.V[i] > 0)).ToList(); float lp = 12; while (lp > 7 && on.Sum(i => 13 + Width(names[i], lp, false)) + 14 * (on.Count - 1) > tw) lp -= .25f; float lx = x + 16; foreach (int i in on) { Box(lx, y + h - 24, 8, 8, 2, cols[i]); Text(names[i], lx + 13, y + h - 20, lp, false, Theme.Dim); lx += 13 + Width(names[i], lp, false) + 14; }

            Panel(x2, y, w, h); Header(x2, y, w, "Both teams' abilities", "Yours on the left, theirs on the right"); ry = y + 54; step = (h - 54 - sh - 18) / Math.Max(1, rows.Count);
            foreach (var q in rows)
            {
                bool even = Math.Abs(q.A - q.B) < .05 * Math.Max(q.A, q.B); string a = q.F(q.A), b = q.F(q.B); float side = Math.Max(Width(a, 14, true), Width(b, 14, true)) + 10; Text(a, x2 + 16, ry + 9, 14, true, Theme.Ink); Text(b, x2 + w - 16, ry + 9, 14, true, Theme.Ink, 1); Text(q.T, x2 + w / 2, ry + 9, Fit(q.T, 12.5f, false, tw - 2 * side), false, Theme.Dim, 0);
                Split(x2 + 16, ry + 22, tw, 7, new[] { q.A, q.B }, new[] { Theme.Win, Theme.Loss }); Hot(x2 + 4, ry - 4, w - 8, 40, q.T + ": " + a + " for your team, " + b + " for theirs" + (even ? ", about even" : "") + "\n" + q.H, null); ry += step;
            }
            Wrapped(say, x2 + 16, y + h - 14 - sh, tw, 12.5f, Theme.Soft); return y + h;
        }

        // ---- one card for each ability ----
        /// <summary>With h 0 only measures. The two cards in a row are then drawn at the height of the taller one.</summary>
        float SkillCard(Match m, Player p, SkillReport r, Skill k, float x, float y, float h)
        {
            bool draw = h > 0; float w = HalfW, tw = w - 32, cy = y + 80; bool none = k.Output + k.Rest == 0; string gone = k.Info == null ? "This version of the app doesn't know this ability yet, so it can't say what it did." : k.Info.New ? "The match file has nothing under its name. Some abilities leave no trace there, such as teleports and walls, so that says nothing about how well you used it." : Skills.Silent(k) ? "The match file doesn't record what it does, so there are no numbers for it. That says nothing about how well you used it." : "No damage, healing or protection from it in this match. If it held enemies, that is counted further down.", does = k.Info == null ? "" : k.Info.Desc;
            if (draw)
            {
                Panel(x, y, w, h); SkillIcon(k.Info, p.Hero, k.Name, x + 16, y + 16, 50); Color tc = k.Verdict > 0 ? Theme.Win : k.Verdict < 0 ? Theme.Loss : none || k.Little ? Theme.Dim : Theme.Accent; string tag = k.Tag == "" ? "Too few to compare" : k.Tag; float pw = Pill(tag, x + w - 16, y + 31, tc, 11, 1), nw = w - 78 - pw - 28;
                Text(k.Name, x + 78, y + 31, Fit(k.Name, 16, true, nw), true, Theme.Ink, -1, nw); string sub = (k.Info != null && k.Info.New ? "New ability" : k.Info != null && k.Info.Ult ? "Ultimate" : "Ability " + (k.Part + 1)) + (k.Rank > 0 ? "  ·  #" + k.Rank + " of the " + k.Ranked + " abilities in this match by damage" : ""); Text(sub, x + 78, y + 54, Fit(sub, 12, false, w - 94), false, Theme.Dim, -1, w - 94);
                Hot(x, y, w, 74, SkillTip(k.Info, k.Name) + (k.Little ? "\n\nIt does less than 3% of what the others in this lobby did on average, so a bit more or less than usual says nothing." : k.Usual > 0 ? "\n\nStrong means at least 30% above its usual output, Low output at least 40% below." : k.Tag == "" ? "\n\nThe app needs three other matches with this hero to say what is usual." : ""), null);
            }
            if (none)
            {
                cy += (draw ? Wrapped(gone, x + 16, cy, tw, 13, Theme.Soft) : Tall(gone, tw, 13)) + 10;
                if (does != "") { if (draw) { Text("What it does, in the game's words", x + 16, cy + 8, 12.5f, true, Theme.Ink); Wrapped(does, x + 16, cy + 20, tw, 13, Theme.Soft); } cy += 20 + Tall(does, tw, 13) + 12; }
            }
            else
            {
                var cells = new List<string[]>();
                if (k.Damage > 0) { cells.Add(new[] { "Damage", Analysis.N(k.Damage), "Damage to enemy heroes, after what they stopped." }); cells.Add(new[] { "Of your damage", Analysis.Pct(k.Damage / Math.Max(1, r.Total)), "Its share of all your damage to heroes." }); cells.Add(new[] { "Worth in kills", Tenth(k.Kills), skillHelp[2] + "\n" + Analysis.Pct(Math.Min(1, k.Fatal / (double)k.Damage)) + " of its damage was done in such fights." }); }
                if (k.AlsoN > 0) cells.Add(new[] { k.Also, Analysis.N(k.AlsoN), k.Also == "Healed" ? "Health it gave back, to you and to teammates." : k.Also == "Regenerated" ? "Health that came back over time because of it, for you and for teammates." : k.Also == "Absorbed" ? "Damage it kept away from you." : skillHelp[5] });
                if (cells.Count < 3 && k.Mates > 0) cells.Add(new[] { "To teammates", Analysis.N(k.Mates), "The part of that health that went to teammates." }); if (cells.Count < 4 && k.Output > 0) cells.Add(new[] { "A minute", Analysis.N(k.PerMin), "Damage to heroes and health a minute, from when it was unlocked." });
                if (draw)
                {
                    float cw = tw / cells.Count; Box(x + 16, cy, tw, 46, Math.Min(R * .7f, 8), Theme.Raised);
                    for (int i = 0; i < cells.Count; i++) { float cx = x + 16 + i * cw; Text(cells[i][0], cx + 12, cy + 14, Fit(cells[i][0], 11.5f, false, cw - 16), false, Theme.Dim); Text(cells[i][1], cx + 12, cy + 32, 15.5f, true, Theme.Ink, -1, cw - 18); Hot(cx, cy, cw, 46, cells[i][0] + "\n" + cells[i][2], null); }
                }
                cy += 56;
                if (k.Usual > 0)
                {
                    if (draw)
                    {
                        // this match's output a minute; the mark is the usual one
                        float bx = x + 16, bw = tw - 150; double top = Math.Max(k.PerMin, k.Usual) * 1.1; Box(bx, cy + 4, bw, 8, 4, Theme.Raised); Box(bx, cy + 4, Math.Max(4, (float)(bw * k.PerMin / top)), 8, 4, k.Verdict > 0 ? Theme.Win : k.Verdict < 0 ? Theme.Loss : Theme.Accent); Box(bx + (float)(bw * k.Usual / top) - 1, cy - 1, 2, 18, 1, Theme.Ink);
                        string rate = Analysis.N(k.PerMin) + " / min", norm = "usual " + Analysis.N(k.Usual); float free = 150 - 12 - 8, np = Fit(norm, 12, false, free * .5f), nw = Width(norm, np, false); Text(rate, bx + bw + 12, cy + 8, Fit(rate, 12.5f, true, free - nw), true, Theme.Ink); Text(norm, x + w - 16, cy + 8, np, false, Theme.Dim, 1);
                        Hot(bx, cy - 4, tw, 24, "Damage to heroes" + (k.Healed + k.Regen + k.Absorbed > 0 ? ", healing and protection" : "") + ": " + Analysis.N(k.PerMin) + " a minute.\nThe mark is what " + Assets.Hero(p.Hero) + " usually gets from it, from " + k.UsualN + " other results in your saved matches, for a lobby that fought as much as this one.", null);
                    }
                    cy += 30;
                }
                if (k.Curve.Count(v => v > 0) >= 2)
                {
                    if (draw)
                    {
                        Text("Over the match", x + 16, cy + 22, 11.5f, false, Theme.Dim); float bx = x + 130, bw = w - 146, by = cy + 36, slot = bw / k.Curve.Length; const float bh = 30; double mx = Math.Max(1, k.Curve.Max());
                        for (int i = 0; i < k.Curve.Length; i++)
                        {
                            float hh = (float)(bh * k.Curve[i] / mx); if (k.Curve[i] > 0) Box(bx + i * slot + 1, by - Math.Max(2, hh), Math.Max(2, slot - 3), Math.Max(2, hh), 2, Own); else Box(bx + i * slot + 1, by - 2, Math.Max(2, slot - 3), 2, 1, Theme.Line);
                            var q = r.Stretches[i]; Hot(bx + i * slot, by - bh - 4, slot, bh + 8, Analysis.Clock(q.A) + " – " + Analysis.Clock(q.B) + ": " + Analysis.N(k.Curve[i]) + " a minute", null);
                        }
                    }
                    cy += 50;
                }
            }
            if (draw) { cy = Points(k.Pros, x + 16, cy, tw, true); cy = Points(k.Cons, x + 16, cy, tw, false); cy = Dots(k.Notes, x + 16, cy, tw); } else cy += PointsH(k.Pros, tw) + PointsH(k.Cons, tw) + PointsH(k.Notes, tw);
            return cy - y + 8;
        }
        /// <summary>Like Points, for facts that are neither good nor bad.</summary>
        float Dots(List<string> l, float x, float y, float w) { foreach (var t in l) { Box(x + 3, y + 1 + Middle(12.5f, false) - 3, 6, 6, 3, Theme.Dim); y += Wrapped(t, x + 20, y + 1, w - 20, 12.5f, Theme.Soft) + 8; } return y; }

        // ---- where the damage came from ----
        /// <summary>Damage to heroes by part of the kit, and how that changed over the match.</summary>
        float SkillSources(Match m, SkillReport r, float y)
        {
            const float RowH = 36, LW = 400; var rows = Enumerable.Range(0, Kit.Parts).Where(k => r.Parts[k] >= .5).ToList(); bool time = r.Stretches.Count >= 2 && r.Curves.Any(c => c.Any(v => v > 0)); float w = W - 2 * Pad, lw = time ? LW : w - 32, h = 46 + 8 + Math.Max(rows.Count * RowH, time ? 216 : 0) + 12, x = Pad + 16, ry = y + 54; double most = rows.Max(k => r.Parts[k]);
            Card(y, h); Header(Pad, y, time ? LW + 32 : w, "Where your damage to heroes came from", time ? null : Analysis.N(r.Total) + " in all"); if (rows.Count * RowH < h - 66) RowSpread(ref ry, rows.Count * RowH, h - 66);
            foreach (int k in rows)
            {
                float mid = ry + RowH / 2; Color c = k < 4 ? Own : k == Kit.Gun ? Theme.Slots[0] : Theme.Mix(Theme.Card, Theme.Ink, .45); string name = k < 4 ? r.Four[k].Name : k == Kit.Other ? "Everything else" : Kit.Names[k], v = Analysis.N(r.Parts[k]), pc = Analysis.Pct(r.Parts[k] / r.Total);
                if (k < 4) SkillIcon(r.Four[k].Info, r.Four[k].Info == null ? 0 : r.Four[k].Info.Hero, name, x, mid - 13, 26); else { Box(x, mid - 13, 26, 26, Math.Min(R * .6f, 6), Theme.Raised); Box(x + 8, mid - 5, 10, 10, 3, c); }
                Text(name, x + 36, mid, Fit(name, 13, k < 4, 124), k < 4, k < 4 ? Theme.Ink : Theme.Soft, -1, 124); float bx = x + 168, bw = lw - 168 - 110; Box(bx, mid - 5, Math.Max(3, (float)(bw * r.Parts[k] / most)), 10, 3, c); Text(v, x + lw - 44, mid, 13, true, Theme.Ink, 1); Text(pc, x + lw, mid, 12.5f, false, Theme.Dim, 1);
                Hot(x - 8, ry, lw + 16, RowH, name + ": " + Analysis.N(r.Parts[k]) + " damage to heroes, " + pc + " of yours" + (k == Kit.Other ? "\nThings that aren't an ability, an item or a weapon, and what an enemy's ability held back and let go later." : ""), null); ry += RowH;
            }
            if (!time) return y + h;

            // the same by stretch, a minute, in three colors
            float cx = Pad + LW + 76, x1 = W - Pad - 20, y1 = y + 66, y0 = y + h - 34; VLine(Pad + LW + 34, y + 20, y + h - 18, Theme.Line); var cols = new[] { Own, Theme.Slots[0], Theme.Mix(Theme.Card, Theme.Ink, .45) }; string[] parts = { "Abilities", "Gun", "Melee and items" };
            Text("Damage a minute", cx - 26, y + 26, 13.5f, true, Theme.Ink); float lx = x1, lp = 12, free = x1 - cx + 26 - Width("Damage a minute", 13.5f, true) - 24; while (lp > 7 && parts.Sum(t => 13 + Width(t, lp, false)) + 28 > free) lp -= .25f; for (int i = 2; i >= 0; i--) { lx -= Width(parts[i], lp, false); Text(parts[i], lx, y + 27, lp, false, Theme.Dim); lx -= 13; Box(lx, y + 23, 8, 8, 2, cols[i]); lx -= 14; }
            int n = r.Stretches.Count; var tot = Enumerable.Range(0, n).Select(i => r.Curves.Sum(c => c[i])).ToArray(); double max = Math.Max(1, tot.Max()), unit = Math.Pow(10, Math.Floor(Math.Log10(max / 3))); foreach (int k in new[] { 1, 2, 5, 10 }) if (max / (unit * k) <= 4.2) { unit *= k; break; } double top = Math.Ceiling(max / unit) * unit; Func<double, float> Y = v => y0 - (float)(v / top) * (y0 - y1);
            for (double v = 0; v <= top + 1e-6; v += unit) { HLine(cx, x1, Y(v), v == 0 ? Theme.Axis : Theme.Line); Text(v == 0 ? "0" : v >= 1000 ? (v / 1000).ToString("0.#") + "k" : v.ToString("0"), cx - 8, Y(v), 11.5f, false, Theme.Dim, 1); }
            float slot = (x1 - cx) / n, bar = Math.Min(46, slot - 6); int each = Math.Max(1, (int)Math.Ceiling(44 / slot));
            for (int i = 0; i < n; i++)
            {
                float mid = cx + slot * (i + .5f), at = y0; var q = r.Stretches[i]; for (int k = 0; k < 3; k++) { double v = r.Curves[k][i]; if (v <= 0) continue; float up = Math.Max(1, (float)(v / top) * (y0 - y1)); Box(mid - bar / 2, at - up, bar, Math.Max(1, up - (at < y0 ? 2 : 0)), Math.Min(3, up / 2), cols[k]); at -= up; }
                if (i % each == 0) Text(Analysis.Clock(q.A), cx + slot * i, y0 + 15, 11, false, Theme.Dim, i == 0 ? -1 : 0);
                var lead = Enumerable.Range(0, 4).Where(k => r.Four[k].Curve[i] > 0).OrderByDescending(k => r.Four[k].Curve[i]).ToList(); Hot(cx + slot * i, y1 - 6, slot, y0 - y1 + 10, Analysis.Clock(q.A) + " – " + Analysis.Clock(q.B) + ": " + Analysis.N(tot[i]) + " a minute" + (tot[i] <= 0 ? "" : "\n" + string.Join("\n", parts.Select((t, k) => t + ": " + Analysis.N(r.Curves[k][i]) + " (" + Analysis.Pct(r.Curves[k][i] / tot[i]) + ")").ToArray()) + (lead.Count > 0 ? "\nMost from an ability: " + r.Four[lead[0]].Name : "")), null);
            }
            return y + h;
        }
        static void RowSpread(ref float y, float need, float have) { y += Math.Max(0, (have - need) / 2); }

        // ---- against each enemy ----
        /// <summary>Who each ability hit, what each enemy stopped of it, and what it was worth against them.</summary>
        float SkillFoes(Match m, Player p, SkillReport r, float y)
        {
            var foes = m.Team(1 - p.Team).OrderByDescending(q => Enumerable.Range(0, 4).Sum(k => p.To(Kit.Damage, k, q))).ToList(); if (foes.Count == 0) return y; const float RowH = 36; float x0 = Pad + 16, x1 = W - Pad - 16, lab = 210, last = 76, cw = (x1 - x0 - lab - last) / foes.Count; int n = 4;
            Func<Player, double> dealt = q => Enumerable.Range(0, 4).Sum(k => (double)p.To(Kit.Damage, k, q)), blocked = q => Enumerable.Range(0, 4).Sum(k => (double)p.To(Kit.Blocked, k, q)), rest = q => Enumerable.Range(4, Kit.Parts - 4).Sum(k => (double)p.To(Kit.Damage, k, q)); Func<Player, double> cut = q => dealt(q) + blocked(q) < 300 ? -1 : blocked(q) / (dealt(q) + blocked(q)), kills = q => q.Fatal <= 0 ? 0 : Enumerable.Range(0, 4).Sum(k => (double)p.To(Kit.Fatal, k, q)) / q.Fatal * q.Deaths.Count;
            var good = foes.OrderByDescending(kills).First(); var hard = foes.Where(q => cut(q) >= 0).OrderByDescending(cut).FirstOrDefault(); string say = (kills(good) < .3 ? "Your abilities didn't lead to many kills on anyone in particular." : "They were worth the most against " + Assets.Hero(good.Hero) + ": about " + Tenth(kills(good)) + " of " + good.Deaths.Count + (good.Deaths.Count == 1 ? " death." : " deaths."))
                + (hard == null || foes.Count < 2 ? "" : " " + Assets.Hero(hard.Hero) + " stopped the largest part of them, " + Analysis.Pct(cut(hard)) + (cut(hard) >= .4 && hard != good ? ", so they do more on the others." : "."));
            float sh = Tall(say, x1 - x0, 13), h = 46 + 62 + (n + 3) * RowH + 10 + sh + 14; Card(y, h); Header(Pad, y, W - 2 * Pad, "Your abilities against each enemy", "Damage; the stronger the color, the more"); double most = Math.Max(1, Enumerable.Range(0, 4).Max(k => foes.Max(q => p.To(Kit.Damage, k, q))));
            for (int i = 0; i < foes.Count; i++) { var q = foes[i]; float mid = x0 + lab + cw * (i + .5f); string t = Assets.Hero(q.Hero); Face(q.Hero, mid - 14, y + 46, 28); Text(t, mid, y + 88, Fit(t, 12, false, cw - 6), false, Theme.Soft, 0, cw - 4); } Text("All", x1, y + 88, 12, false, Theme.Dim, 1);
            float ry = y + 104; Color ink = Own;
            for (int k = 0; k < n; k++, ry += RowH)
            {
                var a = r.Four[k]; float mid = ry + RowH / 2; SkillIcon(a.Info, p.Hero, a.Name, x0, mid - 13, 26); Text(a.Name, x0 + 36, mid, Fit(a.Name, 13, true, lab - 46), true, Theme.Ink, -1, lab - 46); Text(a.Damage > 0 ? Analysis.N(a.Damage) : "–", x1, mid, 13, true, a.Damage > 0 ? Theme.Ink : Theme.Dim, 1);
                for (int i = 0; i < foes.Count; i++)
                {
                    var q = foes[i]; long v = p.To(Kit.Damage, k, q), b = p.To(Kit.Blocked, k, q); float cx = x0 + lab + cw * i; Color back = v <= 0 ? Theme.Mix(Theme.Card, Theme.Ink, .03) : Theme.Mix(Theme.Card, ink, .1 + .5 * v / most); Box(cx + 2, ry + 2, cw - 4, RowH - 4, Math.Min(R * .5f, 6), back); Text(v > 0 ? Analysis.N(v) : "–", cx + cw / 2, mid, 13, v > 0, v > 0 ? Legible(Theme.Ink, back) : Theme.Dim, 0);
                    Hot(cx + 2, ry + 2, cw - 4, RowH - 4, a.Name + " on " + Assets.Hero(q.Hero) + "\n" + (v <= 0 ? "No damage" : Analysis.N(v) + " damage") + (b > 0 ? ", and " + Analysis.N(b) + " stopped" : "") + (p.To(Kit.Fatal, k, q) > 0 && q.Fatal > 0 ? "\nWorth about " + Tenth(p.To(Kit.Fatal, k, q) / (double)q.Fatal * q.Deaths.Count) + " of their " + q.Deaths.Count + (q.Deaths.Count == 1 ? " death" : " deaths") : ""), null, 6);
                }
            }
            string[] heads = { "Gun, melee and items", "Ability damage stopped", "Worth in kills" }; string[] tips = { "Everything else you did to them.", skillHelp[3], skillHelp[2] };
            for (int j = 0; j < 3; j++, ry += RowH)
            {
                float mid = ry + RowH / 2; HLine(x0, x1, ry + (j == 0 ? 2 : 0), Theme.Line); Text(heads[j], x0, mid, Fit(heads[j], 13, false, lab - 10), false, Theme.Soft, -1, lab - 10); Hot(x0, ry, lab, RowH, heads[j] + "\n" + tips[j], null); double all = j == 0 ? r.Total - r.Dealt : j == 1 ? Skills.Stopped(p) : r.Worth; Func<double, string> fmt = v => j == 0 ? Analysis.N(v) : j == 1 ? (v < 0 ? "–" : Analysis.Pct(v)) : Tenth(v);
                Text(fmt(all), x1, mid, 13, true, Theme.Ink, 1); for (int i = 0; i < foes.Count; i++) { var q = foes[i]; double v = j == 0 ? rest(q) : j == 1 ? cut(q) : kills(q); bool mark = j == 1 && q == hard && v >= .4 || j == 2 && q == good && v >= .3; Text(fmt(v), x0 + lab + cw * (i + .5f), mid, 13, mark, mark ? (j == 1 ? Theme.Loss : Theme.Win) : Theme.Soft, 0); }
            }
            Wrapped(say, x0, ry + 10, x1 - x0, 13, Theme.Soft); return y + h;
        }

        // ---- upgrades ----
        /// <summary>A lane for each ability that gets stronger with every upgrade.</summary>
        float SkillUpgrades(Match m, Player p, SkillReport r, float y)
        {
            if (r.Four.All(k => k.At.All(t => t <= 0))) return y; const float RowH = 46; float x = Pad + 16, x0 = Pad + 226, x1 = W - Pad - 150, dur = Math.Max(1, m.Dur); Func<double, float> X = t => x0 + (float)(Math.Min(t, dur) / dur) * (x1 - x0); string say = Order(m, p, r); float sh = Tall(say, W - 2 * Pad - 32, 13), h = (m.Brawl ? 70 : 52) + 4 * RowH + 26 + sh + 14, top = y + (m.Brawl ? 70 : 52), ry = top;
            Card(y, h); Header(Pad, y, W - 2 * Pad, "When you upgraded them", "The stronger the color, the more upgrades"); var rounds = m.Brawl ? Story.Rounds(m) : new List<Span>();
            for (int i = 0; i < rounds.Count; i++) { float a = X(rounds[i].A), b = X(rounds[i].B); if (i > 0) VLine(a, y + 50, top + 4 * RowH, Theme.Axis); if (b - a >= 24) { string t = b - a >= 64 ? "Round " + (i + 1) : (i + 1).ToString(); Text(t, (a + b) / 2, y + 58, 11.5f, false, Theme.Dim, 0, b - a); } }
            foreach (var k in r.Four)
            {
                float mid = ry + RowH / 2, from = k.At[0] < 0 ? -1 : X(k.At[0]); HLine(x, W - Pad - 16, ry, Theme.Line); SkillIcon(k.Info, p.Hero, k.Name, x, mid - 15, 30); Text(k.Name, x + 40, mid, Fit(k.Name, 13, true, 160), true, Theme.Ink, -1, 160); Hot(x - 8, ry, 210, RowH, SkillTip(k.Info, k.Name), null); Box(x0, mid - 5, x1 - x0, 10, 5, Theme.Raised);
                if (from >= 0) for (int i = 0; i < 4 && k.At[i] >= 0; i++) { float a = X(k.At[i]), b = i < 3 && k.At[i + 1] >= 0 ? X(k.At[i + 1]) : x1; if (b - a > .5f) Box(a, mid - 5, b - a, 10, 5, Theme.Mix(Theme.Card, Own, .2 + .24 * i)); }
                float was = x0 - 40; for (int i = m.Brawl ? 1 : 0; i < 4 && k.At[i] >= 0; i++)
                {
                    float cx = Math.Min(x1 - 10 - 23 * (3 - i), Math.Max(X(k.At[i]), was + 23)); was = cx; Color c = Theme.Mix(Theme.Card, Own, .4 + .2 * i); Box(cx - 11, mid - 11, 22, 22, 11, Theme.Card); Box(cx - 9.5f, mid - 9.5f, 19, 19, 9.5f, c); if (i == 0) Box(cx - 3, mid - 3, 6, 6, 3, Theme.On(c)); else Text(i.ToString(), cx, mid, 11.5f, true, Theme.On(c), 0);
                    Hot(cx - 12, mid - 14, 24, 28, k.Name + (i == 0 ? " unlocked at " : ", upgrade " + i + " at ") + Analysis.Clock(k.At[i]) + (i > 0 && k.Info != null && k.Info.Tiers[i - 1] != "" ? "\n" + k.Info.Tiers[i - 1] : ""), null, 6);
                }
                string big = k.At[3] >= 0 ? "Full at " + Analysis.Clock(k.At[3]) : k.At[0] < 0 ? "Never unlocked" : k.Level == 0 ? "Not upgraded" : k.Level + " of 3 upgrades", small = k.UsualFull > 0 ? "usually " + Analysis.Clock((int)k.UsualFull) : ""; float rx = W - Pad - 16;
                Text(big, rx, small == "" ? mid : mid - 8, Fit(big, 13, true, 116), true, Theme.Ink, 1); if (small != "") { Text(small, rx, mid + 10, 12, false, Theme.Dim, 1); Hot(rx - 116, ry, 120, RowH, Assets.Hero(p.Hero) + " usually has all three upgrades of it by " + Analysis.Clock((int)k.UsualFull) + ", in the middle of your other saved matches.", null); } ry += RowH;
            }
            HLine(x, W - Pad - 16, ry, Theme.Line); int every = m.Dur > 1800 ? 600 : m.Dur > 900 ? 300 : 120; for (int t = 0; t <= m.Dur; t += every) Text(t / 60 + ":00", X(t), ry + 14, 11.5f, false, Theme.Dim, 0); Wrapped(say, x, ry + 28, W - 2 * Pad - 32, 13, Theme.Soft); return y + h;
        }
        /// <summary>The order abilities were upgraded in, in words, and whether points were left lying around.</summary>
        static string Order(Match m, Player p, SkillReport r)
        {
            var done = r.Four.Where(k => k.At[3] > 0).OrderBy(k => k.At[3]).ToList(); string t = done.Count == 0 ? "No ability got all three upgrades." : done.Count == 1 ? done[0].Name + " was the only one to get all three upgrades." : "All three upgrades came for " + string.Join(", then ", done.Select(k => k.Name).ToArray()) + ".";
            if (m.Brawl) return t + " Street Brawl gives everyone the same points at the start of each round, so what counts is where they go first.";
            var rest = m.Players.Where(q => q != p).Select(q => q.UnspentPoints).OrderBy(v => v).ToList(); long mid = rest.Count == 0 ? 0 : rest[rest.Count / 2]; return t + (p.UnspentPoints + mid <= 0 ? "" : " Points waiting to be spent, added up every minute: " + p.UnspentPoints + ", where the middle of the lobby had " + mid + ". One point left for ten minutes makes ten.");
        }

        // ---- what enemies did ----
        /// <summary>The enemy abilities that hurt the most, with what each does.</summary>
        float SkillThreats(Player p, SkillReport r, float y)
        {
            var l = r.Foes.Take(5).ToList(); if (l.Count == 0) return y; double taken = Math.Max(1, p.DmgFrom.Values.Sum(d => d.Sum())), all = r.Foes.Sum(k => (double)k.Damage), most = l[0].Damage; const float DW = 392, px = 12.5f; float x0 = Pad + 16, x1 = W - Pad - 16; float[] cx = { x1 - 300, x1 - 200, x1 - 100, x1 };
            Func<Skill, string> what = k => k.Info == null || k.Info.Desc == "" ? "" : Lines(k.Info.Desc, DW, px, 2.2f * F(px, false).Height); var hs = l.Select(k => Math.Max(56, 34 + Tall(what(k), DW, px) + 10)).ToList(); float h = 46 + 28 + hs.Sum() + 8, ry = y + 74;
            Card(y, h); Header(Pad, y, W - 2 * Pad, "Enemy abilities that hurt you most", "Abilities did " + Analysis.N(all) + ", " + Analysis.Pct(Math.Min(1, all / taken)) + " of what heroes did to you"); string[] heads = { "Damage", "Of all you took", "In your deaths", "You stopped" }, tips = { "Damage it did to you.", "Its share of all the damage heroes did to you.", "How many of your deaths it was worth, by the damage in the fights you died in.", "The part of its damage your resists, barriers and abilities took off." };
            float hp = heads.Min(t => Fit(t, 11.5f, false, 92)); for (int i = 0; i < 4; i++) { Text(heads[i], cx[i], y + 60, hp, false, Theme.Dim, 1); Hot(cx[i] - 94, y + 49, 96, 22, heads[i] + "\n" + tips[i], null); }
            for (int i = 0; i < l.Count; i++)
            {
                var k = l[i]; var q = k.On[0].Key; float mid = ry + hs[i] / 2; string d = what(k), hero = Assets.Hero(q.Hero); HLine(x0, x1, ry, Theme.Line); SkillIcon(k.Info, q.Hero, k.Name, x0, mid - 20, 40); float nw = Width(k.Name, 14, true); Text(k.Name, x0 + 54, d == "" ? mid : ry + 18, 14, true, Theme.Ink, -1, DW - 110); Text(hero, x0 + 64 + Math.Min(nw, DW - 110), d == "" ? mid : ry + 19, 12.5f, false, Theme.Dim, -1, 130); if (d != "") Wrapped(d, x0 + 54, ry + 31, DW, px, Theme.Soft);
                Text(Analysis.N(k.Damage), cx[0], mid - 5, 14, true, Theme.Ink, 1); float bw = 70 * (float)(k.Damage / most); Box(cx[0] - bw, mid + 8, Math.Max(3, bw), 4, 2, Theme.Loss); Text(Analysis.Pct(k.Damage / taken), cx[1], mid, 13.5f, false, Theme.Soft, 1);
                Text(p.Deaths.Count == 0 ? "–" : Tenth(k.Kills), cx[2], mid, 13.5f, k.Kills >= .5, k.Kills >= .5 ? Theme.Loss : Theme.Soft, 1); Text(Analysis.Pct(k.Stopped), cx[3], mid, 13.5f, false, Theme.Soft, 1); Hot(x0 - 8, ry, x1 - x0 + 16, hs[i], hero + "'s " + SkillTip(k.Info, k.Name), null); ry += hs[i];
            }
            return y + h;
        }

        /// <summary>Stuns, roots and the like, given on the left and taken on the right, with a mark at the lobby's average.</summary>
        float ControlCard(Match m, Player p, float y)
        {
            var rest = m.Players.Where(q => q != p).ToList(); Func<int, double> by = k => Skills.By(p, k), on = k => Skills.On(m, p, k), avBy = k => rest.Count == 0 ? 0 : rest.Average(q => Skills.By(q, k)), avOn = k => rest.Count == 0 ? 0 : rest.Average(q => Skills.On(m, q, k));
            var kinds = Enumerable.Range(0, Kit.Control.Length).Where(k => by(k) >= .05 || on(k) >= .05).ToList(); if (kinds.Count == 0) return y; const float RowH = 32, lab = 46, num = 54; float x0 = Pad + 16, x1 = W - Pad - 16, mid = W / 2f, len = (x1 - x0) / 2 - lab - num; string[] help = { "They can't do anything at all.", "They can't move, but they can shoot and use abilities.", "They can't do anything until they take damage.", "They can't use abilities.", "They can't shoot.", "They can't get away from a spot.", "They run away and can't do anything.", "They move slower. Nearly everybody slows somebody all the time, so it has a scale of its own and isn't in the totals." };
            const string note = "Seconds, from abilities and items together: the file doesn't say which of them did it. Two enemies held at once count twice. The thin mark is what the others in this lobby averaged."; float nh = Tall(note, x1 - x0, 12.5f), h = 46 + 30 + kinds.Count * RowH + 12 + nh + 14; Card(y, h); Header(Pad, y, W - 2 * Pad, "Control, both ways"); Text("You held them", mid - lab, y + 62, 12.5f, false, Theme.Dim, 1); Text("They held you", mid + lab, y + 62, 12.5f, false, Theme.Dim); float ry = y + 76;
            Func<bool, double> scale = slow => Math.Max(1, kinds.Where(k => k == Kit.Slow == slow).Select(k => Math.Max(Math.Max(by(k), on(k)), Math.Max(avBy(k), avOn(k)))).DefaultIfEmpty(1).Max());
            foreach (int k in kinds)
            {
                float c = ry + RowH / 2; HLine(x0, x1, ry, Theme.Line); Text(Kit.Control[k], mid, c, Fit(Kit.Control[k], 12.5f, true, 2 * lab - 12), true, Theme.Soft, 0); double full = scale(k == Kit.Slow);
                for (int side = 0; side < 2; side++)
                {
                    double v = side == 0 ? by(k) : on(k), av = side == 0 ? avBy(k) : avOn(k); float dir = side == 0 ? -1 : 1, from = mid + dir * lab, bw = (float)(len * v / full), tick = from + dir * (float)(len * av / full); if (v > 0) Box(dir > 0 ? from : from - Math.Max(3, bw), c - 6, Math.Max(3, bw), 12, 3, side == 0 ? Theme.Win : Theme.Loss);
                    if (av >= .05) Box(tick - 1, c - 9, 2, 18, 1, Theme.Ink); Text(v < .05 ? "0 s" : Secs(v), side == 0 ? x0 : x1, c, 13, v >= .05, v >= .05 ? Theme.Ink : Theme.Dim, side == 0 ? -1 : 1);
                }
                Hot(x0, ry, x1 - x0, RowH, Kit.Control[k] + ": " + help[k] + "\nYou did it to them for " + Secs(by(k)) + " (the others averaged " + Secs(avBy(k)) + ")\nThey did it to you for " + Secs(on(k)) + " (others " + Secs(avOn(k)) + ")", null); ry += RowH;
            }
            HLine(x0, x1, ry, Theme.Line); Wrapped(note, x0, ry + 12, x1 - x0, 12.5f, Theme.Dim); return y + h;
        }

        // ---- across matches ----
        /// <summary>Your abilities on one hero, or your best ones on any, a row each: averages a match, how that went in wins and losses, and the last games in a line.</summary>
        float SkillTable(List<SkillLine> l, string title, string note, string say, bool heroes, float y)
        {
            if (l.Count == 0 || l.All(x => x.Nothing)) return y; const float RowH = 46; float x0 = Pad + 16, x1 = W - Pad - 16, first = x0 + 296, step = 65, sx = x1 - 122, sh = Tall(say, x1 - x0, 13), h = 46 + 30 + l.Count * RowH + (say == "" ? 8 : sh + 26), ry = y + 76; Card(y, h); Header(Pad, y, W - 2 * Pad, title, note);
            string[] heads = { "Damage", "Of yours", "Kills", "Healed", "Stopped", "In wins", "In losses", "Full at" }, tips = { "Damage to heroes, on average a match.", "Its share of all your damage to heroes.", "What it was worth in kills, on average a match. " + skillHelp[2], "Health it gave back and damage it absorbed, on average a match.", "The part of its damage that enemies took off. Lower is better.", "Damage and health a minute in matches you won.", "The same in matches you lost.", "When it had all three upgrades, in the middle of your matches." };
            float hp = heads.Min(t => Fit(t, 11.5f, false, step - 8)); for (int i = 0; i < 8; i++) { Text(heads[i], first + i * step, y + 62, hp, false, Theme.Dim, 1); Hot(first + i * step - step + 4, y + 50, step - 4, 24, heads[i] + "\n" + tips[i], null); } Text("Last games", sx, y + 62, 11.5f, false, Theme.Dim, -1, 122);
            foreach (var x in l)
            {
                float mid = ry + RowH / 2, tw = first - step - x0 - 48; HLine(x0, x1, ry, Theme.Line); SkillIcon(x.Info, x.Hero, x.Name, x0, mid - 17, 34); string under = heroes ? Assets.Hero(x.Hero) + "  ·  " + x.Games + (x.Games == 1 ? " game" : " games") : x.Info != null && x.Info.New ? "New ability" : x.Info != null && x.Info.Ult ? "Ultimate" : "Ability " + (x.Part + 1); Text(x.Name, x0 + 46, mid - 8, Fit(x.Name, 13.5f, true, tw), true, Theme.Ink, -1, tw); Text(under, x0 + 46, mid + 10, 11.5f, false, Theme.Dim, -1, tw); Hot(x0 - 8, ry, tw + 54, RowH, SkillTip(x.Info, x.Name), null);
                if (x.Nothing) { Text(x.Info == null || x.Info.New ? "The match files have nothing under its name." : "The match file doesn't record what it does.", first - step + 12, mid, 12.5f, false, Theme.Dim, -1, x1 - first); ry += RowH; continue; }
                var v = new[] { x.Damage > 0 ? Analysis.N(x.Damage) : "–", x.Damage > 0 ? Analysis.Pct(x.Share) : "–", x.Damage > 0 ? Tenth(x.Kills) : "–", x.Health > 0 ? Analysis.N(x.Health) : "–", x.Cut < 0 ? "–" : Analysis.Pct(x.Cut), x.Wins < 0 ? "–" : Analysis.N(x.Wins), x.Losses < 0 ? "–" : Analysis.N(x.Losses), x.Full < 0 ? "–" : Analysis.Clock((int)x.Full) };
                bool up = x.Wins > 0 && x.Losses > 0 && x.Games >= 4 && x.Wins >= x.Losses * 1.25; for (int i = 0; i < 8; i++) Text(v[i], first + i * step, mid, Fit(v[i], 13, i == 0, step - 8), i == 0, v[i] == "–" ? Theme.Dim : i == 5 && up ? Theme.Win : i == 0 ? Theme.Ink : Theme.Soft, 1);
                var line = x.Each.Take(20).Reverse().ToList(); if (line.Count >= 3 && line.Max() > 0) { Spark(line, line.Average(), sx, mid - 16, 122, 32); Hot(sx - 4, ry, 130, RowH, "Damage and health a minute in the last " + line.Count + " games, from the oldest to the newest: from " + Analysis.N(line.Min()) + " to " + Analysis.N(line.Max()) + ". The dashes are the average.", null); } else Text("too few", sx, mid, 12, false, Theme.Dim); ry += RowH;
            }
            if (say != "") { HLine(x0, x1, ry, Theme.Line); Wrapped(say, x0, ry + 12, x1 - x0, 13, Theme.Soft); } return y + h;
        }

        // ---- the lobby ----
        float SkillBoard(SteamData s, Match m, Player sel, float y, Action<Player> pick)
        {
            var l = m.Players.OrderByDescending(Skills.Dealt).ThenByDescending(q => q.Score).ToList(); float rh = Math.Max(38, Theme.Row - 2), H = 50 + 26 + l.Count * rh + 8; Card(y, H); Header(Pad, y, W - 2 * Pad, "Abilities in this lobby", pick == null ? null : "Click a player for their numbers");
            string[] heads = { "Damage", "Of theirs", "Kills", "Stopped", "Healed", "Held" }, tips = { "Damage their abilities did to heroes.", "Its share of all their damage to heroes.", "What their abilities were worth in kills.", "The part of their ability damage that enemies took off. Lower is better.", "Health their abilities gave back, and damage they absorbed.", "Seconds they held enemies, with abilities and items." };
            Func<Player, double>[] f = { Skills.Dealt, Skills.Share, q => Skills.Worth(m, q), Skills.Stopped, Skills.Health, q => Skills.Holding(q, false) }; Func<double, string>[] fmt = { Analysis.N, Whole, Tenth, Whole, Analysis.N, Secs }; float x0 = Pad + 16, x1 = W - Pad - 16, step = 78, first = x0 + 266, bx = first + 5 * step + 34, bt = x1 - bx; var best = f.Select((q, i) => i == 1 || i == 3 ? -1 : m.Players.Max(q)).ToArray();
            for (int i = 0; i < 6; i++) { Text(heads[i], first + i * step, y + 62, Fit(heads[i], 11.5f, false, step - 8), false, Theme.Dim, 1); Hot(first + i * step - step + 6, y + 50, step - 4, 24, heads[i] + "\n" + tips[i], null); } Text("Most from", bx, y + 62, 11.5f, false, Theme.Dim, -1, bt); float ry = y + 76;
            foreach (var q in l)
            {
                var who = q; float mid = ry + rh / 2; if (q == sel) Box(Pad + 6, ry + 1, W - 2 * Pad - 12, rh - 2, R * .6f, Theme.Selected); else HLine(x0, x1, ry, Theme.Line); bool ours = q.Team == sel.Team; Box(x0, mid - 13, 3, 26, 1.5f, ours ? Theme.Win : Theme.Loss); Face(q.Hero, x0 + 12, mid - 14, 28);
                string hero = Assets.Hero(q.Hero), nm = s.NameOf(q) ?? hero; float room = first - 62 - x0 - 50; Text(nm, x0 + 50, mid - 7, 13.5f, q == sel, Theme.Ink, -1, room); Text((ours ? "Your team" : "Enemy") + (nm == hero ? "" : "  ·  " + hero), x0 + 50, mid + 9, 11, false, Theme.Dim, -1, room);
                for (int i = 0; i < 6; i++) { double v = f[i](q); bool top = v > 0 && v == best[i]; string t = v < 0 || i >= 4 && v < .05 ? "–" : fmt[i](v); Text(t, first + i * step, mid, Fit(t, 13, top, step - 8), top, t == "–" ? Theme.Dim : top ? Theme.Ink : Theme.Soft, 1); if (top) Box(first + i * step - Width(t, 13, true), mid + 9, Width(t, 13, true), 2, 1, Theme.Accent); }
                int k = Enumerable.Range(0, 4).OrderByDescending(i => q.Sum(Kit.Damage, i)).First(); long d = q.Sum(Kit.Damage, k); if (d > 0) { var four = q.Four; var a = four == null ? null : four[k]; string an = a == null ? Kit.Names[k] : a.Name; SkillIcon(a, q.Hero, an, bx, mid - 13, 26); Text(an, bx + 34, mid - 7, Fit(an, 12.5f, true, bt - 34), true, Theme.Ink, -1, bt - 34); Text(Analysis.N(d), bx + 34, mid + 9, 11.5f, false, Theme.Dim); }
                if (pick != null) Hot(Pad, ry, W - 2 * Pad, rh, nm + ": click to see this match from their side", () => { pick(who); if (ScrollTo != null) ScrollTo(0); }); ry += rh;
            }
            return y + H;
        }
    }
}
