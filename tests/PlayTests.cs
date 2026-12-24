using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>What a report says beyond the scoreboard, on made-up matches: aim and range, matches someone left, highlights, the comparison with everyone, and what is posted by itself.</summary>
    static partial class Tests
    {
        static void Play() { AimNumbers(); AimPages(); Leavers(); HighRules(); HighPages(); CrowdRules(); CrowdStore(); CrowdPages(); PostRules(); PostSends(); WeekPages(); ItemTexts(); }

        /// <summary>Items of an event have no name in the shop list yet, only a code. Some of the list's amounts have their unit twice, and some are about the enemy.</summary>
        static void ItemTexts()
        {
            Same(new[] { string.Join("|", new[] { "upgrade_yule_log", "upgrade_ghost_of_christmas_yet_to_come", "upgrade_to_all_a_good_night", "upgrade_santas_suit", "upgrade_attack_speed_1", "upgrade_x", "upgrade_", "Siphon Bullets", "" }.Select(Assets.Readable)) },
                "Yule Log|Ghost of Christmas Yet to Come|To All a Good Night|Santa's Suit|Attack Speed 1|X|upgrade_|Siphon Bullets|", "an item's code turned into its name");
            Ok(Assets.Readable(null) == null);
            Same(new[] { string.Join("|", new[] { "2mm", "-0.7m m", "4m m/s", "0.75mm", "12mm", "8%", "13s", "10 s", "1.9% DPS", "300", "-12%", "0m m", "0%", "0.0", "-0m", "0.15mm", "+2mm", "+.5", "asdasd", "", null }.Select(ItemStat.Amount)) }, "2m|-0.7m|4m/s|0.75m|12m|8%|13s|10 s|1.9% DPS|300|-12%|||||0.15m|+2m|+.5|||", "an item's amounts with one unit, and none of nothing");
            Func<string, bool, string> says = (l, b) => { var v = ItemStat.Read(l); return v == null ? "" : v.Say(b) + (v.Neg ? " (own)" : ""); };
            Same(new[] { string.Join("|", new[] { "Spirit Resist~+8%", "Move Speed~-24%~2", "Damage Penalty~-30%~2", "Damage Penalty~-12%~1~", "Max Health~-13%~1", "Cooldown Reduction~+18%~~", "Health Drain~50/s~1", "Label!~asdasd", "Move Speed~0m m", "Only a label", "" }.Select(l => says(l, false))) },
                "+8% Spirit Resist|Enemies: -24% Move Speed|Enemies: -30% Damage|-12% Damage (own)|-13% Max Health (own)|+18% Cooldown Reduction|50/s Health Drain (own)||||", "whose number it is, in words");
            Ok(says("Ability Range~+30%~~+25%", true) == "+25% Ability Range" && says("Ability Range~+30%~~+25%", false) == "+30% Ability Range" && says("Ability Range~+30%~~", true) == "+30% Ability Range", "Street Brawl has its own amount for some items");
            var hex = new ItemInfo(); hex.Stats.AddRange(new[] { "Move Speed~-0.5m~1", "Spirit Resist~-8%~2", "Bonus Health~+50", "Fire Rate~+9%" }.Select(ItemStat.Read));
            foreach (var x in new[] { Script.Standard(), Script.Brawl() })
            {
                var m = Match.Load(x.File()); m.Players[0].Items.Clear(); foreach (var n in new[] { "Greater Expansion", "Mystic Slow", "Glass Cannon" }) if (Assets.ByName(n) != null) m.Players[0].Items.Add(new ItemBuy { T = 60, Id = Assets.ByName(n).Id });
                foreach (var l in Items.For(Saves(100, m), m, m.Players[0]).Items)
                {
                    var two = l.Info.Stats.FirstOrDefault(z => z.Brawl.Length > 0); int price = l.Info.Stats.Count(z => z.Neg);
                    Ok((two == null || l.Pros.Contains(two.Say(m.Brawl)) && !l.Pros.Contains(two.Say(!m.Brawl)) && Items.Tip(l).Contains(two.Say(m.Brawl))) && l.Pros.Count(q => q.StartsWith("Enemies: ")) == Math.Min(1, l.Info.Stats.Count(z => z.Enemy))
                        && l.Cons.Count(q => q.EndsWith(" (built-in drawback)")) == price && l.Info.Stats.Where(z => z.Neg).All(z => l.Pros.All(q => !q.StartsWith(z.Value))), m.ModeName + ": the card of " + l.Info.Name + " says what is a bonus, what is a price and what enemies lose");
                }
            }
            Ok(hex.Shreds("Spirit Resist") && !hex.Gives("Spirit Resist") && !hex.Shreds("Move Speed") && !hex.Gives("Move Speed") && hex.Gives("Bonus Health", 1) && !hex.Gives("Fire Rate", 1) && hex.Gives("Fire Rate", 2), "bonuses, drawbacks and what enemies lose are told apart");
            var all = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("pack.zip"); if (all == null) return;
            using (var r = new StreamReader(new System.IO.Compression.ZipArchive(all).GetEntry("names.tsv").Open()))
            {
                var ids = r.ReadToEnd().Split('\n').Where(l => l.StartsWith("i\t")).Select(l => unchecked((int)uint.Parse(l.Split('\t')[1]))).ToList();
                Ok(ids.Count > 100 && ids.All(i => Assets.Item(i).Length > 0 && Assets.Item(i).IndexOf('_') < 0 && Assets.Info(i).Name == Assets.Item(i)), "no item shows its code");
                var gives = ids.SelectMany(i => Assets.Info(i).Stats).ToList(); Ok(gives.Count > 300 && gives.All(v => System.Text.RegularExpressions.Regex.IsMatch(v.Value, @"^[-+]?\d*[1-9.]") && !v.Value.Contains("mm") && !v.Value.Contains("m m")), "every amount on an item's card is something, with one unit");
                Ok(gives.All(v => !v.Enemy || v.Value[0] == '-' || v.Label == "Cooldown") && gives.Count(v => v.Enemy) > 20 && gives.Count(v => v.Neg) > 3, "what an item takes from enemies has a minus, unless it makes them wait longer");
                // the list as it is today, for the items that are still in it
                Func<string, string, bool, bool> whose = (item, label, enemy) => { var x = Assets.ByName(item); var v = x == null ? null : x.Stats.FirstOrDefault(z => z.Label == label && z.Value[0] == '-'); return v == null ? x == null || x.Stats.All(z => z.Label != label) : v.Enemy == enemy && v.Neg != enemy; };
                Ok(whose("Mystic Slow", "Move Speed", true) && whose("Mystic Slow", "Dash Distance", true) && whose("Inhibitor", "Damage Penalty", true) && whose("Spirit Sap", "Spirit Power", true) && whose("Suppressor", "Fire Rate", true) && whose("Healbane", "Incoming Healing", true)
                    && whose("Glass Cannon", "Max Health", false) && whose("Golden Goose Egg", "Damage Penalty", false) && whose("Weighted Shots", "Stamina Recovery", false), "a slow is the enemy's, a loss of health the buyer's");
            }
        }

        /// <summary>Everything a page writes, in the order it is drawn.</summary>
        static List<string> Words(Func<Canvas, float> draw, List<Hit> hits = null)
        {
            using (var bmp = new Bitmap(10, 10)) using (var g = Graphics.FromImage(bmp)) { var c = new Canvas(g) { Texts = new List<KeyValuePair<string, RectangleF>>() }; draw(c); if (hits != null) { hits.Clear(); hits.AddRange(c.Hits); } return c.Texts.Select(q => q.Key).ToList(); }
        }
        /// <summary>What a click on a piece of text does.</summary>
        static Hit On(Func<Canvas, float> draw, string text)
        {
            using (var bmp = new Bitmap(10, 10)) using (var g = Graphics.FromImage(bmp)) { var c = new Canvas(g) { Texts = new List<KeyValuePair<string, RectangleF>>() }; draw(c); var r = c.Texts.First(q => q.Key == text).Value; return c.Hits.Last(h => h.Click != null && h.R.Contains(r.X + r.Width / 2, r.Y + r.Height / 2)); }
        }
        static bool Any(List<string> words, string part) { return words.Any(w => w.Contains(part)); }
        /// <summary>These matches as if they were saved on this PC. you is the account that plays in them.</summary>
        static SteamData Saves(long you, params Match[] l)
        {
            var s = new SteamData(null, Path.Combine(Path.GetTempPath(), "dmr-nothing-here")) { MyAccounts = new List<long> { you } }; foreach (var m in l) s.Matches[m.Id] = m; return s;
        }
        static Player Shot(Player p, params long[] v) { p.Aim = new Aim(); v.CopyTo(p.Aim.V, 0); return p; }

        static void AimNumbers()
        {
            foreach (var x in new[] { Script.Standard(), Script.Brawl() })
            {
                var m = Match.Load(x.File()); Ok(m.Players.All(p => p.Aim != null && Enumerable.Range(0, Aim.Unspent).All(k => p.Aim.V[k] == x.Counted(p.Slot, k))), m.ModeName + ": shots, parries and distances are read by name, as they stood at the end");
                x.Uncounted = true; var old = Match.Load(x.File()); Ok(old.Players.All(p => p.Aim == null) && old.Players.Select(p => p.UnspentMinutes).SequenceEqual(m.Players.Select(p => p.UnspentMinutes)) && m.Players[0].UnspentMinutes > 0 == (m.Mode == 1), m.ModeName + ": a file without them still opens, and unspent souls don't depend on them");
            }
            Ok(Aim.Names.Length == Aim.UnspentPoints + 1 && Aim.Names[Aim.Unspent] == "Unspent Gold Minutes" && Aim.Names[Aim.UnspentPoints] == "Unspent AP Minutes" && Aim.Names.Distinct().Count() == Aim.Names.Length && Aim.Names[Aim.Parried] == "Parry Success" && Aim.Names[Aim.Full] == "Enemy Hero Falloff##No Falloff" && Aim.Names[Aim.Gun] == "Outgoing Bullet Dist##10" && Aim.Names[Aim.InSkill + 7] == "Incoming Ability Dist##Infinite", "each count has its place");

            Func<int, int, Player, Player> board = (hits, crits, p) => { Stat(p, St.HeroHit, hits); Stat(p, St.Crit, crits); return p; }; var a = board(40, 10, Shot(new Player(), 200, 50, 20, 400, 100, 3, 5));
            Ok(Aim.OnHeroes(a) == .25 && Aim.Heads(a) == .25 && Aim.Struck(a) == .25 && Aim.Tries(a) == 8, "rates from the counts");
            Ok(Aim.OnHeroes(Shot(new Player(), 39, 39)) == -1 && Aim.Struck(Shot(new Player(), 0, 0, 0, 99, 5)) == -1 && Aim.Heads(board(19, 5, new Player())) == -1, "a handful of shots says nothing"); Ok(Aim.OnHeroes(Shot(new Player(), 100, 130)) == 1, "pellets never make more than all of them");
            Ok(Aim.Heads(board(100, 0, Shot(new Player(), 300, 200, 60))) == -1 && Aim.Heads(board(100, 0, Shot(new Player(), 300, 200, 4))) == 0 && Aim.Heads(board(100, 0, new Player())) == 0, "a weapon whose headshots the scoreboard leaves out has no rate; aiming low has one of zero");
            var none = new Player(); Ok(Aim.OnHeroes(none) == -1 && Aim.Struck(none) == -1 && Aim.Distance(none) == -1 && Aim.Tries(none) == 0 && Aim.Mean(new[] { none }, Aim.OnHeroes) == -1 && Aim.Mean(new[] { none, a }, Aim.OnHeroes) == .25, "without counts there is no number, and averages skip it");
            var far = Shot(new Player()); far.Aim.V[Aim.Gun + 1] = 1000; far.Aim.V[Aim.Skill + 3] = 1000; Ok(Aim.Distance(far) == 25 && far.Aim.Fought && !Shot(new Player(), 200, 50).Aim.Fought, "average distance"); far.Aim.V[Aim.Gun + 5] = 1; far.Aim.V[Aim.Gun + 6] = 2; far.Aim.V[Aim.Gun + 7] = 4; Ok(far.Aim.At(Aim.Gun, 5) == 7 && far.Aim.At(Aim.Gun, 1) == 1000, "the far steps are one row");

            Func<double[], double[], string> say = (d, t) => Aim.Read(d, t, false);
            Same(new[] { say(new double[] { 1000, 6000, 2000, 500, 0, 0 }, new double[] { 5000, 3000, 1000, 0, 0, 0 }) }, "Most of your damage lands at 10 to 20 m, most of theirs within 10 m. You come out ahead at 10 to 20 m (6,000 dealt, 3,000 taken) and behind within 10 m (1,000 dealt, 5,000 taken). More distance suits you, at least in this match.", "distances in words");
            Ok(say(new double[] { 6000, 1000, 0, 0, 0, 0 }, new double[] { 3000, 5000, 0, 0, 0, 0 }).Contains("Getting closer suits you") && say(new double[] { 9000, 0, 0, 0, 0, 0 }, new double[] { 1000, 0, 0, 0, 0, 0 }).EndsWith("as you do at every distance.") && say(new double[] { 1000, 0, 0, 0, 0, 0 }, new double[] { 9000, 0, 0, 0, 0, 0 }).Contains("at every distance, which is normal")
                && say(new double[] { 0, 0, 0, 0, 0, 4000 }, new double[] { 0, 0, 0, 0, 0, 4100 }).EndsWith("You give about as much as you take at every distance.") && say(new double[] { 400, 0, 0, 0, 0, 0 }, new double[] { 9000, 0, 0, 0, 0, 0 }) == "", "closer, everywhere, nowhere, even, and too little to say");

            Func<int, int, string> parry = (hit, miss) => { var m = Made(1, 4, 1, 1); Shot(m.Players[0], 0, 0, 0, 0, 0, hit, miss); var t = Analysis.For(m, m.Players[0]).FirstOrDefault(q => q.Key == "parry"); return t == null ? "" : (t.Good ? "+" : "-") + t.Detail.Substring(0, t.Detail.IndexOf(" landed")); };
            Same(new[] { parry(3, 3), parry(2, 1), parry(1, 5), parry(0, 6), parry(1, 4), parry(2, 7), parry(3, 4) }, "+3 of 6  -Only 1 of 6 -None of 6   ", "a parry tip needs several tries and a clear result");
            var mm = Made(1, 4, 1, 1); Ok(!Patterns.Counts("parry", mm)); Shot(mm.Players[2]); Ok(Patterns.Counts("parry", mm), "a file without parries doesn't count as one where they went fine");
        }
        static void Ok(bool c) { Ok(c, "the same"); }

        static void AimPages()
        {
            // the hero page judges what follows from the gun next to other people with the same gun
            Func<int, int, int, int, List<Match>> make = (mine, lobby, same, counted) => Enumerable.Range(0, 6).Select(i => { var m = Made(500 + i, 4, i + 1, 2); foreach (var p in m.Players) Shot(p, 100, lobby); if (same > 0) { m.Players[3].Hero = 1; Shot(m.Players[3], 100, same); } Shot(m.Players[0], i < counted ? 100 : 0, mine); return m; }).ToList();
            Func<List<Match>, HeroStat> stat = l => HeroReport.For(Saves(100, l.ToArray()), l, 1).Stats.FirstOrDefault(x => x.Name == "Shots that hit heroes");
            var alone = stat(make(20, 40, 0, 6)); Ok(alone.Verdict == 4 && Math.Abs(alone.Mine - .2) < 1e-9 && Math.Abs(alone.Lobby - .4) < 1e-9, "nobody else on the hero: the hit rate is shown and not judged"); var usual = stat(make(20, 40, 20, 6)); Ok(usual.Verdict == 0 && Math.Abs(usual.Fair - 1) < .2, "half the lobby's rate is fine when the hero's other players have it too");
            Ok(stat(make(20, 40, 40, 6)).Verdict == -1 && stat(make(60, 40, 40, 6)).Verdict == 1, "and it is judged when they don't"); var some = stat(make(20, 40, 0, 3)); Ok(some != null && Math.Abs(some.Mine - .2) < 1e-9 && stat(make(20, 40, 0, 2)) == null, "matches without counts are skipped, and most of them without means no number at all");
            var bad = make(20, 40, 40, 6); Ok(HeroReport.For(Saves(100, bad.ToArray()), bad, 1).Lines.Any(q => q.Label == "Weakest at" && q.Text.EndsWith("% below other " + Assets.Hero(1) + " players.")), "the summary says who it was compared with");

            var x1 = Script.Brawl(); var file = x1.File(); var b = Match.Load(file); var s = Saves(101, b); var me = b.Players[0]; var hits = new List<Hit>(); var w = Words(c => c.Report(s, b, me, q => { }, Canvas.AimTab, q => { }), hits);
            foreach (string t in new[] { "Shots that hit heroes", "Where the damage happens", "Damage lost to distance", "Parries", "Aim in this lobby", "1 of 2", "44% / 33% / 22%" }) Ok(Any(w, t), "the aim page has " + t); Ok(hits.Count(h => h.Tip != null && h.Tip.EndsWith("click to see this match from their side")) == 8, "everyone in the lobby can be opened from it");
            Ok(Any(Words(c => c.Report(s, b, me, q => { }, 0, q => { })), "Full aim breakdown") && !Any(Words(c => c.Report(s, b, me, null)), "Full aim breakdown"), "the overview leads there, the shared picture doesn't");
            x1.Uncounted = true; var old = Match.Load(x1.File()); s = Saves(101, old); w = Words(c => c.Report(s, old, old.Players[0], q => { }, Canvas.AimTab, q => { })); Ok(Any(w, "has no shot statistics") && !Any(w, "Where the damage happens"), "a file without counts says so");
            foreach (var p in old.Players) p.Snaps.Clear(); w = Words(c => c.Report(s, old, old.Players[0], q => { }, 0, q => { })); Ok(!w.Contains("Aim & range") || w.Count(q => q == "Aim & range") == 1, "and with no shots at all there is only the tab");
            var many = Enumerable.Range(0, 6).Select(i => { var q = Script.Small(4, 3); q.Id = 7400 + i; q.Count(1, Aim.Parried, i).Count(1, Aim.Missed, 1); return Match.Load(q.File()); }).ToArray(); s = Saves(101, many); w = Words(c => c.Overview(s, new OverviewState(), () => { }, q => { })); Ok(Any(w, "Your aim") && w.Contains("15 of 21 tries") && w.Contains("Where the damage happens"), "aim over several matches on the home page");
            Ok(Records.All(s, many.ToList()).Any(q => q.Label == "Most parries landed" && q.Value == 5) && Records.All(s, many.ToList()).Any(q => q.Label == "Best headshot rate"), "and in the personal bests"); w = Words(c => c.Report(s, many[2], many[2].Players[0], q => { }, Canvas.AimTab, q => { })); Ok(Any(w, "Your usual on " + Assets.Hero(many[2].Players[0].Hero)), "your usual on the hero");
        }

        /// <summary>Matches someone left: who counts as a leaver, what they are kept out of, and what the pages say.</summary>
        static void Leavers()
        {
            bool count = Uneven.Count, demo = Program.Demo; var changed = Uneven.Changed; string key = Focus.Key; var since = Focus.Since; int saves = 0; Program.Demo = false; Uneven.Count = false; Uneven.Changed = () => saves++;
            try
            {
                Func<int, long, Match> at = (slot, t) => Match.Load(Script.Small(4, 3).Quit(slot, t).File()); Func<long, int> late = t => { var x = new Script(1, 3, 2400, 0) { Id = 7301 }.Quit(2, t); return Match.Load(x.File()).Leavers.Count; };
                Ok(at(5, 0).Leavers.Count == 0 && at(5, 640).Leavers.Count == 0 && at(5, 639).Leavers.Single().Slot == 5 && at(5, 639).Players[4].Left == 639, "leaving in the last minute changes nothing"); Ok(late(2280) == 0 && late(2279) == 1 && late(5000000000) == 0 && late(-3) == 0, "in a long match it's the last twentieth, and nonsense is ignored");

                var ms = Enumerable.Range(1, 8).Select(i => Made(i, 4, i, i == 3 ? 20 : i)).ToArray(); ms[2].Players[2].Left = 300; ms[2].Players[0].Score = 90; var s = Saves(100, ms); var me = ms[2].Players[0]; int n; var st = new OverviewState();
                foreach (var m in ms) foreach (var p in m.Players) { Shot(p, 100, 30); Stat(p, St.Damage, 1000); }
                Ok(Canvas.Mine(s, st).Count == 7 && !Canvas.Mine(s, st).Contains(ms[2]) && Records.All(s, Canvas.Mine(s, st)).First(b => b.Label == "Most kills").Value == 8, "a match someone left stays out of averages and bests"); Ok(Records.Set(s, ms[2]).Count == 0 && Records.Set(s, ms[7]).Any(b => b.Label == "Most kills" && b.Was == 7), "it sets no record, and doesn't stand in the way of one");
                HeroReport.Against(s, ms[0], out n); Ok(n == 6 && Aim.Others(s, ms[0], ms[0].Players[0]).Count == 6, "nor does it count as your usual"); HeroReport.Against(s, ms[2], out n); Ok(n == 7, "but it can be compared with it"); Focus.Key = "kp"; Focus.Since = new DateTime(2025, 1, 1); Ok(Focus.Of(s, ms[2]) == null && Focus.Of(s, ms[3]) != null, "your focus isn't judged in it");

                var hits = new List<Hit>(); int redraws = 0; Func<List<string>> home = () => Words(c => c.Overview(s, st, () => redraws++, q => { }), hits); Func<string, Hit> link = tip => hits.FirstOrDefault(h => h.Click != null && h.Tip != null && h.Tip.StartsWith(tip));
                foreach (int page in new[] { 0, 1, 2, 3 }) { st.Page = page; Ok(home().Contains("1 match that someone left early isn't counted here."), "page " + page + " says what is left out"); } st.Page = Canvas.GuidePageIndex; Ok(!Any(home(), "left early isn't")); st.Page = 0; home();
                link("The rest of such a match").Click(); Ok(Uneven.Count && saves == 1 && redraws == 1 && Canvas.Mine(s, st).Count == 8 && home().Contains("Includes 1 match that someone left early.") && Records.Set(s, ms[2]).Count == 0 && Focus.Of(s, ms[2]) != null, "one click counts it after all");
                Func<Match, Player, List<string>> report = (m, p) => Words(c => c.Report(s, m, p, q => { }, 0, q => { }), hits); string enemy = Assets.Hero(ms[2].Players[2].Hero); var w = report(ms[2], me); Ok(w.Contains(enemy + " left at 5:00") && w.Contains("The enemy team played the last 5:00 a player short.") && w.Contains("Counted in your averages") && w.Contains("left 5:00"), "the match says who left and when");
                link("This goes for every match").Click(); Ok(!Uneven.Count && saves == 2 && report(ms[2], me).Contains("Not in your averages") && !Any(report(ms[3], ms[3].Players[0]), "in your averages"), "and has the same switch"); Ok(Any(Words(c => c.Report(s, ms[2], me, null)), "left at 5:00") && Any(Words(c => c.Report(s, ms[2], me, q => { }, 1, q => { })), "Left at 5:00") && Any(Words(c => c.Report(s, ms[2], me, q => { }, Canvas.TimelineTab, q => { })), enemy + " left") == ms[2].Players.Any(p => p.Deaths.Count > 0), "so do the picture and the scoreboard");
                me.Left = 200; w = report(ms[2], me); Ok(w.Contains("2 players left early") && w.Contains("You at 3:20, " + enemy + " (the enemy team) at 5:00."), "several of them"); ms[2].Players[2].Left = 0; Ok(report(ms[2], me).Contains("You left at 3:20") && Discord.Summary(s, ms[2], me).Contains(" · left at 3:20"), "you left yourself"); me.Left = 0;
                ms[2].Players[1].Left = 300; s.Names[101] = "Pal"; Ok(report(ms[2], me).Contains("Pal left at 5:00") && report(ms[2], me).Contains("Your team played the last 5:00 a player short.") && Discord.Summary(s, ms[2], me).Contains(" · a teammate left at 5:00") && Discord.Summary(s, ms[2], ms[2].Players[2]).Contains(" · an enemy left at 5:00"), "a friend left"); Ok(s.Fits(ms[2], "left") && !s.Fits(ms[3], "left"), "the search finds these matches");
                foreach (var m in ms) m.Players[1].Left = 100; Ok(Canvas.Mine(s, st).Count == 8 && Any(home(), "Someone left every match here early"), "when every match is like that, they count"); s.MyAccounts = new List<long> { 9 }; Ok(!Any(Words(c => c.Report(s, ms[2], me, q => { }, 0, q => { })), "your averages") && Any(Words(c => c.Report(s, ms[2], me, q => { }, 0, q => { })), "Team 1 played the last"), "a match without you has no averages to be in");

                // a teammate leaves at 3:25: whatever happens to the numbers after that isn't the player's doing
                Func<Script, List<Note>> notes = x => { var m = Match.Load(x.File()); return Coach.Notes(m, m.Players[0]).Where(q => !q.Good).ToList(); }; Func<bool, List<Note>> short1 = says =>
                {
                    var x = new Script(1, 4, 900, 1) { Id = 7302 }; foreach (int t in new[] { 300, 450, 600 }) { foreach (int e in new[] { 1, 5, 6 }) x.Stand(e, t, t + 30, -3000 + 60 * e, 500, Script.Hero); x.Die(1, t + 30, 5, 20); } return notes(says ? x.Quit(4, 205) : x.Leave(4, 205));
                };
                Same(short1(false).Select(q => q.Key).OrderBy(q => q), "lostfight numbers", "three deaths against more players"); Same(short1(true).Select(q => q.Key), "", "but not once a teammate has left: the coach doesn't blame you for being a player short");
                var gone = Script.Standard().Quit(4, 205); var gm = Match.Load(gone.File()); s = Saves(101, gm); Ok(Any(Words(c => c.Report(s, gm, gm.Players[0], q => { }, Canvas.MacroTab, q => { })), "left at 3:25, so your team was a player short from then on") && !Any(Words(c => c.Report(s, gm, gm.Players[4], q => { }, Canvas.MacroTab, q => { })), "a player short from then on"), "and says so under the numbers");
                var it = Match.Load(Script.Small(4, 3).Quit(1, 300).File()); it.Players[0].Items.Add(new ItemBuy { T = 100, Id = Assets.ByName("Healbane").Id }); var held = Items.For(Saves(101, it), it, it.Players[0]).Items; Ok(held.Count == 1 && held[0].Held == 130, "an item is only in use until its owner leaves, and not in the break from 3:20 to 4:30");
            }
            finally { Uneven.Count = count; Uneven.Changed = changed; Program.Demo = demo; Focus.Key = key; Focus.Since = since; }
        }
    }
}
