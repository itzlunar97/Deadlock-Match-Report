using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>The home page's last session and focus cards, the time filter, the guide, and a match against your usual.</summary>
    partial class Canvas
    {
        /// <summary>Set by the window: opens the Heroes page on a hero.</summary>
        public Action<int> OpenHero;
        public const int GuidePageIndex = 5;
        static readonly string[] periods = { "all", "30", "7", "session" };
        public static string PeriodLabel(string k) { return k == "30" ? "Last 30 days" : k == "7" ? "Last 7 days" : k == "session" ? "Last session" : "All time"; }
        /// <summary>ms is newest first.</summary>
        static List<Match> InPeriod(List<Match> ms, string k)
        {
            return k == "session" ? Session.Latest(ms) : k == "30" || k == "7" ? ms.Where(m => m.Start >= DateTime.Now.AddDays(k == "7" ? -7 : -30)).ToList() : ms;
        }

        /// <summary>A small link; returns its width.</summary>
        float Link(string t, float x, float mid, Action click, string tip = null, int align = -1, float px = 12.5f)
        {
            float w = Width(t, px, true); if (align == 1) x -= w; Text(t, x, mid, px, true, Theme.Accent); Hot(x - 4, mid - 12, w + 8, 24, tip, click); return w;
        }

        /// <summary>Last session on the left, your focus on the right.</summary>
        float HomeCards(SteamData s, List<Match> all, float y, OverviewState st, Action changed, Action<Match> open)
        {
            float half = (W - 2 * Pad - Theme.Gap) / 2, x2 = Pad + half + Theme.Gap;
            float h = Math.Max(SessionCard(s, all, Pad, y, half, 0, st, changed, open), FocusCard(s, all, x2, y, half, 0, changed, open));
            SessionCard(s, all, Pad, y, half, h, st, changed, open); FocusCard(s, all, x2, y, half, h, changed, open);
            return y + h;
        }

        /// <summary>With h 0 only measures. The two cards are then drawn at the height of the taller one.</summary>
        float SessionCard(SteamData s, List<Match> all, float x, float y, float w, float h, OverviewState st, Action changed, Action<Match> open)
        {
            var q = Session.For(s, all); int n = q.Ms.Count; float tw = w - 32; const float px = 13;
            string when = q.Ms[n - 1].Start.ToString("dddd d MMM"), len = (q.Length.TotalHours >= 1 ? (int)q.Length.TotalHours + " h " : "") + q.Length.Minutes + " min"; double d = q.Score - q.Before;
            var say = new List<string>();
            if (q.Earlier >= 5) say.Add(Math.Abs(d) < 3 ? "You played at your usual level (" + q.Before.ToString("0") + " impact over the matches before)." : "Your impact was " + Math.Abs(d).ToString("0") + (d > 0 ? " above" : " below") + " the " + q.Before.ToString("0") + " you averaged over the matches before." + (n < 4 ? " A few matches can do that by chance." : ""));
            if (q.Habit != null) say.Add("What came up most: " + Label(q.Habit.Key, false).ToLowerInvariant() + ", in " + q.Habit.Games + " of " + q.Habit.Of + " " + q.Habit.Where + ".");
            float need = 46 + 70 + say.Sum(t => Tall(t, tw, px) + 6) + 38; if (h == 0) return need;

            Panel(x, y, w, h); Header(x, y, w, "Last session", when);
            string[][] big = { new[] { q.W + "–" + q.L, n + (n == 1 ? " match" : " matches") }, new[] { Analysis.Grade(q.Score) + " " + q.Score.ToString("0"), "Avg grade" }, new[] { len, "Time in matches" } };
            for (int i = 0; i < 3; i++)
            {
                float cx = x + 16 + i * (tw / 3); Color c = i == 0 ? (q.W > q.L ? Theme.Win : q.W < q.L ? Theme.Loss : Theme.Ink) : i == 1 ? GradeColor(q.Score) : Theme.Ink;
                Text(big[i][0], cx, y + 68, Fit(big[i][0], 26, true, tw / 3 - 10), true, c); Text(big[i][1], cx, y + 95, 12.5f, false, Theme.Dim);
            }
            float ry = y + 116; foreach (var t in say) ry += Wrapped(t, x + 16, ry, tw, px, Theme.Soft) + 6;
            float ly = y + h - 22; var best = q.Best; var bp = s.Me(best);
            if (open != null) Link("Best match: " + Assets.Hero(bp.Hero) + ", " + Analysis.Grade(bp.Score) + " " + bp.Score.ToString("0") + "  →", x + 16, ly, () => open(best), null, -1, 12);
            if (st.Period != "session" && InPeriod(all, "session").Count < all.Count) Link("Only this session", x + w - 16, ly, () => { st.Period = "session"; changed(); }, "Shows every number on this page for these matches only.\nCopy image then shares just this session.", 1, 12);
            return h;
        }

        float FocusCard(SteamData s, List<Match> all, float x, float y, float w, float h, Action changed, Action<Match> open)
        {
            const float px = 13; float tw = w - 32; bool draw = h > 0;
            if (Focus.Key == "")
            {
                var recent = all.Take(20).ToList(); var top = Patterns.Find(recent, recent.Select(s.Me).ToList()).Where(q => !q.Good && q.Of >= 3).OrderByDescending(q => q.Games).Take(3).ToList();
                string intro = top.Count == 0 ? "Once a mistake shows up in a few matches, you can pick it here and the app will tell you after every match whether you avoided it."
                    : "Pick one mistake to work on. After every match the app tells you whether you avoided it.";
                float th = Tall(intro, tw, px); if (!draw) return 46 + 14 + th + 8 + top.Count * 32 + 10;
                Panel(x, y, w, h); Header(x, y, w, "Your focus", top.Count == 0 ? null : "from your last " + recent.Count + " matches"); Wrapped(intro, x + 16, y + 58, tw, px, Theme.Soft);
                float ry = y + 58 + th + 8;
                foreach (var q in top)
                {
                    var key = q.Key; HLine(x + 16, x + w - 16, ry, Theme.Line); string c = q.Games + " of " + q.Of; const string go = "Focus on this"; float gw = Width(go, 12.5f, true);
                    Text(Label(key, false), x + 16, ry + 16, 13.5f, true, Theme.Ink, -1, tw - gw - 80); Text(c, x + w - 32 - gw, ry + 16, 12.5f, false, Theme.Dim, 1);
                    Text(go, x + w - 16, ry + 16, 12.5f, true, Theme.Accent, 1); Hot(x, ry, w, 32, HeroReport.Advice(key, false)[0] + "\nTry: " + HeroReport.Advice(key, false)[1], () => { Focus.Set(key); changed(); }); ry += 32;
                }
                return h;
            }
            var res = Focus.Results(s, false); var old = Focus.Results(s, true); int hit = res.Count(r => r.CameUp), was = old.Count(r => r.CameUp); double now = res.Count == 0 ? 0 : hit / (double)res.Count, then = old.Count == 0 ? 0 : was / (double)old.Count;
            string before = old.Count == 0 ? "" : "It came up in " + was + " of the " + old.Count + (old.Count == 20 ? " matches" : old.Count == 1 ? " match" : " matches") + " before that.";
            string text = res.Count == 0 ? "No matches since you chose this. " + before + " Play one and this card says whether it happened again."
                : "Avoided in " + (res.Count - hit) + " of " + res.Count + (res.Count == 1 ? " match" : " matches") + " since " + Focus.Since.ToString("d MMM") + ". " + before
                + (res.Count < 5 ? "" : now <= then / 2 ? " That's working. Pick the next one when you're ready." : now >= then ? " No change yet: open one of the crossed matches and look at what happened just before." : " It's moving the right way.");
            string tip = "Try: " + HeroReport.Advice(Focus.Key, false)[1]; float a = Tall(tip, tw, px), b = Tall(text, tw, px), dots = res.Count == 0 ? 0 : 34;
            if (!draw) return 46 + 36 + a + 8 + dots + b + 12;
            Panel(x, y, w, h); Header(x, y, w, "Your focus"); Link("Choose another", x + w - 16, y + 26, () => { Focus.Set(""); changed(); }, "Clears this focus and suggests what to pick next.", 1, 12);
            Text(Label(Focus.Key, false), x + 16, y + 66, 16, true, Theme.Ink, -1, tw); Hot(x + 16, y + 52, tw, 28, HeroReport.Advice(Focus.Key, false)[0], null);
            float ty = y + 82; ty += Wrapped(tip, x + 16, ty, tw, px, Theme.Ink) + 8;
            float dx = x + 16; int fit = (int)(tw / 28);
            foreach (var r in res.Take(fit).Reverse())
            {
                var m = r.M; Color c = r.CameUp ? Theme.Loss : Theme.Win; Box(dx, ty, 22, 22, 11, Theme.Mix(Theme.Card, c, .25)); Mark(dx + 11, ty + 11, !r.CameUp, c);
                Hot(dx, ty, 24, 24, m.Start.ToString("ddd d MMM") + ", " + Assets.Hero(s.Me(m).Hero) + ": " + (r.CameUp ? "it came up. " + r.Detail : "avoided"), open == null ? (Action)null : () => open(m)); dx += 28;
            }
            Wrapped(text, x + 16, ty + dots, tw, px, Theme.Soft); return h;
        }
        /// <summary>A tick or a cross, so the result never rests on color alone.</summary>
        void Mark(float cx, float cy, bool tick, Color c)
        {
            using (var p = new Pen(c, 2.2f))
                if (tick) g.DrawLines(p, new[] { new PointF(cx - 4.5f, cy), new PointF(cx - 1.2f, cy + 3.4f), new PointF(cx + 4.8f, cy - 3.6f) });
                else { g.DrawLine(p, cx - 3.6f, cy - 3.6f, cx + 3.6f, cy + 3.6f); g.DrawLine(p, cx - 3.6f, cy + 3.6f, cx + 3.6f, cy - 3.6f); }
        }

        /// <summary>On a match played since the focus was chosen: whether the mistake came up.</summary>
        float FocusStrip(SteamData s, Match m, Player p, float y)
        {
            if (Still || p != s.Me(m)) return y; var r = Focus.Of(s, m); if (r == null) return y;
            const float H = 46; Card(y, H); Color c = r.CameUp ? Theme.Loss : Theme.Win;
            Text("Your focus", Pad + 16, y + H / 2, 13.5f, false, Theme.Dim); float x = Pad + 16 + Width("Your focus", 13.5f, false) + 14; string t = Label(Focus.Key, false); Text(t, x, y + H / 2, 13.5f, true, Theme.Ink); x += Width(t, 13.5f, true) + 12;
            x += Pill(r.CameUp ? "Came up" : "Avoided", x, y + H / 2, c, 12) + 12; string d = r.CameUp ? r.Detail : "Not in this match. Well done."; Text(d, x, y + H / 2, 12.5f, false, Theme.Dim, -1, W - Pad - 16 - x);
            Hot(Pad, y, W - 2 * Pad, H, (d + "\n" + HeroReport.Advice(Focus.Key, false)[0]).Trim(), null); return y + H + Theme.Gap;
        }

        /// <summary>This match next to your average on the same hero and mode, once there are three other games to average.</summary>
        float AgainstUsual(SteamData s, Match m, Player p, float y)
        {
            if (p != s.Me(m)) return y; int n; var l = HeroReport.Against(s, m, out n); if (l == null) return y;
            string hero = Assets.Hero(p.Hero); var up = l.Skip(1).Where(z => z.Verdict == 1).OrderByDescending(z => Math.Abs(Math.Log(Math.Max(.05, z.Rel)))).FirstOrDefault(); var down = l.Skip(1).Where(z => z.Verdict == -1).OrderByDescending(z => Math.Abs(Math.Log(Math.Max(.05, z.Rel)))).FirstOrDefault();
            double d = l[0].Mine - l[0].Lobby; string text = (Math.Abs(d) < 5 ? "About your usual level on " + hero + "." : d > 0 ? "Better than your usual " + hero + " game." : "Below your usual " + hero + " game.")
                + (up == null ? "" : " Most improved: " + up.Topic.ToLowerInvariant() + ".") + (down == null ? "" : " Furthest below: " + down.Topic.ToLowerInvariant() + ".");
            const float H = 156; float cw = (W - 2 * Pad) / (float)l.Count; Card(y, H); Header(Pad, y, W - 2 * Pad, "Against your usual " + hero, "Average of your " + n + " other " + ModeLabel(ModeKey(m)) + " games on " + hero);
            for (int i = 0; i < l.Count; i++)
            {
                var z = l[i]; float x = Pad + i * cw, tx = x + 16; Color c = z.Verdict == 1 ? Theme.Win : z.Verdict == -1 ? Theme.Loss : Theme.Dim;
                Text(z.Name, tx, y + 62, Fit(z.Name, 12, false, cw - 22), false, Theme.Dim); Text(z.Fmt(z.Mine), tx, y + 84, 22, true, Theme.Ink); string u = "usual " + z.Fmt(z.Lobby);
                if (z.Verdict != 0) Tri(tx, y + 107, 8, z.Mine > z.Lobby, c); Text(u, tx + (z.Verdict != 0 ? 13 : 0), y + 107, Fit(u, 12, z.Verdict != 0, cw - 34), z.Verdict != 0, c);
                Hot(x, y + 46, cw, 74, z.Name + ": " + z.Fmt(z.Mine) + " here, " + z.Fmt(z.Lobby) + " usually.\n" + z.Means, null);
            }
            float lw = OpenHero == null || Still ? 0 : Link("Your " + hero + " page  →", W - Pad - 16, y + H - 22, () => OpenHero(p.Hero), null, 1) + 20;
            Text(text, Pad + 16, y + H - 22, Fit(text, 13, false, W - 2 * Pad - 32 - lw), false, Theme.Soft); return y + H + Theme.Gap;
        }

        // ---- first start ----
        /// <summary>What to do when there are no matches yet.</summary>
        public float Welcome(bool steam, Action again, Action add)
        {
            const float H = 470; float y = Pad; var card = new RectangleF(Pad, y, W - 2 * Pad, H); Card(y, H); Rays(card, W / 2f, y + H + 40, 560, Theme.Accent, 40);
            Text(steam ? "Let's find your matches" : "Steam wasn't found on this PC", W / 2f, y + 72, 34, true, Theme.Ink, 0);
            Text(steam ? "Steam keeps a match's stats on your PC once you've looked at it in the game." : "The app reads the match files Steam saves. You can still add a match by its number.", W / 2f, y + 112, 14.5f, false, Theme.Soft, 0);
            string[][] steps = { new[] { "Open Deadlock", "Go to your profile and find your match history." }, new[] { "Click a match", "Its stats load, and Steam saves them. Click as many as you like." }, new[] { "Come back here", "Reports appear on their own when you return to this window." } }; float cw = 270, x = W / 2f - (3 * cw + 2 * 20) / 2;
            for (int i = 0; i < 3; i++, x += cw + 20)
            {
                Box(x, y + 158, cw, 170, R, Theme.Raised); Box(x + 20, y + 178, 34, 34, 17, Theme.Accent); Text((i + 1).ToString(), x + 37, y + 195, 16, true, Theme.OnAccent, 0);
                Text(steps[i][0], x + 20, y + 238, 17, true, Theme.Ink); Wrapped(steps[i][1], x + 20, y + 256, cw - 40, 13, Theme.Soft);
            }
            string a = "Check again", b = "Add a match by ID"; float aw = Width(a, 14, true) + 44, bw = Width(b, 14, true) + 44, bx = W / 2f - (aw + bw + 12) / 2, by = y + 368;
            Box(bx, by, aw, 44, Math.Min(12, R), Theme.Accent); Text(a, bx + aw / 2, by + 22, 14, true, Theme.OnAccent, 0); Hot(bx, by, aw, 44, null, again, 12); bx += aw + 12;
            Box(bx, by, bw, 44, Math.Min(12, R), Theme.Mix(Theme.Card, Theme.Ink, .22)); Text(b, bx + bw / 2, by + 22, 14, true, Theme.Ink, 0); Hot(bx, by, bw, 44, null, add, 12);
            return y + H + Pad;
        }

        // ---- guide ----
        /// <summary>A card of terms with an explanation beside each.</summary>
        float Terms(string title, IEnumerable<string[]> rows, float y, string note = null)
        {
            var l = rows.ToList(); float tx = Pad + 230, tw = W - Pad - 20 - tx; var hs = l.Select(q => Math.Max(20, Tall(q[1], tw, 13)) + 12).ToList(); float h = 46 + 12 + hs.Sum() + 2, ry = y + 58;
            Card(y, h); Header(Pad, y, W - 2 * Pad, title, note);
            for (int i = 0; i < l.Count; i++) { Text(l[i][0], Pad + 16, ry + 8, Fit(l[i][0], 13, true, 206), true, Theme.Ink); Wrapped(l[i][1], tx, ry, tw, 13, Theme.Soft); ry += hs[i]; }
            return y + h;
        }
        float GuidePage(float y)
        {
            y = Terms("Grades", new[]
            {
                new[] { "Impact", "One score for the whole match, built from damage, kills, staying alive, objectives, ally healing and, in Standard, souls. 50 is an average player in that lobby; twice the average in everything would be 100." },
                new[] { "Grade", "Impact as a letter: S from 72, A from 60, B from 48, C from 38, D below that. A B is a solid game." },
                new[] { "The lobby", "Everyone else in the same match. Comparing with them is fairer than a fixed target, because every match runs at its own pace." },
                new[] { "MVP, 2nd, 3rd", "Valve's own awards from the match file. They can disagree with the grade, because Valve weighs things differently." }
            }, y) + Theme.Gap;
            y = Terms("Numbers", new[]
            {
                new[] { "K / D / A", "Kills, deaths and assists. The ratio is kills plus assists for every death." },
                new[] { "Kill participation", "Share of your team's kills you got or helped with. 70% and up means you're there for most fights." },
                new[] { "Hero damage", "Damage to enemy heroes only, not troopers or objectives. Expect less on supports and tanks." },
                new[] { "Objective damage", "Damage to guardians, walkers, shrines, the mid boss and the Patron." },
                new[] { "Damage taken", "Neither good nor bad on its own. A tank should take more, but only while staying alive." },
                new[] { "Time dead", "Time spent waiting to respawn. The wait grows during a match, or during a round in Street Brawl, so late deaths cost the most." },
                new[] { "Souls and last hits", "Your income in Standard. Street Brawl gives everyone the same, so it isn't judged there." }
            }, y) + Theme.Gap;
            y = Terms("Timeline and fights", new[]
            {
                new[] { "Kill lead", "Your team's kills minus the enemy's. It shows who was winning fights, not who was winning the match." },
                new[] { "Fight", "Three or more deaths within 15 seconds of each other, and near each other on the big map. Won means more enemies died than teammates." },
                new[] { "Died first", "The first death often decides a fight, because the rest is played a player down." },
                new[] { "Rounds", "Street Brawl files don't say when a round started. The app works it out from when objectives fell and players shopped, so it can be a few seconds off." }
            }, y) + Theme.Gap;
            y = Terms("Highlights", new[]
            {
                new[] { "Double, triple kill", "Kills with no more than " + Highlights.Gap + " seconds from one to the next. Only your own count, not assists." },
                new[] { "Kills without dying", "A streak of " + Highlights.Long + " kills or more between two of your deaths." },
                new[] { "Beat the odds", "You got a kill and lived in a fight that began with more enemies than teammates near you." },
                new[] { "Team wipe", "Their whole team was dead at the same time, and at least one of the kills was yours." }
            }, y) + Theme.Gap;
            y = Terms("Aim and range", new[]
            {
                new[] { "Shots that hit heroes", "Of the shots you fired at enemy heroes, the share that hit. The game counts every pellet of a shotgun on its own." },
                new[] { "Headshots", "Of your hits on heroes, the share that were headshots." },
                new[] { "Accuracy", "Of all your shots, the share that hit anything, troopers and objectives included." },
                new[] { "A dash", "The game doesn't count the shots of some heroes. Distances and parries are there for everyone." },
                new[] { "Damage by distance", "How far apart you and the enemy were when damage landed, both ways. It shows at what distance you win." },
                new[] { "Full, reduced, least", "Inside a gun's range a hit does full damage; past it, less and less. Every gun has its own range." },
                new[] { "Parries", "A parry stops a melee attack and stuns the attacker. After a missed one you can't parry for a few seconds." }
            }, y) + Theme.Gap;
            y = Terms("Abilities", new[]
            {
                new[] { "Ability damage", "What your four abilities did to enemy heroes. Bullets, melee and items are counted on their own." },
                new[] { "Worth in kills", "Every enemy death is shared out by who did the damage in the fight that ended it. An ability that did a quarter of that damage gets a quarter of the kill, whoever had the last hit." },
                new[] { "Stopped by enemies", "The part of your ability damage that spirit resist, barriers and enemy abilities took off. The lobby loses about a third." },
                new[] { "Healed or absorbed", "Health your abilities gave back, to you and to teammates, and damage they kept away." },
                new[] { "Enemies held", "Seconds of stuns, roots, sleep, silence, disarming, tethers and fear, from abilities and items together. Two enemies at once count twice, and slows are left out." },
                new[] { "Strong, Low output", "At least 30% above, or 40% below, the middle result of the same ability in your other saved matches, whoever played it. A lobby that fought more counts for more, and an ability that never does much isn't judged." },
                new[] { "Not recorded", "Teleports, walls and most buffs leave no trace in the match file. That says nothing about how useful they were." }
            }, y) + Theme.Gap;
            y = Terms("Averages and comparisons", new[]
            {
                new[] { "Per minute", "Counted over the whole match, but in Street Brawl only over the rounds. Nobody can fight in the breaks between them, and updates change how long those are." },
                new[] { "Against your usual", "Your other saved matches on the same hero, in the same mode." },
                new[] { "Against everyone", "Every match of the last 30 days on the same hero, in the same mode and at any rank, from deadlock-api.com. Better than 75% means that three out of four results were below yours. Totals that grow with the length of a match, such as deaths, are left out." },
                new[] { "Someone left early", "The rest of that match was played a player short, so it stays out of your averages and personal bests unless you count it. Its own report still shows everything." },
                new[] { "Weekly recap", "Monday to Sunday. A match belongs to the day it began." }
            }, y) + Theme.Gap;
            y = Terms("Items", new[]
            {
                new[] { "Output", "Damage, healing and healing stopped that the game credits to the item. A dash means the game doesn't record its effect, not that the item is bad." },
                new[] { "Usual output", "The middle result of the same item in your other saved matches, whoever built it. Strong and Low output are judged against that." },
                new[] { "Power spike", "Your damage against the lobby in the stretch after getting an item, next to the stretch before." },
                new[] { "From the Broker", "Free items that come with an event, such as the holiday items of December 2026. They aren't counted as souls, and their timing isn't judged, because the game decides when they come. Each one has a random downside, but the match file doesn't say which." }
            }, y) + Theme.Gap;
            y = Terms("Macro", new[]
            {
                new[] { "Macro", "Where you are and when you fight, as opposed to aim and abilities. The app works it out from everyone's position in the match file, second by second." },
                new[] { "Macro grade", "The same letters as the impact grade, and 50 is again this lobby's average. It covers the numbers in your fights, being near the action, avoiding bad deaths, using an advantage and staying on the map." },
                new[] { "Fighting time", "Seconds when enemy heroes were hitting you, or when one within " + Macro.Close.ToString("0") + " m of you was being hit. A fight that goes on counts as a new one every " + Macro.Stretch + " seconds." },
                new[] { "2 v 3", "Living heroes within " + Macro.Reach.ToString("0") + " m of you, your side first. You count too, so 1 v 2 means you were alone against two." },
                new[] { "Bad death", "One that came down to where or when you fought: outnumbered, alone, already hurt, or after the numbers had turned. The rest were fair fights." },
                new[] { "Advantage", "Your team has more players alive than theirs. Respawns end it, so its value is what you take before then." },
                new[] { "Respawn wait", "In Standard it grows with the match, from under 10 seconds to well over a minute. In Street Brawl it starts over with each round: up to half a minute at first, close to a minute after 3:00, and more after 4:30." }
            }, y) + Theme.Gap;
            Func<string, string[]> about = k => { var a = HeroReport.Advice(k, false); return new[] { Label(k, false), a[0] + " Try: " + a[1] }; };
            y = Terms("Macro mistakes the app looks for, and what to try", new[] { "numbers", "lostfight", "regroup", "alone", "hurt", "firstdown", "late", "advantage", "deadobj" }.Select(about), y) + Theme.Gap;
            y = Terms("Other mistakes, and what to try", new[] { "damage", "kp", "deaths", "nemesis", "burst", "objectives", "antiheal", "resist", "quiet", "parry", "lane", "creeps", "camps", "souls", "deathloss", "unspent", "points" }.Select(about), y, "the last seven only in Standard") + 12;
            return y + Wrapped("The app compares numbers; it can't see why something happened. Treat every tip as a place to look, and trust the replay over the report.", Pad + 4, y, W - 2 * Pad - 8, 12.5f, Theme.Dim);
        }
    }
}
