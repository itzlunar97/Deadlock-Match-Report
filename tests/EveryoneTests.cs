using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>The comparison with everyone: what the app takes from the match site, how a number is ranked, and that nothing is asked before the player says yes.</summary>
    static partial class Tests
    {
        /// <summary>An answer as the site writes it, from "name:nine marks".</summary>
        static string Site(params string[] numbers)
        {
            int[] at = { 1, 5, 10, 25, 50, 75, 90, 95, 99 }; return "{" + string.Join(",", numbers.Select(n => { var f = n.Split(':'); return "\"" + f[0] + "\":{\"avg\":1.5,\"std\":2," + string.Join(",", f[1].Split(',').Select((x, i) => "\"percentile" + at[i] + "\":" + x).ToArray()) + "}"; }).ToArray()) + "}";
        }
        const string Hundreds = "player_damage_per_min:100.0,200,300,400.5,500,600,700,800,900";

        static void CrowdRules()
        {
            Ok(Everyone.Address(85, true) == "https://api.deadlock-api.com/v1/analytics/player-stats/metrics?hero_ids=85&game_mode=street_brawl" && Everyone.Address(1, false).EndsWith("?hero_ids=1&game_mode=normal"), "the request says which hero and which mode, and nothing else");
            var c = Everyone.Parse(Site(Hundreds, "kda:0,1,2,3,6,9,12,14,20", "assists:0,1,2,3,4,5,6,7,8"), 85, true); Ok(c.Hero == 85 && c.Brawl && c.Marks.Count == 2 && c.Marks["kda"][4] == 6 && c.Marks["player_damage_per_min"][3] == 400.5, "the numbers the app knows are read, the others left alone");
            foreach (var bad in new[] { "1,2,3,4,5,6,7,8", "1,2,3,4,\"5\",6,7,8,9", "1,2,3,4,null,6,7,8,9", "1,2,3,4,[5],6,7,8,9", "-1,2,3,4,5,6,7,8,9", "1,2,3,4,3,6,7,8,9", "1,2,3,4,5,6,7,8,1e12", "0,0,0,0,0,0,0,0,0", "0,0,0,0,0,0,1,2,3", "1,1,5,5,5,5,8,8,9" })
                Ok(Everyone.Parse(Site("kda:" + bad, Hundreds), 1, true).Marks.Keys.Single() == "player_damage_per_min", "left out, and only that one: " + bad);
            Ok(Everyone.Parse("{}", 1, true).Marks.Count == 0 && Everyone.Parse("{\"kda\":7,\"accuracy\":null}", 1, false).Marks.Count == 0, "an answer without numbers is an answer"); foreach (var junk in new[] { "", "[]", "null", "5", "<html><body>Bad gateway</body></html>", "{\"kda\":", "{\"kda\":{\"percentile1\":1e999}}", new string('[', 5000), "{\"a\":" + new string('1', Everyone.Most) + "}" })
                Ok(Refuses(() => Everyone.Parse(junk, 1, true)), "refused: " + junk.Substring(0, Math.Min(30, junk.Length)));

            var m = c.Marks["player_damage_per_min"]; Func<double[], double, string> beat = (v, x) => Everyone.Beaten(v, x).ToString("0.##"); m[3] = 400;
            Same(new[] { 0, 100, 150, 200, 450, 500, 899, 900, 5000 }.Select(x => beat(m, x)), "1 1 3 5 37.5 50 98.96 99 99", "between two marks it is a straight line, and nobody is better than all or worse than all"); var flat = new double[] { 0, 0, 0, 0, 10, 20, 20, 20, 50 };
            Same(new[] { 0, 5, 20, 35 }.Select(x => beat(flat, x)), "13 37.5 85 97", "a value many people share counts as the middle of them");

            // three matches: 500, 400 and 900 damage a minute beat 50, 25 and 99 in 100
            Func<int, int, Match> game = (id, dmg) => { var g = Made(id, 4, 1 + id % 20, id % 5); if (dmg >= 0) Stat(g.Players[0], St.Damage, dmg * 10); return g; }; Func<Match[], List<Standing>> with = ms => Everyone.Compare(c, ms.ToList(), ms.Select(g => g.Players[0]).ToList());
            var l = with(new[] { game(1, 500), game(2, 400), game(3, 900) }); Ok(l.Count == 2 && l[0].Mine == 500 && Math.Abs(l[0].Beat - 58) < 1e-9 && l[1].Mine == 2 && Math.Abs(Everyone.Overall(l) - (l[0].Beat + l[1].Beat) / 2) < 1e-9, "several matches: the middle one, and the average of what each was better than"); Ok(with(new[] { game(1, 400), game(2, 500) })[0].Mine == 450, "the middle of two");
            Ok(with(new[] { game(1, 500), game(2, 500), game(3, -1) })[0].Beat == 50 && with(new[] { game(1, 500), game(2, -1), game(3, -1) }).Count == 0 && Everyone.Overall(new List<Standing>()) == -1, "matches without the number are skipped, unless that is most of them");
            var all = Everyone.Parse(Site(Everyone.All.Select(q => q.Site + ":1,2,3,4,5,6,7,8,9").ToArray()), 1, false); var one = new[] { game(4, 5) }.ToList(); var p = one[0].Players.Take(1).ToList(); one[0].Mode = 1; Ok(Everyone.Compare(all, one, p).Count == 5 && !Everyone.Compare(all, one, p).Any(q => q.What.Name == "Headshots" || q.What.Name == "Accuracy"), "aim only counts with enough shots");
            Stat(p[0], St.HeroHit, 40); Stat(p[0], St.Crit, 10); Stat(p[0], St.Hit, 60); Stat(p[0], St.Miss, 40); l = Everyone.Compare(all, one, p); Ok(l.Count == 7 && l[4].Mine == .25 && l[5].Mine == .6 && l.Count(q => q.What.Farm) == 1 && l.Single(q => q.What.Plain).What.Name == "Healing / min", "then it is there"); double judged = l.Where(q => !q.What.Plain).Average(q => q.Beat); Ok(Math.Abs(Everyone.Overall(l) - judged) < 1e-9, "healing says more about items than about play, so it doesn't count");
            all.Brawl = true; Ok(!Everyone.Compare(all, one, p).Any(q => q.What.Farm), "no farming in Street Brawl"); Ok(Everyone.Has(Made(1, 4, 1, 1)) && Everyone.Has(Made(1, 1, 1, 1)) && !Everyone.Has(Made(1, 3, 1, 1)), "only the two modes the site has");
        }

        static void CrowdStore()
        {
            string dir = Path.Combine(Path.GetTempPath(), "dmr-crowd-" + Guid.NewGuid().ToString("N")), f = Path.Combine(dir, "everyone.txt"), log = ErrorLog.Dir; Directory.CreateDirectory(dir); int state = Everyone.State; ErrorLog.Dir = dir;
            try
            {
                Func<int, Crowd> make = days => { var c = Everyone.Parse(Site(Hundreds, "kda:0,1,2,3.25,6,9,12,14,20"), 85, true); c.At = DateTime.UtcNow.AddDays(-days); return c; }; Func<string> want = () => { Everyone.Want = null; Everyone.For(85, true); return Everyone.Want ?? "-"; };
                Everyone.Load(f); foreach (int off in new[] { 0, 2 }) { Everyone.State = off; Ok(Everyone.For(85, true) == null && want() == "-", "without a yes nothing is asked for, " + off); } Everyone.State = 1; Ok(want() == "85|brawl" && Everyone.For(85, true) == null, "with one, the page says what it needs");
                Everyone.Answer("85|brawl", make(0)); Ok(want() == "-" && Everyone.For(85, true).Marks.Count == 2 && Everyone.Known(85, false) == null, "an answer is for one hero and one mode"); Everyone.State = 2; Ok(Everyone.Known(85, true) == null, "and only shown while it is switched on"); Everyone.State = 1;
                Everyone.Load(f); var back = Everyone.Known(85, true); Ok(back != null && back.Marks["kda"][3] == 3.25 && back.Marks["player_damage_per_min"].SequenceEqual(make(0).Marks["player_damage_per_min"]) && (DateTime.UtcNow - back.At).TotalMinutes < 5 && want() == "-", "it is there again after a restart");
                Everyone.Answer("85|brawl", make(6)); string fresh = want(); Everyone.Answer("85|brawl", make(8)); Ok(fresh == "-" && want() == "85|brawl" && Everyone.For(85, true).Marks.Count == 2, "after a week it is asked for again, and shown until then"); Everyone.Answer("85|brawl", make(-3)); Ok(want() == "85|brawl", "also when the clock was wrong"); Everyone.Answer("85|brawl", make(8));
                Everyone.Answer("85|brawl", null); Ok(want() == "-" && Everyone.Silent(85, true) && Everyone.For(85, true) != null, "no answer: the old numbers stay, and it isn't tried at every click"); Everyone.Retry(85, true); Ok(want() == "85|brawl" && !Everyone.Silent(85, true), "unless the player asks");
                var none = new Crowd { Hero = 85, Brawl = true, At = DateTime.UtcNow.AddHours(-20) }; Everyone.Answer("85|brawl", none); fresh = want(); Everyone.Load(f); Ok(fresh == "-" && want() == "-" && Everyone.Known(85, true).Marks.Count == 0, "nothing for a hero is remembered too"); none.At = DateTime.UtcNow.AddHours(-25); Everyone.Answer("85|brawl", none); Ok(want() == "85|brawl", "for a day");
                long now = DateTime.UtcNow.Ticks; string good = "85|brawl|" + now + "|kda=0,1,2,3,6,9,12,14,20"; File.WriteAllLines(f, new[] { "", "|", "||||", "x|brawl|1", "85|other|" + now, "85|brawl|-5", "85|brawl|99999999999999999999", "85|brawl|" + long.MaxValue, "-85|brawl|" + now, "85|brawl|" + now + "|kda", "85|brawl|" + now + "|kda=1,2,3", "85|brawl|" + now + "|kda=a,b,c,d,e,f,g,h,i", "\0\0\u263a" }); Everyone.Load(f); Ok(Everyone.Known(85, true) == null && want() == "85|brawl", "damaged lines are skipped");
                File.WriteAllLines(f, new[] { "junk", good + "|assists=0,1,2,3,6,9,12,14,20|accuracy=9,8,7,6,5,4,3,2,1|crit_shot_rate=NaN,NaN,NaN,NaN,NaN,NaN,NaN,NaN,NaN" }); Everyone.Load(f); Ok(Everyone.Known(85, true).Marks.Keys.Single() == "kda", "and so are numbers that make no sense, but not the rest"); File.WriteAllText(f, good + "\r\n" + new string('x', 5 << 20)); Everyone.Load(f); Ok(Everyone.Known(85, true) == null, "a huge file isn't ours"); File.Delete(f); Everyone.Load(f); Ok(want() == "85|brawl", "no file, a fresh start");
                using (File.Open(f, FileMode.Create, FileAccess.ReadWrite, FileShare.None)) { Everyone.Load(f); Everyone.Answer("85|brawl", make(0)); Ok(Everyone.Known(85, true) != null, "a file someone else holds doesn't stop anything"); }
            }
            finally { Everyone.State = state; Everyone.Load(null); ErrorLog.Dir = log; Directory.Delete(dir, true); }
        }

        static void CrowdPages()
        {
            bool demo = Program.Demo; int state = Everyone.State; var changed = Everyone.Changed; int saves = 0, tab = -1; Program.Demo = false; Everyone.Changed = () => saves++; Everyone.Load(null); Everyone.State = 0;
            try
            {
                var ms = Enumerable.Range(0, 4).Select(i => { var g = Made(600 + i, i == 0 ? 1 : 4, i + 1, 2); foreach (var q in g.Players) Stat(q, St.Damage, 5000); return g; }).ToArray(); var s = Saves(100, ms); var m = ms[3]; var me = m.Players[0]; string hero = Assets.Hero(1); var hits = new List<Hit>();
                Func<Player, List<string>> page = p => Words(c => c.Report(s, m, p, q => { }, 0, t => tab = t), hits); Func<List<string>> picture = () => Words(c => c.Report(s, m, me, null)), copy = () => Words(c => { c.Still = true; return c.Report(s, m, me, null, 0, t => { }); }), home = () => Words(c => c.Overview(s, new OverviewState { Page = Canvas.HeroPageIndex }, () => { }, q => { }), hits); Func<Canvas, float> draw = c => c.Report(s, m, me, q => { }, 0, t => tab = t);
                string ask = "How do you compare with everyone on " + hero + "?", card = "Against everyone on " + hero; Everyone.Want = null;
                foreach (var w in new[] { page(me), home() }) Ok(w.Contains(ask) && Any(w, "deadlock-api.com") && Any(w, "IP address") && w.Contains("Compare me") && !w.Contains(card), "it asks first, and says what is sent"); Ok(!page(m.Players[2]).Contains("Compare me") && !picture().Contains(ask) && !copy().Contains(ask), "not on someone else's report or in a picture"); Program.Demo = true; Ok(!page(me).Contains(ask) && !home().Contains(ask), "nor in demo mode"); Program.Demo = false; Ok(Everyone.Want == null && saves == 0, "and nothing has been asked for yet");
                On(draw, "No thanks").Click(); Ok(Everyone.State == 2 && saves == 1 && tab == 0 && !page(me).Contains(ask) && !page(me).Contains(card) && !home().Contains(ask) && Everyone.Want == null, "no means no"); Everyone.State = 0; tab = -1; On(draw, "Compare me").Click(); Ok(Everyone.State == 1 && saves == 2 && tab == 0, "yes switches it on");
                var wait = page(me); Ok(wait.Contains(card) && Any(wait, "Asking the match site") && Everyone.Want == "1|brawl", "while the site is asked, the page says so"); Everyone.Shown = null; Ok(!picture().Contains(card) && !copy().Contains(card) && Everyone.Shown == null, "a picture has no empty card"); page(me); Ok(Everyone.Shown == "1|brawl", "and only the page says what it is about"); Program.Demo = true; Ok(!page(me).Contains(card), "demo mode doesn't wait for something it never asks for"); Program.Demo = false;
                Everyone.Answer("1|brawl", null); var lost = page(me); Ok(Any(lost, "didn't answer") && lost.Contains("Try now"), "no answer"); Everyone.Want = null; On(draw, "Try now").Click(); page(me); Ok(Everyone.Want == "1|brawl", "trying again asks again");
                Everyone.Answer("1|brawl", new Crowd { Hero = 1, Brawl = true, At = DateTime.UtcNow }); Ok(Any(page(me), "has no numbers for " + hero + " in Street Brawl"), "a hero nobody plays"); Everyone.Answer("1|brawl", Everyone.Parse(Site(Hundreds, "kda:0,1,2,3,6,9,12,14,20", "player_healing_per_min:0,0,0,10,20,30,40,50,60"), 1, true)); Everyone.Want = null;
                foreach (var w in new[] { page(me), picture(), copy() }) Ok(w.Contains(card) && w.Contains("30%") && w.Contains("Better than 50%") && w.Contains("Better than 10%") && w.Contains("Higher than 6%") && Any(w, "The mark in each bar"), "the numbers, on the page and in both pictures: " + string.Join(" / ", w.Where(q => q.Contains("%")).Take(9).ToArray())); Program.Demo = true; Ok(page(me).Contains(card) && Everyone.Want == null, "and in demo mode");
                Program.Demo = false; Ok(home().Contains("Your 3 Street Brawl matches against all of the last 30 days, every rank"), "the hero page takes the mode with the most matches"); Ok(page(me).Contains(Everyone.Breaks) && home().Contains(Everyone.Breaks), "in Street Brawl it says that the site counts the breaks"); page(me); Ok(hits.Any(h => (h.Tip ?? "").StartsWith("Damage / min: 500\nHalf of all " + hero + " results are between 401 and 600, with 500 in the middle.")) && hits.Any(h => (h.Tip ?? "").EndsWith("so it isn't judged.")), "what the bars mean");
                Ok(page(m.Players[2]).Contains("Against everyone on " + Assets.Hero(3)) && Everyone.Want == "3|brawl", "once it is on, other players can be looked at too"); var look = Theme.Look; Theme.Apply(new Look { Hidden = new HashSet<string> { "everyone" } }); Ok(!picture().Contains(card) && page(me).Contains(card), "it can be left out of the shared picture"); Theme.Apply(look);
                Ok(Discord.Summary(s, m, me).Contains(", better than 30% of everyone on " + hero) && !Discord.Summary(s, m, m.Players[2]).Contains("better than"), "the text for Discord says it"); Everyone.State = 2; Ok(!Discord.Summary(s, m, me).Contains("better than"), "unless it is off"); Everyone.State = 1; m.Mode = 3; Everyone.Want = null; Ok(!Any(page(me), "Against everyone") && Everyone.Want == null, "nothing in other modes"); m.Mode = 4;
            }
            finally { Program.Demo = demo; Everyone.State = state; Everyone.Changed = changed; Everyone.Load(null); }
            if (Environment.GetEnvironmentVariable("DMR_NET") == "1") { var c = Everyone.Ask("1|standard"); Ok(c.Marks.Count == Everyone.All.Length && c.Hero == 1 && !c.Brawl, "the match site still has all of these numbers: " + string.Join(" ", c.Marks.Keys.ToArray())); }
        }
    }
}
