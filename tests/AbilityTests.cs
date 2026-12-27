using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace DeadlockReport
{
    /// <summary>
    /// The Abilities tab on made-up matches: which part of a kit a name in the file belongs to, numbers worked out by hand, what is called
    /// strong or low, the tips, and what every page says. Names come from the list in the pack, so a change to the game doesn't break these.
    /// </summary>
    static partial class Tests
    {
        static void Abilities() { KitNames(); SkillNumbers(); SkillUpgradeTimes(); SkillUsual(); SkillTips(); SkillRecord(); SkillPages(); SkillText(); }

        static bool Near(double a, double b) { return Math.Abs(a - b) < 1e-6; }
        const string Stun = "Citadel_Graph_CrowdControl_Stun", Root = "Citadel_Graph_CrowdControl_Root", Slowed = "Citadel_Graph_CrowdControl_Slow", Resist = "Citadel_Graph_Mitigation_SpiritResist";

        /// <summary>Which part of a hero's kit every name in the file belongs to.</summary>
        static void KitNames()
        {
            var all = Assets.Abilities.ToList(); var heroes = all.Select(a => a.Hero).Distinct().ToList(); int whole = heroes.Count(h => Assets.Four(h).All(a => a != null)); Ok(all.Count > 120 && whole > 25, "the pack has " + all.Count + " abilities, and all four of " + whole + " heroes");
            Ok(all.All(a => a.Name.Trim() == a.Name && a.Name != "" && !new[] { a.Desc, a.Name }.Concat(a.Tiers).Any(t => t.IndexOfAny("<>{}\t_".ToCharArray()) >= 0 || t.Contains(".:") || t.Contains("  ") || t.StartsWith("#"))), "what they are called and do is in plain text"); Ok(all.Count(a => a.Desc.Length > 20 && a.Tiers.All(t => t != "")) > 100 && all.Count(a => Assets.AbilityIcon(a.Id) != null) > 100, "with descriptions, upgrades and pictures");
            Ok(all.All(a => ReferenceEquals(Assets.Ability(a.Id), a) && ReferenceEquals(Assets.AbilityByClass(a.Class), a)) && Assets.Ability(5) == null && Assets.AbilityByClass(null) == null && Assets.Four(999) == null, "and each is found by its number and its name");

            var sinclair = heroes.FirstOrDefault(h => Assets.Four(h)[3] != null && Assets.Four(h)[3].Class == "ability_magician_copyult"); string wrong = "";
            foreach (var a in all) foreach (string end in new[] { "", "_dot", "_part_two" })
                {
                    string n = a.Class + end; if (end != "" && Assets.AbilityByClass(n) != null) continue; int own = a.Slot > 0 ? a.Slot - 1 : 3, other = heroes.First(h => h != a.Hero && h != sinclair);
                    if (Kit.Part(a.Hero, n) != own || Kit.Part(other, n) != Kit.Other || sinclair != 0 && a.Hero != sinclair && end == "" && Kit.Part(sinclair, n) != 3 && !n.EndsWith("defer_damage") && !n.EndsWith("adrenaline_rush")) wrong += " " + n;
                    if (Kit.Say(n, a.Hero).IndexOf('_') >= 0 || Kit.Say(n, 1) == "") wrong += " says " + Kit.Say(n, a.Hero);
                }
            Ok(wrong == "", "every ability counts for its own hero, and a copied one as Sinclair's ultimate" + wrong);
            foreach (var q in new[] { new[] { "citadel_weapon_werewolf_claws_x", "ability_werewolf_transformation" }, new[] { "citadel_weapon_priest_crossbow_x", "ability_priest_weaponswap" }, new[] { "ability_baba_bench_melee", "ability_baba_bench_run" } })
            { var a = Assets.AbilityByClass(q[1]); if (a != null) Ok(Kit.Owner(q[0]) == a && Kit.Part(a.Hero, q[0]) == (a.Slot > 0 ? a.Slot - 1 : 3), q[0] + " is part of " + a.Name); }
            Same(new[] { "upgrade_anything", "ability_melee_atlas", "citadel_ability_melee_x", "citadel_weapon_inferno_set", "x_primary_weapon_y", "Bullet", "Ability", "Melee", "Misc", "UnknownAbility", "citadel_ability_zip_line", "", "_", "junk" }.Select(n => Kit.Part(1, n)), "6 5 5 4 4 -1 -1 -1 -1 -1 7 7 7 7", "items, melee, guns, the file's own sums and everything else");
            var late = Assets.AbilityByClass("citadel_ability_shiv_defer_damage"); if (late != null) Ok(Kit.Part(late.Hero, late.Class) == late.Slot - 1 && Kit.Part(1, late.Class) == Kit.Other && Kit.Say(late.Class, 1) == "Delayed by " + Assets.Hero(late.Hero) + "'s " + late.Name, "damage an enemy's ability held back isn't the ability's own");
            foreach (string n in new[] { "citadel_ability_zip_line", "base_stat_regen", "modifier_citadel_in_fountain", "medic_trooper_x", "citadel_pickup_health_x", "survival_powerup_x", "ability_melee_x", "citadel_weapon_x_crit", "citadel_weapon_x_alt", "citadel_weapon_x", "nothing_we_know", "" }) Ok(Kit.Say(n, 1).Length > 3 && Kit.Say(n, 1).IndexOf('_') < 0, "in words: " + n + " is " + Kit.Say(n, 1));
            Same(new[] { Stun, Root, Slowed, "Citadel_Graph_CrowdControl_", "Citadel_Graph_CrowdControl_New", "Stun", "" }.Select(Kit.ControlOf), "0 1 7 -1 -1 -1 -1", "kinds of control"); Ok(Kit.Control[Kit.Slow] == "Slow" && Enumerable.Range(0, Kit.Control.Length).All(k => Skills.Doing(k).Length > 3), "and a word for each");

            // a damaged file can make up names without end
            var kept = (Dictionary<string, AbilityInfo>)typeof(Kit).GetField("known", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null); for (int i = 0; i < 6000; i++) Kit.Part(1, "made_up_" + i); Ok(kept.Count <= 5000 && Kit.Part(1, "made_up_5999") == Kit.Other && Kit.Part(1, Assets.Four(1)[0].Class + "_x") == 0, "made-up names don't pile up: " + kept.Count); lock (kept) kept.Clear();
            Func<string, bool> reads = l => AbilityInfo.Read(l.Split('|')) != null; Ok(reads("a|5|Name|class|1|2|ult|What it does|one|two|three") && reads("a|4294967295|Name|class|1|0|") && AbilityInfo.Read("a|5|Name|class|1|2|ult|What it does|one".Split('|')).Tiers.SequenceEqual(new[] { "one", "", "" }), "a line of the list");
            Ok(!new[] { "a|5|Name|class|1|2", "a|x|Name|class|1|2|", "a|5|Name|class|x|2|", "a|5|Name|class|1|5|", "a|5|Name|class|1|-1|", "a|5||class|1|2|", "a|5|Name||1|2|", "a|-5|Name|class|1|2|", "a" }.Any(reads), "and lines that aren't one");
        }

        /// <summary>One match with every kind of number in it, all worked out by hand.</summary>
        static void SkillNumbers()
        {
            var x = Hand(); var m = Match.Load(x.File()); Player p = m.Players[0], mate = m.Players[1], e4 = m.Players[3], e5 = m.Players[4]; string a = "by hand: ";
            Ok(m.Players.Select((q, i) => q.Place == i).All(q => q) && Skills.Known(m) && !Skills.Known(Match.Load(Script.Small(1, 3).File())), a + "a file that says which ability did what, and one with only totals");
            Same(Enumerable.Range(0, Kit.Parts).Select(k => p.Sum(Kit.Damage, k)), "5000 0 0 2000 2500 300 200 100", a + "damage to heroes by part"); Same(new[] { p.To(Kit.Damage, 0, e4), p.To(Kit.Damage, 0, e5), p.To(Kit.Damage, 3, e5), p.To(Kit.Damage, 3, e4), p.To(Kit.Damage, 0, mate) }, "4000 1000 2000 0 0", a + "and by enemy");
            Same(p.Rest, "800 0 0 0 5000 0 0 0", a + "damage to what isn't a hero"); Same(new[] { p.Sum(Kit.Blocked, 0), p.Sum(Kit.Blocked, 3), p.To(Kit.Blocked, 0, e4), p.To(Kit.Blocked, 3, e5), e4.Sum(Kit.Blocked, 0) }, "1000 2000 1000 2000 700", a + "what the other side took off");
            Same(new[] { p.Sum(Kit.Healed, 1), p.Sum(Kit.Regen, 1), p.To(Kit.Healed, 1, p), p.To(Kit.Healed, 1, mate), p.To(Kit.Regen, 1, mate) }, "500 50 300 200 50", a + "health"); Same(new[] { e4.Fatal, e5.Fatal, p.Fatal }, "2000 1000 1000", a + "damage in the fights each died in, without the file's own sums");
            Ok(Skills.Dealt(p) == 7000 && Skills.Rest(p) == 800 && Near(Skills.Share(p), 7000 / 10100.0) && Near(Skills.Stopped(p), .3) && Skills.Health(p) == 1250, a + "the numbers at the top"); Ok(Near(Skills.Worth(m, p, 0), .6) && Near(Skills.Worth(m, p, 3), 1) && Near(Skills.Worth(m, p, Kit.Gun), .4) && Near(Skills.Worth(m, p), 1.6) && Near(Skills.Worth(m, mate), .8) && Near(Skills.Worth(m, e4), .5), a + "each death is shared out by the damage that led to it");
            Ok(Near(m.Team(0).Sum(q => Enumerable.Range(0, Kit.Parts).Sum(k => Skills.Worth(m, q, k))), 2.8), a + "with a bit for the troopers"); Ok(Near(Skills.Holding(p, false), 4) && Near(Skills.Holding(p, true), 9) && Near(Skills.HeldFor(m, p, false), 3) && Near(Skills.HeldFor(m, p, true), 0) && Near(Skills.On(m, p, 1), 3) && Near(Skills.On(m, e4, 0), 1.5) && Near(Skills.By(p, 0), 4) && Skills.By(mate, 0) == 0, a + "control, with slows on their own");
            var none = new Player(); Ok(Skills.Share(none) == -1 && Skills.Stopped(none) == -1 && Skills.Dealt(none) == 0 && Skills.Holding(none, false) == 0 && none.Sum(0, 0) == 0 && none.To(0, 0, p) == 0, "someone who did nothing");

            var s = Saves(101, m); var r = Skills.For(s, m, p); var k0 = r.Four[0]; Skill k1 = r.Four[1], k2 = r.Four[2], k3 = r.Four[3];
            Ok(r.Total == 13500 && r.Parts[Kit.Other] == 3500 && r.Dealt == 7000 && Near(r.Worth, 1.6) && Near(r.AvgWorth, 1.3 / 5) && r.TeamKills == 3 && r.Team == m.Team(0).Sum(q => q.Cur(St.Damage)), "what the file leaves out of the scoreboard's number is counted as something else");
            Ok(k0.Damage == 5000 && k0.Rest == 800 && k0.Cut == 90 && Near(k0.Kills, .6) && k0.Rank == 1 && k0.Ranked == 3 && k3.Rank == 2 && k1.Rank == 0 && Near(k0.Stopped, 1 / 6.0) && Near(k3.Stopped, .5), "the first ability"); Ok(k1.Healed == 500 && k1.Regen == 50 && k1.Mates == 250 && k1.Output == 550 && k2.Absorbed == 700 && k2.Output == 700, "one that heals and one that protects");
            Func<string> most = () => { var again = Match.Load(Hand().File()); return Skills.For(Saves(101, again), again, again.Players[0]).Lines.First(l => l.Label == "Did the most").Text; }; Ok(most().Contains(", worth about 1.0 kill.") && In("de-DE", most).Contains(", worth about 1,0 kill."), "one kill is one kill in every region: " + In("de-DE", most));
            Same(k0.Curve.Select(v => Math.Round(v * 3)), "800 800 1300 1300 800", "over the match, with a part that came later"); Same(r.Curves[0].Select(v => Math.Round(v * 3)), "800 800 1300 2300 1800", "all abilities together"); Same(r.Curves[1].Select(v => Math.Round(v * 3)), "500 500 500 500 500", "and the gun"); Ok(Near(r.Curves[2].Sum() * 3, 600), "melee, items and the rest");
            Ok(k0.On.Count == 2 && k0.On[0].Key == e4 && k0.On[0].Value == 4000 && k0.Split.Count == 2 && k0.Split[0].Key == "Direct" && k0.Split[0].Value == 4000 && k0.Split[1].Key == "Damage over time" && k0.Split[1].Value == 1000 && k3.Split.Count == 0, "who it hit, and what it is made of");
            Ok(k0.Also == "Other targets" && k0.AlsoN == 800 && k1.Also == "Healed" && k1.AlsoN == 500 && k1.Notes.Count == 0 && k1.Pros.Count == 0 && k2.Also == "Absorbed" && k0.Notes.Any(t => t.StartsWith("Hit " + Assets.Hero(4) + " hardest, for 4,000 (80% of it)")) && k0.Notes.Any(t => t == "Its damage: 80% direct and 20% damage over time") && k0.Pros.Any(t => t == "Stopped 90 enemy healing"), "said once each, and too little to mention isn't: " + string.Join(" | ", k0.Notes.Concat(k0.Pros).Concat(k1.Notes).ToArray()));
            Ok(r.Foes.Count == 1 && r.Foes[0].Info == Assets.Four(4)[0] && r.Foes[0].Damage == 1200 && r.Foes[0].On[0].Key == e4 && Near(r.Foes[0].Kills, .5) && Near(r.Foes[0].Stopped, 700 / 1900.0), "what hurt the player"); Ok(r.Four.All(k => k.Tag == "" && k.Usual == 0 && k.Verdict == 0), "nothing to compare with yet");

            // the match cut into stretches: a short one at the end goes with the one before
            Func<int, string> cut = dur => string.Join(" ", Skills.Cut(Match.Load(new Script(1, 1, dur, 0) { Id = 7810 }.File())).Select(q => q.A + "-" + q.B + ":" + q.From + "," + q.To).ToArray());
            Same(new[] { cut(900), cut(600), cut(100), cut(640) }, "0-180:-1,0 180-360:0,1 360-540:1,2 540-720:2,3 720-900:3,4 0-180:-1,0 180-360:0,1 360-600:1,3 0-100:-1,0 0-180:-1,0 180-360:0,1 360-540:1,2 540-640:2,3", "stretches"); Ok(Skills.Cut(new Match()).Count == 0, "and none without samples");
        }
        /// <summary>Three against three, 15 minutes of Standard: slot 1 kills two enemies, a teammate the third, and dies once.</summary>
        static Script Hand()
        {
            var x = new Script(1, 3, 900, 0) { Id = 7800 }; string gun = "citadel_weapon_x"; x.Die(4, 300, 1, 20).Die(4, 600, 2, 20).Die(5, 610, 1, 20).Die(1, 700, 4, 20);
            x.Did(1, Mx.Damage, x.Of(1, 0), 4, 3000).Did(1, Mx.Damage, x.Of(1, 0, "_dot"), 4, 1000, 360, 720).Did(1, Mx.Damage, x.Of(1, 0), 5, 1000).Did(1, Mx.Damage, x.Of(1, 3), 5, 2000, 540, 900).Did(1, Mx.Damage, x.Of(1, 0), 0, 800);
            x.Did(1, Mx.Damage, gun, 4, 2500).Did(1, Mx.Damage, gun, 0, 5000).Did(1, Mx.Damage, "ability_melee_x", 4, 300).Did(1, Mx.Damage, "upgrade_x", 6, 200).Did(1, Mx.Damage, "something", 6, 100);
            x.Did(1, Mx.Lethal, x.Of(1, 0), 4, 600).Did(1, Mx.Lethal, "Ability", 4, 600).Did(1, Mx.Lethal, gun, 4, 400).Did(2, Mx.Lethal, x.Of(2, 0), 4, 800).Did(0, Mx.Lethal, "trooper", 4, 200).Did(1, Mx.Lethal, x.Of(1, 3), 5, 1000).Did(4, Mx.Lethal, x.Of(4, 0), 1, 500).Did(5, Mx.Lethal, gun, 1, 500);
            x.Did(4, Mx.Mitigated, x.Of(1, 0), 1, 1000).Did(4, Mx.MitigatedBy, Resist, 1, 1000).Did(5, Mx.Mitigated, x.Of(1, 3), 1, 2000).Did(5, Mx.MitigatedBy, "upgrade_x", 1, 2000).Did(1, Mx.Mitigated, x.Of(4, 0), 4, 700).Did(1, Mx.MitigatedBy, x.Of(1, 2), 4, 700);
            x.Did(1, Mx.Healing, x.Of(1, 1), 1, 300).Did(1, Mx.Healing, x.Of(1, 1), 2, 200).Did(1, Mx.Regen, x.Of(1, 1), 2, 50).Did(1, Mx.HealPrevented, x.Of(1, 0), 4, 90).Did(4, Mx.Damage, x.Of(4, 0), 1, 1200);
            return x.Did(1, Mx.CrowdControl, Stun, 4, 1500).Did(1, Mx.CrowdControl, Stun, 5, 2500).Did(1, Mx.CrowdControl, Slowed, 4, 9000).Did(4, Mx.CrowdControl, Root, 1, 3000).Did(4, Mx.CrowdControl, "Citadel_Graph_CrowdControl_New", 1, 9000);
        }

        /// <summary>When abilities were unlocked and upgraded, also when the file skips a step, and items that are put into one.</summary>
        static void SkillUpgradeTimes()
        {
            var info = Assets.ByName("Mystic Slow") ?? Assets.ByName("Healbane"); var f = Assets.Four(1); Func<Script, Skill[]> four = z => { var q = Match.Load(z.File()); return Skills.For(Saves(101, q), q, q.Players[0]).Four; };
            var x = Hand(); x.Point(1, 60, 0, 0).Point(1, 200, 0, 1).Point(1, 400, 0, 2).Point(1, 500, 0, 3).Point(1, 300, 1, 2).Point(1, 450, 3, 0).Buy(1, 100, info.Id, f[0].Id).Buy(1, 120, info.Id, f[1].Id, 0, 300); var k = four(x);
            Same(k.SelectMany(q => q.At), "60 200 400 500 300 300 300 -1 -1 -1 -1 -1 450 -1 -1 -1", "each ability's steps"); Same(k.Select(q => q.Level), "3 2 -1 0", "and how far it got"); Same(k.Select(q => q.Held), "840 600 900 450", "seconds it was there to use"); Ok(Near(k[0].PerMin, 5000 / 14.0), "a minute from when it was unlocked");
            Ok(k[0].Into.Count == 1 && k[0].Into[0] == info && k[1].Into.Count == 0 && k[0].Notes.Contains("Imbued with " + info.Name), "an item put into it, unless it was sold"); var m = Match.Load(x.File()); Ok(m.Players[0].Items.Count == 8 && m.Players[0].Items.Count(b => b.Points < 0) == 2 && Items.For(Saves(101, m), m, m.Players[0]).Items.Count == 1, "points aren't items");
            var b4 = new Script(4, 3, 600, 0) { Id = 7820 }; b4.Did(1, Mx.Damage, b4.Of(1, 0), 4, 900).Point(1, 200, 0, 1).Point(1, 400, 0, 3); k = four(b4); Same(k.SelectMany(q => q.At), "0 200 400 400 0 -1 -1 -1 0 -1 -1 -1 0 -1 -1 -1", "Street Brawl starts with all of them"); Same(four(Hand().Point(1, 60, 0, 0).Quit(1, 500)).Select(q => q.Held).Take(2), "440 500", "nobody uses them after leaving");
            x = Hand().Count(1, Aim.UnspentPoints, 77); m = Match.Load(x.File()); b4.Count(1, Aim.UnspentPoints, 77); Ok(m.Players[0].UnspentPoints == 77 && m.Players[1].UnspentPoints == 0 && Match.Load(b4.File()).Players[0].UnspentPoints == 0, "points left unspent are only counted in Standard");
        }

        /// <summary>Strong, typical or low, next to the same ability in other saved matches of the same mode.</summary>
        static void SkillUsual()
        {
            Func<long, int, int, int, int, Match> make = (id, mode, side, damage, full) => { var x = new Script(mode, side, 600, 0) { Id = id }; x.Did(1, Mx.Damage, x.Of(1, 0), side + 1, damage).Did(1, Mx.Damage, "citadel_weapon_x", side + 1, 3000); if (full > 0) for (int n = mode == 4 ? 1 : 0; n < 4; n++) x.Point(1, full - 30 + 10 * n, 0, n); return Match.Load(x.File()); };
            var past = Enumerable.Range(0, 4).Select(i => make(7830 + i, 4, 3, 1000, 300)).ToList(); Func<Match, Skill> judge = m => Skills.For(Saves(101, past.Concat(new[] { m }).ToArray()), m, m.Players[0]).Four[0]; int next = 7840;
            foreach (var q in new[] { new { D = 1300, T = "Strong", V = 1 }, new { D = 1299, T = "Typical", V = 0 }, new { D = 600, T = "Typical", V = 0 }, new { D = 599, T = "Low output", V = -1 } }) { var k = judge(make(next++, 4, 3, q.D, 300)); Ok(k.Tag == q.T && k.Verdict == q.V && k.UsualN == 4 && Near(k.Usual, 100), q.D + " where 1,000 is usual: " + k.Tag + ", usual " + k.Usual); }
            var wide = judge(make(next++, 4, 6, 1000, 300)); Ok(wide.Tag == "Low output" && Near(wide.Usual, 200), "in a lobby that fought twice as much, the same is little: " + wide.Tag + ", usual " + wide.Usual); Ok(judge(make(next++, 4, 6, 2000, 300)).Tag == "Typical", "and twice as much is usual");
            var other = judge(make(next++, 1, 3, 1000, 300)); Ok(other.Tag == "" && other.UsualN == 0, "Standard isn't compared with Street Brawl"); past.RemoveRange(2, 2); Ok(judge(make(next++, 4, 3, 1000, 300)).Tag == "", "two others are too few"); past.Clear(); for (int i = 0; i < 5; i++) past.Add(make(7860 + i, 4, 3, i < 2 ? 0 : 1000, 300)); Ok(judge(make(next++, 4, 3, 1000, 300)).Usual == 0, "an ability most of them didn't use has no usual output");

            // under 3% of what the others did a minute, here and usually, nothing is said about it
            var probe = make(8109, 4, 3, 1000, 300); double pace = probe.Players.Skip(1).Average(q => (double)q.Cur(St.Damage)) / 10; int over = (int)Math.Ceiling(.3 * pace - 1e-9), under = over - 1, group = 8110; Ok(over > 30, "a line to stand on: " + over);
            foreach (var q in new[] { new { Was = under, Now = under, T = "Too little to judge", V = 0 }, new { Was = under / 3, Now = under, T = "Too little to judge", V = 0 }, new { Was = under, Now = under / 3, T = "Too little to judge", V = 0 }, new { Was = under, Now = 0, T = "Nothing recorded", V = 0 }, new { Was = under, Now = over, T = "Typical", V = 0 }, new { Was = under / 3, Now = over, T = "Strong", V = 1 }, new { Was = over, Now = under / 3, T = "Low output", V = -1 } })
            {
                past.Clear(); for (int i = 0; i < 4; i++) past.Add(make(group + i, 4, 3, q.Was, 300)); var now = make(group + 4, 4, 3, q.Now, 300); group += 10; var r = Skills.For(Saves(101, past.Concat(new[] { now }).ToArray()), now, now.Players[0]); var k = r.Four[0];
                Ok(k.Tag == q.T && k.Verdict == q.V && k.Little == (over > Math.Max(q.Was, q.Now)) && Near(k.Usual, q.Was / 10.0), q.Was + " before and " + q.Now + " now, with the line at " + over + ": " + k.Tag); Ok(r.Lines.Any(z => z.Label == "Least from") == q.V < 0 && k.Pros.Concat(k.Cons).Any(z => z.Contains("usually gets")) == (q.V != 0), "and only then is it praised or blamed");
            }
            var troops = new Script(4, 3, 600, 0) { Id = 8200 }; troops.Did(1, Mx.Damage, troops.Of(1, 0), 0, 900).Did(1, Mx.Damage, "citadel_weapon_x", 4, 3000); var tm = Match.Load(troops.File()); var t0 = Skills.For(Saves(101, tm), tm, tm.Players[0]).Four[0]; Ok(t0.Tag == "No hero damage" && t0.Also == "Other targets" && t0.AlsoN == 900, "one that only hit troopers: " + t0.Tag);

            past.Clear(); for (int i = 0; i < 4; i++) past.Add(make(7870 + i, 1, 3, 1000, 300)); Func<int, Skill> at = full => judge(make(next++, 1, 3, 1000, full)); Func<Skill, string, bool> notes = (k, t) => k.Notes.Any(n => n.Contains(t)); var early = at(210);
            Ok(early.UsualFull == 300 && notes(early, "Fully upgraded at 3:30, 1:30 earlier than usual") && !early.Pros.Concat(early.Cons).Any(t => t.Contains("pgraded")), "upgraded early, which is neither good nor bad"); Ok(!notes(at(240), "pgraded") && !notes(at(400), "pgraded") && notes(at(420), "2:00 later than usual"), "about as always, and late");
            var half = new Script(1, 3, 600, 0) { Id = next++ }; half.Did(1, Mx.Damage, half.Of(1, 0), 4, 1000).Point(1, 50, 0, 0).Point(1, 90, 0, 1); var hm = Match.Load(half.File()); Ok(notes(judge(hm), "Never fully upgraded. " + Assets.Hero(1) + " usually has it by 5:00"), "never finished");

            // a stretch without it while everybody else fought
            var quiet = new Script(1, 3, 900, 0) { Id = next++ }; quiet.Did(1, Mx.Damage, quiet.Of(1, 0), 4, 2000, 0, 360).Did(1, Mx.Damage, quiet.Of(1, 0), 5, 1000, 720, 900); var qm = Match.Load(quiet.File()); Ok(judge(qm).Cons.Contains("Did nothing from 6:00 to 12:00, while the lobby kept fighting"), "a quiet spell: " + string.Join(" | ", judge(qm).Cons.ToArray()));
            foreach (var p in qm.Players) foreach (var n in p.Snaps) n.V[St.Damage] = 100; Ok(!judge(qm).Cons.Any(t => t.StartsWith("Did nothing")), "but not when nobody fought");
        }

        /// <summary>The four things the Tips tab says about abilities, each just over and just under its line.</summary>
        static void SkillTips()
        {
            Func<Script, string, Insight> tip = (x, key) => { var m = Match.Load(x.File()); return Analysis.For(m, m.Players[0]).FirstOrDefault(t => t.Key == key); }; int id = 7900;
            Func<int, int, int, int, Script> kills = (mode, deaths, mine, rival) => { var x = new Script(mode, 3, 900, 0) { Id = id++ }; for (int i = 0; i < deaths; i++) x.Die(4, 100 + 100 * i, 1, 20); x.Die(1, 850, 4, 20); return x.Did(1, Mx.Damage, x.Of(1, 1), 4, 3000).Did(1, Mx.Lethal, x.Of(1, 1), 4, mine).Did(2, Mx.Lethal, x.Of(2, 0), 4, 1000 - mine).Did(4, Mx.Lethal, x.Of(4, 2), 1, rival); };
            var t1 = tip(kills(4, 2, 750, 1), "finisher"); Ok(t1 != null && t1.Good && t1.Title == Assets.Four(1)[1].Name + " decided fights" && t1.Detail.StartsWith("Worth about 1.5 of your team's 2 kills"), "one and a half kills in Street Brawl: " + (t1 == null ? "" : t1.Title + ", " + t1.Detail)); Ok(tip(kills(4, 2, 740, 1), "finisher") == null && tip(kills(1, 5, 590, 1), "finisher") == null && tip(kills(1, 5, 610, 1), "finisher") != null, "Standard asks for three"); Ok(tip(kills(4, 4, 500, 1), "finisher") == null, "only the best in the lobby");

            Func<int, int, Script> hold = (mine, others) => { var x = new Script(4, 3, 600, 0) { Id = id++ }; x.Did(1, Mx.Damage, x.Of(1, 0), 4, 1000).Did(1, Mx.CrowdControl, Stun, 4, mine).Did(1, Mx.CrowdControl, Slowed, 4, 90000); for (int e = 2; e <= 6; e++) x.Did(e, Mx.CrowdControl, Root, e <= 3 ? 4 : 1, others); return x; };
            var t2 = tip(hold(12000, 8000), "control"); Ok(t2 != null && t2.Good && t2.Detail.Contains("for 12 s, the most in the lobby. The others averaged 8 s."), "held them half as long again as the others: " + (t2 == null ? "" : t2.Detail)); Ok(tip(hold(11900, 1000), "control") == null && tip(hold(15000, 10100), "control") == null, "but not under 12 seconds, or when everybody does");

            var shred = new[] { "Mystic Vulnerability", "Spirit Shredder", "Escalating Exposure" }.Select(Assets.ByName).FirstOrDefault(i => i != null && i.Shreds("Spirit Resist"));
            Func<int, string, bool, int, Script> into = (off, by, item, gun) =>
            {
                var x = new Script(4, 3, 600, 0) { Id = id++ }.Point(2, 30, 0, 0); x.Did(1, Mx.Damage, x.Of(1, 0), 4, 10000 - off).Did(1, Mx.Damage, "citadel_weapon_x", 4, gun).Did(4, Mx.Mitigated, x.Of(1, 0), 1, off).Did(4, Mx.MitigatedBy, by, 1, off); for (int e = 2; e <= 6; e++) { int foe = e <= 3 ? 4 : 1; x.Did(e, Mx.Damage, x.Of(e, 0), foe, 7000).Did(foe, Mx.Mitigated, x.Of(e, 0), e, 3000); } return item && shred != null ? x.Buy(1, 60, shred.Id) : x;
            };
            var t3 = tip(into(4000, Resist, false, 1000), "resist"); Ok(t3 != null && !t3.Good && t3.Detail.StartsWith("40% of your ability damage was stopped, where the rest of the lobby lost 30%."), "into resist: " + (t3 == null ? "" : t3.Detail)); Ok(tip(into(3900, Resist, false, 1000), "resist") == null && tip(into(4000, "upgrade_x", false, 1000), "resist") == null && tip(into(4000, Resist, false, 9100), "resist") == null, "not for less, for something other than resist, or for who plays with the gun");
            if (shred != null) Ok(tip(into(4000, Resist, true, 1000), "resist") == null, "nor with " + shred.Name + " in the build");

            Func<int, int, int, Script> points = (mode, mine, others) => { var x = new Script(mode, 3, 600, 0) { Id = id++ }.Count(1, Aim.UnspentPoints, mine); for (int e = 2; e <= 6; e++) x.Count(e, Aim.UnspentPoints, others + e - 4); return x; };
            var t4 = tip(points(1, 60, 40), "points"); Ok(t4 != null && !t4.Good && t4.Detail.Contains("60 in all when they are counted once a minute, where the middle of the lobby had 40."), "points left lying around, in a file without abilities too: " + (t4 == null ? "" : t4.Detail)); Ok(tip(points(1, 59, 40), "points") == null && tip(points(1, 44, 4), "points") == null && tip(points(4, 90, 10), "points") == null, "not under the line, and never in Street Brawl");

            var full = Match.Load(new Script(1, 3, 600, 0) { Id = id++ }.Kits().File()); var brawl = Match.Load(new Script(4, 3, 600, 0) { Id = id++ }.Kits().File()); var bare = Match.Load(new Script(1, 3, 600, 0) { Id = id++ }.File());
            foreach (string k in new[] { "finisher", "control", "resist" }) Ok(Patterns.Counts(k, full) && Patterns.Counts(k, brawl) && !Patterns.Counts(k, bare) && Canvas.Label(k, false) != k && HeroReport.Advice(k, k != "resist")[0].Length > 20, k + " is counted where the file says which ability did what, and explained");
            Ok(Patterns.Counts("points", full) && Patterns.Counts("points", bare) && !Patterns.Counts("points", brawl) && Canvas.Label("points", false) != "points" && HeroReport.Advice("points", false).All(q => q.Length > 20), "points only in Standard");
        }

        /// <summary>Your abilities over several matches, and the two records.</summary>
        static void SkillRecord()
        {
            Func<int, int, int, Match> make = (i, damage, winner) => { var x = new Script(4, 3, 600, winner) { Id = 7950 + i }; x.Die(4, 100, 1, 20); return Match.Load(x.Did(1, Mx.Damage, x.Of(1, 0), 4, damage).Did(1, Mx.Damage, x.Of(1, 3), 5, 500).Did(1, Mx.Lethal, x.Of(1, 3), 4, 1000).Did(4, Mx.Mitigated, x.Of(1, 0), 1, damage).Did(1, Mx.Healing, x.Of(1, 1), 1, 300).Did(1, Mx.CrowdControl, Stun, 4, 1000 * i).Point(1, 200 + 10 * i, 0, 3).File()); };
            var ms = Enumerable.Range(0, 4).Select(i => make(i, i < 2 ? 3000 : 1000, i < 2 ? 0 : 1)).ToList(); var ps = ms.Select(q => q.Players[0]).ToList(); var l = Skills.Record(ms, ps); var a = l[0]; Ok(l.Count == 4 && l.All(q => q.Hero == 1 && q.Games == 4) && a.Info == Assets.Four(1)[0], "a row for each ability");
            Ok(a.Damage == 2000 && Near(a.Share, 8000 / ps.Sum(p => (double)p.Cur(St.Damage))) && Near(a.Cut, .5) && Near(a.Wins, 300) && Near(a.Losses, 100) && a.Full == 215 && a.Kills == 0 && l[3].Kills == 1 && l[1].Health == 300 && l[1].Cut == -1 && l[3].Full == -1, "its averages, in wins and in losses"); Same(a.Each, "300 300 100 100", "and match by match, the newest first"); Ok(l[2].Nothing && !a.Nothing, "one the file knows nothing of");
            string say = Skills.Read(l, 4), n0 = Assets.Four(1)[0].Name, n3 = Assets.Four(1)[3].Name; Ok(say.StartsWith(n0 + " does the most damage") && say.Contains(n3 + " is worth the most, about 1.0 kills a match.") && say.Contains("Wins and losses differ the most for " + n0 + ": 300 a minute when you win, 100 when you lose.") && say.EndsWith("Enemies stop 50% of " + n0 + ", so look at who has spirit resist before you use it."), "in words: " + say); Ok(!Skills.Read(l, 3).Contains("Wins and losses") && Skills.Read(new List<SkillLine>(), 4) == "", "three games are too few for that");
            var bare = Match.Load(Script.Small(4, 3).File()); Ok(Skills.Record(new List<Match> { bare }, new List<Player> { bare.Players[0] }).Count == 0 && Skills.Record(ms.Concat(new[] { bare }).ToList(), ps.Concat(new[] { bare.Players[0] }).ToList())[0].Games == 4, "matches with only totals are left out");
            var s = Saves(101, ms.ToArray()); var best = Records.All(s, ms.OrderBy(q => q.Id).ToList()); Ok(best.Any(b => b.Label == "Most damage with one ability" && b.Value == 3000) && best.Any(b => b.Label == "Longest hold on enemies" && b.Value == 3 && b.M == ms[3]), "personal bests with abilities");
        }

        /// <summary>What the tab says on every kind of match, the way in from the overview, and the tables on the hero page and at home.</summary>
        static void SkillPages()
        {
            bool demo = Program.Demo; Program.Demo = false; var was = Theme.Look;
            try
            {
                var std = Script.Standard().Kits(); std.Id = 8001; var brawl = Script.Brawl().Kits(); brawl.Id = 8002; var hits = new List<Hit>(); int tab = -1; Player seen = null; Func<SteamData, Match, Player, int, List<string>> page = (d, q, who, t) => Words(c => c.Report(d, q, who, z => seen = z, t, z => tab = z), hits);
                foreach (var x in new[] { std, brawl })
                {
                    var m = Match.Load(x.File()); var s = Saves(101, m); var p = m.Players[0]; string n = m.ModeName + ": "; var w = page(s, m, p, Canvas.SkillTab); var f = Assets.Four(p.Hero);
                    foreach (string t in new[] { "Ability damage", "Of your damage", "Worth in kills", "Stopped by enemies", "Healed or absorbed", "Enemies held", "Effect on the game", "Your abilities in your team's total", "Both teams' abilities", "Ability by ability", "Where your damage to heroes came from", "Damage a minute", "Your abilities against each enemy", "When you upgraded them", "Enemy abilities that hurt you most", "Control, both ways", "You held them", "They held you", "Abilities in this lobby" }) Ok(w.Contains(t), n + "the tab has " + t);
                    Ok(f.All(a => w.Count(t => t == a.Name) >= 3), n + "all four abilities by name"); Ok(!w.Any(t => t.Contains("_") || t.Contains("NaN") || t.Contains("∞") || t.Contains("  .") || t.Contains("..")), n + "no codes or odd numbers: " + w.FirstOrDefault(t => t.Contains("_") || t.Contains("NaN") || t.Contains("∞") || t.Contains("..")));
                    Ok(Any(w, "Round 1") == m.Brawl && Any(w, "Street Brawl gives everyone the same points") == m.Brawl, n + "rounds and points"); Ok(hits.Any(h => h.Tip != null && h.Tip.Contains(f[0].Desc)) && hits.Any(h => h.Tip != null && h.Tip.Contains(f[1].Tiers[0])), n + "the game's own words on hover");
                    var others = hits.Where(h => h.Click != null && h.Tip != null && h.Tip.EndsWith("click to see this match from their side")).ToList(); Ok(others.Count == 8, n + "everyone in the lobby can be opened"); others.Last().Click(); Ok(seen != null, n + "and is");
                    foreach (var q in m.Players) Ok(page(s, m, q, Canvas.SkillTab).Count > 100, n + "from the side of " + Assets.Hero(q.Hero));
                    w = page(s, m, p, 0); Ok(w.Contains("Your abilities") && f.All(a => w.Contains(a.Name)), n + "the overview has them in brief"); hits.First(h => h.Click != null && h.Tip == "Open the Abilities tab").Click(); Ok(tab == Canvas.SkillTab, n + "and leads to the tab"); w = Words(c => c.Report(s, m, p, null), hits); Ok(w.Contains("Your abilities") && !Any(w, "Full ability breakdown") && hits.All(h => h.Click == null), n + "so has the picture, with nothing to click");
                    Theme.Apply(new Look { Hidden = new HashSet<string> { "abilities" } }); Ok(!Words(c => c.Report(s, m, p, null)).Contains("Your abilities") && page(s, m, p, 0).Contains("Your abilities"), n + "the picture can do without them, the page keeps them"); Theme.Apply(was);
                    w = Words(c => { c.Still = true; return c.Report(s, m, p, null, Canvas.SkillTab, z => { }); }, hits); Ok(w.Contains("Ability by ability") && !Any(w, "Hover") && hits.All(h => h.Click == null), n + "the copied page has nothing to hover or click");
                }

                // files that don't have it all
                var bare = Match.Load(Script.Small(1, 3).File()); var bs = Saves(101, bare); var b = page(bs, bare, bare.Players[0], Canvas.SkillTab); Ok(Any(b, "only has totals") && !Any(b, "Ability by ability") && !page(bs, bare, bare.Players[0], 0).Contains("Your abilities"), "a file with only totals says so, and the overview leaves them out");
                foreach (int mode in new[] { 1, 4 })
                {
                    var odd = new Script(mode, 3, 700, 0) { Id = 8010 + mode }.As(1, 999).As(4, 998).Die(4, 200, 1, 20).Kits(); var m = Match.Load(odd.File()); var s = Saves(101, m); var w = page(s, m, m.Players[0], Canvas.SkillTab); Ok(w.Contains("Ability 1") && w.Contains("Ability 4") && page(s, m, m.Players[1], Canvas.SkillTab).Contains(Assets.Four(2)[0].Name) && page(s, m, m.Players[0], 0).Count > 50, "a hero the list doesn't know yet, in " + m.ModeName);
                    var idle = new Script(mode, 3, 700, 0) { Id = 8020 + mode }; idle.Did(2, Mx.Damage, idle.Of(2, 0), 4, 2000); m = Match.Load(idle.File()); s = Saves(101, m); w = page(s, m, m.Players[0], Canvas.SkillTab); Ok(Any(w, "did no damage to heroes") && w.Contains("Nothing recorded") && w.Contains("Abilities in this lobby") && !page(s, m, m.Players[0], 0).Contains("Your abilities"), "someone who did nothing, in " + m.ModeName);
                }
                var walls = new Script(4, 1, 400, 0) { Id = 8030 }.As(1, 11); walls.Did(1, Mx.Damage, walls.Of(1, 0), 2, 2000).Did(1, Mx.Healing, walls.Of(1, 2), 1, 400); var wm = Match.Load(walls.File()); var ww = page(Saves(101, wm), wm, wm.Players[0], Canvas.SkillTab); Ok(ww.Contains("Not recorded") && Any(ww, "doesn't record what it does") && Any(ww, "What it does, in the game's words") && ww.Contains("Too few to compare"), "an ability that leaves no trace isn't called useless");
                var sin = Assets.Abilities.FirstOrDefault(a => a.Class == "ability_magician_copyult"); if (sin != null) { var copy = new Script(4, 3, 600, 0) { Id = 8031 }.As(1, sin.Hero); copy.Did(1, Mx.Damage, copy.Of(2, 3), 4, 3000).Did(1, Mx.Damage, copy.Of(3, 3), 5, 1000); var cm = Match.Load(copy.File()); var k = Skills.For(Saves(101, cm), cm, cm.Players[0]).Four[3]; Ok(k.Damage == 4000 && k.Split.Count == 2 && k.Split[0].Key == "Copied " + Assets.Four(2)[3].Name && k.Notes.Any(t => t.Contains("75% " + Assets.Four(2)[3].Name)), "a copied ultimate by the name of the one it copied: " + string.Join(" | ", k.Notes.ToArray())); }

                // over several matches
                var many = Enumerable.Range(0, 5).Select(i => { var x = new Script(4, 3, 600, i % 2) { Id = 8040 + i }.Die(4, 100 + i, 1, 20).Kits(); return Match.Load(x.File()); }).ToArray(); var ds = Saves(101, many); int hero = many[0].Players[0].Hero; var home = Words(c => c.Overview(ds, new OverviewState(), () => { }, q => { })); var hp = Words(c => c.Overview(ds, new OverviewState { Page = Canvas.HeroPageIndex, Hero = hero }, () => { }, q => { }));
                Ok(home.Contains("Your best abilities") && home.Contains(Assets.Four(hero)[0].Name) && hp.Contains("Your abilities on " + Assets.Hero(hero)) && Assets.Four(hero).All(a => hp.Contains(a.Name)), "the tables at home and on the hero page"); Ok(Words(c => c.Overview(ds, new OverviewState { Page = Canvas.GuidePageIndex }, () => { }, q => { })).Contains("Abilities"), "the guide explains the tab");
                var tw = page(ds, many[4], many[4].Players[0], Canvas.SkillTab); Ok(tw.Contains("Typical") && !tw.Contains("Too few to compare") && Any(tw, "usual "), "with other matches to compare with"); Ok(!Words(c => c.Overview(Saves(101, bare), new OverviewState(), () => { }, q => { })).Contains("Your best abilities"), "and no table from files with only totals");
            }
            finally { Program.Demo = demo; Theme.Apply(was); }
        }

        /// <summary>No text on the tab runs into other text, in any font and size, for small and full lobbies and long names.</summary>
        static void SkillText()
        {
            var was = Theme.Look; int bad = 0; string such = ""; var byName = Assets.Abilities.GroupBy(a => a.Hero).Where(q => Assets.Four(q.Key).All(a => a != null)).OrderByDescending(q => Assets.Four(q.Key).Max(a => a.Name.Length)).Select(q => q.Key).ToList();
            try
            {
                var files = new List<Script> { new Script(1, 6, 2400, 0) { Id = 8101 }, new Script(4, 4, 1500, 0) { Id = 8102 }, new Script(4, 1, 200, 0) { Id = 8103 } }; foreach (int t in new[] { 400, 700, 900 }) files[1].Round(t / 2, t % 2); foreach (var x in files) { for (int i = 1; i <= 2 * x.Side; i++) x.As(i, byName[(i - 1) % byName.Count]); for (int i = 0; i < 4 && x.Dur > 1000; i++) x.Die(x.Side + 1 + i % x.Side, 200 + 150 * i, 1, 20).Die(1, 250 + 150 * i, x.Side + 1, 20); x.Kits(); }
                var ms = files.Select(x => Match.Load(x.File())).ToArray(); var s = Saves(101, ms);
                foreach (string font in Look.Fonts()) for (int z = 0; z < 3; z++)
                    {
                        Theme.Apply(new Look { Font = font, Size = z, Density = z }); int here = 0; string one = ""; foreach (var m in ms) { foreach (var p in new[] { m.Players[0], m.Players.Last() }) here += Clashes(c => c.Report(s, m, p, q => { }, Canvas.SkillTab, q => { }), ref one); here += Clashes(c => c.Report(s, m, m.Players[0], q => { }, 0, q => { }), ref one) + Clashes(c => c.Report(s, m, m.Players[0], null), ref one); }
                        here += Clashes(c => c.Overview(s, new OverviewState(), () => { }, q => { }), ref one) + Clashes(c => c.Overview(s, new OverviewState { Page = Canvas.HeroPageIndex, Hero = ms[0].Players[0].Hero }, () => { }, q => { }), ref one); if (here > 0) such = font + " size " + z + ": " + one; bad += here;
                    }
                Ok(bad == 0, bad + " text overlaps on the ability pages, such as " + such);
            }
            finally { Theme.Apply(was); }
        }
    }
}
