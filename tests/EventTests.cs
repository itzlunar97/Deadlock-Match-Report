using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DeadlockReport
{
    /// <summary>
    /// What the game's Christmas update of December 2026 brought, on made-up matches: free items from the Broker, items that swap places,
    /// longer breaks in Street Brawl and new sources of souls.
    /// </summary>
    static partial class Tests
    {
        const int FromBroker = 385, FromItem = 257;      // how the game marks these two
        static long eventId = 9000;
        static Match New(Script x) { x.Id = eventId++; return Match.Load(x.File()); }
        static void Events() { FreeItems(); FreeRecord(); Swapped(); RoundTimes(); PlayTime(); SoulSources(); EventItems(); }

        /// <summary>A free item cost no souls, and nobody chose when to get it, so neither counts against the player or for them.</summary>
        static void FreeItems()
        {
            var a = Assets.ByName("Healbane"); var b = Assets.ByName("Glass Cannon"); var c = Assets.ByName("Mystic Slow"); if (a == null || b == null || c == null) return;
            foreach (int mode in new[] { 1, 4 })
            {
                var m = New(Script.Small(mode, 3).Buy(1, 150, a.Id).Buy(1, 160, b.Id, mark: FromBroker).Buy(1, 170, c.Id, mark: FromItem).Buy(2, 150, a.Id, mark: 3).Buy(2, 160, b.Id, mark: FromBroker)
                    .Did(1, Mx.Damage, a.Class, 4, 4000, 200).Did(2, Mx.Damage, a.Class, 4, 900, 200).Did(1, Mx.Damage, b.Class, 4, 500, 200).Did(2, Mx.Damage, b.Class, 4, 3000, 200));
                var me = m.Players[0]; var s = Saves(101, m); var r = Items.For(s, m, me); string n = m.ModeName + ": ";
                Same(me.Items.Select(i => (i.Broker ? "broker" : i.Free ? "free" : "bought") + ":" + Items.Paid(i)), "bought:" + a.Cost + " broker:0 free:0", n + "what was paid"); Ok(!m.Players[1].Items[0].Free && Items.Paid(m.Players[1].Items[0]) == a.Cost, n + "an enhanced item was bought too");
                Same(new[] { string.Join("|", me.Items.Select(i => Items.Got(me, i))) }, "Bought at 2:30|Free from the Broker at 2:40|Free at 2:50", n + "how each one came");
                Ok(r.Items.Count == 3 && r.Souls.Sum() == a.Cost && r.Souls[a.SlotIndex] == a.Cost && Near(r.Lobby[a.SlotIndex], .2), n + "only souls that were spent are counted, for the lobby as well");
                string ally = Assets.Hero(m.Players[1].Hero); Ok(r.Items.All(l => l.PerK > 0 == !l.Free), n + "no output per soul for something free");
                Ok(r.Items[0].Pros.Contains("Got more from it than " + ally + " who built it here") && r.Items[1].Cons.Contains("Got less from it than " + ally + " who got it here"), n + "next to others with the same item");
                var sold = New(Script.Small(mode, 3).Buy(1, 100, a.Id, sold: 300).Buy(1, 110, b.Id, sold: 300, mark: FromBroker).Buy(1, 120, c.Id)); var sr = Items.For(Saves(101, sold), sold, sold.Players[0]);
                Ok(sr.Items.Count == 1 && sr.Sold == 1 && sr.LostToSales == a.Cost / 2, n + "a free item that made way for another one lost nothing");

                // the same item five times: four times bought at 1:00, and once late
                Func<int, int, string> says = (mark, t) =>
                {
                    var ms = Enumerable.Range(0, 5).Select(k => New(Script.Small(mode, 3).Buy(1, k == 0 ? t : 60, a.Id, mark: k == 0 ? mark : 1).Did(1, Mx.HealPrevented, a.Class, 4, 500, k == 0 ? t : 60))).ToArray();
                    var l = Items.For(Saves(101, ms), ms[0], ms[0].Players[0]).Items.Single(); return string.Join("|", l.Pros.Concat(l.Cons).Concat(new[] { l.Tag, Items.Tip(l) }));
                };
                Ok(says(1, 420).Contains("Bought 6:00 later than usual (1:00)") && !says(FromBroker, 420).Contains("later than usual"), n + "the Broker decides when it comes, so it's never late");
                Ok(says(1, 670).Contains("Bought with 0:30" + (mode == 4 ? " of play" : "") + " left") && says(1, 670).Contains("Late buy") && !says(FromBroker, 670).Contains(" left") && says(FromBroker, 670).Contains("Came late"), n + "nor is it a bad buy at the end");
                Ok(says(1, 100).Contains(Analysis.N(a.Cost) + " souls") && !says(FromBroker, 100).Contains(Analysis.N(a.Cost) + " souls") && says(FromBroker, 100).Contains("each has a random downside") && !says(1, 100).Contains("random downside"), n + "what hovering it says");

                var hits = new List<Hit>(); Func<string, bool> tip = t => hits.Any(h => (h.Tip ?? "").Contains(t)); var w = Words(k => k.Report(s, m, me, q => { }, Canvas.BuildTab, q => { }), hits); string card = string.Join("\n", w), first = string.Join(" ", b.Desc.Split(' ').Take(3));
                Ok(card.Contains("free from the Broker at 2:40") && card.Contains("free at 2:50") && card.Contains(Analysis.N(a.Cost) + " souls  ·  bought 2:30") && !card.Contains(Analysis.N(b.Cost) + " souls  ·"), n + "the cards say so"); Ok(b.Desc == "" || card.Contains(first) && !card.Contains(string.Join(" ", a.Desc.Split(' ').Take(4))), n + "and what a free item does");
                Ok(card.Contains(Analysis.N(a.Cost) + "  +  2 free") && tip("aren't in these numbers") && card.Contains("After getting") && card.Contains("After buying"), n + "the souls in the build leave them out");
                Words(k => k.Report(s, m, me, q => { }, Canvas.TimelineTab, q => { }), hits); Ok(tip("Free from the Broker at 2:40") && tip("Free at 2:50") && tip("Bought at 2:30"), n + "hovering an item on the timeline");
                Words(k => k.Report(s, m, me, q => { }), hits); Ok(tip("Free from the Broker at 2:40") && tip("Free at 2:50") && tip("Bought at 2:30"), n + "and in the final build of the picture to share");
                var none = Words(k => k.Report(s, m, m.Players[2], q => { }, Canvas.BuildTab, q => { }), hits); Ok(!Any(none, " free") && !tip("Broker"), n + "a build without free items doesn't mention them");
            }
        }

        /// <summary>The Broker's items in the tables over many matches.</summary>
        static void FreeRecord()
        {
            var a = Assets.ByName("Healbane"); var b = Assets.ByName("Mystic Slow"); if (a == null || b == null) return;
            var ms = Enumerable.Range(0, 4).Select(k => New(Script.Small(4, 3).Buy(1, 100, a.Id).Buy(1, 200, b.Id, mark: FromBroker))).ToArray(); var s = Saves(101, ms); var rec = Items.Record(s, q => true);
            Ok(rec.Count == 2 && !rec.Single(x => x.Info == a).Broker && rec.Single(x => x.Info == b).Broker && rec.All(x => x.Games == 4), "an item's record knows it was free");
            var hits = new List<Hit>(); var tips = new List<string>(); foreach (int page in new[] { 0, 1, 2, 3 }) { int k = page; Words(c => c.Overview(s, new OverviewState { Page = k, Hero = k == 1 ? ms[0].Players[0].Hero : 0 }, () => { }, q => { }), hits); tips.AddRange(hits.Select(h => h.Tip ?? "")); }
            Ok(tips.Any(t => t.StartsWith(b.Name) && t.Contains("rom the Broker at 3:20")) && tips.Any(t => t.StartsWith(a.Name) && t.Contains("Bought at 1:40")) && !tips.Any(t => t.StartsWith(b.Name) && t.Contains("Bought at")), "and so do the home and hero pages");
        }

        /// <summary>
        /// A White Elephant takes an item from slot 1 for 30 seconds, and later another one, which is still away when the match ends. The file then has the moment
        /// of the swap back as the time the first item and the elephant were bought. Any item can play the elephant here: only its mark matters.
        /// </summary>
        static void Swapped()
        {
            var a = Assets.ByName("Healbane"); var b = Assets.ByName("Mystic Slow"); var c = Assets.ByName("Glass Cannon"); var e = Assets.ByName("Greater Expansion"); var gift = Assets.ByClass("upgrade_white_elephant_gift"); if (a == null || b == null || c == null || e == null) return;
            var x = Script.Small(4, 3).Buy(1, 330, a.Id, first: 100).Buy(1, 150, b.Id).Buy(1, 200, c.Id, sold: 600);
            x.Buy(4, 120, b.Id).Buy(4, 330, e.Id, sold: 600, mark: FromBroker, first: 250).Buy(4, 300, a.Id, sold: 330, mark: FromItem).Buy(4, 600, c.Id, mark: FromItem);
            if (gift != null) x.Buy(1, 300, gift.Id, sold: 330).Buy(1, 600, gift.Id); x.Buy(2, 400, b.Id, first: 100).Buy(2, 200, c.Id); var m = New(x); var me = m.Players[0]; var thief = m.Players[3]; var s = Saves(101, m); Func<Player, ItemInfo, ItemBuy> of = (p, i) => p.Items.Last(q => q.Id == i.Id);
            Same(new[] { string.Join("|", me.Items.Where(i => Assets.Info(i.Id) != gift).Select(i => Items.Got(me, i) + (i.Back ? " back" : "") + (i.Sold > 0 ? " sold" : ""))) }, "Bought before 2:30 back|Bought at 2:30|Bought at 3:20", "an item that came back keeps its place in the build, and one that's still away wasn't sold");
            Same(new[] { string.Join("|", thief.Items.Select(i => Items.Got(thief, i) + (i.Sold > 0 ? " sold" : ""))) }, "Bought at 2:00|Free from the Broker before 5:00 sold|Free at 5:00 sold|Came from " + e.Name + " at 10:00", "the other side of it");
            Ok(m.Players[1].Items[0].T == 400 && !m.Players[1].Items[0].Back, "items nobody took keep their times, even in an odd order");
            if (gift != null) Ok(of(me, gift).Free && !of(me, gift).Broker && Items.Paid(of(me, gift)) == 0, "what they left behind isn't a purchase");
            var r = Items.For(s, m, me); Ok(r.Items.Count(l => !l.Free) == 3 && r.Souls.Sum() == a.Cost + b.Cost + c.Cost && r.Sold == 0 && r.LostToSales == 0, "nothing is missing from your build, and nothing counts as sold");
            r = Items.For(s, m, thief); Ok(r.Items.Count == 2 && r.Souls.Sum() == b.Cost && r.Sold == 0, "and what they took wasn't paid for by them"); string page = string.Join("\n", Words(k => k.Report(s, m, me, q => { }, Canvas.BuildTab, q => { }))); Ok(page.Contains("bought before 2:30") && page.Contains("bought 3:20"), "the card says about when it was bought");
            // without a swap nothing is touched, even if both teams have the same items and one is sold as the other is bought
            m = New(Script.Small(4, 3).Buy(1, 100, a.Id, sold: 300).Buy(1, 300, b.Id).Buy(4, 300, a.Id).Buy(4, 310, b.Id, mark: FromBroker, sold: 400).Buy(4, 400, c.Id)); Ok(m.Players.All(p => p.Items.All(i => !i.Back)) && m.Players[0].Items[0].Sold == 300 && m.Players[0].Items[0].T == 100, "ordinary sales stay as they are");
        }

        /// <summary>Rounds of Street Brawl are found from what fell and who shopped, however long the breaks between them are.</summary>
        static void RoundTimes()
        {
            var item = Assets.ByName("Healbane"); if (item == null) return; Func<int[], int[], Match> game = (len, won) => { var g = Made(eventId++, 4, 1, 0); for (int i = 0; i < len.Length; i++) g.Rounds.Add(new Round { Dur = len[i], Winner = won[i] }); return g; };
            Action<Match, int, int> fell = (g, t, team) => { g.Objectives.Add(new Objective { T = t, Id = 1, Team = team }); g.Objectives.Add(new Objective { T = t + 3, Id = 1, Team = 1 - team }); }; Action<Match, int[]> shop = (g, at) => { foreach (int t in at) g.Players[t % 4].Items.Add(new ItemBuy { T = t, Id = item.Id }); };
            Action<Match, int> pick = (g, t) => g.Players[t % 4].Items.Add(new ItemBuy { T = t, Id = item.Id, Free = true, Broker = true }); Func<Match, string> says = g => Line(Story.Rounds(g).Select(q => q.A + "-" + q.B));

            // 80-200, 294-384, 454-600: breaks of 94 and 70 seconds
            var m = game(new[] { 120, 90, 146 }, new[] { 0, 1, 0 }); fell(m, 200, 1); fell(m, 384, 0); fell(m, 600, 1); Ok(says(m) == "80-200 294-384 454-600", "breaks as long as the game has them now: " + says(m));
            shop(m, new[] { 10, 30, 50, 70, 206, 220, 240, 262, 280, 390, 410, 430, 450 }); Ok(says(m) == "80-200 294-384 454-600", "with people shopping: " + says(m));
            // the same without the second round's fall: the first round's is older, and shopping starts 6 seconds after the round
            m.Objectives.RemoveAll(o => o.T == 384 || o.T == 387); Ok(says(m) == "79-199 295-385 454-600" || says(m) == "80-200 295-385 454-600", "a fall the file doesn't have: " + says(m));
            // free items out of others, and those that came back, may turn up in the middle of a round
            m.Players[0].Items.Add(new ItemBuy { T = 340, Id = item.Id, Free = true }); m.Players[1].Items.Add(new ItemBuy { T = 350, Id = item.Id, Back = true }); Ok(says(m).EndsWith("295-385 454-600"), "items that weren't bought say nothing about breaks: " + says(m));
            m = game(new[] { 45, 120 }, new[] { 1, 0 }); shop(m, new[] { 5, 20, 45, 60, 62, 78, 140, 160, 180, 200 }); m.Dur = 330; pick(m, 105); Ok(says(m) == "90-135 210-330", "a Broker's item picked 15 seconds into a short round doesn't join two breaks: " + says(m));
            m = game(new[] { 100, 100 }, new[] { 1, 0 }); Ok(says(m) == "" + "100-200 500-600" || Story.Rounds(m).Count == 2 && Story.Rounds(m)[0].A >= 0 && Story.Rounds(m)[0].B <= Story.Rounds(m)[1].A, "nothing to go by: " + says(m)); Ok(Story.Rounds(Made(eventId++, 4, 1, 0)).Count == 0, "no rounds in the file");

            // objectives a match doesn't use are cleared away as it starts, sometimes a few seconds late. Nobody took those
            var b = Match.Load(Script.Brawl().File()); var late = Match.Load(Script.Brawl().Fell(8, 5, 0).Fell(8, 7, 0).Fell(8, 7, 1).File()); Func<Match, string> marks = g => Line(Story.Marks(g, 0).Select(k => k.T + (k.For ? "+" : "-") + k.Name.Replace(' ', '_')));
            Ok(b.Objectives.Count + 3 == late.Objectives.Count && marks(b) == marks(late) && marks(b).Length > 0 && late.Players.All(p => p.Macro.Score == b.Players.First(q => q.Slot == p.Slot).Macro.Score), "what is cleared away at the start wasn't taken: " + marks(late));

            // many made-up matches: breaks as they were, as they are, and longer than ever
            foreach (var gap in new[] { new[] { 32, 56 }, new[] { 51, 104 }, new[] { 120, 170 } }) foreach (int lost in new[] { 0, 15 })
            {
                var rnd = new Random(gap[0] + lost); int rounds = 0, worst = 0;
                for (int g = 0; g < 400; g++)
                {
                    m = game(new int[0], new int[0]); int t = 0, count = rnd.Next(2, 6); var truth = new List<int>();
                    for (int i = 0; i < count; i++)
                    {
                        int from = t + rnd.Next(gap[0], gap[1]), len = rnd.Next(40, 240), won = rnd.Next(2); for (int at = t + rnd.Next(5, 9); at <= from; at += rnd.Next(1, 25)) if (rnd.Next(4) > 0) shop(m, new[] { at }); else pick(m, at);
                        if (rnd.Next(5) == 0) pick(m, from + rnd.Next(1, 18));
                        t = from + len; truth.Add(t); m.Rounds.Add(new Round { Dur = len, Winner = won }); if (i == count - 1 || rnd.Next(100) >= lost) fell(m, t, 1 - won); else m.Objectives.Add(new Objective { T = t + 3, Id = 1, Team = won });
                    }
                    m.Dur = t; var r = Story.Rounds(m); for (int i = 0; i < count; i++) { rounds++; worst = Math.Max(worst, Math.Abs(r[i].B - truth[i])); }
                }
                Ok(worst <= (lost == 0 ? 0 : 3), "breaks of " + gap[0] + " to " + gap[1] + " seconds with " + lost + "% of the falls missing: " + rounds + " rounds, the worst " + worst + " s off");
            }
        }

        /// <summary>What's per minute counts the rounds only. So the same three rounds say the same with breaks of 50 seconds and with breaks of 95.</summary>
        static void PlayTime()
        {
            var item = Assets.ByName("Healbane"); if (item == null) return;
            Func<int, Match> game = gap =>
            {
                int a = gap, b = a + 120, c = b + gap, d = c + 90, e = d + gap, f = e + 150; var x = new Script(4, 4, f, 0).Round(120, 0).Round(90, 1).Round(150, 0).Fell(b, 1, 1).Fell(d, 1, 0).Fell(f, 1, 1).Buy(1, b + 10, item.Id).Did(1, Mx.HealPrevented, item.Class, 5, 3000, b + 10, f);
                foreach (int foe in new[] { 5, 6 }) x.Did(1, Mx.Damage, x.Of(1, 0), foe, 1200, a, f); x.Die(5, f - 5, 1, 5).Die(1, b - 5, 5, 20); var g = New(x);
                foreach (var p in g.Players) { var v = p.Snaps.Last().V; v[St.Damage] = 1000 * (5 + p.Slot); v[St.Boss] = 300 * p.Slot; v[St.Taken] = 9000; v[St.Healing] = 700; } return g;
            };
            var ms = new[] { 50, 95, 50, 60, 70, 80 }.Select(game).ToArray(); var near = ms[0]; var far = ms[1]; var s = Saves(101, ms); Player p1 = near.Players[0], p2 = far.Players[0];
            Ok(near.Dur == 510 && far.Dur == 645 && ms.All(m => m.Play == 360 && m.Played(0, m.Dur) == 360), "360 seconds of play, whatever the breaks"); Same(new[] { far.Played(95, 215), far.Played(100, 215), far.Played(215, 310), far.Played(200, 320), far.Played(400, 300), far.Played(-50, 9999) }, "120 115 0 25 0 360", "and between two moments");
            var std = New(Script.Small(1, 3)); Ok(std.Play == std.Dur && std.Played(100, 400) == 300, "all of it in Standard"); var odd = Made(eventId++, 4, 1, 0); odd.Rounds.Add(new Round { Dur = Match.Longest }); odd.Rounds.Add(new Round { Dur = Match.Longest }); Ok(odd.Play == odd.Dur && odd.Played(0, odd.Dur) <= odd.Dur, "never more than the match");

            Func<Match, Player, ItemLine> held = (m, p) => Items.For(s, m, p).Items.Single(); ItemLine i1 = held(near, p1), i2 = held(far, p2); Ok(i1.Held == 240 && i2.Held == 240 && i1.PerMin == 750 && i2.PerMin == 750 && i2.Usual == 750 && i2.Tag == "Typical", "an item's output: " + i1.PerMin + " and " + i2.PerMin + ", usually " + i2.Usual);
            Skill k1 = Skills.For(s, near, p1).Four[0], k2 = Skills.For(s, far, p2).Four[0]; Ok(k1.Held == 360 && k2.Held == 360 && k1.PerMin == 400 && k2.PerMin == 400 && Near(k2.Usual, 400) && k2.Tag == "Typical", "an ability's: " + k1.PerMin + " and " + k2.PerMin + ", usually " + k2.Usual); Ok(Near(Skills.Cut(far).Sum(c => c.Mins), 6), "the stretches of a match add up to its play");
            int others; var usual = HeroReport.Against(s, far, out others); Ok(others == 5 && usual.Count > 3 && usual.All(u => u.Verdict == 0 && Near(u.Mine, u.Lobby)) && Near(usual.Single(u => u.Name == "Hero damage / min").Mine, 1000) && Near(usual.Single(u => u.Name == "Deaths / 10 min").Mine, 10 / 6.0), "the same match with longer breaks is your usual one: " + string.Join(", ", usual.Select(u => u.Name + " " + u.Fmt(u.Mine) + " / " + u.Fmt(u.Lobby))));
            Ok(Near(Records.All(s, ms.ToList()).Single(b => b.Label == "Most damage / min").Value, 1000) && Records.All(s, ms.ToList()).Single(b => b.Label == "Most damage / min").M == ms.OrderBy(m => m.Start).First(), "and no record either");
            // a wait of 20 seconds that began five before the end of a round
            Ok(Analysis.DeadTime(near, p1) == 5 && Analysis.DeadTime(far, p2) == 5 && Analysis.DeadTime(far, far.Players[4]) == 5, "nobody waits to respawn in a break"); var all = Canvas.Mine(s, new OverviewState()); var hero = HeroReport.For(s, all, p1.Hero); Func<string, double> mine = name => hero.Stats.Single(u => u.Name == name).Mine;
            Ok(all.Count == 6 && Near(mine("Time spent dead"), 5 / 360.0) && Near(mine("Hero damage / min"), 1000) && Near(mine("Objective damage / min"), 50) && hero.Stats.Where(u => u.Name.EndsWith(" min")).All(u => Near(u.Mine, u.Wins)), "the hero page: " + string.Join(", ", hero.Stats.Select(u => u.Name + " " + u.Fmt(u.Mine))));
            // on the pages, and in the picture for Discord
            Func<Match, Player, int, List<string>> page = (m, p, tab) => Words(c => c.Report(s, m, p, q => { }, tab, q => { })); Func<List<string>, string, int, string> by = (w, label, step) => { int at = w.IndexOf(label); return at < 0 || at + step < 0 ? "none" : w[at + step]; };
            foreach (var g in new[] { near, far }) { var w = page(g, g.Players[0], 0); Ok(by(w, "Damage / min", 1) == Analysis.N(1000) && by(w, "Damage taken / min", 1) == Analysis.N(1500) && by(w, "Time dead", 1) == "0:05", g.Dur + " s: on the match page " + by(w, "Damage / min", 1) + ", " + by(w, "Damage taken / min", 1) + ", " + by(w, "Time dead", 1)); w = Words(c => c.Report(s, g, g.Players[0], null)); Ok(by(w, "Damage / min", -1) == Analysis.N(1000) && by(w, "Time dead", -1) == "0:05", "in the picture " + by(w, "Damage / min", -1) + ", " + by(w, "Time dead", -1)); Ok(page(g, g.Players[0], Canvas.BuildTab).Contains(Analysis.N(750) + " / min") && page(g, g.Players[0], Canvas.SkillTab).Contains(Analysis.N(400) + " / min"), "and on the cards of the item and the ability"); }
            var home = Words(c => c.Overview(s, new OverviewState(), () => { }, q => { })); Ok(home.Any(w => w.EndsWith(Analysis.N(1000) + " damage / min")), "and on the home page"); Same(new[] { "Damage / min", "Taken / min", "Obj. damage / min", "Time dead / match" }.Select(k => by(home, k, 1)), Analysis.N(1000) + " " + Analysis.N(1500) + " " + Analysis.N(50) + " 0:05", "with your averages");
            // the match site counts the breaks, so the comparison with everyone does too
            Ok(Near(Everyone.All[0].V(near, p1), 6000 * 60 / 510.0) && Near(Everyone.All[0].V(far, p2), 6000 * 60 / 645.0), "next to everyone, the whole match counts");
        }

        /// <summary>Souls from items that came with the event, and from a source nobody has heard of yet.</summary>
        static void SoulSources()
        {
            var plain = Match.Load(Script.Standard().File()); var m = Match.Load(Script.Standard().Earn(1, 14, 5000).Earn(1, 15, 400).Earn(1, 16, 300).Earn(1, 17, 200).Earn(1, 60, 70).File()); var p = m.Players[0];
            Same(new[] { 14, 15, 16, 17, 0 }.Select(k => p.Income[k]), "5000 400 300 200 70", "each source, and one place for those the app doesn't know"); Ok(p.Income.Sum() == plain.Players[0].Income.Sum() + 5970, "nothing is lost");
            var hits = new List<Hit>(); var s = Saves(101, m); var w = Words(c => c.Report(s, m, p, q => { }, Canvas.MacroTab, q => { }), hits); int at = w.IndexOf("Other"); Ok(at >= 0 && w[at + 1] == Analysis.N(5970) && hits.Any(h => (h.Tip ?? "").StartsWith("Other: " + Analysis.N(5970) + " souls")), "they are the last row of where your souls came from");
        }

        /// <summary>The names and descriptions this repo adds for an event's items, and what became of them in the item list.</summary>
        static void EventItems()
        {
            Func<string, string> letters = t => Regex.Replace(t.ToLowerInvariant(), "[^a-z]", "");
            foreach (string q in new[] { "upgrade_eight_maids_a_milking|Eight Maids a-Milking", "upgrade_jack_in_the_box|Jack-in-the-Box", "upgrade_new_years_countdown|New Year's Countdown", "upgrade_white_elephant|White Elephant", "upgrade_letter_to_santa|Letter to Santa", "upgrade_yule_log|Yule Log" })
            {
                var i = Assets.ByClass(q.Split('|')[0]); if (i != null) Ok(letters(i.Name) == letters(q.Split('|')[1]) && i.Desc.Length > 20 && i.SlotIndex >= 0 && Assets.ItemIcon(i.Id) != null, q.Split('|')[1] + " has its name, picture and description: " + i.Name + ", " + i.Desc);
            }
            string path = Path.Combine("tools", "event-items.tsv"); if (!File.Exists(path)) return;       // only when run from the repo's folder
            var known = new HashSet<string>(); string item = null; int version = 0, missing = 0; var wrong = new List<string>();
            foreach (string line in File.ReadAllLines(path).Where(l => l.Length > 0 && l[0] != '#'))
            {
                var c = line.Split('\t'); if (c[0] == "version") { version = int.Parse(c[1]); continue; }
                if (c[0] != "") { item = c[0]; bool fine = c.Length == 3 && Regex.IsMatch(item, "^upgrade_[a-z0-9_]+$") && known.Add(item) && c[1].Trim() == c[1] && c[1].Length > 2 && c[1].IndexOf('_') < 0 && c[2].EndsWith(".") && c[2].Length > 20 && c[2].Length < 150 && c[2].IndexOf("  ") < 0; if (!fine) wrong.Add(line); if (Assets.ByClass(item) == null) missing++; }
                else if (item == null || c.Length < 5 || c.Length > 6 || c[1] == "" || c[4] == "" || !new[] { "", "+", "-" }.Contains(c[2]) || c.Length == 6 && c[5] != "2") wrong.Add(line);
            }
            Ok(wrong.Count == 0 && known.Count >= 69 && version >= 6953, "the list of an event's items is in order: " + known.Count + " items. " + string.Join(" / ", wrong.Take(3))); Console.WriteLine("Items of past events: " + known.Count + ", not in the item list: " + missing);
        }
    }
}
