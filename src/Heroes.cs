using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>One number on the hero page: yours, the lobby's, other players' on the hero, and in wins against losses.</summary>
    class HeroStat
    {
        public string Name, Means, Phrase, Topic, Unit; public bool Lower; public Func<double, string> Fmt;
        public double Mine, Lobby, Theirs = -1, Wins = -1, Losses = -1;      // Theirs is relative to their own lobbies; -1 = not enough games
        public double Rel { get { return Lobby <= 0 ? 1 : Mine / Lobby; } }
        /// <summary>Follows from the hero's gun or size, so it is judged against other people on the hero, each next to their own lobby.</summary>
        public bool Gun;
        public double Fair { get { return Gun && Theirs > 0 ? Rel / Theirs : Rel; } }
        /// <summary>1 a strength, -1 to work on, 2 low or high for the lobby but usual for this hero, 0 around average, 3 down to your items, 4 down to the gun, -2 too few games to say.</summary>
        public int Verdict;
    }
    /// <summary>A mistake or strength that shows up in several games on a hero.</summary>
    class HeroHabit { public string Key; public bool Good; public int Games, Of, W, L, OtherW, OtherL; public string Where = "games"; public Match Last; public string Example; }
    /// <summary>One line of the page's summary: a short label and a sentence.</summary>
    class HeroLine { public string Label, Text; public int Tone; }

    /// <summary>Everything the hero page says about you on one hero, worked out from your saved matches.</summary>
    class HeroReport
    {
        public int Hero, W, L; public string Name;
        public List<Match> Ms; public List<Player> Ps;                  // newest first
        public int Others;                                              // other players on this hero in the same saved matches
        public double Score, ElseScore; public int ElseGames;           // average impact here and on your other heroes
        public bool Mixed;                                              // both modes are in the list
        public List<HeroStat> Stats = new List<HeroStat>();
        public List<HeroHabit> Habits = new List<HeroHabit>();
        public List<HeroLine> Lines = new List<HeroLine>();
        public int[] DeathsIn = new int[3]; public int Deaths, Timed, Fast, Fights, FirstIn; public double FirstFair;
        public List<KeyValuePair<int, int>> Killers = new List<KeyValuePair<int, int>>();
        public double[] Power = { -1, -1, -1 };                         // hero damage against the lobby, by third of the match
        public int Games { get { return Ms.Count; } }

        public string Trust { get { return Games < 3 ? "Too few games to judge" : Games < 8 ? "Early picture" : Games < 20 ? "Fair picture" : "Solid picture"; } }
        public string TrustHelp
        {
            get
            {
                string g = Games + (Games == 1 ? " game" : " games");
                return Games < 3 ? "With " + g + " these numbers describe those games, not how you play the hero. Three games start to show patterns."
                    : Games < 8 ? "With " + g + ", one unusual match still moves every average. Read this as a first impression."
                    : Games < 20 ? "With " + g + ", large differences mean something. Small ones can still be luck." : "With " + g + ", most averages here have settled.";
            }
        }

        static double Per(double v, Match m) { return v * 60.0 / Math.Max(1, m.Dur); }
        class Def { public string Name, Means, Phrase, Topic, Unit; public bool Lower, Farm, Healer, Items, Moves, Gun; public Func<double, string> Fmt; public Func<Match, Player, double> V; }
        /// <summary>A rate the game doesn't count for every hero: not a number where it is missing.</summary>
        static double Or(double v) { return v < 0 ? double.NaN : v; }
        /// <summary>The average of the values that are there, or 0 without any.</summary>
        static double Mean(IEnumerable<double> l) { var v = l.Where(x => !double.IsNaN(x)).ToList(); return v.Count == 0 ? 0 : v.Average(); }
        static readonly Def[] defs =
        {
            new Def { Name = "Kill participation", Phrase = "kill participation", Topic = "Kill participation", Unit = "", Means = "Share of your team's kills you got or helped with. Low means fights happen without you.", Fmt = Analysis.Pct, V = (m, p) => Analysis.KillPart(m, p) },
            new Def { Name = "Hero damage / min", Phrase = "hero damage a minute", Topic = "Hero damage", Unit = " a minute", Means = "Damage to enemy heroes each minute. Supports and tanks are often lower than the lobby.", Fmt = Analysis.N, V = (m, p) => Per(p.Cur(St.Damage), m) },
            new Def { Name = "Deaths / 10 min", Phrase = "deaths every 10 minutes", Topic = "Staying alive", Unit = " deaths every 10 minutes", Lower = true, Means = "How often you die, whatever the match length. Lower is better.", Fmt = v => v.ToString("0.0"), V = (m, p) => Per(p.D * 10, m) },
            new Def { Name = "Time spent dead", Phrase = "time spent dead", Topic = "Time spent dead", Unit = " of each match", Lower = true, Means = "Share of the match you spent waiting to respawn. The wait grows during a match, or during a round in Street Brawl.", Fmt = Analysis.Pct, V = (m, p) => Analysis.DeadTime(m, p) / (double)Math.Max(1, m.Dur) },
            new Def { Name = "Time outnumbered", Phrase = "time outnumbered", Topic = "Time outnumbered", Unit = " of your fighting time", Lower = true, Moves = true, Means = "Share of your fighting time with more enemies than teammates near you. Low means you pick your fights.", Fmt = Analysis.Pct, V = (m, p) => p.Macro == null ? 0 : p.Macro.ShortShare },
            new Def { Name = "Objective damage / min", Phrase = "objective damage a minute", Topic = "Objective damage", Unit = " a minute", Means = "Damage to guardians, walkers and the Patron. This is what turns won fights into wins.", Fmt = Analysis.N, V = (m, p) => Per(p.Cur(St.Boss), m) },
            new Def { Name = "Healing / min", Phrase = "healing a minute", Topic = "Healing", Unit = " a minute", Items = true, Means = "Health you restored to yourself and allies. It mostly follows from your items, so low isn't bad by itself.", Fmt = Analysis.N, V = (m, p) => Per(p.Cur(St.Healing), m) },
            new Def { Name = "Ally healing / min", Phrase = "ally healing a minute", Topic = "Healing teammates", Unit = " a minute", Healer = true, Means = "Healing and barriers you gave teammates.", Fmt = Analysis.N, V = (m, p) => Per(Analysis.Support(p), m) },
            new Def { Name = "Shots that hit heroes", Phrase = "the share of your shots that hit heroes", Topic = "Aim", Unit = " of your shots at heroes hit", Gun = true, Means = "Of the shots you fired at heroes, the share that hit. Guns differ, so it's judged next to other people on this hero.", Fmt = Analysis.Pct, V = (m, p) => Or(Aim.OnHeroes(p)) },
            new Def { Name = "Headshots", Phrase = "your headshot rate", Topic = "Headshots", Unit = " of your hits", Gun = true, Means = "Of your hits on heroes, the share that were headshots. Also judged next to others on this hero.", Fmt = Analysis.Pct, V = (m, p) => Or(Aim.Heads(p)) },
            new Def { Name = "Enemy shots that hit you", Phrase = "the share of enemy shots that hit you", Topic = "Dodging shots", Unit = " of the shots at you hit", Lower = true, Gun = true, Means = "Of the enemy team's shots at you, the share that hit. Large heroes are hit more, so it's judged the same way.", Fmt = Analysis.Pct, V = (m, p) => Or(Aim.Struck(p)) },
            new Def { Name = "Souls / min", Phrase = "souls a minute", Topic = "Income", Unit = " souls a minute", Farm = true, Means = "Your income, which decides how soon your items arrive.", Fmt = Analysis.N, V = (m, p) => Per(p.Net, m) }
        };

        /// <summary>What a repeated pattern means and what to try, in plain words.</summary>
        public static string[] Advice(string key, bool good)
        {
            if (good) switch (key)
            {
                case "damage": return new[] { "You were among the top damage dealers in the lobby.", "" };
                case "kp": return new[] { "You were there for at least 70% of your team's kills, more than your teammates.", "" };
                case "deaths": return new[] { "You died about half as often as the lobby, or not at all.", "" };
                case "objectives": return new[] { "You did well over your share of your team's objective damage.", "" };
                case "support": return new[] { "You healed and shielded teammates more than anyone on your team.", "" };
                case "lane": return new[] { "You had at least 10% more souls than your lane opponents at 9:00.", "" };
                case "souls": return new[] { "You earned clearly more souls than the lobby's midpoint.", "" };
                case "numbers": return new[] { "You had more teammates than enemies near you for clearly more of your fighting time than the lobby.", "" };
                case "advantage": return new[] { "While your team had more players up, you were at an enemy objective more than the lobby.", "" };
                case "clean": return new[] { "At most one of your deaths came down to where or when you fought.", "" };
                case "finisher": return new[] { "One of your abilities was worth more kills than any other in the match.", "" };
                case "control": return new[] { "You held enemies with stuns, roots and the like for longer than anyone else in the lobby.", "" };
                case "parry": return new[] { "At least three of your parries landed, and half or more of those you tried.", "" };
            }
            switch (key)
            {
                case "damage": return new[] { "You did well under an even share of your team's hero damage, or less than the lobby.", "Start hitting before the fight does: poke, then commit. Use abilities as soon as they're ready." };
                case "kp": return new[] { "Your team got kills while you were somewhere else.", "Look at the map before you start something alone. If two teammates are walking the same way, go with them." };
                case "deaths": return new[] { "You died clearly more than the lobby. Each death also gives the enemy time to take something.", "Leave when your escape is on cooldown, not when your health is low." };
                case "nemesis": return new[] { "One enemy got at least half of your deaths in a match.", "Find out what kills you (bullets or spirit) in the Build & items tab, and buy one item against it early." };
                case "burst": return new[] { "At least half of your deaths took under 7 seconds, too fast to react to.", "Add health or a resist before your next damage item, or keep a defensive active ready." };
                case "objectives": return new[] { "You did less than half your share of your team's objective damage, or less than the lobby.", "After a won fight, hit the nearest objective first and reset second." };
                case "antiheal": return new[] { "An enemy healed a lot and nobody on your team cut it.", "Buy Healbane early when you see a big healer. It's cheap, and one per team is often enough." };
                case "lane": return new[] { "You were at least 10% behind your lane opponents in souls at 9:00.", "Take fewer trades and make sure of your troopers. A quiet lane beats a losing one." };
                case "creeps": return new[] { "You killed a smaller share of your troopers than the lobby did.", "Clear the wave before you leave the lane." };
                case "camps": return new[] { "You took under half as many neutral camps as the lobby's midpoint.", "Take a camp on the way whenever you change lanes." };
                case "souls": return new[] { "You earned clearly less than the lobby's midpoint, so your items came late.", "Between fights, always be walking towards a wave or a camp." };
                case "deathloss": return new[] { "You carried a lot of unspent souls when you died.", "Go and spend before a risky fight." };
                case "numbers": return new[] { "You were outnumbered for clearly more of your fighting time than the lobby.", "Count both sides before you commit. A player down, stay at range until someone joins you." };
                case "lostfight": return new[] { "At least a third of your deaths came once the numbers were already against you.", "When a teammate falls first, back off toward your own objective and let the respawns catch up." };
                case "regroup": return new[] { "Two or more deaths came within 30 seconds of a respawn, while your team was still a player down.", "Wait for the next teammate and walk in together. It costs less than another respawn." };
                case "alone": return new[] { "At least a quarter of your deaths had no teammate within 45 m.", "Look at where your team is before you push past the middle of the map." };
                case "hurt": return new[] { "Many of your deaths were in fights you began on less than half your health.", "Heal up or hang back before the next fight." };
                case "late": return new[] { "You died more often than the lobby after a round had passed three minutes, when the wait to respawn is about twice as long.", "Once a round passes three minutes, only take fights you can walk away from." };
                case "firstdown": return new[] { "You were often the first to die in a round or team fight, which leaves your team to play the rest a player down.", "Let someone sturdier open the fight, and keep your escape for its first seconds." };
                case "advantage": return new[] { "Your team had more players up, and you spent less of that time at an enemy objective than the lobby.", "When two enemies are down, walk to the objective first and chase kills second." };
                case "deadobj": return new[] { "Your team lost objectives while you were waiting to respawn.", "Play safer when the enemy is close to an objective. Being alive is worth more than one more kill." };
                case "unspent": return new[] { "You carried far more unspent souls than the lobby. That's items you owned but weren't using.", "Shop on every respawn and before any fight over an objective." };
                case "parry": return new[] { "You tried at least six parries and one in five or fewer landed. After a miss you can't parry for a few seconds.", "Don't guess. Wait for the wind-up of a melee attack, and step back instead when you're not sure." };
                case "resist": return new[] { "Enemies stopped clearly more of your ability damage than the lobby's, and nothing in your build took off spirit resist.", "Buy one item against spirit resist, and use your abilities on whoever stops the least of them. The Abilities tab shows who that is." };
                case "points": return new[] { "Ability points waited to be spent for at least half as long again as the lobby's.", "Know which ability you upgrade next before the point comes in, and take it on the way to the next wave." };
                case "quiet": return new[] { "For at least two minutes you did about half the lobby's hero damage or less.", "Rewatch that stretch. It is usually a long walk, a long farm or waiting on cooldowns." };
            }
            return new[] { "", "" };
        }

        /// <summary>One match next to your average on the same hero and mode: impact first. Null under three other games; others is how many there are.</summary>
        public static List<HeroStat> Against(SteamData s, Match m, out int others)
        {
            var me = s.Me(m); others = 0; if (me == null) return null;
            var rest = s.Matches.Values.Where(x => x != m && !Uneven.Skip(x) && Canvas.ModeKey(x) == Canvas.ModeKey(m)).Select(x => new { M = x, P = s.Me(x) }).Where(x => x.P != null && x.P.Hero == me.Hero).ToList(); others = rest.Count; if (rest.Count < 3) return null;
            var r = new List<HeroStat> { new HeroStat { Name = "Impact", Topic = "Impact", Means = "Your score for the match, where 50 is an average player in the lobby.", Fmt = v => Analysis.Grade(v) + " " + v.ToString("0"), Mine = me.Score, Lobby = rest.Average(x => x.P.Score) } };
            foreach (var d in defs.Where(z => !z.Items && !z.Healer && !z.Moves && !z.Gun && z.Name != "Time spent dead" && !(z.Farm && m.Brawl)))
                r.Add(new HeroStat { Name = d.Name, Topic = d.Topic, Means = d.Means, Lower = d.Lower, Fmt = d.Fmt, Mine = d.V(m, me), Lobby = rest.Average(x => d.V(x.M, x.P)) });
            foreach (var x in r) x.Verdict = x.Rel >= 1.15 ? (x.Lower ? -1 : 1) : x.Rel <= .85 ? (x.Lower ? 1 : -1) : 0;
            return r;
        }

        /// <summary>Heroes in your matches, most played first.</summary>
        public static List<KeyValuePair<int, int>> Played(SteamData s, List<Match> ms)
        {
            return ms.GroupBy(m => s.Me(m).Hero).OrderByDescending(q => q.Count()).ThenByDescending(q => q.Max(m => m.Start)).Select(q => new KeyValuePair<int, int>(q.Key, q.Count())).ToList();
        }

        /// <summary>all: your matches under the mode filter, on any hero.</summary>
        public static HeroReport For(SteamData s, List<Match> all, int hero)
        {
            var r = new HeroReport { Hero = hero, Name = Assets.Hero(hero), Ms = all.Where(m => s.Me(m).Hero == hero).OrderByDescending(m => m.Start).ToList() };
            r.Ps = r.Ms.Select(s.Me).ToList(); int n = r.Games; if (n == 0) return r;
            var won = r.Ms.Select((m, i) => m.Won(r.Ps[i].Team)).ToList();
            r.W = won.Count(w => w == true); r.L = won.Count(w => w == false); r.Mixed = r.Ms.Select(m => m.Brawl).Distinct().Count() > 1;
            r.Score = r.Ps.Average(p => p.Score);
            var rest = all.Where(m => s.Me(m).Hero != hero).Select(m => s.Me(m).Score).ToList(); r.ElseGames = rest.Count; r.ElseScore = rest.Count == 0 ? 0 : rest.Average();
            var others = all.SelectMany(m => m.Players.Where(p => p != s.Me(m) && p.Hero == hero).Select(p => new { M = m, P = p })).ToList(); r.Others = others.Count;

            foreach (var d in defs)
            {
                if (d.Farm && r.Ms.Any(m => m.Brawl) || d.Moves && all.Any(m => m.Players.Any(p => p.Macro == null))) continue;
                if (d.Healer && r.Ps.Average(p => Analysis.Support(p)) < 1000) continue;
                Func<Match, Player, double> lobby = (m, p) => Mean(m.Players.Where(q => q != p).Select(q => d.V(m, q)));
                var v = r.Ms.Select((m, i) => d.V(m, r.Ps[i])).ToList(); var there = Enumerable.Range(0, n).Where(i => !double.IsNaN(v[i])).ToList(); if (there.Count * 2 < n) continue;     // a gun the game doesn't count
                var x = new HeroStat { Name = d.Name, Means = d.Means, Phrase = d.Phrase, Topic = d.Topic, Unit = d.Unit, Lower = d.Lower, Gun = d.Gun, Fmt = d.Fmt, Mine = Mean(v), Lobby = there.Average(i => lobby(r.Ms[i], r.Ps[i])) };
                var also = others.Where(o => !double.IsNaN(d.V(o.M, o.P))).ToList(); if (also.Count >= 3) { double lo = also.Average(o => lobby(o.M, o.P)); if (lo > 0) x.Theirs = also.Average(o => d.V(o.M, o.P)) / lo; }
                if (there.Any(i => won[i] == true)) x.Wins = Mean(v.Where((z, i) => won[i] == true));
                if (there.Any(i => won[i] == false)) x.Losses = Mean(v.Where((z, i) => won[i] == false));
                Func<double, int> side = z => z >= 1.15 ? (d.Lower ? -1 : 1) : z <= .85 ? (d.Lower ? 1 : -1) : 0;
                x.Verdict = n < 3 ? -2 : d.Items ? 3 : d.Gun && x.Theirs <= 0 ? 4 : side(x.Fair); if (d.Healer && x.Verdict == -1) x.Verdict = 0;
                // below the lobby, but no worse than other people on this hero: that's the hero, not you
                if (!d.Gun && x.Verdict == -1 && x.Theirs > 0 && side(x.Theirs) == -1 && (d.Lower ? x.Rel <= x.Theirs * 1.1 : x.Rel >= x.Theirs * .9)) x.Verdict = 2;
                r.Stats.Add(x);
            }

            r.Habits = Patterns.Find(r.Ms, r.Ps);

            // deaths and strength over the match
            for (int i = 0; i < n; i++)
            {
                var m = r.Ms[i]; var p = r.Ps[i];
                foreach (var d in p.Deaths) { r.Deaths++; r.DeathsIn[Math.Max(0, Math.Min(2, d.T * 3 / Math.Max(1, m.Dur)))]++; if (d.Ttk > 0) { r.Timed++; if (d.Ttk < 7) r.Fast++; } }
                var f = Story.Fights(m, p); r.Fights += f.Count; r.FirstIn += f.Count(z => z.DiedFirst); r.FirstFair += f.Count / (double)m.Players.Count;
            }
            r.Killers = r.Ms.SelectMany((m, i) => r.Ps[i].Deaths.Select(d => m.Players.FirstOrDefault(q => q.Slot == d.Killer && q.Team != r.Ps[i].Team))).Where(q => q != null).GroupBy(q => q.Hero)
                .Select(q => new KeyValuePair<int, int>(q.Key, q.Count())).OrderByDescending(q => q.Value).Take(3).ToList();
            for (int k = 0; k < 3; k++)
            {
                double a = 0, b = 0;
                for (int i = 0; i < n; i++)
                {
                    var m = r.Ms[i]; double t0 = m.Dur * k / 3.0, t1 = m.Dur * (k + 1) / 3.0; Func<Player, double> did = q => q.At(St.Damage, t1) - q.At(St.Damage, t0);
                    double avg = m.Players.Where(q => q != r.Ps[i]).Average(did); if (avg <= 0) continue;
                    a += Math.Min(4, did(r.Ps[i]) / avg); b++;
                }
                if (b > 0) r.Power[k] = a / b;
            }
            r.Write();
            return r;
        }

        static string Diff(double rel) { return rel >= 2 ? rel.ToString("0.0") + "×" : Analysis.Pct(Math.Abs(rel - 1)) + (rel >= 1 ? " above" : " below"); }

        /// <summary>What a stat was judged against, in words.</summary>
        string Beside(HeroStat x) { return x.Gun ? Diff(x.Fair) + " other " + Name + " players" : Diff(x.Rel) + " the lobby"; }
        /// <summary>The summary at the top: only what the numbers support, said once each.</summary>
        void Write()
        {
            Action<string, string, int> say = (l, t, tone) => Lines.Add(new HeroLine { Label = l, Text = t, Tone = tone });
            string res = W + L == 0 ? "No results recorded in " + Games + (Games == 1 ? " game" : " games") + "." : "You won " + W + " of " + (W + L) + (W + L == 1 ? " game" : " games") + " on " + Name + ".";
            res += " Your average grade is " + Analysis.Grade(Score) + " (" + Score.ToString("0") + ", where 50 is an average player in your lobbies)";
            double d = Score - ElseScore;
            if (ElseGames >= 3 && Games >= 3) res += Math.Abs(d) < 3 ? ", about the same as on your other heroes" : ", " + Math.Abs(d).ToString("0") + " points " + (d > 0 ? "higher" : "lower") + " than on your other heroes";
            say("Results", res + ".", 0);
            if (Games < 3) { say("Read with care", TrustHelp, 0); return; }

            var best = Stats.Where(x => x.Verdict == 1).OrderByDescending(x => x.Lower ? 1 / Math.Max(.1, x.Fair) : x.Fair).FirstOrDefault();
            if (best != null) say("Best at", best.Topic + ": " + best.Fmt(best.Mine) + best.Unit + ", " + Beside(best) + ".", 1);
            var weak = Stats.Where(x => x.Verdict == -1).OrderByDescending(x => x.Lower ? x.Fair : 1 / Math.Max(.1, x.Fair)).FirstOrDefault();
            if (weak != null) say("Weakest at", weak.Topic + ": " + weak.Fmt(weak.Mine) + weak.Unit + ", " + Beside(weak) + "." + (weak.Theirs > 0 && !weak.Gun ? " Other " + Name + " players are " + (Math.Abs(weak.Theirs - 1) < .05 ? "about level with their lobbies." : Diff(weak.Theirs) + " their lobbies.") : ""), -1);
            var norm = Stats.Where(x => x.Verdict == 2).ToList();
            if (norm.Count > 0) say("Don't worry about", string.Join(" and ", norm.Take(2).Select((x, i) => i == 0 ? x.Topic : x.Topic.ToLowerInvariant()).ToArray()) + ". " + (norm.Count == 1 ? "It looks" : "They look") + " bad next to the lobby, but other " + Name + " players in your matches are much the same.", 0);
            var bad = Habits.Where(h => !h.Good && !norm.Any(x => Same(x, h.Key))).ToList(); var habit = bad.FirstOrDefault(h => PartHero(h.Key) == null) ?? bad.FirstOrDefault();
            if (habit != null) say("Fix first", Canvas.Label(habit.Key, false) + ", in " + habit.Games + " of " + habit.Of + " " + habit.Where + ". " + Advice(habit.Key, false)[1], -1);
            if (W >= 2 && L >= 2)
            {
                var gap = Stats.Where(x => x.Verdict != 3 && x.Wins > 0 && x.Losses > 0).Select(x => new { X = x, R = x.Lower ? x.Losses / x.Wins : x.Wins / x.Losses }).Where(z => z.R >= 1.25).OrderByDescending(z => z.R).FirstOrDefault();
                if (gap != null) say("Wins vs losses", "The biggest difference is " + gap.X.Phrase + ": " + gap.X.Fmt(gap.X.Wins) + " when you win, " + gap.X.Fmt(gap.X.Losses) + " when you lose. Losing also makes this number worse, so treat it as a clue.", 0);
            }
            if (Games >= 6)
            {
                int k = Math.Min(5, Games / 2); double now = Ps.Take(k).Average(p => p.Score), was = Ps.Skip(k).Average(p => p.Score);
                say("Trend", "Your last " + k + " games average " + now.ToString("0") + " impact, the " + (Games - k) + " before them " + was.ToString("0") + ". " + (now - was >= 8 ? "You're improving." : was - now >= 8 ? "You've dipped lately." : Math.Abs(now - was) >= 4 ? "That's too small a change to call a trend." : "That's steady."), now - was >= 8 ? 1 : was - now >= 8 ? -1 : 0);
            }
        }
        /// <summary>For a weakness that other people on this hero share to a lesser degree: a sentence saying so. Otherwise null.</summary>
        public string PartHero(string key)
        {
            var x = Stats.FirstOrDefault(z => z.Verdict == -1 && Same(z, key) && z.Theirs > 0 && (z.Lower ? z.Theirs >= 1.15 : z.Theirs <= .85));
            return x == null ? null : "other " + Name + " players are " + Diff(x.Theirs) + " their lobbies too.";
        }
        /// <summary>True when a stat and a pattern are about the same thing, so the page doesn't excuse and blame it at once.</summary>
        public static bool Same(HeroStat x, string key)
        {
            return key == "damage" ? x.Name.StartsWith("Hero damage") : key == "kp" ? x.Name.StartsWith("Kill") : key == "deaths" ? x.Name.StartsWith("Deaths") : key == "objectives" ? x.Name.StartsWith("Objective") : key == "souls" && x.Name.StartsWith("Souls");
        }
    }
}
