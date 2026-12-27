using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace DeadlockReport
{
    /// <summary>
    /// Deadlock was updated and the app wasn't: items, abilities, heroes and objectives that aren't in the app's list, on made-up matches. They have to be there
    /// with the right numbers, and the app may not say anything about them that it can't know.
    /// </summary>
    static partial class Tests
    {
        const string Rocket = "upgrade_new_year_rocket", Quiet = "upgrade_quiet_thing"; static readonly string[] rocketeer = { "ability_rocketeer_launch", "citadel_ability_rocketeer_boost", "ability_rocketeer_shield", "ability_rocketeer_meteor" };
        static void GameUpdates() { try { CodeNumbers(); NewItems(); NewParts(); NewHero(); NewAbility(); GameNames(); NewObjectives(); TooMany(); MissingParts(); CalledOff(); NewMap(); NewRecording(); } finally { Forget(); } }
        static IDictionary Kept(string what) { return (IDictionary)typeof(Fresh).GetField(what, BindingFlags.NonPublic | BindingFlags.Static).GetValue(null); }
        /// <summary>As if the app had just been started.</summary>
        static void Forget() { foreach (string f in new[] { "items", "abilities", "heroes" }) Kept(f).Clear(); Kit.Forget(); }
        static List<ItemInfo> Listed()
        {
            using (var r = new StreamReader(new System.IO.Compression.ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("pack.zip")).GetEntry("names.tsv").Open()))
                return r.ReadToEnd().Split('\n').Where(l => l.StartsWith("i\t")).Select(l => Assets.Info(unchecked((int)uint.Parse(l.Split('\t')[1])))).ToList();
        }
        /// <summary>Every text and every hover text on all pages of a match, from one player's side.</summary>
        static string Everything(SteamData s, Match m, Player p)
        {
            var all = new List<string>(); var hits = new List<Hit>();
            for (int i = -1; i < Canvas.TabNames.Length; i++) { int tab = i; all.AddRange(Words(c => tab < 0 ? c.Report(s, m, p, q => { }) : c.Report(s, m, p, q => { }, tab, q => { }), hits)); all.AddRange(hits.Where(h => h.Tip != null).Select(h => h.Tip)); }
            return string.Join("\n", all);
        }

        /// <summary>The number of an item or an ability follows from its code name, for all of them.</summary>
        static void CodeNumbers()
        {
            var items = Listed(); var wrong = items.Where(x => Fresh.Number(x.Class) != x.Id).Select(x => x.Class).Concat(Assets.Abilities.Where(a => Fresh.Number(a.Class) != a.Id).Select(a => a.Class)).ToList();
            Ok(wrong.Count == 0 && items.Count > 100 && items.Select(x => x.Class.Length % 4).Distinct().Count() == 4, "the number of all " + items.Count + " items and " + Assets.Abilities.Count() + " abilities follows from their code names. " + string.Join(", ", wrong.Take(5)));
            Ok(Fresh.Number("UPGRADE_Yule_Log") == Fresh.Number("upgrade_yule_log") && new[] { "", "a", "ab", "abc", "\u00e9" }.Select(Fresh.Number).Distinct().Count() == 5, "capitals don't matter, and any text has a number");
        }

        /// <summary>Items that the list doesn't have. One does damage under its own name, the other leaves no trace.</summary>
        static void NewItems()
        {
            var a = Assets.ByName("Healbane"); var b = Assets.ByName("Glass Cannon"); if (a == null || b == null) return; int rocket = Fresh.Number(Rocket), quiet = Fresh.Number(Quiet);
            foreach (int mode in new[] { 1, 4 })
            {
                Forget(); Ok(Fresh.Wanted() == "" && !Assets.IsItem(rocket) && Assets.Info(quiet) == null, "nothing new yet");
                var m = New(Script.Small(mode, 3).Buy(1, 150, a.Id).Buy(1, 160, rocket, mark: 3).Buy(1, 170, quiet).Buy(1, 180, quiet, mark: FromBroker, sold: 200).Buy(2, 150, rocket).Did(1, Mx.Damage, Rocket, 4, 3000, 200).Did(2, Mx.Damage, Rocket, 4, 900, 200)); string n = m.ModeName + ": ";
                var me = m.Players[0]; var s = Saves(101, m); var r = Items.For(s, m, me); var l = r.Items.FirstOrDefault(i => i.Info.Id == rocket);
                Same(me.Items.Select(i => Assets.Item(i.Id) + "/" + Items.Paid(i) + (i.Broker ? "/free" : "")), a.Name + "/" + a.Cost + " New Year Rocket/0 New item/0 New item/0/free", n + "they are items, and one that did something has a name made from its code name");
                Ok(r.Items.Count == 3 && r.Unpriced == 2 && r.Souls.Sum() == a.Cost && r.Sold == 0, n + "in the build, with their price left open"); Ok(l != null && l.Dmg == 3000 && l.PerK == 0 && l.PerMin > 0 && l.Pros.Contains("Got more from it than " + Assets.Hero(m.Players[1].Hero) + " who built it here"), n + "with what they did");
                string all = Everything(s, m, me); Ok(all.Contains("New item  ·  bought 2:40") && all.Contains("New item  ·  bought 2:50") && all.Contains(Items.TooNew) && all.Contains(Analysis.N(a.Cost) + "  +  2 new") && all.Contains("2 items aren't in them either") && all.Contains("New Year Rocket\nBought at 2:40"), n + "the pages show them");
                Ok(Words(c => c.Report(s, m, me, q => { }, Canvas.BuildTab, q => { })).Count(t => t == Items.TooNew) == 2 && Assets.ByClass(Rocket) == Assets.Info(rocket) && Assets.ByClass(Rocket.ToUpperInvariant()) == null, n + "each card says why there is so little on it"); Ok(!all.Contains("tier 0") && !all.Contains("·  0 souls") && !all.Contains(", 0 souls") && !all.Contains("upgrade_"), n + "without a tier, a price or a code name");
                var rec = Items.Record(s, q => true); Ok(rec.Any(q => q.Info.Id == rocket && q.Games == 1), n + "and in the table of all your items");
                Ok(Items.For(s, m, m.Players[3]).Items.Count == 0 && !Everything(s, m, m.Players[3]).Contains("2 new"), n + "someone without them");
                var plain = New(Script.Small(mode, 3).Buy(1, 150, a.Id).Buy(2, 150, a.Id)); const string left = "Items that are too new for this version of the app aren't in it."; Ok(all.Contains(left) && !Everything(Saves(101, plain), plain, plain.Players[0]).Contains(left), n + "the average build of the others doesn't have them, and says so");

                // what a build lacks can only be said when everything in it is known
                Func<bool, string> lacks = fresh =>
                {
                    var x = Script.Small(mode, 3).Buy(1, 150, b.Id).Did(4, Mx.MitigatedBy, "Citadel_Graph_Mitigation_BulletResist", 1, 2500).Did(4, Mx.MitigatedBy, "Citadel_Graph_Mitigation_SpiritResist", 1, 2500); if (fresh) x.Buy(1, 160, quiet);
                    var f = New(x); foreach (var sn in f.Players[3].Snaps) sn.V[St.Healing] = 12000; f.Players[0].Tips = null; var sv = Saves(101, f); var br = Items.For(sv, f, f.Players[0]);
                    return string.Join("\n", br.Cons.Concat(br.CounterCons).Concat(Analysis.For(f, f.Players[0]).Select(t => t.Title + ": " + t.Detail)));
                };
                string known = lacks(false), open = lacks(true), with = " would help."; Ok(known.Contains("no healing reduction item") && known.Contains("No healing reduction: ") && known.Contains("no bullet resist item") && known.Split('\n').Count(q => q.StartsWith("Enemy ") && q.Contains(" resist blocked ") && q.EndsWith(with)) == 2, n + "a build of known items: " + known);
                Ok(!open.Contains("no healing reduction item") && !open.Contains("No healing reduction: ") && !open.Contains("no bullet resist item") && open.Split('\n').Count(q => q.StartsWith("Enemy ") && q.Contains(" resist blocked ")) == 2 && !open.Contains(with), n + "the same with something new in it: " + open);
                // the same goes for where the souls went
                var c0 = Assets.ByName("Mystic Slow"); if (c0 != null)
                {
                    Func<bool, string> heavy = fresh => { var x = new Script(mode, 3, 700, 1).Buy(1, 150, c0.Id); for (int e = 4; e <= 6; e++) x.Did(1, Mx.Damage, x.Of(1, 0), e, 3000); if (fresh) x.Buy(1, 160, quiet); var f = New(x); foreach (var g in new[] { "Bullet", "Ability" }) f.Players[0].Src[Mx.Damage][g] = g == "Bullet" ? 1000 : 9000; var y = Items.For(Saves(101, f), f, f.Players[0]); return string.Join("\n", y.Pros.Concat(y.Cons)); };
                    Ok(heavy(false).Contains("of souls)") && !heavy(true).Contains("of souls)"), n + "what a build is made for: " + heavy(false) + " / " + heavy(true));
                }
                // one that stopped healing is an answer to healing
                var cut = New(Script.Small(mode, 3).Buy(1, 160, rocket).Did(1, Mx.HealPrevented, Rocket, 4, 2000, 200)); Ok(Items.For(Saves(101, cut), cut, cut.Players[0]).Pros.Concat(Items.For(Saves(101, cut), cut, cut.Players[0]).Items[0].Pros).Any(t => t.Contains("2,000 enemy healing")), n + "a new item that stops healing");
            }
            // purchases say when a round of Street Brawl begins, whatever was bought
            Func<int, string> begins = id => string.Join(" ", Story.Rounds(New(Script.Small(4, 3).Buy(1, 228, id).Buy(4, 229, id).Buy(2, 452, id))).Select(q => q.A + "-" + q.B).ToArray()); Ok(begins(quiet) == begins(a.Id), "rounds: " + begins(quiet) + " instead of " + begins(a.Id));
            // nothing else in the list is taken for an item
            Forget(); var four = Assets.Four(1); int other = Fresh.Number("ability_nobody_knows"); var odd = New(Script.Small(1, 3).Buy(1, 40, four[0].Id).Buy(1, 50, other, mark: 0).Buy(1, 60, other, mark: 70000).Buy(1, 70, other, mark: 1 << 30)); Ok(!Assets.IsItem(four[0].Id) && !Assets.IsItem(other) && Kept("items").Count == 0 && Items.For(Saves(101, odd), odd, odd.Players[0]).Items.Count == 0, "abilities stay abilities");
            // a name can only be as odd as its code name, and the file can come from anyone
            string evil = "upgrade_[x](https://evil.example)_<b>@everyone</b>_`" + new string('w', 90); var bad = New(Script.Small(1, 3).Buy(1, 100, Fresh.Number(evil)).Did(1, Mx.Damage, evil, 4, 100, 200)); string name = Assets.Item(Fresh.Number(evil));
            Ok(name != "New item" && name.Length <= 40 && name.IndexOfAny("[]<>/@`_*|~\\#".ToCharArray()) < 0, "nothing but plain words in a name: " + name); string none = "upgrade_[]"; New(Script.Small(1, 3).Buy(1, 100, Fresh.Number(none)).Did(1, Mx.Damage, none, 4, 100, 200)); Ok(Assets.Item(Fresh.Number(none)) == "New item", "or none at all");
        }

        /// <summary>What an item was made from, when the list doesn't say or two steps were bought at once.</summary>
        static void NewParts()
        {
            Forget(); int rocket = Fresh.Number(Rocket); var top = Listed().FirstOrDefault(x => !x.Special && x.Parts.Select(c => Assets.ByClass(c)).Any(c => c != null && c.Parts.Any(d => Assets.ByClass(d) != null))); if (top == null) return;
            var mid = top.Parts.Select(c => Assets.ByClass(c)).First(c => c != null && c.Parts.Any(d => Assets.ByClass(d) != null)); var low = mid.Parts.Select(c => Assets.ByClass(c)).First(c => c != null); var other = Assets.ByName("Healbane") ?? low;
            Func<Script, BuildReport> of = x => { var m = New(x); return Items.For(Saves(101, m), m, m.Players[0]); }; Func<BuildReport, int, string> from = (r, id) => string.Join(",", r.Items.Single(l => l.Info.Id == id).Grew.Select(g => g.Name).ToArray()); Func<Script> game = () => Script.Small(1, 3);
            var one = of(game().Buy(1, 100, low.Id, sold: 200, used: true).Buy(1, 200, mid.Id, sold: 400, used: true).Buy(1, 400, top.Id)); Ok(from(one, top.Id) == low.Name + "," + mid.Name && one.Sold == 0 && one.Items.Count == 1, "step by step: " + from(one, top.Id));
            var two = of(game().Buy(1, 100, low.Id, sold: 400, used: true).Buy(1, 400, top.Id).Did(1, Mx.Damage, low.Class, 4, 6000, 100, 400).Did(1, Mx.Damage, top.Class, 4, 1000, 400, 700)); var tl = two.Items.Single();
            Ok(from(two, top.Id) == low.Name && two.Sold == 0 && two.LostToSales == 0 && !two.Cons.Any(t => t.Contains("resale")), "two steps at once aren't a sale"); Ok(tl.Output == 7000 && tl.Own == 1000 && tl.Held == 300 && tl.PerMin == 200, "a part counts for what the item did in all, but not for what it does a minute: " + tl.PerMin);
            var sold = of(game().Buy(1, 100, low.Id, sold: 400).Buy(1, 400, top.Id)); Ok(from(sold, top.Id) == "" && sold.Sold == 1 && sold.LostToSales == low.Cost / 2, "and a sale in the same second is one");
            Ok(from(of(game().Buy(1, 100, other.Id, sold: 400, used: true).Buy(1, 400, rocket)), rocket) == other.Name, "a new item, made from a known one"); Ok(from(of(game().Buy(1, 100, rocket, sold: 400, used: true).Buy(1, 400, other.Id)), other.Id) == Assets.Item(rocket), "a known one, made from a new one");
            Ok(from(of(game().Buy(1, 100, other.Id, sold: 400).Buy(1, 400, rocket)), rocket) == "" && from(of(game().Buy(1, 100, other.Id, sold: 401, used: true).Buy(1, 400, rocket)), rocket) == "", "but not from something that was sold, or used at another time");
            var later = of(game().Buy(1, 100, low.Id, sold: 400, used: true).Buy(1, 400, top.Id, sold: 600).Buy(1, 650, rocket)); Ok(later.Items.Count == 1 && later.Sold == 1 && later.LostToSales == top.Cost / 2, "only the sale of what it became costs souls: " + later.Sold + ", " + later.LostToSales);
            var both = of(game().Buy(1, 100, low.Id, sold: 400, used: true).Buy(1, 400, rocket).Buy(1, 400, top.Id)); Ok(from(both, rocket) == "" && from(both, top.Id) == low.Name && both.Sold == 0, "nor from what another purchase took");
        }

        /// <summary>A hero with four abilities that nobody has seen before. One of them leaves no trace.</summary>
        static void NewHero()
        {
            var id = rocketeer.Select(Fresh.Number).ToArray(); int[] order = { 0, 1, 2, 3 }, mixed = { 2, 0, 1, 3 };
            Func<int, int[], Script> game = (mode, unlocks) =>
            {
                var x = Script.Small(mode, 3).As(1, 900).As(5, 901); for (int k = 0; k < 4; k++) x.Learn(1, 30 + 40 * k, id[unlocks[k]]).Learn(1, 300 + 40 * k, id[unlocks[k]], 1);
                return x.Did(1, Mx.Damage, rocketeer[0], 4, 1000).Did(1, Mx.Damage, rocketeer[0] + "_dot", 4, 500).Did(1, Mx.Damage, rocketeer[3], 5, 2000).Did(1, Mx.Healing, rocketeer[1], 2, 700).Did(4, Mx.Mitigated, rocketeer[0], 1, 250).Did(1, Mx.Damage, "citadel_weapon_rocketeer_set", 4, 3000);
            };
            foreach (int mode in new[] { 1, 4 })
            {
                Forget(); var m = New(game(mode, order)); var p = m.Players[0]; string n = m.ModeName + ": "; var s = Saves(101, m); var r = Skills.For(s, m, p);
                Same(p.Four.Select(a => a.Name.Replace(' ', '_')), "Rocketeer_Launch Rocketeer_Boost New_ability Rocketeer_Meteor", n + "a new hero's abilities, in the order they were unlocked"); Same(Enumerable.Range(0, Kit.Parts).Select(k => p.Sum(Kit.Damage, k)), "1500 0 0 2000 3000 0 0 0", n + "each with its own damage");
                Ok(p.Sum(Kit.Healed, 1) == 700 && p.Sum(Kit.Blocked, 0) == 250 && r.Dealt == 3500 && r.Four[0].At[1] == 300 && r.Four[2].Info.New && !Skills.Sure(p), n + "healing, what was stopped and the upgrades"); Ok(m.Players[4].Own == null && m.Players[4].Four == null && Assets.Hero(900) == "Hero 900" && Assets.Hero(901) == "Hero 901", n + "a hero nobody knows anything about");
                string all = Everything(s, m, p); Ok(all.Contains("Rocketeer Launch") && all.Contains("The match file has nothing under its name.") && all.Contains("This ability is newer than this version of the app") && !all.Contains("did no damage to heroes") && !all.Contains("well below the") && !all.Contains("ability_"), n + "what the pages say");
                Ok(Everything(s, m, m.Players[3]).Contains("Rocketeer Launch"), n + "and from the other side"); Everything(s, m, m.Players[4]);
                // another match, where they were unlocked in another order: every ability keeps its place, so that it is compared with itself
                var again = New(game(mode, mixed)); var shuffled = New(Script.Small(mode, 3).As(1, 902).Buy(1, 200, Fresh.Number("ability_late"), mark: 0, first: 10).Buy(1, 20, Fresh.Number("ability_early"), mark: 0, first: 11)); Same(shuffled.Players[0].Four.Take(2).Select(a => a.Id), Fresh.Number("ability_early") + " " + Fresh.Number("ability_late"), n + "by when they were unlocked, not by their place in the file"); Same(again.Players[0].Four.Select(a => a.Id), string.Join(" ", id), n + "the same places in every match"); Ok(again.Players[0].Sum(Kit.Damage, 0) == 1500 && again.Players[0].Sum(Kit.Damage, 3) == 2000, n + "with the same numbers");
                var few = Skills.Record(new List<Match> { m, again }, new List<Player> { p, again.Players[0] }); Ok(few.Count == 4 && few.All(q => q.Games == 2) && few[0].Damage == 1500 && few[2].Nothing, n + "over many matches");
            }
            // the damage of an ability can come up in a file before anyone is known to have it
            Forget(); New(Script.Small(1, 3).Did(1, Mx.Damage, rocketeer[0] + "_dot", 4, 500)); Ok(Kit.Owner(rocketeer[0] + "_dot") == null && New(game(1, order)).Players[0].Sum(Kit.Damage, 0) == 1500, "a name nobody knew is looked up again when there is a new ability");
            // a hero whose abilities can't all be told apart isn't called weak
            Func<bool, string> weak = fresh => { Forget(); var x = Script.Small(1, 1); if (fresh) x.As(1, 900); for (int k = 0; k < 4; k++) if (fresh) x.Learn(1, 30 + 40 * k, id[k]); else x.Point(1, 30 + 40 * k, k, 0); var y = New(x.Did(1, Mx.Damage, fresh ? rocketeer[0] : x.Of(1, 0), 2, 500).Did(2, Mx.Damage, x.Of(2, 0), 1, 3000).Did(2, Mx.Lethal, x.Of(2, 0), 1, 3000)); return string.Join("\n", Skills.For(Saves(101, y), y, y.Players[0]).Lines.Select(l => l.Text)); };
            Ok(weak(false).Contains("well below the") && weak(true).Contains("500 damage to heroes") && !weak(true).Contains("well below the"), "nor is what it did compared with the others: " + weak(true));
            // nothing to go by at all: no name of an ability in the file
            Forget(); var bare = Script.Small(1, 3).As(1, 900); for (int k = 0; k < 4; k++) bare.Learn(1, 30 + 40 * k, id[k]); var b = New(bare.Did(1, Mx.Damage, "citadel_weapon_rocketeer_set", 4, 3000)); string text = Everything(Saves(101, b), b, b.Players[0]);
            Ok(text.Contains("This version of the app doesn't know all of Hero 900's abilities yet") && !text.Contains("Your abilities did no damage"), "the app says so when it can't tell");
        }

        /// <summary>One ability of a hero was replaced by another.</summary>
        static void NewAbility()
        {
            Forget(); const string code = "ability_brand_new_trick"; int id = Fresh.Number(code), hero = new Script(1, 3, 600, 0).HeroOf(1); var four = Assets.Four(hero); if (four == null || four.Any(a => a == null)) return;
            Func<bool, Match> game = after => { var x = Script.Small(1, 3); foreach (int k in new[] { 0, 1, 3 }) x.Point(1, 30 + 40 * k, k, 0).Did(1, Mx.Damage, four[k].Class, 4, 1000); if (after) x.Learn(1, 110, id).Did(1, Mx.Damage, code + "_dot", 4, 900); else x.Point(1, 110, 2, 0).Did(1, Mx.Damage, four[2].Class, 4, 5000); return New(x); };
            var old = Enumerable.Range(0, 4).Select(k => game(false)).ToList(); var now = game(true); var p = now.Players[0]; Ok(old.All(q => q.Players[0].Own == null) && p.Own != null && p.Four[2].Id == id && p.Four[2].Name == "Brand New Trick" && new[] { 0, 1, 3 }.All(k => p.Four[k] == four[k]), "it takes the place of the one that is gone");
            Same(Enumerable.Range(0, 4).Select(k => p.Sum(Kit.Damage, k)), "1000 1000 900 1000", "and has its own damage"); Ok(old[0].Players[0].Sum(Kit.Damage, 2) == 5000 && Assets.Four(hero)[2] == four[2], "older matches still have the old one");
            var s = Saves(101, old.Concat(new[] { now }).ToArray()); var r = Skills.For(s, now, p); Ok(r.Four[0].Usual > 0 && r.Four[2].Usual <= 0, "it isn't compared with what the old one did"); Ok(Skills.For(s, old[0], old[0].Players[0]).Four[2].Usual > 0, "which has its own results");
            var ms = new[] { now }.Concat(old).ToList(); var rec = Skills.Record(ms, ms.Select(q => q.Players[0]).ToList()); Ok(rec[0].Games == 5 && rec[2].Games == 1 && rec[2].Damage == 900 && rec[2].Name == "Brand New Trick", "the table counts the matches with the new one");
            // one that wasn't unlocked yet doesn't make room for anything
            var x2 = Script.Small(1, 3); foreach (int k in new[] { 0, 1, 2, 3 }) x2.Point(1, 30 + 40 * k, k, 0); x2.Learn(1, 400, id).Did(1, Mx.Damage, code, 4, 700); var full = New(x2).Players[0]; Ok(full.Own == null && full.Four.SequenceEqual(four) && full.Sum(Kit.Damage, 2) == 0 && full.Sum(Kit.Damage, Kit.Other) == 700, "four known abilities stay, whatever else is there");
            var x3 = Script.Small(1, 3); foreach (int k in new[] { 0, 1, 3 }) x3.Point(1, 30 + 40 * k, k, 0); x3.Learn(1, 110, id).Did(1, Mx.Damage, four[2].Class, 4, 600); full = New(x3).Players[0]; Ok(full.Own == null && full.Sum(Kit.Damage, 2) == 600, "so does one without points that did something");
        }

        /// <summary>The names in the text files of the game on this PC.</summary>
        static void GameNames()
        {
            Forget(); string dir = Path.Combine(Path.GetTempPath(), "dmr-names-" + Guid.NewGuid().ToString("N")), root = Path.Combine(dir, "Steam"), texts = Path.Combine(root, @"steamapps\common\Deadlock\game\citadel\resource\localization"); bool demo = Program.Demo; Program.Demo = false;
            Func<string, string, string> text = (name, lines) => { string f = Path.Combine(texts, name, name + "_english.txt"); Directory.CreateDirectory(Path.GetDirectoryName(f)); Put(f, new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes("\"lang\"\r\n{\r\n\t\"Language\"\t\t\"english\"\r\n\t\"Tokens\"\r\n\t{\r\n" + lines + "\t}\r\n}\r\n")).ToArray()); return f; };
            Func<string, string, string> line = (code, say) => "\t\t\"" + code + "\"\t\t\"" + say + "\"\r\n"; var known = Assets.ByName("Healbane"); var id = rocketeer.Select(Fresh.Number).ToArray(); int rocket = Fresh.Number(Rocket), quiet = Fresh.Number(Quiet), odd = Fresh.Number("upgrade_odd_one"), longest = Fresh.Number("upgrade_long_one");
            try
            {
                string items = text("citadel_gc_mod_names", line(Rocket, "New Year’s Rocket") + line(known == null ? "upgrade_x" : known.Class, "Wrong") + line("upgrade_odd_one", "<b>[x](https://evil.example)</b> \\\"@everyone\\\"") + line("upgrade_long_one", new string('W', 90)) + line(Quiet + "_desc", "Not a name") + "\t\t// " + line(Quiet, "") + "\t\t\"broken\r\n");
                text("citadel_heroes", line(rocketeer[0], "Liftoff") + line(rocketeer[1], "Afterburner") + line(rocketeer[3].ToUpperInvariant(), "Meteor") + line(rocketeer[0] + "_desc", "Not a name")); text("citadel_gc_hero_names", line("hero_rocketeer:n", "Rocketeer") + line("hero_launch:n", "Nobody") + line("hero_rocketeer_search", "Rocket Man"));
                text("citadel_mods", line(Rocket, "Some rocket"));
                Put(Path.Combine(texts, @"citadel_gc_mod_names\citadel_gc_mod_names_german.txt"), Encoding.UTF8.GetBytes(line(Quiet, "Leises Ding"))); string big = text("citadel_generated_vo", line(Quiet, "Something somebody says")); using (var f = File.OpenWrite(big)) f.SetLength(5 << 20);
                Func<string> all = () => string.Join("\n", Directory.GetFileSystemEntries(root, "*", SearchOption.AllDirectories).OrderBy(f => f).Select(f => f + File.GetLastWriteTimeUtc(f).Ticks + (File.Exists(f) ? ":" + new FileInfo(f).Length : "")).ToArray()); string before = all();

                var s = new SteamData(root, Path.Combine(dir, "store")); var x = Script.Small(1, 3).As(1, 900).As(2, 901).Buy(1, 200, rocket).Buy(1, 210, quiet).Buy(1, 220, odd).Buy(1, 230, longest).Did(1, Mx.Damage, Rocket, 4, 100, 200).Did(1, Mx.Damage, rocketeer[3], 4, 100, 200).Did(4, Mx.HealPrevented, Rocket, 1, 5000, 200); for (int k = 0; k < 4; k++) x.Learn(1, 30 + 40 * k, id[k]);
                using (var f = new FileStream(items, FileMode.Open, FileAccess.Read, FileShare.None)) Ok(s.Add(x.File(), true) && Assets.Item(rocket) == "New Year Rocket" && Assets.Hero(900) == "Hero 900", "while the game is being updated the match is read all the same"); s.Scan(); var p = s.Matches.Values.First().Players[0];
                Ok(Assets.Item(rocket) == "New Year’s Rocket" && Assets.Item(quiet) == "New item" && (known == null || known.Name == "Healbane"), "names of items from the game: " + Assets.Item(rocket) + ", " + Assets.Item(quiet)); Same(p.Four.Select(a => a.Name.Replace(' ', '_')), "Liftoff Afterburner New_ability Meteor", "and of abilities"); Ok(Assets.Hero(900) == "Rocketeer" && Assets.Hero(901) == "Hero 901", "and of a hero, by its abilities: " + Assets.Hero(900) + ", " + Assets.Hero(901));
                Ok(Assets.Item(odd).IndexOfAny("[]<>/@`_*|~\\#\"".ToCharArray()) < 0 && Assets.Item(odd).Contains("everyone") && Assets.Item(longest).Length == 40, "nothing but a plain name is taken from there: " + Assets.Item(odd)); Ok(Everything(s, s.Matches.Values.First(), p).Contains("Liftoff") && Discord.Summary(s, s.Matches.Values.First(), p).Contains("Rocketeer"), "they are on the pages and in the text for Discord"); Ok(all() == before, "nothing in the game's folder was changed");

                // the files are only read again when they are different
                var time = File.GetLastWriteTimeUtc(items); string t = File.ReadAllText(items, Encoding.UTF8); int size = File.ReadAllBytes(items).Length; string more = t.Replace(line(Quiet + "_desc", "Not a name"), line(Quiet, "Hush").TrimEnd('\r', '\n').PadRight(line(Quiet + "_desc", "Not a name").Length - 2) + "\r\n");
                Put(items, new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(more)).ToArray()); Disk(() => { File.SetLastWriteTimeUtc(items, time); return 0; }); s.Scan(); Ok(File.ReadAllBytes(items).Length == size && Assets.Item(quiet) == "New item", "the same date and size: they aren't read again"); Disk(() => { File.SetLastWriteTimeUtc(items, time.AddMinutes(1)); return 0; }); s.Scan(); Ok(Assets.Item(quiet) == "Hush", "after an update of the game they are");
                Ok(Everything(s, s.Matches.Values.First(), p).Contains("of your healing (") && Everything(s, s.Matches.Values.First(), p).Contains("mostly New Year’s Rocket from "), "an enemy's item goes by its name as well");
                Forget(); var direct = new SteamData(root, Path.Combine(dir, "other")); Ok(direct.Add(x.File(), true) && Assets.Item(rocket) == "New Year’s Rocket" && Assets.Hero(900) == "Rocketeer", "a match that is added by hand has the names right away");
                Forget(); Directory.Delete(texts, true); var gone = new SteamData(root, Path.Combine(dir, "store")); Ok(gone.Scan() == 1 && Assets.Item(rocket) == "New Year Rocket", "without the game on this PC there are still the names from the match");
            }
            finally { Program.Demo = demo; Disk(() => { if (Directory.Exists(dir)) Directory.Delete(dir, true); return 0; }); }
        }

        /// <summary>Objectives with numbers the game didn't use before.</summary>
        static void NewObjectives()
        {
            Same(new[] { 0, 1, 4, 5, 8, 9, 10, 11, 12, 15, 16, 99, -1 }.Select(q => Story.ObjectiveName(q).Replace(' ', '_')), "Patron Guardian Guardian Walker Walker Patron's_first_phase Shrine Shrine Base_Guardians Base_Guardians Objective Objective Objective", "what objectives are called");
            Same(new[] { "Patron", "Patron's first phase", "Mid boss", "Walker", "Base Guardians", "Objective" }.Select(q => Coach.Name(q).Replace(' ', '_')), "the_Patron the_Patron's_first_phase the_mid_boss a_Walker Base_Guardians an_objective", "and in a sentence");
            var m = New(Script.Standard().Fell(845, 17, 1).Fell(1010, 40, 0).Fell(0, 23, 1)); string all = Everything(Saves(101, m), m, m.Players[0]);
            Ok(all.Contains("Your team took an objective") && all.Contains("Your team lost an objective") && !all.Contains("Their Objective") && !all.Contains("Your Objective") && !all.Contains("a Objective") && !all.Contains("a Base"), "they are in the story, but not on the map, because nobody knows where they stand"); Ok(m.Players.All(p => p.Macro != null), "and the coach still works");
        }

        /// <summary>A damaged file can have any number of things that nobody knows.</summary>
        static void TooMany()
        {
            Forget(); var x = Script.Small(1, 3); for (int i = 0; i < 1500; i++) x.Buy(1 + i % 6, 60 + i % 600, Fresh.Number("upgrade_junk_" + i)); for (int s = 1; s <= 6; s++) { x.As(s, 1000 + s); for (int k = 0; k < 100; k++) x.Learn(s, 30 + k, Fresh.Number("ability_junk_" + s + "_" + k)); }
            var m = New(x); Ok(Kept("items").Count == 400 && Kept("abilities").Count == 24 && Kept("heroes").Count == 6, "they don't pile up: " + Kept("items").Count + " items, " + Kept("abilities").Count + " abilities"); Ok(Everything(Saves(101, m), m, m.Players[0]).Length > 1000, "and the match can still be opened");
            for (int i = 0; i < 160; i++) { var y = Script.Small(1, 3); for (int s = 1; s <= 6; s++) y.As(s, 2000 + 6 * i + s).Learn(s, 50, Fresh.Number("ability_more_" + i + "_" + s)); New(y); } Ok(Kept("abilities").Count <= 405 && Kept("heroes").Count == 400, "over many files too: " + Kept("abilities").Count + " abilities, " + Kept("heroes").Count + " heroes");
        }

        /// <summary>A message without some of its fields. way: the numbers of the messages to go down into, every one of them each time.</summary>
        static byte[] Without(byte[] d, int[] way, params int[] gone)
        {
            var o = new MemoryStream(); int i = 0; Func<ulong> num = () => { ulong v = 0; int s = 0; while (true) { byte c = d[i++]; v |= (ulong)(c & 127) << s; s += 7; if (c < 128) return v; } };
            Action<ulong> put = v => { while (v > 127) { o.WriteByte((byte)(v & 127 | 128)); v >>= 7; } o.WriteByte((byte)v); };
            while (i < d.Length)
            {
                int from = i, len = 0; ulong tag = num(); int n = (int)(tag >> 3), kind = (int)(tag & 7); if (kind == 0) num(); else { len = kind == 1 ? 8 : kind == 5 ? 4 : (int)num(); i += len; }
                if (way.Length == 0 ? gone.Contains(n) : false) continue; if (way.Length == 0 || n != way[0] || kind != 2) { o.Write(d, from, i - from); continue; }
                var q = Without(d.Skip(i - len).Take(len).ToArray(), way.Skip(1).ToArray(), gone); put(tag); put((ulong)q.Length); o.Write(q, 0, q.Length);
            }
            return o.ToArray();
        }

        /// <summary>
        /// Parts of the file that an update moved to where the app doesn't look yet. Without the kills, the deaths or the damage every page would be wrong, so such a file
        /// counts as one that can't be read. Without the others the app only says less.
        /// </summary>
        static void MissingParts()
        {
            Func<Script, int[], int[], Match> less = (x, way, gone) => { x.Id = eventId++; return Match.Load(Script.Pack(Without(x.Bytes(), new[] { 2, 2 }.Concat(way).ToArray(), gone))); };
            Func<Script, int[], int[], bool> refused = (x, way, gone) => { try { less(x, way, gone); return false; } catch (InvalidDataException) { return true; } };
            int[] top = { }, each = { 4 }, snap = { 4, 5 }, death = { 4, 3 };
            foreach (int mode in new[] { 1, 4 })
            {
                var few = less(Script.Small(mode, 3), snap, new[] { St.Damage }); var calm = less(Script.Small(mode, 3), each, new[] { 3, 8, 9, 10 });
                Ok(few.Players.All(p => p.Cur(St.Damage) == 0) && few.Players.Sum(p => p.D) > 0 && calm.Players.All(p => p.K + p.D + p.A == 0) && calm.Players.Any(p => p.Cur(St.Damage) > 0), few.ModeName + ": a few kills and no damage, and damage without a kill"); Ok(!few.Empty && !calm.Empty && few.Won(0) != null, few.ModeName + ": are matches like any other");
            }
            foreach (var make in new Func<Script>[] { () => Script.Standard().Kits(), () => Script.Brawl().Kits() })
            {
                var m = less(make(), each, new[] { 999 }); string n = m.ModeName + ": "; var s = Saves(101, m); string all = Everything(s, m, m.Players[0]); const string nothing = "so there is nothing to coach from.";
                Ok(m.Players.All(p => p.Macro != null && p.Items.Count > 0) && !all.Contains(nothing) && all.Contains("Lane opponents (avg)") == !m.Brawl, n + "all of it");
                Ok(refused(make(), each, new[] { 3 }), n + "no list of deaths, though the table has some"); Ok(refused(make(), each, new[] { 8, 9, 10 }), n + "deaths, but a table full of zeros");
                Ok(refused(make(), each, new[] { 5 }) && refused(make(), snap, new[] { St.Damage }), n + "kills, but nobody did any damage");
                foreach (int part in new[] { 11, 12, 33 })
                {
                    if (part == 33 && !m.Brawl) continue; var q = less(make(), top, new[] { part }); all = Everything(Saves(101, q), q, q.Players[0]);
                    Ok(q.Players.All(p => p.Macro == null && p.Score > 0) && all.Contains(nothing) && !all.Contains("hardly ever had more players up"), n + "nothing to coach from without part " + part);
                }
                var o = less(make(), death, new[] { 10 }); double far = m.Players.SelectMany((p, i) => p.Deaths.Select((d, k) => Track.Apart(d.X, d.Y, o.Players[i].Deaths[k].X, o.Players[i].Deaths[k].Y))).Max(); Ok(far < 2, n + "deaths without a place are where the player was last seen, " + far.ToString("0.0") + " m off");
                var l = less(make(), each, new[] { 17 }); all = Everything(Saves(101, l), l, l.Players[0]); Ok(!all.ToLowerInvariant().Contains("lane opponents") && all.Contains("Rest of lobby (avg)"), n + "nobody is a lane opponent when the lanes aren't known");
                Func<Match, string> lacks = q => { foreach (var x in q.Players[4].Snaps) x.V[St.Healing] = 90000; var me = q.Players[0]; me.Tips = null; var b = Items.For(Saves(101, q), q, me); return string.Join("\n", b.Cons.Concat(b.CounterCons).Concat(Analysis.For(q, me).Select(t => t.Title + ": " + t.Detail))); };
                string with = lacks(m), none = lacks(less(make(), each, new[] { 4 })); Ok(with.Contains("No healing reduction: ") && !none.Contains("No healing reduction: ") && !none.Contains("resist item") && !none.Contains("would help"), n + "no word about what a build lacks when there are no purchases: " + none);
            }
        }

        /// <summary>
        /// An update that changed the map: objectives fall in other places than the app knows. The coach has to notice, because what it says depends on them, and a few
        /// that fell to troopers alone must not be taken for it.
        /// </summary>
        static void NewMap()
        {
            var at = (int[,,])typeof(Ground).GetField("spots", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null); var real = (int[,,])at.Clone(); const int far = 3937;           // 100 m
            Action<Func<int, int, int[]>> move = how => { for (int t = 0; t < 2; t++) for (int i = 0; i < 16; i++) { var q = how(real[t, i, 0], real[t, i, 1]); at[t, i, 0] = q[0]; at[t, i, 1] = q[1]; } };
            try
            {
                // when everything is 100 m aside, a defender happens to stand where four of them would be. That says nothing, only attackers count
                var std = Script.Standard().Take(8, 900, 4, 0).Take(8, 960, 3, 0).Take(3, 1100, 1, 1).Take(3, 1160, 4, 1).Take(4, 1400, 8, 1).Kits(); foreach (var d in new[] { new[] { 2, 900, 4, 0 }, new[] { 2, 960, 3, 0 }, new[] { 6, 1100, 1, 1 }, new[] { 6, 1400, 8, 1 } }) std.Stand(d[0], d[1] - 6, d[1], real[d[3], d[2], 0] + far, real[d[3], d[2], 1]);
                var files = new[] { std, Script.Brawl().Kits() }.Select(x => { x.Id = eventId++; return x.File(); }).ToArray(); var few = Script.Standard().File();
                Func<string, bool, string> all = (what, known) =>
                {
                    string page = ""; foreach (var file in files)
                    {
                        var m = Match.Load(file); string n = m.ModeName + ", " + what + ": "; var s = Saves(101, m); page = Everything(s, m, m.Players[0]); const string why = "so an update must have changed the map";
                        Ok(m.Moved == !known && m.Players.All(p => p.Macro != null == known) && page.Contains(why) == !known, n + (known ? "the coach has something to say" : "the coach says why it keeps quiet"));
                        if (!known) Ok(m.Bouts.Count == 0 && m.Edges.Count == 0 && !page.Contains("Next step") && !page.Contains("Macro grade") && !Discord.Summary(s, m, m.Players[0]).Contains("macro") && page.Contains("Damage / min") && m.Players[0].Score > 0, n + "and the rest is there");
                    }
                    return page;
                };
                all("the map as it is", true); move((x, y) => new[] { x + far * 3 / 10, y }); all("everything 30 m aside", true);
                move((x, y) => new[] { x + far, y }); all("everything 100 m aside", false); move((x, y) => new[] { -y, x }); all("the map turned", false); move((x, y) => new[] { x * 14 / 10, y * 14 / 10 }); all("a larger map", false);
                move((x, y) => new[] { -x, y }); all("the lanes the other way around", false); var m2 = Match.Load(few); Ok(!m2.Moved && m2.Players.All(p => p.Macro != null), "two fallen objectives say nothing about the map");
                // one of the first enemy Guardians and a Walker fell with nobody around
                move((x, y) => new[] { x, y }); at[1, 1, 0] += 3 * far; at[1, 8, 1] -= 3 * far; var alone = Match.Load(files[0]); Ok(!alone.Moved && alone.Players.All(p => p.Macro != null), "troopers took two of them");
            }
            finally { move((x, y) => new[] { x, y }); }
        }

        /// <summary>
        /// An update that changed how movement is written. The list of deaths says when somebody was down, and a recording that doesn't agree with it can't be used.
        /// </summary>
        static void NewRecording()
        {
            foreach (var make in new Func<Script>[] { () => Script.Standard().Kits(), () => Script.Brawl().Kits() })
            {
                var std = New(make()); string n = std.ModeName + ": "; Ok(std.Players.All(p => p.Macro != null), n + "movement as it is");
                foreach (string how in new[] { "the dead keep their health", "a sample every other second", "nobody has any health" })
                {
                    var x = make(); if (how[0] == 'a') x.Every = 2; else if (how[0] == 't') x.Unblanked = true; else for (int slot = 1; slot <= 8; slot++) x.Stand(slot, 0, x.Dur, 0, 0, 0, 0); var m = New(x); string all = Everything(Saves(101, m), m, m.Players[0]), what = n + how + ", ";
                    Ok(m.Players.All(p => p.Macro == null && p.Score > 0) && !m.Moved && m.Bouts.Count == 0, what + "so there is no macro"); Ok(all.Contains("This match file doesn't say enough about where everyone was and what they did") && !all.Contains("Macro grade") && all.Contains("Damage / min"), what + "and the rest is there");
                }
                // one player's recording that makes no sense doesn't cost everyone theirs
                var y = make(); y.Stand(3, 1, y.Dur, 0, 0, 0, 0); var one = New(y); Ok(one.Players.All(p => p.Macro != null) && one.Players[2].Macro.Away, n + "a player who is never there");
            }
        }

        /// <summary>A match that ended before anyone fought, for example because somebody never got in. It isn't a win, a good game or anything else.</summary>
        static void CalledOff()
        {
            bool count = Uneven.Count; var changed = Uneven.Changed; Uneven.Changed = null;
            try
            {
                foreach (int mode in new[] { 1, 4 })
                {
                    var x = Script.Small(mode, 3); x.Id = eventId++; var m = Match.Load(Script.Pack(Without(Without(x.Bytes(), new[] { 2, 2 }, 11, 12, 33), new[] { 2, 2, 4 }, 3, 4, 5, 8, 9, 10))); var real = New(Script.Small(mode, 3)); string n = m.ModeName + ": "; var s = Saves(101, m, real); var me = m.Players[0];
                    foreach (bool c in new[] { false, true }) { Uneven.Count = c; Ok(m.Empty && !real.Empty && Uneven.Skip(m) && !Uneven.Skip(real) && Canvas.Mine(s, new OverviewState()).SequenceEqual(new[] { real }), n + "it counts nowhere" + (c ? ", whatever you chose for uneven matches" : "")); }
                    string all = Everything(s, m, me); Ok(Analysis.For(m, me).Count == 0 && all.Contains("Called off before it began") && all.Contains("No tips here") && all.Contains("Not in your averages"), n + "its own page says why");
                    Ok(!new[] { "Deathless", "Carried the damage", "Next step", "Count it", "Leave it out", "strong across the board" }.Any(all.Contains), n + "and praises nobody"); Ok(Words(c => c.Overview(Saves(101, m), new OverviewState(), () => { }, q => { })).Any(t => t.StartsWith("No matches with you in them yet")), n + "alone it's no match yet");
                    var a = new Autopost(); a.Decode(DateTime.UtcNow.AddYears(-20).Ticks + "|0|0|"); m.Start = real.Start = DateTime.Now.AddHours(-1); Ok(a.Waiting(s, DateTime.UtcNow).SequenceEqual(new[] { real }), n + "nor does it go to Discord by itself");
                    real.Winner = 16; bool? nobody = real.Won(0) ?? real.Won(1); real.Winner = 1; Ok(nobody == null && real.Won(0) == false && real.Won(1) == true, n + "a winner that is neither team"); Ok(m.Won(0) == null && m.Won(1) == null && !all.Contains("Victory") && !all.Contains("Defeat") && all.Split('\n').Contains("Called off"), n + "nobody won"); Ok(Discord.Summary(s, m, me).StartsWith("**Called off before it began** · " + m.ModeName) && !Discord.Summary(s, m, me).Contains("0/0/0"), n + "as a message: " + Discord.Summary(s, m, me));
                    Ok(s.Fits(m, "called off") && !s.Fits(m, "won") && !s.Fits(m, "lost") && !s.Fits(real, "called off"), n + "the search finds it as what it is");
                    using (var tip = new System.Windows.Forms.ToolTip()) using (var l = new MatchList(s.Me, tip) { Size = new System.Drawing.Size(280, 400), Rows = new List<Match> { real, m } })
                    {
                        string head = ((IEnumerable)typeof(MatchList).GetField("lines", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(l)).Cast<object>().Select(o => (string)o.GetType().GetField("Note").GetValue(o)).First(), one = l.AccessibilityObject.GetChild(1).Name;
                        Ok(head == "0–1" && one.Contains(", called off before it began, ") && !one.Contains("grade") && l.AccessibilityObject.GetChild(0).Name.Contains(", lost, "), n + "and the list of matches: " + head + " / " + one);
                    }
                }
            }
            finally { Uneven.Count = count; Uneven.Changed = changed; }
        }
    }
}
