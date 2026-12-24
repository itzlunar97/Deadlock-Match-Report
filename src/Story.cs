using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>A stretch of the match clock with a winner: one Street Brawl round.</summary>
    class Span { public int A, B, Winner; }
    /// <summary>Three or more deaths close together. Mine and Theirs are kills for and against the player's team.</summary>
    class Fight
    {
        public int A, B, Mine, Theirs, MyKills; public bool Died, DiedFirst; public string Then = "";
        public int Net { get { return Mine - Theirs; } }
    }
    /// <summary>An objective or mid boss: For is true when it went the player's way.</summary>
    class Mark { public int T; public bool For; public string Name; }

    /// <summary>What happened when: rounds, fights, objectives and the kill lead, from the times in the match file.</summary>
    static class Story
    {
        /// <summary>
        /// The file gives how long each round lasted but not when it started. A round ends when the loser's objective falls, so working back from
        /// the end of the match and looking for that moment places each one. About one fall in ten isn't in the file. Then shopping tells: people buy
        /// from 5 seconds after a round until the next one starts, and only a free item from the Broker is ever picked later, up to 17 seconds into
        /// the round. Nothing here knows how long a break is, because updates change that: in December 2026 it grew from 50 seconds to as many as 95.
        /// </summary>
        public static List<Span> Rounds(Match m)
        {
            var r = new List<Span>(); if (m.Rounds.Count == 0) return r; int end = m.Dur, before = m.Rounds.Sum(x => x.Dur);
            var buys = m.Players.SelectMany(p => p.Items).Where(b => b.Points < 0 && (b.Broker || !b.Free) && !b.Back && Assets.IsItem(b.Id)).Select(b => b.T).OrderByDescending(t => t).ToList();
            for (int i = m.Rounds.Count - 1; i >= 0; i--)
            {
                int start = Math.Max(0, end - m.Rounds[i].Dur);
                r.Insert(0, new Span { A = start, B = end, Winner = m.Rounds[i].Winner });
                if (i == 0) break;
                // the time that no round takes up, shared out over the breaks that are left; no break is twice as long as that
                before -= m.Rounds[i].Dur; int loser = 1 - m.Rounds[i - 1].Winner, usual = Math.Max(20, (start - before) / (i + 1)), from = start - 2 * usual, open = -1;
                int fell = m.Objectives.Where(o => o.Team == loser && o.T > 1 && o.T <= start - 20 && o.T >= from).Select(o => o.T).DefaultIfEmpty(-1).Max();
                // the first purchase of this break. A gap that the round itself would nearly fill means the ones before it belong to the break before
                int gap = Math.Min(40, Math.Max(26, m.Rounds[i - 1].Dur - 14)); foreach (int t in buys.Where(t => t <= start && t >= from)) { if (open >= 0 && open - t > gap) break; open = t; }
                end = Math.Max(0, fell >= 0 ? fell : open >= 0 ? open - 5 : start - usual);
            }
            return r;
        }

        public static string ObjectiveName(int id)
        {
            return id == 0 ? "Patron" : id <= 4 ? "Guardian" : id <= 8 ? "Walker" : id == 9 ? "Patron's first phase" : id <= 11 ? "Shrine" : "Base Guardians";
        }

        /// <summary>
        /// Objectives in time order. Ones stamped 0 or 1 were never in play. When a Street Brawl round ends, the winner's own
        /// objective is also stamped as fallen 3 or 4 seconds later while the arena resets; nobody took those.
        /// </summary>
        public static List<Mark> Marks(Match m, int team)
        {
            var rounds = m.Brawl ? Rounds(m) : new List<Span>();
            return m.Objectives.Where(o => o.T > 1 && o.T <= m.Dur + 5 && !rounds.Any(r => r.Winner == o.Team && o.T >= r.B - 2 && o.T <= r.B + 8)).Select(o => new Mark { T = Math.Min(o.T, m.Dur), For = o.Team != team, Name = ObjectiveName(o.Id) })
                .Concat(m.MidBosses.Where(o => o.T > 1).Select(o => new Mark { T = Math.Min(o.T, m.Dur), For = o.Team == team, Name = "Mid boss" })).OrderBy(x => x.T).ToList();
        }

        /// <summary>Kills for minus kills against after each death, starting at 0.</summary>
        public static List<KeyValuePair<int, int>> Lead(Match m, int team)
        {
            var r = new List<KeyValuePair<int, int>> { new KeyValuePair<int, int>(0, 0) }; int v = 0;
            foreach (var d in m.Players.SelectMany(p => p.Deaths.Select(x => new { x.T, p.Team })).OrderBy(x => x.T)) { v += d.Team == team ? -1 : 1; r.Add(new KeyValuePair<int, int>(d.T, v)); }
            return r;
        }

        /// <summary>
        /// Groups deaths within 15 seconds of each other. On the big Standard map they must also be near each other,
        /// so two duels in different lanes don't count as one fight.
        /// </summary>
        public static List<Fight> Fights(Match m, Player p)
        {
            var groups = new List<List<KeyValuePair<Player, Death>>>();
            foreach (var d in m.Players.SelectMany(q => q.Deaths.Select(x => new KeyValuePair<Player, Death>(q, x))).OrderBy(x => x.Value.T))
            {
                var g = groups.LastOrDefault(z => z.Any(o => d.Value.T - o.Value.T <= 15 && (m.Brawl || Near(o.Value, d.Value))));
                if (g == null) groups.Add(g = new List<KeyValuePair<Player, Death>>());
                g.Add(d);
            }
            var marks = Marks(m, p.Team); var r = new List<Fight>();
            foreach (var g in groups.Where(z => z.Count >= 3))
            {
                var f = new Fight { A = g[0].Value.T, B = g[g.Count - 1].Value.T, Mine = g.Count(x => x.Key.Team != p.Team), Theirs = g.Count(x => x.Key.Team == p.Team) };
                f.MyKills = g.Count(x => x.Key.Team != p.Team && x.Value.Killer == p.Slot); f.Died = g.Any(x => x.Key == p);
                f.DiedFirst = g.First(x => true).Key == p;
                var next = f.Net == 0 ? null : marks.FirstOrDefault(k => k.T >= f.A && k.T <= f.B + 30 && k.For == f.Net > 0);
                if (next != null) f.Then = (next.For ? "Took " : "Lost ") + (next.Name.StartsWith("Patron") || next.Name.StartsWith("Base") ? "the " : "a ") + next.Name;
                if (next != null && next.Name == "Mid boss") f.Then = next.For ? "Took the mid boss" : "Lost the mid boss";
                r.Add(f);
            }
            return r;
        }
        static bool Near(Death a, Death b)
        {
            double x = a.X - b.X, y = a.Y - b.Y;
            return Math.Sqrt(x * x + y * y) < 3000;             // about 75 m
        }
    }

    /// <summary>A Steam friend you've played with.</summary>
    class Mate { public string Name; public int Games, W, L, Hero; public double Mine, Theirs; public DateTime Last; }
    /// <summary>Your history against one enemy hero.</summary>
    class Versus { public int Hero, Games, W, L, Kills, Deaths; public double To, From; public double Net { get { return (Kills - Deaths) / (double)Games; } } }

    static class People
    {
        /// <summary>
        /// Friends on your team, most games first. Strangers are left out: the app only ever names Steam friends.
        /// The last entry, without a name, is your matches with no friend on the team.
        /// </summary>
        public static List<Mate> Mates(SteamData s, List<Match> ms)
        {
            var by = new Dictionary<long, List<Match>>(); var alone = new List<Match>();
            foreach (var m in ms)
            {
                var me = s.Me(m); bool any = false;
                foreach (var p in m.Team(me.Team).Where(q => q != me && q.Account != 0 && s.Names.ContainsKey(q.Account)))
                { List<Match> l; if (!by.TryGetValue(p.Account, out l)) by[p.Account] = l = new List<Match>(); l.Add(m); any = true; }
                if (!any) alone.Add(m);
            }
            Func<List<Match>, long, Mate> make = (l, a) =>
            {
                var x = new Mate { Games = l.Count, W = l.Count(m => m.Won(s.Me(m).Team) == true), L = l.Count(m => m.Won(s.Me(m).Team) == false), Mine = l.Average(m => s.Me(m).Score), Last = l.Max(m => m.Start) };
                if (a == 0) return x;
                var them = l.Select(m => m.Players.First(p => p.Account == a)).ToList();
                x.Theirs = them.Average(p => p.Score); x.Hero = them.GroupBy(p => p.Hero).OrderByDescending(g => g.Count()).First().Key;
                return x;
            };
            var r = new List<Mate>();
            foreach (var kv in by.OrderByDescending(k => k.Value.Count).ThenByDescending(k => k.Value.Max(m => m.Start)))
            {
                var x = make(kv.Value, kv.Key); x.Name = Program.Demo ? "Friend " + (r.Count + 1) : s.Names[kv.Key]; r.Add(x);
            }
            if (alone.Count > 0) r.Add(make(alone, 0));
            return r;
        }

        public static List<Versus> Foes(SteamData s, List<Match> ms)
        {
            var by = new Dictionary<int, Versus>();
            foreach (var m in ms)
            {
                var me = s.Me(m); bool? won = m.Won(me.Team);
                foreach (var q in m.Team(1 - me.Team))
                {
                    Versus v; if (!by.TryGetValue(q.Hero, out v)) by[q.Hero] = v = new Versus { Hero = q.Hero };
                    v.Games++; if (won == true) v.W++; else if (won == false) v.L++;
                    v.Kills += q.Deaths.Count(d => d.Killer == me.Slot); v.Deaths += me.Deaths.Count(d => d.Killer == q.Slot);
                    double[] x; if (me.DmgTo.TryGetValue(q.Slot, out x)) v.To += x.Sum(); if (me.DmgFrom.TryGetValue(q.Slot, out x)) v.From += x.Sum();
                }
            }
            return by.Values.ToList();
        }
    }

    /// <summary>One personal best: the value, the match it came from and what it beat.</summary>
    class Best { public string Label, Help; public double Value, Was; public Match M; public Func<double, string> Fmt; public string Show { get { return Fmt(Value); } } }

    static class Records
    {
        class Def { public string Label, Help; public bool Farm; public Func<Match, Player, double> V; public Func<double, string> Fmt; }
        static Def D(string label, string help, Func<double, string> fmt, Func<Match, Player, double> v, bool farm = false) { return new Def { Label = label, Help = help, Fmt = fmt, V = v, Farm = farm }; }
        static string Whole(double v) { return v.ToString("0"); }
        static readonly Def[] defs =
        {
            D("Highest impact", "Your grade score, where 50 is the lobby average.", v => Analysis.Grade(v) + " " + v.ToString("0"), (m, p) => p.Score),
            D("Most kills", null, Whole, (m, p) => p.K),
            D("Most assists", null, Whole, (m, p) => p.A),
            D("Best KDA ratio", Analysis.Help("kda"), v => v.ToString("0.0"), (m, p) => (p.K + p.A) / (double)Math.Max(1, p.D)),
            D("Longest kill streak", "Kills without dying in between.", Whole, (m, p) => { int n = Highlights.Streak(m, p); return n < 3 ? 0 : n; }),
            D("Most kills at once", "Kills with no more than " + Highlights.Gap + " seconds from one to the next.", Whole, (m, p) => { int n = Highlights.AtOnce(m, p); return n < 2 ? 0 : n; }),
            D("Most hero damage", null, Analysis.N, (m, p) => p.Cur(St.Damage)),
            D("Most damage / min", Analysis.Help("dpm"), Analysis.N, (m, p) => p.Cur(St.Damage) * 60.0 / m.Play),
            D("Most objective damage", Analysis.Help("objective"), Analysis.N, (m, p) => p.Cur(St.Boss)),
            D("Best kill participation", Analysis.Help("kp"), Analysis.Pct, (m, p) => Math.Round(Analysis.KillPart(m, p), 2)),
            D("Most healing", Analysis.Help("healing"), Analysis.N, (m, p) => p.Cur(St.Healing)),
            D("Most ally healing", Analysis.Help("allyheal"), Analysis.N, (m, p) => Analysis.Support(p)),
            D("Most damage with one ability", "To heroes, in one match.", Analysis.N, (m, p) => Enumerable.Range(0, 4).Max(k => p.Sum(Kit.Damage, k))),
            D("Longest hold on enemies", "Seconds of stuns, roots and other control on enemies in one match. Several enemies at once add up.", v => v.ToString("0") + " s", (m, p) => Skills.Holding(p, false)),
            D("Best headshot rate", "Headshots among your hits on heroes, in matches with at least 50 hits.", Analysis.Pct, (m, p) => p.Cur(St.HeroHit) < 50 ? 0 : Math.Round(Aim.Heads(p), 2)),
            D("Most parries landed", null, Whole, (m, p) => p.Aim == null ? 0 : p.Aim.V[Aim.Parried]),
            D("Most souls / min", Analysis.Help("spm"), Analysis.N, (m, p) => p.Net * 60.0 / m.Play, true),
            D("Most last hits", Analysis.Help("lh"), Whole, (m, p) => p.LastHits, true)
        };

        /// <summary>Your bests in a list of matches of one mode. Ties go to the earlier match, which set the mark first.</summary>
        public static List<Best> All(SteamData s, List<Match> ms)
        {
            var r = new List<Best>(); var o = ms.OrderBy(m => m.Start).ToList();
            foreach (var d in defs.Where(z => !z.Farm || o.All(m => !m.Brawl)))
            {
                Best b = null;
                foreach (var m in o) { double v = d.V(m, s.Me(m)); if (v > 0 && (b == null || v > b.Value + 1e-9)) b = new Best { Label = d.Label, Help = d.Help, Fmt = d.Fmt, Value = v, Was = b == null ? 0 : b.Value, M = m }; }
                if (b != null) r.Add(b);
            }
            return r;
        }

        /// <summary>The bests a match set when it was played. Needs five earlier matches in the mode, or everything would be a record.</summary>
        public static List<Best> Set(SteamData s, Match m)
        {
            if (s.Me(m) == null || Uneven.Skip(m)) return new List<Best>();
            var upTo = s.Matches.Values.Where(x => !Uneven.Skip(x) && x.Start <= m.Start && Canvas.ModeKey(x) == Canvas.ModeKey(m) && s.Me(x) != null).ToList();
            return upTo.Count < 6 ? new List<Best>() : All(s, upTo).Where(b => b.M == m).ToList();
        }
    }
}
