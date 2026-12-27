using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>One thing the macro coach has to say: what happened, what to try and which moments to watch again.</summary>
    class Note { public string Key, Title, What, Do; public bool Good; public double Weight; public List<int> Times = new List<int>(); }

    /// <summary>A moment worth looking at again: one of the player's deaths, or a stretch when their team had more players up.</summary>
    class Moment
    {
        public int T, From, To; public string Title, Sub, What, Do; public bool Good; public double X, Y, Weight; public Fall F; public Edge E; public Highlight Top;
        public bool Death { get { return F != null; } }
    }

    /// <summary>One of the five parts of the macro grade, in words.</summary>
    class PartLine { public string Name, Short, Means, Mine, Lobby, Help, Say; public bool Lower; public double Score; }

    /// <summary>
    /// Turns the numbers in MacroLine into advice. Like the other tips, everything is measured against the rest of the lobby, and a
    /// note needs a clear difference before it appears: about one player in ten gets each of them.
    /// </summary>
    static class Coach
    {
        static string Pct(double v) { return Analysis.Pct(v); }
        static string Some(int n, string one) { return n + " " + one + (n == 1 ? "" : "s"); }
        /// <summary>"4 of your 9 deaths", or "Both of your deaths" when it's all of them.</summary>
        static string Of(int n, int all, string what) { return n < all ? n + " of your " + all + " " + what : n == 2 ? "Both of your " + what : "All " + n + " of your " + what; }
        static bool Ready(Match m) { return m.Players.All(q => q.Macro != null); }

        /// <summary>What to do about each kind of death.</summary>
        public static string Try(string why)
        {
            switch (why)
            {
                case "back": return "After a respawn, wait for the next teammate and walk in together. A few seconds of waiting costs less than another respawn.";
                case "lost": case "stayed": return "When a teammate falls first, back off toward your own objective and let the respawns catch up.";
                case "away": return "Look at where your team is before you push past the middle of the map.";
                case "outnumbered": return "Count both sides before you commit. A player down, stay at range until someone joins you.";
                case "hurt": return "Heal up or hang back before the next fight. A full health bar buys the seconds you need to leave.";
                case "ahead": return "You had the numbers, so look at the order of things: who went in first, and whether you still had your escape.";
            }
            return "The numbers were fair, so this one was about the fight itself: aim, abilities, items and timing.";
        }
        public static string Cause(string why)
        {
            return why == "back" ? "Went back in too soon" : why == "lost" ? "Fought a player down" : why == "stayed" ? "Stayed after it turned" : why == "away" ? "Caught alone"
                : why == "outnumbered" ? "Took on too many" : why == "hurt" ? "Started it hurt" : why == "ahead" ? "Died with the numbers" : "Lost an even fight";
        }

        const string LateTip = "Once a round passes three minutes, only take fights you can walk away from.";

        // ---- tips ----
        /// <summary>What stood out, most important first. Empty when the match has no movement data.</summary>
        public static List<Note> Notes(Match m, Player p)
        {
            var r = new List<Note>(); var l = p.Macro; if (l == null || !Ready(m)) return r;
            var rest = m.Players.Where(q => q != p).Select(q => q.Macro).ToList(); var mates = m.Team(p.Team).Where(q => q != p).Select(q => q.Macro).ToList(); int n = l.Fell; bool brawl = m.Brawl;
            Func<string, bool, double, string, string, string, Note> add = (key, good, w, title, what, tip) => { var x = new Note { Key = key, Good = good, Weight = w, Title = title, What = what, Do = tip }; r.Add(x); return x; };
            var gone = Uneven.Gone(m, p);                                           // a player short for the rest of the match: from then on, bad numbers aren't a choice
            Func<string, string, List<Fall>> by = (a, b) => l.Falls.Where(f => (f.Why == a || f.Why == b) && (gone == null || f.T < gone.Left)).ToList();

            // numbers in fights
            double few = l.ShortShare, few0 = rest.Average(q => q.ShortShare), more = l.StrongShare, more0 = rest.Average(q => q.StrongShare);
            if (gone == null && l.Fought >= 40 && l.Short >= 15 && few - few0 >= (brawl ? .12 : .065))
                add("numbers", false, 2.3 + (few - few0) * 5, "Fought outnumbered", "You were outnumbered for " + Pct(few) + " of your fighting time; the lobby averaged " + Pct(few0) + "."
                    + (l.Died[2] >= 2 ? " You died in " + l.Died[2] + " of the " + l.Began[2] + " fights you started that way." : ""), Try("outnumbered")).Times = l.Falls.Where(f => f.Them > f.Us).Select(f => f.T).ToList();
            else if (l.Fought >= 40 && more - more0 >= (brawl ? .14 : .09) && few <= few0)
                add("numbers", true, 2 + (more - more0) * 4, "Picked your fights", "You had the numbers for " + Pct(more) + " of your fighting time; the lobby averaged " + Pct(more0) + ".", "");

            // the ways to throw a life away
            var back = by("back", "back");
            if (back.Count >= 2)
                add("regroup", false, 2.6 + back.Count * .3, "Went back in too soon", Of(back.Count, n, "deaths") + " came within 30 seconds of respawning, while your team was still a player down.", Try("back")).Times = back.Select(f => f.T).ToList();
            var lost = by("lost", "stayed");
            if (lost.Count >= 3 && lost.Count >= n * .35 || lost.Count == 2 && n <= 3)
                add("lostfight", false, 2.2 + lost.Count * .25, "Fought on a player down", Of(lost.Count, n, "deaths") + " came once the numbers were already against you, after about " + Some((int)Math.Round(lost.Average(f => Math.Max(1, f.Short))), "second") + " of fighting on.", Try("lost")).Times = lost.Select(f => f.T).ToList();
            var away = by("away", "away"); var gaps = away.Where(f => f.Gap >= 0).ToList();
            if (away.Count >= 2 && away.Count >= n * .25)
                add("alone", false, 2.2 + away.Count * .3, "Caught alone", Of(away.Count, n, "deaths") + " happened with no teammate within 45 m." + (gaps.Count > 0 ? " The nearest was about " + gaps.Average(f => f.Gap).ToString("0") + " m away." : ""), Try("away")).Times = away.Select(f => f.T).ToList();
            var hurt = l.Falls.Where(f => f.Hp <= 45).ToList();
            if (hurt.Count >= (brawl ? 2 : 3) && hurt.Count >= n * .4)
                add("hurt", false, 2 + hurt.Count * .2, "Started fights hurt", Of(hurt.Count, n, "deaths") + " were in fights you began on less than half your health (" + List(hurt.Take(4).Select(f => f.Hp + "%")) + ").", Try("hurt")).Times = hurt.Select(f => f.T).ToList();

            // first to fall
            if (brawl)
            {
                var first = l.Falls.Where(f => f.First).ToList(); int rounds = m.Bouts.Count(b => b.FirstTeam >= 0);
                if (first.Count >= 2 && first.Count >= rounds * .4)
                    add("firstdown", false, 2.3 + first.Count * .25, "First to fall", "You were the first player to die in " + first.Count + " of " + rounds + " rounds. The side that loses the first player usually loses the round.", "Let someone sturdier open the fight, and keep your escape for its first seconds.").Times = first.Select(f => f.T).ToList();
                var late = l.Falls.Where(f => f.Late).ToList(); double late0 = rest.Average(q => q.Falls.Count(f => f.Late)), shorter, longer;
                if (late.Count >= 2 && late.Count - late0 >= 1 && Macro.LateWaits(m, out shorter, out longer))
                    add("late", false, 2.3 + late.Count * .25, "Died late in rounds", Of(late.Count, n, "deaths") + " came more than three minutes into a round; the lobby averaged " + late0.ToString("0.0") + ". By then it took about " + longer.ToString("0") + " seconds to respawn instead of " + shorter.ToString("0") + ".", LateTip + " The side that loses a player first from there usually loses the round.").Times = late.Select(f => f.T).ToList();
            }
            else
            {
                var fights = Story.Fights(m, p); var first = fights.Where(f => f.DiedFirst).ToList();
                if (first.Count >= 2 && first.Count >= fights.Count * .25)
                    add("firstdown", false, 2.2 + first.Count * .25, "First to fall", "You were the first to die in " + first.Count + " of " + fights.Count + " team fights, which leaves your team to play the rest a player down.", "Let someone sturdier open the fight, and keep your escape for its first seconds.").Times = first.Select(f => f.A).ToList();
            }

            // what an advantage was worth
            double use = l.UseShare, use0 = rest.Average(q => q.UseShare); string place = brawl ? "at the enemy Guardian or Walker" : "at an enemy objective";
            var idle = m.Edges.Where(e => e.Team == p.Team && e.Got == null && Chance(m, e)).ToList();
            if (l.Ahead >= 40 && use0 - use >= (brawl ? .17 : .075))
                add("advantage", false, 2.1 + (use0 - use) * 3, "Advantages not used", "Your team had more players up for " + Analysis.Clock(l.Ahead) + ", and you spent " + Pct(use) + " of that " + place + "; the lobby averaged " + Pct(use0) + ".", "When two enemies are down, walk to the objective first and chase kills second.").Times = idle.Select(e => e.A).ToList();
            else if (l.Ahead >= 40 && use - use0 >= (brawl ? .17 : .08))
                add("advantage", true, 1.9 + (use - use0) * 3, "Turned kills into ground", "While your team had more players up you spent " + Pct(use) + " of the time " + place + "; the lobby averaged " + Pct(use0) + ".", "");

            // objectives lost while waiting to respawn
            double dead0 = mates.Count == 0 ? 0 : mates.Average(q => q.LostDead);
            if (brawl ? l.LostDead >= 2 && l.LostDead == l.Lost : l.LostDead >= 3 && l.LostDead >= l.Lost * .4 && l.LostDead >= dead0 * 1.3)
                add("deadobj", false, 2.2 + l.LostDead * .1, "Dead when objectives fell", brawl ? "You were waiting to respawn at the end of " + (l.Lost == 2 ? "both" : "all " + l.Lost) + " rounds your team lost." : "You were waiting to respawn when " + l.LostDead + " of your team's " + l.Lost + " lost objectives fell; teammates averaged " + dead0.ToString("0.#") + ".",
                    "When an objective is low, staying alive next to it is worth more than one more kill.").Times = l.Falls.Where(f => f.Cost != null).Select(f => f.T).ToList();

            // souls carried around (Standard only)
            if (!brawl && l.Unspent > 0)
            {
                var all = rest.Where(q => q.Unspent > 0).Select(q => (double)q.Unspent).OrderBy(v => v).ToList(); double mid = all.Count == 0 ? 0 : all[all.Count / 2];
                if (mid > 0 && l.Unspent >= 3000 && l.Unspent >= mid * 1.5)
                    add("unspent", false, 1.7 + l.Unspent / mid * .2, "Sat on your souls", "You carried " + Analysis.N(l.Unspent) + " unspent souls on average; the lobby's midpoint was " + Analysis.N(mid) + ". That's items you owned but weren't using.", "Shop on every respawn and before any fight over an objective.");
            }

            int bad = l.Falls.Count(f => f.Macro); double bad0 = rest.Average(q => q.Falls.Count(f => f.Macro));
            if (n >= 1 && l.Unseen == 0 && bad <= 1 && bad0 - bad >= (brawl ? 1.5 : 2.4))
                add("clean", true, 2.1, "Few careless deaths", (bad == 0 ? "None of your " + (n == 1 ? "deaths" : n + " deaths") : "Only 1 of your " + n + " deaths") + " came down to where or when you fought; the lobby averaged " + bad0.ToString("0.0") + ".", "");
            return r.OrderByDescending(x => x.Weight).ToList();
        }
        static string List(IEnumerable<string> v) { var l = v.ToList(); return l.Count < 2 ? string.Join("", l.ToArray()) : string.Join(", ", l.Take(l.Count - 1).ToArray()) + " and " + l[l.Count - 1]; }

        /// <summary>
        /// The coach's list for the Macro tab: up to three things to work on. When fewer than two stand out, the weakest parts of the
        /// grade fill the gap, so a good match still ends with a next step.
        /// </summary>
        public static List<Note> Plan(Match m, Player p)
        {
            var r = Notes(m, p).Where(x => !x.Good).Take(3).ToList(); if (p.Macro == null || !Ready(m)) return r;
            var covers = new[] { "numbers", "", "regroup lostfight alone hurt", "advantage", "deadobj firstdown late" }; var parts = Parts(m, p); var l = p.Macro;
            foreach (int i in Enumerable.Range(0, 5).OrderBy(k => parts[k].Score))
            {
                if (r.Count >= 2 || (r.Count == 1 && parts[i].Score >= 60)) break; if (covers[i] != "" && r.Any(x => covers[i].Split(' ').Contains(x.Key))) continue;
                if (i == 2 && (l.Blind || l.Falls.Count(f => f.Macro) == 0) || i == 4 && (l.Fell == 0 || l.Gone * 2 > l.Did[MacroLine.Dead])) continue;
                var worst = l.Falls.Where(f => f.Macro).GroupBy(f => f.Why == "stayed" ? "lost" : f.Why).OrderByDescending(g => g.Count()).FirstOrDefault();
                string tip = i == 0 ? Try("outnumbered") : i == 1 ? "Drift toward the group as soon as a fight looks likely, not once it has started." : i == 2 ? Try(worst.Key) : i == 3 ? "After a won fight, walk to the nearest objective before you do anything else."
                    : m.Brawl ? "The wait to respawn roughly doubles three minutes into a round. " + LateTip : "Late respawns are the longest, so play the last third of a match a little safer than the first.";
                r.Add(new Note
                {
                    Key = "part-" + i, Weight = 1 - parts[i].Score / 100, Title = (parts[i].Score < 45 ? "Below average: " : "Next step: ") + parts[i].Name.ToLowerInvariant(), What = parts[i].Say, Do = tip,
                    Times = i == 2 ? worst.Select(f => f.T).ToList() : i == 0 ? l.Falls.Where(f => f.Them > f.Us).Select(f => f.T).ToList() : new List<int>()
                });
            }
            return r;
        }
        /// <summary>One thing that went well: a tip if there is one, otherwise the best part of the grade when it's above average.</summary>
        public static Note Praise(Match m, Player p)
        {
            var x = Notes(m, p).FirstOrDefault(q => q.Good); if (x != null || p.Macro == null || !Ready(m)) return x;
            var b = Parts(m, p).OrderByDescending(q => q.Score).First();
            return b.Score < 55 ? null : new Note { Key = "best", Good = true, Title = b.Name, What = b.Say };
        }

        /// <summary>Why some deaths have no explanation: "The file doesn't show what led to 2 of your 5 deaths". Empty when they all have one.</summary>
        public static string Unseen(MacroLine l)
        {
            return l.Unseen == 0 ? "" : "The file doesn't show what led to " + (l.Falls.Count > 0 ? l.Unseen + " of your " + l.Fell + " deaths" : l.Unseen == 1 ? "your death" : "your " + l.Unseen + " deaths");
        }
        /// <summary>How long the file doesn't show the player although they weren't dead.</summary>
        public static string Away(MacroLine l) { return "For " + Analysis.Clock(l.Gone) + " the file doesn't show you although you weren't dead, as when somebody loses the connection or leaves."; }

        /// <summary>The five parts of the grade with the player's own number and the lobby's.</summary>
        public static List<PartLine> Parts(Match m, Player p)
        {
            var l = p.Macro; var rest = m.Players.Where(q => q != p).Select(q => q.Macro).ToList(); Func<Func<MacroLine, double>, double> avg = f => rest.Average(f); int bad = l.Falls.Count(f => f.Macro);
            string more = Pct(l.StrongShare), few = Pct(l.ShortShare), more0 = Pct(avg(q => q.StrongShare)), few0 = Pct(avg(q => q.ShortShare)), near0 = Pct(avg(q => q.NearShare)), bad0 = avg(q => q.Falls.Count(f => f.Macro)).ToString("0.0"), use0 = Pct(avg(q => q.UseShare)), dead0 = Pct(avg(q => q.DeadShare));
            Func<int, string, string, string, string, string, PartLine> line = (i, means, mine, lobby, help, say) => new PartLine { Name = Macro.PartNames[i], Means = means, Mine = mine, Lobby = lobby, Help = help, Say = say, Score = l.Parts[i] };
            var r = new List<PartLine>
            {
                line(0, "Fighting time with more players than the enemy, and with fewer", more + " / " + few, more0 + " / " + few0, "Counts heroes within " + Macro.Reach.ToString("0") + " m of you, for every second you were fighting.",
                    "You had the numbers for " + more + " of your fighting time and were outnumbered for " + few + ". The lobby averaged " + more0 + " and " + few0 + "."),
                line(1, "Kills and deaths within 50 m of you", Pct(l.NearShare), near0, "Of every kill and death in the match while you were alive, how many you were close enough to join.",
                    "You were close to " + Pct(l.NearShare) + " of the match's kills and deaths; the lobby averaged " + near0 + "."),
                line(2, "Deaths that came down to where or when you fought", l.Fell == 0 ? "no deaths" : l.Blind ? "not known" : bad + " of " + l.Falls.Count, bad0 + " of " + avg(q => q.Falls.Count).ToString("0.0"), "Deaths where you were alone, outnumbered, already hurt, or still there after the numbers had turned.",
                    l.Fell == 0 ? "You didn't die at all." : l.Blind ? Unseen(l) + ", so this part counts as average."
                        : bad + (l.Unseen == 0 ? " of your " + (l.Fell == 1 ? "1 death" : l.Fell + " deaths") : " of the " + l.Falls.Count + " deaths that the file shows") + " came down to where or when you fought; the lobby averaged " + bad0 + "." + (l.Unseen == 0 ? "" : " " + Unseen(l) + ".")),
                line(3, "Time at an enemy objective while your team had more players up", l.Ahead < 15 ? "no chance" : Pct(l.UseShare), use0, l.Ahead < 15 ? "Your team hardly ever had more players up, so this part counts as average." : "Your team had more players up for " + Analysis.Clock(l.Ahead) + ". This is how much of it you spent where it counts.",
                    l.Ahead < 15 ? "Your team hardly ever had more players up." : "While your team had more players up you were at an enemy objective for " + Pct(l.UseShare) + " of the time; the lobby averaged " + use0 + "."),
                line(4, l.Away ? "Time dead or gone" : "Time spent dead", Pct(l.DeadShare), dead0, "Waiting to respawn" + (l.Away ? ", or gone" : "") + ", as a share of the match. Nobody can make a good decision from there.",
                    l.Away ? "You were dead or gone for " + Pct(l.DeadShare) + " of the match; the lobby averaged " + dead0 + ". " + Away(l) : l.Fell == 0 ? "You didn't miss a second." : "You spent " + Pct(l.DeadShare) + " of the match waiting to respawn; the lobby averaged " + dead0 + ".")
            };
            string[] brief = { "Fighting with more / fewer", "Kills and deaths nearby", "Bad deaths", "At objectives when ahead", l.Away ? "Dead or gone" : "Time dead" }; for (int i = 0; i < 5; i++) { r[i].Short = brief[i]; r[i].Lower = i == 2 || i == 4; }
            return r;
        }

        /// <summary>True for a stretch with so many more players up, for so long, that the team should have taken something.</summary>
        static bool Chance(Match m, Edge e) { return e.Best >= 2 && (m.Brawl ? e.Len >= 15 && e.Best * e.Len >= 50 : e.Len >= 30 && e.Best * e.Len >= 90); }
        /// <summary>How often a team had such a chance, and how often it took something with it.</summary>
        public static int Chances(Match m, int team, out int all)
        {
            var l = m.Edges.Where(e => e.Team == team && e.Best >= 2 && (e.Got != null || Chance(m, e))).ToList(); all = l.Count; return l.Count(e => e.Got != null);
        }
        /// <summary>The biggest advantage the player's team got nothing out of, or null.</summary>
        public static Edge Missed(Match m, int team)
        {
            return m.Edges.Where(e => e.Team == team && e.Got == null && Chance(m, e) && e.Best * e.Len >= (m.Brawl ? 80 : 150)).OrderByDescending(e => e.Best * e.Len).FirstOrDefault();
        }

        // ---- moments ----
        static string Side(int us, int them) { return us + " v " + them; }
        /// <summary>
        /// Every death of the player and every stretch when their team had two or more players extra, in the order they happened.
        /// tracks can be empty; then the stretches don't say where the player was.
        /// </summary>
        public static List<Moment> Moments(Match m, Player p, Dictionary<int, Track> tracks)
        {
            var r = new List<Moment>(); if (p.Macro == null) return r;
            foreach (var f in p.Macro.Falls)
                r.Add(new Moment
                {
                    T = f.T, From = Math.Max(0, f.T - 15), To = f.T, F = f, X = f.X, Y = f.Y, Title = Cause(f.Why), Sub = Side(f.Us, f.Them) + (f.Us != f.UsEnd || f.Them != f.ThemEnd ? ", then " + Side(f.UsEnd, f.ThemEnd) : "") + "  ·  " + Ground.Place(f.X, f.Y, p.Team),
                    What = Why(m, f), Do = Try(f.Why), Weight = (f.Macro ? 2 : 1) + Math.Min(60, f.Wait) / 60.0 + (f.Cost != null ? .8 : 0)
                });
            Track t; tracks.TryGetValue(p.Slot, out t); var at = t == null ? null : Macro.AtObjective(m, t, p.Team); var wait = Macro.Waits(p, m.Dur + 1);
            foreach (var e in m.Edges.Where(z => z.Team == p.Team && (z.Got == null ? Chance(m, z) : z.Best >= 2)))
            {
                int here = at == null ? -1 : Enumerable.Range(e.A, e.Len).Count(s => s < at.Length && at[s]), alive = t == null ? 0 : Enumerable.Range(e.A, e.Len).Count(t.Up);
                string took = e.Got == null ? "" : Name(e.Got); var x = new Moment { T = e.A, From = e.A, To = Math.Min(e.B, m.Dur), E = e, Good = e.Got != null, Weight = e.Got != null ? 1.2 : 1.6 + e.Best * .2 };
                x.Title = e.Got != null ? "Used an advantage" : "Advantage not used"; x.Sub = Some(e.Best, "player") + " up for " + e.Len + " s  ·  " + (e.Got != null ? "took " + took : "took nothing");
                x.What = "From " + Analysis.Clock(e.A) + " your team had up to " + e.Best + " more players alive, for " + Some(e.Len, "second") + ", and " + (e.Got != null ? "took " + took + "." : "nothing fell.")
                    + (here < 0 ? "" : alive < e.Len / 3 ? (Enumerable.Range(e.A, e.Len).Count(s => s < wait.Length && wait[s]) * 2 > e.Len ? " You were dead for " : " You weren't there for ") + (alive == 0 ? "all" : "most") + " of it." : here == 0 ? " You weren't at an enemy objective during it." : " You were at an enemy objective for " + (here >= e.Len - 1 ? "all" : here.ToString()) + " of them.");
                x.Do = e.Got != null ? "" : "With two or more enemies down, go to the objective first. " + (m.Brawl ? "The round ends when it falls." : "It stays down; the players you kill come back.");
                if (t != null && t.Up(e.A)) { x.X = t.X[e.A]; x.Y = t.Y[e.A]; } else if (m.Brawl) { var b = m.Bouts.FirstOrDefault(z => e.A >= z.S.A && e.A <= z.S.B); if (b != null) Ground.Spot(1 - p.Team, b.Id[1 - p.Team], out x.X, out x.Y); }
                r.Add(x);
            }
            return r.OrderBy(x => x.T).ToList();
        }
        /// <summary>"the Walker", "a Shrine".</summary>
        public static string Name(string objective) { return objective.StartsWith("Patron") || objective == "Mid boss" ? "the " + (objective == "Mid boss" ? "mid boss" : objective) : objective == "Base Guardians" ? objective : objective == "Objective" ? "an objective" : "a " + objective; }

        /// <summary>A death in a few sentences: the numbers, what made it a macro mistake, and what it cost.</summary>
        static string Why(Match m, Fall f)
        {
            bool moved = f.Us != f.UsEnd || f.Them != f.ThemEnd; string s = f.Us == 1 ? "You were alone against " + (f.Them == 1 ? "one enemy" : f.Them + " enemies") : !f.Long ? "It began " + f.Us + " against " + f.Them : moved ? "In the last 25 seconds of a long fight it went from " + f.Us + " against " + f.Them : "It was " + f.Us + " against " + f.Them + " at the end of a long fight";
            s += !moved ? "." : f.Us == 1 ? (f.Long ? " 25 seconds before" : " when it began") + ", and it was " + f.UsEnd + " against " + f.ThemEnd + " when you died." : (f.Long ? " to " : " and was ") + f.UsEnd + " against " + f.ThemEnd + (f.Long ? "." : " when you died.");
            if (f.Why == "back") s += " You had respawned " + Some(f.Fresh, "second") + " earlier, with " + f.Mine + " of your team alive against " + f.Theirs + ".";
            else if (f.Why == "lost") s += " Your team was already down to " + f.Mine + " alive against " + f.Theirs + ".";
            else if (f.Why == "stayed") s += " You stayed for " + Some(f.Short, "second") + " after the numbers turned.";
            if (f.Us == 1 && f.Gap > 45) s += " The nearest teammate was " + f.Gap + " m away.";
            if (f.Hp <= 45) s += " You started it on " + f.Hp + "% health.";
            if (f.First && m.Brawl) s += " Nobody else had died yet this round.";
            double early, late; return s + " You were out for " + Some(f.Wait, "second") + (f.Cost == null ? "." : ", and your team lost " + Name(f.Cost) + " in that time.")
                + (f.Late && Macro.LateWaits(m, out early, out late) ? " This was " + Analysis.Clock(f.Into) + " into the round, and from three minutes on the wait to respawn is about twice as long." : "");
        }
    }
}
