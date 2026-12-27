using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>The macro coach, checked on made-up matches (see Script) whose answers were worked out by hand.</summary>
    static partial class Tests
    {
        static string Line<T>(IEnumerable<T> v) { return string.Join(" ", v.Select(x => "" + x).ToArray()); }
        /// <summary>Compares and says what came out instead.</summary>
        static void Same<T>(IEnumerable<T> got, string want, string what) { string g = Line(got); Ok(g == want, what + ": " + g + (g == want ? "" : " instead of " + want)); }

        static void Movement()
        {
            foreach (var s in new[] { Script.Standard(), Script.Brawl() })
            {
                var file = s.File(); var m = Match.Load(file); var ts = m.Movement(file); string n = m.ModeName + ": "; int off = 0, all = 0;
                Ok(m.Id == s.Id && m.Players.Count == 8 && ts.Count == 8 && m.Players.All(p => p.Macro != null) && m.HasMatrix, n + "the file reads back");
                for (int slot = 1; slot <= 8; slot++) for (int t = 0; t <= m.Dur; t++) { var k = ts[slot]; all++; if (k.Up(t) != s.Up(slot, t) || k.Up(t) && (Math.Abs(k.X[t] - s.X(slot, t)) > 3 || Math.Abs(k.Y[t] - s.Y(slot, t)) > 3)) off++; }
                Ok(off == 0, n + "teleports don't push anyone off the clock: " + off + " of " + all + " seconds are wrong");
                foreach (var p in m.Players)
                {
                    var l = p.Macro; string who = n + "slot " + p.Slot + " "; Ok(l.Did.Sum() == l.Play, who + "every second is spent on one thing"); Ok(l.Parts.All(v => v >= 0 && v <= 100) && l.Score >= 0 && l.Score <= 100, who + "grade in range"); Ok(l.Falls.Count == p.D, who + "every death is explained");
                    Ok(l.Falls.All(f => f.Us > 0 && f.Them > 0 && f.UsEnd > 0 && f.ThemEnd > 0 && f.Wait >= 0 && Coach.Cause(f.Why) != "" && Coach.Try(f.Why).Length > 20), who + "deaths have numbers and advice");
                    foreach (var q in Coach.Moments(m, p, ts)) Ok(q.From <= q.T && q.T <= q.To && q.To <= m.Dur && q.What.EndsWith(".") && !q.What.Contains("  ") && q.Title != "", who + "moment at " + q.T);
                    Ok(Coach.Moments(m, p, new Dictionary<int, Track>()).Count == Coach.Moments(m, p, ts).Count, who + "the same moments when the file is gone");
                }
                Ok(Math.Abs(m.Players.Average(p => p.Macro.Score) - 50) < 6, n + "the lobby's average is about 50: " + m.Players.Average(p => p.Macro.Score).ToString("0.0"));
            }
            StandardNumbers(); BrawlNumbers();

            // two against three that ends three against one: whatever it was, it wasn't the numbers
            var tn = new Script(1, 4, 700, 0) { Id = 7500 }; foreach (int e in new[] { 1, 2, 5, 6, 7 }) tn.Stand(e, 100, 118, -3000 + 60 * e, 500, Script.Hero); tn.Stand(3, 112, 118, -2800, 500, Script.Hero).Die(6, 108, 1, 30).Die(7, 110, 2, 30).Die(1, 118, 5, 20);
            Same(Match.Load(tn.File()).Players[0].Macro.Falls.Select(f => f.Why + ":" + f.Us + "v" + f.Them + ":" + f.UsEnd + "v" + f.ThemEnd + ":" + f.Macro), "ahead:2v3:3v1:False", "a fight that turned the player's way isn't put down to its first numbers");

            // someone who is never hit still fights; a long fight counts once every 25 seconds, back from its end; shots from far away don't count, and a kill after your own death does
            var lf = new Script(1, 4, 500, 0) { Id = 7600 }; lf.Stand(1, 100, 110, -3000, 500).Stand(5, 100, 110, -2200, 500, Script.Hero).Die(5, 110, 1, 20); foreach (int e in new[] { 1, 5 }) lf.Stand(e, 200, 262, -3000 + 60 * e, 500, Script.Hero);
            lf.Stand(2, 200, 230, -2800, 500, Script.Hero).Stand(6, 240, 262, -2600, 500, Script.Hero).Die(1, 262, 5, 20).Die(5, 270, 1, 20).Stand(1, 300, 310, 8000, 4000, Script.Hero); var fm = Match.Load(lf.File()); var fl = fm.Players[0].Macro;
            Same(fl.Began, "2 2 0", "fights in a long one"); Same(fl.Died, "0 1 0", "and its death"); Same(fl.Kills, "0 2 0", "a kill without being hit, and one after the player's own death"); Ok(fl.Did[MacroLine.Heroes] == 85, "seconds in fights: " + fl.Did[MacroLine.Heroes]);
            var lo = fl.Falls[0]; Ok(lo.Long && lo.Us == 1 && lo.Them == 1 && lo.UsEnd == 1 && lo.ThemEnd == 2 && lo.Short == 23 && lo.Why == "stayed" && lo.Hp == 100, "the last 25 seconds of a long fight count: " + lo.Us + "v" + lo.Them + ", " + lo.UsEnd + "v" + lo.ThemEnd + ", " + lo.Short + " s, " + lo.Why);
            Func<int, string> end = leave => { var x = new Script(1, 4, 500, 0) { Id = 7601 }; foreach (int e in new[] { 1, 2, 5, 6 }) x.Stand(e, 200, e == 2 ? leave : 262, -3000 + 60 * e, 500, Script.Hero); x.Die(1, 262, 5, 20); var y = Match.Load(x.File()); return Coach.Moments(y, y.Players[0], y.Movement(x.File())).First(q => q.Death).What; };
            Ok(end(262).StartsWith("It was 2 against 2 at the end of a long fight. ") && end(250).StartsWith("In the last 25 seconds of a long fight it went from 2 against 2 to 1 against 2. "), "and the words fit: " + end(250));

            // a pause of three seconds doesn't end a fight and one of four does, in the table and in the reason for a death alike
            var ps = new Script(1, 4, 500, 0) { Id = 7610 }; foreach (int t in new[] { 100, 200 }) { int gap = t / 100 + 2; foreach (int e in new[] { 1, 5 }) ps.Stand(e, t, t + 24, -3000 + 60 * e, 500).Stand(e, t, t + 10, -3000 + 60 * e, 500, Script.Hero).Stand(e, t + 11 + gap, t + 18 + gap, -3000 + 60 * e, 500, Script.Hero); ps.Stand(6, t, t + 8, -2700, 500, Script.Hero).Die(1, t + 18 + gap, 5, 20); }
            ps.Stand(7, 215, 215, -2700, 500, Script.Hero).Die(7, 215, 1, 20); var pl = Match.Load(ps.File()).Players[0].Macro; Same(pl.Falls.Select(f => f.Us + "v" + f.Them), "1v2 1v1", "where a fight begins, after a pause of three seconds and of four"); Same(pl.Began.Concat(pl.Died).Concat(pl.Kills), "0 1 2 0 1 1 0 1 0", "and how many fights that makes, with a kill in the first second of one");

            // everyone starts a round together, so a wait that was cut short by the end of the last one isn't going back in too soon
            var nr = new Script(4, 4, 330, 1) { Id = 7410 }; foreach (int e in new[] { 1, 5 }) nr.Stand(e, 105, 115, 60 * e, 300, Script.Hero); nr.Die(1, 115, 5, 75).Stand(1, 170, 199, 0, 300).Die(2, 190, 5, 60); foreach (int e in new[] { 1, 5, 6 }) nr.Stand(e, 200, 210, 60 * e, 300, Script.Hero); nr.Die(1, 210, 5, 20);
            foreach (int e in new[] { 1, 5, 6 }) nr.Stand(e, 236, 246, 60 * e, 300, Script.Hero); nr.Die(1, 246, 5, 20).Fell(120, 3, 0).Fell(330, 3, 0).Round(100, 1).Round(160, 1); Same(Match.Load(nr.File()).Players[0].Macro.Falls.Select(f => f.Why + ":" + f.Fresh), "even:999 lost:999 back:6", "only a respawn in the same round can be too early");

            // a round that goes past three minutes, when respawning takes longer
            var lng = new Script(4, 4, 330, 1) { Id = 7400 }; foreach (int t in new[] { 80, 230, 310 }) { lng.Stand(1, t, t + 10, 0, 300, Script.Hero).Stand(5, t, t + 10, 200, 300, Script.Hero).Die(1, t + 10, 5, t < 200 ? 25 : 55); } lng.Fell(330, 3, 0).Round(300, 1); var rm = Match.Load(lng.File()); var fs = rm.Players[0].Macro.Falls; double early, late;
            Same(fs.Select(f => f.Into + ":" + f.Full + ":" + f.Wait + ":" + (f.Late ? "late" : "early")), "60:25:25:early 210:55:55:late 290:55:10:late", "how far into a round each death was"); Ok(Macro.LateWaits(rm, out early, out late) && early == 25 && late == 55, "respawns late in a round take longer");
            var told = Coach.Moments(rm, rm.Players[0], rm.Movement(lng.File())).Where(q => q.Death).ToList(); Ok(!told[0].What.Contains("twice") && told[1].What.Contains("3:30 into the round"), "and the moment says so: " + told[1].What); Ok(Coach.Notes(rm, rm.Players[0]).Any(q => q.Key == "late" && q.Times.SequenceEqual(new[] { 240, 320 })), "and the coach");

            // a file can lack a player, end early for one, belong to another match or be damaged
            var some = Match.Load(Script.Standard().Lose(3).File()); Ok(some.Players.All(p => p.Macro == null) && some.Edges.Count == 0 && Analysis.For(some, some.Players[0]).Count > 0, "without everyone's movement there is no macro, and the rest still works");
            var left = Script.Standard().Leave(4, 600); var lm = Match.Load(left.File()); var lt = lm.Movement(left.File())[4]; Ok(lt.Up(600) && !lt.Up(601) && !lt.Up(1500) && lm.Players[3].Macro.Did[MacroLine.Dead] == 900, "someone who left counts as gone from then on");
            var std = Match.Load(Script.Standard().File()); Ok(std.Movement(Script.Brawl().File()).Count == 0 && std.Movement(new byte[] { 1, 2, 3, 4, 5, 6 }).Count == 0 && std.Movement(Script.Standard().File().Take(900).ToArray()).Count == 0, "another match's file, or half of one, gives no movement");
            foreach (long team in new[] { -1L, 2, 16, long.MaxValue }) { var x = Script.Standard(); x.OddTeam[8] = team; var m = Match.Load(x.File()); Ok(m.Players.Count == 7 && m.Players.All(p => p.Macro != null && Analysis.For(m, p).Count > 0), "a player on team " + team + " is left out"); }
            var rnd = new Random(11); int odd = 0, fine = 0;
            foreach (var s in new[] { Script.Standard(), Script.Brawl() })
            {
                var good = s.Bytes(); for (int i = 0; i < 400; i++) { var d = (byte[])good.Clone(); for (int k = 0; k < 4; k++) d[rnd.Next(i % 4 == 0 ? 600 : d.Length)] = (byte)rnd.Next(256); try { var m = Match.Parse(d); fine++; foreach (var p in m.Players) { Analysis.For(m, p); Coach.Moments(m, p, new Dictionary<int, Track>()); } } catch (InvalidDataException) { } catch (Exception e) { odd++; if (odd < 4) Console.WriteLine(e); } }
            }
            Ok(odd == 0 && fine > 200, "damaged movement is refused cleanly (" + odd + " unexpected errors, " + fine + " of 800 still readable)");
        }

        /// <summary>Real matches: every kill and death is in the table of fights, and every second is spent on one thing.</summary>
        static void AddsUp(IEnumerable<Match> ms)
        {
            foreach (var m in ms.Where(q => q.Players.All(p => p.Macro != null)))
            {
                Func<int, bool> on = t => !m.Brawl || m.Bouts.Any(b => t >= b.S.A && t <= b.S.B); int lost = 0; bool kills = true, falls = true, time = true;
                foreach (var p in m.Players)
                {
                    var l = p.Macro; lost += p.Deaths.Count(d => on(d.T)) - l.Died.Sum(); kills &= l.Kills.Sum() == m.Players.Where(q => q.Team != p.Team).SelectMany(q => q.Deaths).Count(d => d.Killer == p.Slot && on(d.T)); time &= l.Did.Sum() == l.Play;
                    falls &= Enumerable.Range(0, 3).All(i => l.Died[i] <= l.Began[i] && l.Died[i] == l.Falls.Count(f => on(f.T) && (f.Us > f.Them ? 0 : f.Us == f.Them ? 1 : 2) == i));
                }
                string n = m.ModeName + " of " + m.Start.ToString("d MMM HH:mm") + ": "; Ok(kills, n + "every kill is in a fight"); Ok(falls && lost >= 0 && lost <= 1, n + "the table and the list of deaths agree, " + lost + " without a recorded place"); Ok(time, n + "every second is spent on one thing");
            }
        }

        static void StandardNumbers()
        {
            var m = Match.Load(Script.Standard().File()); var p = m.Players[0]; var l = p.Macro; var f = l.Falls;
            Same(f.Select(x => x.Why), "away outnumbered stayed lost back hurt ahead even", "each way to die is told apart"); if (f.Count != 8) return;
            Same(f.Select(x => x.Us + "v" + x.Them), "1v2 2v3 2v2 1v2 1v2 1v1 3v1 1v1", "numbers when the fight began"); Same(f.Select(x => x.UsEnd + "v" + x.ThemEnd), "1v2 2v3 1v2 1v2 1v2 1v1 3v1 1v1", "numbers when it ended");
            Same(f.Select(x => x.Wait), "10 10 10 10 10 10 10 20", "seconds out"); Same(f.Select(x => x.Cost ?? "-"), "- - - - - - - Guardian", "what fell in the meantime"); Same(f.Select(x => x.Macro ? 1 : 0), "1 1 1 1 1 1 0 0", "position and timing, or the fight itself");
            Ok(f[0].Gap == 339 && f[0].Short == 13 && f[2].Short == 12 && f[3].Mine == 3 && f[3].Theirs == 4 && f[3].Fresh == 88 && f[4].Fresh == 4 && f[5].Hp == 40, "distance to help, time outnumbered, who was up, time since respawn and health: " + Line(new[] { f[0].Gap, f[0].Short, f[2].Short, f[3].Mine, f[3].Theirs, f[3].Fresh, f[4].Fresh, f[5].Hp }));
            Same(f.Take(3).Select(x => Ground.Place(x.X, x.Y, 0) + "."), "in the left lane, on their side. in the right lane, on your side. in the jungle, near the middle.", "places in words"); Ok(Ground.Place(f[0].X, f[0].Y, 1) == "in the right lane, on your side", "the same place from the other side");
            Ok(Ground.Place(0, -8000, 0) == "in your base" && Ground.Place(0, -8000, 1) == "in their base", "bases");
            Same(l.Did, "96 31 40 30 20 24 90 1170", "where the seconds went"); Same(l.Began, "1 6 4", "fights by the numbers they began with, with three kills from far away"); Same(l.Died, "1 3 4", "deaths by numbers"); Same(l.Kills, "0 3 0", "kills by numbers"); Ok(!f.Any(x => x.Long), "no fight went on for longer than 25 seconds");
            Same(new[] { l.Seen, l.Near, l.Took, l.TookAt, l.Lost, l.LostAt, l.LostDead, l.Ahead, l.AheadAt, l.Unspent }, "6 1 1 1 1 0 1 165 31 4000", "nearby kills, objectives, time ahead and unspent souls");
            Same(m.Edges.Where(e => e.Team == 0).Select(e => e.A + "-" + e.B + ":" + e.Best + ":" + (e.Got ?? "nothing") + ":" + e.At + "/" + e.Pair), "801-865:2:Walker:31/31 1001-1100:2:nothing:0/0", "stretches with more players up"); int all;
            Ok(Coach.Missed(m, 0) != null && Coach.Missed(m, 0).A == 1001 && Coach.Chances(m, 0, out all) == 1 && all == 2, "the chance that was missed"); Ok(Coach.Moments(m, p, new Dictionary<int, Track>()).Count == 10, "eight deaths and two advantages to look at");
            Ok(m.Players.Min(q => q.Macro.Score) == l.Score && Analysis.Grade(l.Score) == "D" && m.Players.OrderBy(q => q.Macro.Score).Last().Slot == 6, "the player who did everything wrong is last, and the one who always had company first: " + Line(m.Players.Select(q => q.Macro.Score.ToString("0"))));
            Ok(p.Income[1] > 0 && Math.Abs(p.Income[3] - 3.1 * m.Dur) < 2, "souls by source, " + p.Income[3]);
        }

        static void BrawlNumbers()
        {
            var m = Match.Load(Script.Brawl().File()); var l = m.Players[0].Macro;
            Same(m.Bouts.Select(b => b.S.A + "-" + b.S.B + ":" + b.Lane + ":" + b.Id[0] + "/" + b.Id[1]), "20-120:0:1/1 170-270:1:3/3 320-400:2:4/4 450-540:0:1/5", "rounds, their lanes and what each side protects: the Walker once one win is missing");
            Same(m.Bouts.Select(b => b.Alone), "False False False True", "a round that ended with no attacker near the objective");
            Same(m.Bouts.Select(b => b.FirstTeam + ":" + b.FirstSlot), "1:5 0:1 1:6 1:7", "who fell first in each round"); Same(Macro.Real(m).Select(o => o.T + ":" + o.Team), "120:1 270:0 400:1 540:1", "objectives that really fell, without the arena resets");
            Same(m.Edges.Select(e => e.Team + ":" + e.A + "-" + e.B + ":" + e.Best + ":" + (e.Got ?? "nothing")), "0:61-92:2:nothing 0:101-120:2:Guardian 1:201-248:2:nothing 1:263-270:1:Guardian 0:351-375:1:nothing 0:481-505:1:nothing", "advantages inside rounds");
            Same(l.Falls.Select(f => f.Why + (f.First ? "!" : "") + ":" + f.Us + "v" + f.Them + ":" + f.Wait + ":" + (f.Cost ?? "-")), "even!:4v4:15:- back:1v4:20:- even:4v4:8:Guardian", "deaths in a round"); Ok(l.Play == 374 && l.Did[MacroLine.Dead] == 43, "only rounds count: " + l.Play + " s, " + l.Did[MacroLine.Dead] + " s out");
            Same(new[] { l.Took, l.TookAt, l.Lost, l.LostDead, l.Unspent }, "3 1 1 1 -1", "objectives and the player's part in them"); Ok(Coach.Missed(m, 1) != null && Coach.Missed(m, 1).A == 201 && Coach.Missed(m, 0) == null, "a missed chance on the other side");
        }

        /// <summary>A match in which everyone's macro is the same, so that one change at a time can be judged.</summary>
        static Match Level(int mode)
        {
            var m = Made(1, mode, 1, 3); foreach (var p in m.Players) p.Macro = new MacroLine { Play = 600, Fought = 100, Short = 20, Strong = 30, Ahead = 100, AheadAt = 40, Seen = 10, Near = 6, Unspent = mode == 1 ? 1000 : -1, Parts = new double[] { 50, 50, 50, 50, 50 }, Score = 50 };
            for (int i = 0; i < 3; i++) m.Bouts.Add(new Bout { S = new Span { A = i * 200, B = i * 200 + 150 }, FirstTeam = i % 2, FirstSlot = 1 + 2 * (i % 2) }); return m;
        }
        static Fall Lost(int t, string why, int us = 2, int them = 2) { return new Fall { T = t, Why = why, Us = us, Them = them, UsEnd = us, ThemEnd = them, Hp = 90, Wait = 10, Gap = us == 1 ? 80 : 10, Fresh = why == "back" ? 6 : 99, Mine = why == "back" || why == "lost" ? 1 : 2, Theirs = 2, Short = 7 }; }

        static void Coaching()
        {
            foreach (int mode in new[] { 1, 4 })
            {
                string n = mode == 1 ? "Standard: " : "Street Brawl: "; var m = Level(mode); var p = m.Players[0]; Ok(Coach.Notes(m, p).Count == 0 && Coach.Praise(m, p) == null, n + "nothing to say about a match where everyone did the same");
                var plan = Coach.Plan(m, p); Ok(plan.Count == 2 && plan.All(q => q.Title.StartsWith("Next step: ") && q.Do != "" && q.What.EndsWith(".")), n + "there is still a next step");
                Action<string, bool, Action<Match, MacroLine>> when = (key, good, change) =>
                {
                    var x = Level(mode); var q = x.Players[0]; change(x, q.Macro); var notes = Coach.Notes(x, q); var hit = notes.FirstOrDefault(z => z.Key == key); Ok(notes.Count == 1 && hit != null && hit.Good == good, n + key + (good ? " praised" : " noticed") + ": " + Line(notes.Select(z => z.Key))); if (hit == null) return;
                    Ok(hit.What.EndsWith(".") && !hit.What.Contains("  ") && (good || hit.Do.EndsWith(".")) && (good || HeroReport.Advice(key, false).All(t => t.Length > 10)) && Canvas.Label(key, good) != key, n + key + " is explained");
                    var tip = Analysis.For(x, q).FirstOrDefault(z => z.Key == key); Ok(tip != null && tip.Good == good && tip.Times.SequenceEqual(hit.Times), n + key + " reaches the tips"); Ok(Patterns.Counts(key, x), n + key + " can be counted"); foreach (var o in x.Players) o.Macro = null; Ok(!Patterns.Counts(key, x) || key == "deadobj" && mode == 1, n + key + " isn't counted without movement");
                };
                when("numbers", false, (x, l) => { l.Short = 60; l.Falls.Add(Lost(90, "outnumbered", 2, 3)); }); when("numbers", true, (x, l) => { l.Strong = 60; l.Short = 10; });
                when("regroup", false, (x, l) => { l.Falls.Add(Lost(90, "back", 1, 2)); l.Falls.Add(Lost(290, "back", 1, 2)); }); when("lostfight", false, (x, l) => { l.Falls.Add(Lost(90, "lost", 1, 2)); l.Falls.Add(Lost(290, "stayed", 2, 2)); });
                when("alone", false, (x, l) => { l.Falls.Add(Lost(90, "away", 1, 2)); l.Falls.Add(Lost(290, "away", 1, 3)); }); when("hurt", false, (x, l) => { for (int i = 0; i < 3; i++) { l.Falls.Add(Lost(90 + 100 * i, "hurt")); l.Falls[i].Hp = 20 + i; } });
                when("advantage", false, (x, l) => { l.AheadAt = 5; x.Edges.Add(new Edge { Team = 0, A = 100, B = 160, Best = 2 }); }); when("advantage", true, (x, l) => l.AheadAt = 90);
                when("deadobj", false, (x, l) => { l.LostDead = mode == 1 ? 3 : 2; l.Lost = mode == 1 ? 5 : 2; l.Falls.Add(Lost(90, "even")); l.Falls[0].Cost = "Guardian"; });
                when("clean", true, (x, l) => { l.Falls.Add(Lost(90, "even")); foreach (var o in x.Players.Skip(1)) for (int i = 0; i < 4; i++) o.Macro.Falls.Add(Lost(50 + 100 * i, "outnumbered", 2, 3)); });
                if (mode == 1) { when("unspent", false, (x, l) => l.Unspent = 4000); var y = Level(1); Ok(!Patterns.Counts("late", y) && Patterns.Counts("late", Level(4)), "late deaths belong to Street Brawl"); }
                else when("late", false, (x, l) => { foreach (int t in new[] { 260, 460 }) { l.Falls.Add(Lost(t, "even")); l.Falls.Last().Into = 200; l.Falls.Last().Full = 55; } x.Players[3].Macro.Falls.Add(Lost(90, "even")); x.Players[3].Macro.Falls[0].Into = 40; x.Players[3].Macro.Falls[0].Full = 28; });
                if (mode == 4) when("firstdown", false, (x, l) => { foreach (int t in new[] { 60, 460 }) { l.Falls.Add(Lost(t, "even")); l.Falls.Last().First = true; } });
                var worst = Level(mode); worst.Players[0].Macro.Parts = new double[] { 20, 80, 50, 30, 50 }; plan = Coach.Plan(worst, worst.Players[0]); Same(plan.Select(q => q.Key), "part-0 part-3", n + "the weakest parts come first"); Ok(plan[0].Title.StartsWith("Below average: "), n + "and are called that"); Ok(Coach.Praise(worst, worst.Players[0]).Title == Macro.PartNames[1], n + "the best part is the one to keep");
            }
            Ok(Analysis.Grade(59.5) == "A" && Analysis.Grade(59.4) == "B" && Analysis.Grade(47.5) == "B" && Analysis.Grade(71.6) == "S" && Analysis.GradeWord(59.5) == Analysis.GradeWord(60), "the letter always fits the number that is shown");
        }

        /// <summary>
        /// Text that runs into other text or off the page. Widths are measured with the real fonts, so this is what a reader would see.
        /// </summary>
        static int Clashes(Func<Canvas, float> draw, ref string first)
        {
            int bad = 0;
            using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b))
            {
                var c = new Canvas(g) { Texts = new List<KeyValuePair<string, RectangleF>>() }; draw(c); var t = c.Texts.Where(q => q.Key.Trim() != "").OrderBy(q => q.Value.Y).ToList();
                for (int i = 0; i < t.Count; i++)
                {
                    if (t[i].Value.X < 22 || t[i].Value.Right > 980) { bad++; first = t[i].Key; }
                    for (int j = i + 1; j < t.Count && t[j].Value.Y < t[i].Value.Bottom; j++) { var o = RectangleF.Intersect(t[i].Value, t[j].Value); if (o.Width > 1 && o.Height > 1.5f) { bad++; first = t[i].Key + " / " + t[j].Key; } }
                }
            }
            return bad;
        }

        /// <summary>The Macro tab: what can be clicked, what a moment shows, the pages around it, and that no text collides.</summary>
        static void MacroPages(string pictures)
        {
            string dir = Path.Combine(Path.GetTempPath(), "dmr-macro-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); bool demo = Program.Demo; Program.Demo = false; var v = Canvas.Replay;
            try
            {
                foreach (var x in new[] { Script.Standard(), Script.Brawl() }) for (int i = 0; i < 2; i++) { x.Id += 10 * i; File.WriteAllBytes(Path.Combine(dir, x.Id + ".meta"), x.File()); }
                var s = new SteamData(null, dir) { MyAccounts = new List<long> { 101, 102 } }; Ok(s.Scan() == 4 && s.Unreadable == 0, "made-up matches load like real ones"); s.Names[101] = "One"; s.Names[102] = "Two";
                var std = s.Matches[7001]; var brawl = s.Matches[7002]; Ok(s.NameOf(std.Players[1]) == "Two", "names"); Program.Demo = true; Ok(s.NameOf(std.Players[0]) == "Lunar" && s.NameOf(std.Players[1]) == null, "demo names one person, even when two accounts from this PC played"); Program.Demo = false;
                Ok(s.Movement(std).Count == 8 && ReferenceEquals(s.Movement(std), s.Movement(std)), "movement is read once and kept");
                foreach (var m in new[] { std, brawl })
                {
                    var me = m.Players[0]; string n = m.ModeName + ": "; int redraws = 0, tab = -1; var hits = new List<Hit>(); Film film = null; double sought = -1; int plays = 0; Player picked = null;
                    Func<Hit, bool> row = h => h.Click != null && h.Tip == null && h.R.Height == 38 && h.R.X > 490 && h.R.X < 505;       // a line of the list of moments
                    Func<int, Bitmap> page = t => Canvas.ToBitmap(1, c => { c.PlayMoment = () => plays++; c.SeekMoment = q => sought = q; var h = c.Report(s, m, me, q => picked = q, t, q => { tab = q; redraws++; }); film = c.Film; return h; }, hits);
                    v.Id = 0; using (var b = page(Canvas.MacroTab)) Ok(b.Height > 1500 && film == null, n + "the page opens on the whole match"); if (pictures != null) using (var b = page(Canvas.MacroTab)) b.Save(Path.Combine(pictures, "macro-" + m.Id + ".png"));
                    var all = Highlights.With(Coach.Moments(m, me, s.Movement(m)), m, me); var first = all[0]; string at = Analysis.Clock(first.T); hits.First(h => h.Click != null && h.Tip != null && h.Tip.StartsWith(first.Title + ", " + at)).Click(); Ok(redraws == 1, n + "a moment's time can be clicked");
                    using (var b = page(Canvas.MacroTab)) { Ok(v.Pick == 0 && film != null && film.From == first.From && film.To == first.To && film.Area.Width > 400, n + "its replay covers the seconds before"); if (pictures != null) b.Save(Path.Combine(pictures, "macro-" + m.Id + "-moment.png")); }
                    if (film != null) using (var b = new Bitmap(1000, 1400)) using (var g = Graphics.FromImage(b)) for (double t = film.From; t <= film.To; t += .75) film.Draw(new Canvas(g), t);
                    hits.First(h => h.Tip == "Play or stop these seconds").Click(); string end = first.Death ? "When you died" : Analysis.Clock(first.To); hits.Last(h => h.Tip == end).Click(); Ok(plays == 1 && sought == first.To, n + "play and the time bar are connected");
                    hits.First(h => row(h)).Click(); using (page(Canvas.MacroTab)) Ok(v.Pick == -1 && film == null, n + "clicking the open moment in the list closes it");
                    hits.Last(h => row(h)).Click(); using (page(Canvas.MacroTab)) Ok(v.Pick > 0 && film != null, n + "and the list opens another");
                    v.Ask = all.Last().T; using (page(Canvas.MacroTab)) Ok(v.Pick == all.Count - 1 && v.Ask == -1, n + "a time from somewhere else opens its moment"); v.Ask = 3; using (page(Canvas.MacroTab)) Ok(v.Ask == -1, n + "an unknown time is ignored");
                    v.Pick = -1; for (int k = 1; k <= (m.Brawl ? 4 : 2); k++) { v.Part = k; using (page(Canvas.MacroTab)) Ok(film == null, n + "part " + k); } v.Part = 99; using (page(Canvas.MacroTab)) Ok(v.Part == 0, n + "a part that isn't there"); v.Part = 0;
                    hits.Last(h => h.Click != null).Click(); Ok(picked != null, n + "the ranking switches the player"); picked = null; using (Canvas.ToBitmap(1, c => c.Report(s, m, m.Players[6], q => picked = q, Canvas.MacroTab, q => { }), hits)) { } hits.First(h => h.Click != null && h.Tip != null && h.Tip.StartsWith("Shows this match from your side")).Click(); Ok(picked == me, n + "and there is a way back"); v.For(m, m.Players[3]); Ok(v.Pick == -1 && v.Slot == 4, n + "another player starts from the whole match");
                    // the other tabs lead here
                    redraws = 0; using (page(0)) { } hits.First(h => h.Click != null && h.Tip != null && h.Tip.StartsWith("Macro") == false && h.Tip.Contains(Macro.PartNames[2])).Click(); Ok(tab == Canvas.MacroTab, n + "the overview leads to the breakdown");
                    using (var b = Canvas.ToBitmap(1, c => { c.Still = true; return c.Report(s, m, me, null, Canvas.MacroTab, q => { }); }, hits)) Ok(b.Height > 1400 && hits.All(h => h.Click == null), n + "a copied macro page has nothing to click");
                    Ok(Discord.Summary(s, m, me).Contains(", macro " + me.Macro.Score.ToString("0")), n + "macro in the Discord text");
                    // no saved file: the numbers stay, the map can't move
                    string f = Path.Combine(dir, m.Id + ".meta"); File.Move(f, f + ".x"); var bare = new SteamData(null, dir) { MyAccounts = s.MyAccounts }; v.Id = 0; using (var b = Canvas.ToBitmap(1, c => c.Report(bare, m, me, q => { }, Canvas.MacroTab, q => { }), hits)) Ok(b.Height > 1000 && !hits.Any(h => h.Tip == "Play or stop these seconds"), n + "the tab without its file"); File.Move(f + ".x", f);
                }
                var none = Match.Load(Script.Brawl().Lose(5).File()); using (var b = Canvas.ToBitmap(1, c => c.Report(s, none, none.Players[0], q => { }, Canvas.MacroTab, q => { }), null)) Ok(b.Height > 150 && b.Height < 500, "the tab says so when there is no movement"); for (int t = 0; t < Canvas.TabNames.Length; t++) { int tb = t; using (Canvas.ToBitmap(1, c => c.Report(s, none, none.Players[0], q => { }, tb, q => { }), null)) { } }

                // any number of players, down to a private one against one
                foreach (int mode in new[] { 1, 4 }) foreach (int side in new[] { 1, 2, 5, 6 })
                {
                    var x = Script.Small(mode, side); var m = Match.Load(x.File()); string n = m.ModeName + " " + side + " v " + side + ": "; File.WriteAllBytes(Path.Combine(dir, m.Id + ".meta"), x.File()); Ok(m.Players.Count == 2 * side && m.Players.All(p => Analysis.For(m, p).Count > 0), n + "everyone gets tips"); Ok(m.Players.All(p => p.Macro != null == side > 1), n + "macro needs teammates"); if (side > 1) Ok(m.Players[0].Macro.Falls.Count == 3 && m.Players[0].Macro.Falls[0].Why == "even" && m.Players[0].Macro.Falls[0].Gap >= 0, n + "deaths");
                    for (int t = 0; t < Canvas.TabNames.Length; t++) { int tb = t; foreach (var p in new[] { m.Players[0], m.Players.Last() }) { var who = p; using (var b = Canvas.ToBitmap(1, c => c.Report(s, m, who, q => { }, tb, q => { }), null)) Ok(b.Height > 200, n + "tab " + t); } }
                    var all = Highlights.With(Coach.Moments(m, m.Players[0], s.Movement(m)), m, m.Players[0]); v.For(m, m.Players[0]); for (int i = 0; i < all.Count; i++) { v.Pick = i; using (Canvas.ToBitmap(1, c => c.Report(s, m, m.Players[0], q => { }, Canvas.MacroTab, q => { }), null)) { } } v.Id = 0;
                }

                // a chance that began while you were still at your base, outside the lane a round's map shows
                foreach (bool home in new[] { false, true })
                {
                    var x = Script.Brawl(); x.Id = 7400; if (home) x.Stand(1, 55, 75, 1200, -9300); File.WriteAllBytes(Path.Combine(dir, "7400.meta"), x.File()); var fresh = new SteamData(null, dir) { MyAccounts = s.MyAccounts }; fresh.Scan(); var m = fresh.Matches[7400]; var me = m.Players[0]; string n = home ? "from the base: " : "from the lane: ";
                    var all = Highlights.With(Coach.Moments(m, me, fresh.Movement(m)), m, me); int k = all.FindIndex(q => q.E != null && q.T == 61); Ok(k >= 0 && (all[k].Y < -9000) == home, n + "a chance in the first round"); if (k < 0) continue; v.Id = 0; v.For(m, me); v.Part = 1; Film film = null; Func<Bitmap> page = () => Canvas.ToBitmap(1, c => { var h = c.Report(fresh, m, me, q => { }, Canvas.MacroTab, q => { }); film = c.Film; return h; }, null);
                    using (var b = page()) { int row = (int)v.MapY + 50 + 440 + 6; Ok(Enumerable.Range(40, 440).All(q => b.GetPixel(q, row) == b.GetPixel(40, row)), n + "nothing sticks out under the map"); }
                    v.Pick = k; v.At = all[k].From; using (var b = page())
                    {
                        var l = home ? Lens.Of(new RectangleF(40, v.MapY + 50, 440, 440), 0, 0, 0, Ground.Half) : Lens.Of(new RectangleF(40, v.MapY + 50, 440, 440), 0, -5000, 0, 6000); var at = l.At(all[k].X, all[k].Y); Func<float, float, int> ink = (dx, dy) => { var c = b.GetPixel((int)Math.Round(at.X + dx), (int)Math.Round(at.Y + dy)); return Math.Abs(c.R - Theme.Ink.R) + Math.Abs(c.G - Theme.Ink.G) + Math.Abs(c.B - Theme.Ink.B); };
                        Ok(film != null && ink(-16.5f, 0) < 60 && ink(16, 0) < 60 && ink(0, -16.5f) < 60, n + "you are in its replay from the start: " + ink(-16.5f, 0) + ", " + ink(16, 0) + ", " + ink(0, -16.5f));
                    }
                    File.Delete(Path.Combine(dir, "7400.meta"));
                }

                foreach (double far in new[] { 1e30, -4e9, double.NaN, double.PositiveInfinity })
                {
                    var x = Script.Standard().Where(1, far, far); x.Id = 7300; var m = Match.Load(x.File()); File.WriteAllBytes(Path.Combine(dir, "7300.meta"), x.File()); var fresh = new SteamData(null, dir) { MyAccounts = s.MyAccounts }; v.Id = 0; Ok(m.Players[0].Deaths.All(d => Math.Abs(d.X) < 32000), "a death off the map, at " + far);
                    using (Canvas.ToBitmap(1, c => c.Report(fresh, m, m.Players[0], q => { }, Canvas.MacroTab, q => { }), null)) { } int gone = Highlights.With(Coach.Moments(m, m.Players[0], new Dictionary<int, Track>()), m, m.Players[0]).FindLastIndex(q => q.Death); v.Pick = gone; using (Canvas.ToBitmap(1, c => c.Report(fresh, m, m.Players[0], q => { }, Canvas.MacroTab, q => { }), null)) Ok(gone >= 7 && v.Pick == gone, "and its replay"); File.Delete(Path.Combine(dir, "7300.meta"));
                }

                int bad = 0; string such = ""; var was = Theme.Look;
                foreach (string font in Look.Fonts()) for (int z = 0; z < 3; z++)
                {
                    Theme.Apply(new Look { Font = font, Size = z }); int here = 0; string one = "";
                    foreach (var m in new[] { std, brawl })
                    {
                        var me = m.Players[0]; Action<int, int> look = (part, pick) => { v.For(m, me); v.Part = part; v.Pick = pick; v.At = 0; here += Clashes(c => c.Report(s, m, me, q => { }, Canvas.MacroTab, q => { }), ref one); };
                        look(0, -1); look(0, 1); look(0, 2); look(2, -1); here += Clashes(c => c.Report(s, m, me, null), ref one); here += Clashes(c => c.Report(s, m, me, q => { }, Canvas.TipsTab, q => { }), ref one);
                    }
                    here += Clashes(c => c.Overview(s, new OverviewState(), () => { }, q => { }), ref one); if (here > 0) such = font + " size " + z + ": " + one; bad += here;
                }
                Theme.Apply(was); Ok(bad == 0, bad + " text overlaps on the macro pages, such as " + such);
                using (var b = Canvas.ToBitmap(1, c => c.Overview(s, new OverviewState(), () => { }, q => { }), null)) { Ok(b.Height > 600, "home page with macro"); if (pictures != null) b.Save(Path.Combine(pictures, "macro-home.png")); }
                Ok(Discord.OverviewSummary(s, new OverviewState()).ToLowerInvariant().Contains("macro"), "average macro in the overview text");
            }
            finally { Program.Demo = demo; v.Id = 0; v.Pick = v.Ask = -1; Directory.Delete(dir, true); }
        }
    }
}
