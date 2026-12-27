using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>What the match file leaves out about the map: where the objectives and lanes are. The numbers come from the game's own map file.</summary>
    static class Ground
    {
        /// <summary>Half the width of the square the game's minimap covers, in map units.</summary>
        public const double Half = 10752;
        // where each team's objectives stand, by their number in the match file: the Patron, Guardians 1-4, Walkers 5-8, the Patron, both
        // shrines and the middle of each pair of base Guardians. 2, 6 and 13 belong to a fourth lane the map used to have.
        static readonly int[,,] spots =
        {
            {
                { -1280, -8034 }, { -8192, -1856 }, { 0, -1792 }, { 0, -1792 }, { 7040, -1984 }, { -6272, -4736 }, { -1288, -3472 }, { -1288, -3472 }, { 5628, -5060 },
                { -1280, -8034 }, { 299, -7535 }, { -2859, -7535 }, { -3040, -6576 }, { -1280, -5456 }, { -1280, -5456 }, { 480, -6576 }
            },
            {
                { 1280, 8048 }, { -7040, 1984 }, { 0, 1792 }, { 0, 1792 }, { 8128, 1856 }, { -5416, 5024 }, { 1288, 3472 }, { 1288, 3472 }, { 6444, 4776 },
                { 1280, 8048 }, { 2816, 7536 }, { -256, 7536 }, { -480, 6592 }, { 1280, 5454 }, { 1280, 5454 }, { 3040, 6592 }
            }
        };
        /// <summary>Whether an objective is one of those above. For one that an update brought, nobody knows where it stands.</summary>
        public static bool Knows(int id) { return id >= 0 && id <= 15; }
        public static void Spot(int team, int id, out double x, out double y)
        {
            if (!Knows(id)) id = 0;
            x = spots[team == 0 ? 0 : 1, id, 0]; y = spots[team == 0 ? 0 : 1, id, 1];
        }
        /// <summary>The zip line of each lane, x and y in turn, from the first team's base to the other's.</summary>
        public static readonly int[][] Lines =
        {
            new[]
            {
                -1555, -10300, -1760, -9088, -1776, -7488, -2592, -6848, -3840, -6398, -4352, -5888, -4672, -5696, -4992, -5376, -6144, -4864, -6528, -4352, -6784, -3712,
                -6912, -3200, -8156, -2448, -8224, -2208, -8181, -1870, -7942, -1280, -7794, -389, -7437, 387, -7168, 1920, -6994, 2560, -6464, 3052, -5779, 3968,
                -5680, 4608, -5528, 4984, -4251, 5711, -3196, 6432, -2322, 6541, -1696, 6487, -512, 6592, 784, 7488, 880, 9088, 1045, 10300
            },
            new[] { -1280, -10300, -1264, -3880, -1184, -3448, -976, -3152, 0, -2560, 128, -1696, 128, -736, -128, 736, -128, 1696, 0, 2560, 976, 3152, 1200, 3440, 1272, 3856, 1280, 10300 },
            new[]
            {
                -1005, -10300, -800, -9088, -784, -7488, 288, -6592, 2315, -6272, 3082, -6016, 4078, -5120, 5131, -5106, 5392, -4992, 5610, -4608, 5696, -3968,
                6400, -3520, 6539, -3116, 7197, -2560, 7179, -1920, 7448, -388, 7805, 388, 7953, 1280, 8192, 1870, 8224, 2208, 8167, 2448, 6912, 3200,
                6769, 3712, 6848, 4352, 6464, 4800, 4027, 6452, 3232, 6608, 2592, 6848, 1776, 7488, 1680, 9088, 1507, 10300
            }
        };
        /// <summary>
        /// Metres from an objective that still count as being at it. In the seconds before one in a lane fell, attackers near it were within
        /// 50 m nine times out of ten. Bases are larger than lanes.
        /// </summary>
        public static double Reach(int id) { return id == 0 || id >= 9 ? 60 : 50; }

        /// <summary>0, 1 or 2 across the map, as the first team sees it.</summary>
        public static int LaneOf(double x) { return x < -3800 ? 0 : x > 3800 ? 2 : 1; }
        static readonly string[] lanes = { "left", "middle", "right" };
        /// <summary>Lane name as the team sees it, with its own base at the bottom.</summary>
        public static string Lane(int lane, int team) { return lanes[team == 0 ? lane : 2 - lane]; }
        /// <summary>How far up the map a spot is for a team: -10000 at its own base, 10000 at the enemy's.</summary>
        public static double Deep(double y, int team) { return team == 0 ? y : -y; }
        /// <summary>Where a spot is, in words, from a team's side.</summary>
        public static string Place(double x, double y, int team)
        {
            double d = Deep(y, team); if (d < -5800) return "in your base"; if (d > 5800) return "in their base";
            double a = Math.Abs(x); string lane = a > 5000 || a < 1700 ? "in the " + Lane(LaneOf(x), team) + " lane" : "in the jungle";
            return lane + (d < -900 ? ", on your side" : d > 900 ? ", on their side" : ", near the middle");
        }
    }

    /// <summary>
    /// One death and the numbers around it. Us counts the player; both count living heroes within 45 m. Mine and Theirs are
    /// the players each team had alive, Gap the metres to the nearest teammate (-1: none alive) and Fresh the seconds since the last respawn, or 999 without one this round.
    /// Full is the whole time to respawn, which the end of a round can cut short to Wait. Into is the time into a Street Brawl round, or -1.
    /// Us, Them, Mine, Theirs, Gap and Fresh are from when the fight began or, if it was Long, from 25 seconds before the death. Hp is the
    /// health the player began it with; a Long fight has 100, because that no longer explains the death.
    /// </summary>
    class Fall
    {
        public int T, Wait, Full, Into = -1, Short, Us, Them, UsEnd, ThemEnd, Hp, Killer, Mine, Theirs, Gap, Fresh; public bool First, Long; public double X, Y; public string Why, Cost;
        public bool Down { get { return Mine < Theirs; } }
        /// <summary>So far into a Street Brawl round that the wait to respawn is about twice as long.</summary>
        public bool Late { get { return Into >= DeadlockReport.Macro.LateAt; } }
        /// <summary>True when where and when the player fought explains the death, more than how they fought.</summary>
        public bool Macro { get { return Why != "even" && Why != "ahead"; } }
    }

    /// <summary>A stretch when one team had more players alive. At and Pair are the seconds with at least one and at least two of them at an enemy objective.</summary>
    class Edge { public int Team, A, B, Best, At, Pair; public string Got; public int Len { get { return B - A + 1; } } }

    /// <summary>A Street Brawl round with its lane and the objective each side had to protect. Alone: it fell without a living hero of the winners near it.</summary>
    class Bout { public Span S; public int Lane; public int[] Id = new int[2]; public Fall First; public int FirstTeam = -1, FirstSlot; public bool Alone; }

    /// <summary>One player's macro in one match: where their time went, the numbers in their fights, and what they did with an advantage.</summary>
    class MacroLine
    {
        public const int Heroes = 0, Push = 1, Troopers = 2, Camps = 3, Zip = 4, Home = 5, Dead = 6, Rest = 7;
        public static readonly string[] Kinds = { "Fighting heroes", "At an objective", "Fighting troopers", "Jungle camps", "On the zip line", "In your base", "Dead", "Moving and waiting" };
        public int[] Did = new int[8]; public int Play;                             // seconds
        public int Fought, Short, Strong;                                           // seconds in hero fights; of those with fewer and with more players near than the enemy
        public int[] Began = new int[3], Died = new int[3], Kills = new int[3];     // fights by the numbers they began with: more, even, fewer
        public int Ahead, AheadAt;                                                  // seconds alive while the team had more players up; of those at an enemy objective
        public int Seen, Near;                                                      // other players' kills and deaths while alive, and how many within 50 m
        public int Took, TookAt, Lost, LostAt, LostDead;                            // objectives
        public int Unspent = -1;                                                    // souls carried on average, or -1 when the file doesn't say (and in Street Brawl)
        public int Gone;                                                            // of the seconds dead, those outside a wait to respawn: the file doesn't show the player, as when their connection was lost
        public int Unseen;                                                          // deaths while it didn't, so nobody knows what led to them
        public List<Fall> Falls = new List<Fall>(); public List<Feat> Feats = new List<Feat>();
        /// <summary>All of the player's deaths.</summary>
        public int Fell { get { return Falls.Count + Unseen; } }
        /// <summary>True when the file doesn't show half of them or more, which is too little to say how the player dies.</summary>
        public bool Blind { get { return Unseen > 0 && Unseen >= Falls.Count; } }
        /// <summary>True when the player was missing from the file for long enough to say so.</summary>
        public bool Away { get { return Gone >= 10; } }
        public double[] Parts; public double Score;
        public int Alive { get { return Math.Max(1, Play - Did[Dead]); } }
        public double ShortShare { get { return Fought == 0 ? 0 : Short / (double)Fought; } }
        public double StrongShare { get { return Fought == 0 ? 0 : Strong / (double)Fought; } }
        public double NearShare { get { return Seen == 0 ? 0 : Near / (double)Seen; } }
        public double UseShare { get { return Ahead == 0 ? 0 : AheadAt / (double)Ahead; } }
        public double DeadShare { get { return Play == 0 ? 0 : Did[Dead] / (double)Play; } }
    }

    /// <summary>
    /// The macro side of a match: decisions about where to be and when, as opposed to aim and abilities. Worked out from each player's
    /// position, health and combat state, second by second. Kept small, because every saved match holds one.
    /// </summary>
    static class Macro
    {
        /// <summary>Metres within which a hero counts as part of your fight.</summary>
        public const double Reach = 45;
        /// <summary>Metres from an enemy who is being hit that still count as fighting them.</summary>
        public const double Close = 30;
        /// <summary>Seconds after which a fight that is still going on counts as a new one, so that its numbers stay the ones that matter.</summary>
        public const int Stretch = 25;
        /// <summary>
        /// Street Brawl: seconds into a round after which respawning takes about twice as long. In every match looked at it was 25 to 30
        /// seconds before that, 50 to 60 after it, and 65 to 75 once a round had passed four and a half minutes.
        /// </summary>
        public const int LateAt = 180;
        /// <summary>The average wait to respawn in a match, early in its rounds and late in them. False when it has no late deaths, or when they didn't take longer.</summary>
        public static bool LateWaits(Match m, out double early, out double late)
        {
            var l = m.Players.Where(p => p.Macro != null).SelectMany(p => p.Macro.Falls).Where(f => f.Into >= 0).ToList(); var a = l.Where(f => !f.Late).ToList(); var b = l.Where(f => f.Late).ToList();
            early = a.Count == 0 ? 0 : a.Average(f => f.Full); late = b.Count == 0 ? 0 : b.Average(f => f.Full); return early > 0 && late >= early * 1.4;
        }

        /// <summary>Macro is about playing around your team, so one against one has none.</summary>
        public static bool Teams(Match m) { return m.Team(0).Count > 1 && m.Team(1).Count > 1; }
        /// <summary>Fills in Player.Macro, Match.Edges and Match.Bouts. Does nothing unless there are teams, the file has every player's movement, the objectives and Street Brawl's rounds, and the map is the one the app knows.</summary>
        public static void Build(Match m, Dictionary<int, Track> tracks)
        {
            if (tracks.Count == 0 || !Teams(m) || m.Objectives.Count == 0 || m.Brawl && m.Rounds.Count == 0 || m.Players.Any(p => !tracks.ContainsKey(p.Slot))) return;
            int n = m.Dur + 1, k = m.Players.Count; var ps = m.Players; var ts = ps.Select(p => tracks[p.Slot]).ToArray();
            for (int i = 0; i < k; i++) foreach (var d in ps[i].Deaths.Where(z => !z.Placed))        // no place in the file: where the player was last seen
            { int s = Math.Min(d.T, n - 1); while (s > 0 && s > d.T - 4 && !ts[i].Up(s)) s--; if (ts[i].Up(s)) { d.X = ts[i].X[s]; d.Y = ts[i].Y[s]; } }
            var up = Alive(m, tracks); if (!Fits(m, ts)) return;
            m.Bouts = m.Brawl ? FindBouts(m, ts) : new List<Bout>(); if (Moved(m, ts)) { m.Moved = true; m.Bouts.Clear(); return; }
            var on = new bool[n];                                                   // the match was running: rounds only, in Street Brawl
            if (m.Brawl) foreach (var b in m.Bouts) for (int s = b.S.A; s <= b.S.B && s < n; s++) on[s] = true; else for (int s = 0; s < n; s++) on[s] = true;
            m.Edges = FindEdges(m, tracks, up, on);

            // war: in a fight with heroes. The file only marks who is being hit, so being close to an enemy who is counts as well
            var us = new int[k][]; var them = new int[k][]; var war = new bool[k][];
            for (int i = 0; i < k; i++) { us[i] = new int[n]; them[i] = new int[n]; war[i] = new bool[n]; for (int s = 0; s < n; s++) war[i][s] = ts[i].Up(s) && ts[i].Fight(s) == Track.Hero; }
            double r2 = Reach * 39.37 * Reach * 39.37, c2 = Close * 39.37 * Close * 39.37;
            for (int i = 0; i < k; i++) for (int j = i + 1; j < k; j++)
            {
                Track a = ts[i], b = ts[j]; bool same = ps[i].Team == ps[j].Team; int[] ci = same ? us[i] : them[i], cj = same ? us[j] : them[j];
                for (int s = 0; s < n; s++) { if (a.Hp[s] == 0 || b.Hp[s] == 0) continue; double dx = a.X[s] - b.X[s], dy = a.Y[s] - b.Y[s], d2 = dx * dx + dy * dy; if (d2 > r2) continue; ci[s]++; cj[s]++; if (same || d2 > c2) continue; if (b.Fight(s) == Track.Hero) war[i][s] = true; if (a.Fight(s) == Track.Hero) war[j][s] = true; }
            }

            for (int i = 0; i < k; i++)
            {
                var p = ps[i]; var t = ts[i]; var l = new MacroLine(); int side = p.Team, foe = 1 - side; var wait = Waits(p, n);
                var at = AtObjective(m, t, side);
                for (int s = 0; s < n; s++)
                {
                    if (!on[s]) continue; l.Play++;
                    if (!t.Up(s)) { l.Did[MacroLine.Dead]++; if (!wait[s]) l.Gone++; continue; }
                    int f = t.Fight(s);
                    l.Did[war[i][s] ? MacroLine.Heroes : at[s] ? MacroLine.Push : f == Track.Npc && !m.Brawl ? MacroLine.Troopers : f == Track.Jungle && !m.Brawl ? MacroLine.Camps
                        : Track.Base(t.X[s], t.Y[s]) ? MacroLine.Home : t.Move(s) == Track.Zip ? MacroLine.Zip : MacroLine.Rest]++;
                    if (war[i][s]) { l.Fought++; if (them[i][s] > us[i][s] + 1) l.Short++; else if (them[i][s] < us[i][s] + 1) l.Strong++; }
                    if (up[side][s] > up[foe][s]) { l.Ahead++; if (at[s]) l.AheadAt++; }
                }
                foreach (var q in ps)
                    if (q != p) foreach (var d in q.Deaths)
                    {
                        int s = t.Up(d.T) ? d.T : d.T - 4; if (d.T >= n || !on[Math.Max(0, d.T)] || !t.Up(s)) continue;
                        l.Seen++; if (t.Far(s, d.X, d.Y) < 50) l.Near++;
                    }
                foreach (var o in Real(m))
                {
                    double x, y; Ground.Spot(o.Team, o.Id, out x, out y); bool near = false, alive = false;
                    for (int s = Math.Max(0, o.T - 10); s <= o.T && s < n; s++) if (t.Up(s)) { alive |= s >= o.T - 2; near |= t.Far(s, x, y) < Ground.Reach(o.Id) + 6; }
                    if (o.Team != side) { l.Took++; if (near) l.TookAt++; } else { l.Lost++; if (near && alive) l.LostAt++; if (!alive && wait[Math.Min(n - 1, o.T)]) l.LostDead++; }
                }
                foreach (var d in p.Deaths.OrderBy(z => z.T)) { var f = Explain(m, p, d, tracks, war[i], us[i], them[i], up, n); if (f != null) l.Falls.Add(f); else l.Unseen++; }
                Clashes(m, p, t, war[i], us[i], them[i], on, l);
                if (!m.Brawl && p.UnspentMinutes > 0) l.Unspent = (int)(p.UnspentMinutes * 60 / Math.Max(60, m.Dur));
                p.Macro = l;
            }
            foreach (var b in m.Bouts)                                              // who was lost first in each round
            {
                var d = ps.SelectMany(p => p.Deaths.Where(z => z.T >= b.S.A && z.T <= b.S.B).Select(z => new { P = p, D = z })).OrderBy(z => z.D.T).FirstOrDefault(); if (d == null) continue;
                b.FirstTeam = d.P.Team; b.FirstSlot = d.P.Slot; b.First = d.P.Macro.Falls.FirstOrDefault(z => z.T == d.D.T); if (b.First != null) b.First.First = true;
            }
            foreach (var p in ps) Grade(m, p);
        }

        /// <summary>Living players per team at each second.</summary>
        public static int[][] Alive(Match m, Dictionary<int, Track> tracks)
        {
            var up = new[] { new int[m.Dur + 1], new int[m.Dur + 1] };
            foreach (var p in m.Players) { Track t; if (tracks.TryGetValue(p.Slot, out t)) for (int s = 0; s <= m.Dur; s++) if (t.Hp[s] > 0) up[p.Team][s]++; }
            return up;
        }

        /// <summary>
        /// The lane of each round and what each side protects in it. A team attacks the lane's Guardian until it is one round from
        /// winning the match, and then has to take the Walker instead.
        /// </summary>
        static List<Bout> FindBouts(Match m, Track[] ts)
        {
            var r = new List<Bout>(); var wins = new int[2]; int need = Math.Max(1, Math.Max(m.RoundWins(0), m.RoundWins(1))); if (m.Outcome != 0) need = Math.Max(3, need);
            foreach (var s in Story.Rounds(m))
            {
                int mid = Math.Min(m.Dur, (s.A + s.B) / 2); var xs = ts.Where(t => t.Up(mid)).Select(t => (int)t.X[mid]).OrderBy(x => x).ToList();
                var b = new Bout { S = s, Lane = xs.Count == 0 ? 1 : Ground.LaneOf(xs[xs.Count / 2]) };
                for (int side = 0; side < 2; side++) b.Id[side] = (wins[1 - side] >= need - 1 ? new[] { 5, 7, 8 } : new[] { 1, 3, 4 })[b.Lane];
                if (s.Winner == 0 || s.Winner == 1)
                {
                    double ox, oy; int end = Math.Min(m.Dur, s.B), from = Math.Max(s.A, end - 8); Ground.Spot(1 - s.Winner, b.Id[1 - s.Winner], out ox, out oy); wins[s.Winner]++;
                    b.Alone = !ts.Where((t, i) => m.Players[i].Team == s.Winner).Any(t => Enumerable.Range(from, end - from + 1).Any(k => t.Up(k) && t.Far(k, ox, oy) <= 60));
                }
                r.Add(b);
            }
            return r;
        }

        /// <summary>Objectives that a team really lost, leaving out the ones Street Brawl clears away when a round ends.</summary>
        public static IEnumerable<Objective> Real(Match m)
        {
            var rounds = m.Brawl ? Story.Rounds(m) : new List<Span>();
            return m.Objectives.Where(o => o.T > 1 && o.T <= m.Dur + 5 && (o.Team == 0 || o.Team == 1) && !rounds.Any(r => r.Winner == o.Team && o.T >= r.B - 2 && o.T <= r.B + 8));
        }

        /// <summary>The seconds a player waits to respawn, by the list of deaths, and the few until the recording has them back.</summary>
        public static bool[] Waits(Player p, int n)
        {
            var r = new bool[n]; foreach (var d in p.Deaths) for (int s = d.T; s < n && s <= d.T + d.Dur + 3; s++) r[s] = true; return r;
        }

        /// <summary>
        /// Whether the recording goes with the list of deaths: who dies was up just before it and isn't just after. If an update changes how movement is written, that is
        /// where it shows, and everything worked out from it would be wrong. In 137 matches from May 2025 to December 2026, 93% of the deaths or more did.
        /// </summary>
        static bool Fits(Match m, Track[] ts)
        {
            int all = 0, good = 0;
            for (int i = 0; i < ts.Length; i++) foreach (var d in m.Players[i].Deaths.Where(z => z.T > 4 && z.T + 2 < m.Dur && z.Dur > 3)) { all++; if (Enumerable.Range(d.T - 4, 5).Any(ts[i].Up) && !ts[i].Up(d.T + 2)) good++; }
            return all < 4 || good >= all * 3 / 4;
        }

        /// <summary>
        /// Whether the objectives stand somewhere else than Ground says, because an update changed the map. Somebody has to take an objective down, so when one falls, an
        /// attacker is near it. In 151 matches from May 2025 to December 2026 the closest one in the ten seconds before was 13 m away in the middle case, and no match came
        /// out above 31 m. With places that are 100 m off, all of them did. A few that fell to troopers alone don't matter, because it's the middle one that counts.
        /// </summary>
        static bool Moved(Match m, Track[] ts)
        {
            var gaps = new List<double>(); Action<int, int, int> fell = (team, id, t) =>
            {
                double x, y, near = 999; Ground.Spot(team, id, out x, out y);
                for (int i = 0; i < ts.Length; i++) if (m.Players[i].Team != team) for (int s = Math.Max(0, t - 10); s <= t; s++) if (ts[i].Up(s)) near = Math.Min(near, ts[i].Far(s, x, y));
                gaps.Add(near);
            };
            if (m.Brawl) foreach (var b in m.Bouts.Where(b => b.S.Winner == 0 || b.S.Winner == 1)) fell(1 - b.S.Winner, b.Id[1 - b.S.Winner], Math.Min(m.Dur, b.S.B));
            else foreach (var o in Real(m).Where(o => Ground.Knows(o.Id))) fell(o.Team, o.Id, o.T);
            gaps.Sort(); return gaps.Count >= (m.Brawl ? 3 : 4) && gaps[gaps.Count / 2] > 40;
        }

        /// <summary>For each second, whether the player was at an enemy objective that was still standing, or hitting the mid boss.</summary>
        public static bool[] AtObjective(Match m, Track t, int team)
        {
            int n = t.Len; var r = new bool[n]; int foe = 1 - team; double x, y;
            Action<int, int, int> mark = (id, a, b) =>
            {
                Ground.Spot(foe, id, out x, out y); double reach = Ground.Reach(id);
                for (int s = Math.Max(0, a); s <= b && s < n; s++) if (!r[s] && t.Hp[s] > 0 && t.Far(s, x, y) < reach) r[s] = true;
            };
            if (m.Brawl) { foreach (var b in m.Bouts) mark(b.Id[foe], b.S.A, b.S.B); return r; }
            foreach (var o in m.Objectives.Where(z => z.Team == foe && z.T != 1 && Ground.Knows(z.Id))) mark(o.Id, 0, o.T == 0 ? n : o.T);
            for (int s = 0; s < n; s++) if (t.Hp[s] > 0 && t.Fight(s) >= Track.Npc && t.Far(s, 0, 0) < 25) r[s] = true;
            return r;
        }

        /// <summary>Every stretch of at least 8 seconds when a team had more players alive, and what it got out of it.</summary>
        static List<Edge> FindEdges(Match m, Dictionary<int, Track> tracks, int[][] up, bool[] on)
        {
            var r = new List<Edge>(); int n = m.Dur + 1; var took = Real(m).ToList();
            for (int side = 0; side < 2; side++)
            {
                var ats = m.Players.Where(p => p.Team == side).Select(p => AtObjective(m, tracks[p.Slot], side)).ToList();
                for (int s = 0; s < n; s++)
                {
                    if (!on[s] || up[side][s] <= up[1 - side][s]) continue;
                    var e = new Edge { Team = side, A = s };
                    while (s < n && on[s] && up[side][s] > up[1 - side][s]) { e.Best = Math.Max(e.Best, up[side][s] - up[1 - side][s]); int there = ats.Count(z => z[s]); if (there > 0) e.At++; if (there > 1) e.Pair++; s++; }
                    e.B = s - 1; if (e.Len < 8) continue;
                    var o = took.Where(z => z.Team != side && z.T >= e.A && z.T <= e.B + 4).OrderBy(z => z.Id == 0 ? 0 : 1).FirstOrDefault();
                    if (o != null) e.Got = Story.ObjectiveName(o.Id); else if (m.MidBosses.Any(b => b.Team == side && b.T >= e.A && b.T <= e.B + 4)) e.Got = "Mid boss";
                    r.Add(e);
                }
            }
            return r.OrderBy(e => e.A).ToList();
        }

        /// <summary>
        /// Counts fights by the numbers they began with. A fight lasts four seconds or more, or has a kill or the player's death in it; pauses up to
        /// three seconds don't end one, and a long one counts once for every 25 seconds, back from its end. So every kill and death is in exactly
        /// one, and a death is counted with the numbers its own explanation gives.
        /// </summary>
        static void Clashes(Match m, Player p, Track t, bool[] war, int[] us, int[] them, bool[] on, MacroLine l)
        {
            var kills = m.Players.Where(q => q.Team != p.Team).SelectMany(q => q.Deaths.Where(d => d.Killer == p.Slot && d.T < on.Length && on[d.T])).Select(d => d.T).ToList(); var falls = l.Falls.Where(f => f.T < on.Length && on[f.T]).ToList();
            Func<int, int, int> side = (mine, foes) => mine > Math.Max(1, foes) ? 0 : mine == Math.Max(1, foes) ? 1 : 2;       // nobody within 45 m: the other one was further away
            for (int s = 0; s < t.Len; s++)
            {
                if (!on[s] || !war[s]) continue;
                int a = s, b = s; while (s < t.Len && on[s] && t.Up(s) && s - b <= 4) { if (war[s]) b = s; s++; } s--;
                var fall = falls.FirstOrDefault(f => f.T >= a && f.T <= b + 3); falls.Remove(fall); bool lived = fall == null;
                for (int stop = fall == null ? b : Math.Max(b, fall.T), late = b + 3; ;)
                {
                    int from = Math.Max(a, stop - Stretch - 1), at = Math.Min(stop, from + 1), got = kills.RemoveAll(k => k >= from && k <= Math.Max(stop, late));
                    if (fall != null) { int c = side(fall.Us, fall.Them); l.Began[c]++; l.Died[c]++; l.Kills[c] += got; }
                    else if (got > 0 || stop - from >= 4 && them[at] > 0)
                    {
                        int c = side(us[at] + 1, them[at]), low = 100; l.Began[c]++; l.Kills[c] += got;
                        if (got > 0 && lived) { for (int z = from; z <= stop; z++) if (t.Up(z)) low = Math.Min(low, t.Hp[z]); if (c == 2 || low <= 10) l.Feats.Add(new Feat { A = from, B = Math.Max(stop, late), Us = us[at] + 1, Them = them[at], Low = low }); }
                    }
                    if (from == a) break; stop = from - 1; late = 0; fall = null;
                }
            }
            foreach (var f in falls) { int c = side(f.Us, f.Them); l.Began[c]++; l.Died[c]++; }                                   // killed without a hero near, such as by an objective
            foreach (int k in kills)
            {
                var f = t.Up(k) ? null : l.Falls.LastOrDefault(z => z.T <= k); int c = f != null ? side(f.Us, f.Them) : side(us[k] + 1, them[k]);
                l.Kills[c]++; if (f == null) l.Began[c]++;                          // a kill from far away; one after the player's own death belongs to that fight
            }
        }

        /// <summary>Puts a death down to one cause, from the numbers when the fight began and when it ended. Null when the recording doesn't show it.</summary>
        static Fall Explain(Match m, Player p, Death d, Dictionary<int, Track> tracks, bool[] war, int[] us, int[] them, int[][] up, int n)
        {
            var t = tracks[p.Slot]; int end = Math.Min(d.T, n - 1); while (end > 0 && end > d.T - 4 && !t.Up(end)) end--; if (!t.Up(end) || d.T + 4 < n && Enumerable.Range(d.T, 5).All(t.Up)) return null;
            int a = end, quiet = 0;                                                 // back to where this fight began
            for (int s = end; s > 0 && t.Up(s) && quiet <= 3; s--) if (war[s]) { a = s; quiet = 0; } else quiet++;
            a = Math.Min(a, Math.Max(0, end - 3)); while (!t.Up(a)) a++;
            bool far = a < end - Stretch - 1; if (far) a = end - Stretch - 1;       // in a long fight, the numbers from its last 25 seconds are the ones that matter
            int at = Math.Min(end, a + 1);
            var f = new Fall { Long = far, T = d.T, Killer = d.Killer, X = d.X, Y = d.Y, Us = us[at] + 1, Them = them[at], UsEnd = us[end] + 1, ThemEnd = Math.Max(1, them[end]), Hp = far ? 100 : t.Hp[a], Mine = up[p.Team][at], Theirs = up[1 - p.Team][at] };
            var near = m.Players.Where(q => q != p && q.Team == p.Team && tracks[q.Slot].Up(at)).Select(q => t.Far(at, tracks[q.Slot])).ToList(); f.Gap = near.Count == 0 ? -1 : (int)Math.Round(near.Min());
            if (f.Them == 0) f.Them = 1;                                            // the killer was further away than 45 m
            for (int s = end; s >= 0 && t.Up(s) && them[s] > us[s] + 1; s--) f.Short++;
            var bout = m.Bouts.FirstOrDefault(b => d.T >= b.S.A && d.T <= b.S.B + 2); int stop = bout == null ? m.Dur : bout.S.B;
            f.Full = d.Dur; f.Wait = Math.Max(0, Math.Min(d.Dur, stop - d.T)); if (bout != null) f.Into = d.T - bout.S.A;
            // everyone is back a few seconds after a round ends, so only a wait in this round counts
            var last = p.Deaths.Where(z => z.T < d.T && (bout == null || z.T >= bout.S.A)).OrderByDescending(z => z.T).FirstOrDefault(); f.Fresh = last == null ? 999 : Math.Max(0, a - (last.T + last.Dur));
            // a fight that had turned the player's way by the end isn't put down to the numbers it began with
            f.Why = f.Them > f.Us && f.UsEnd <= f.ThemEnd ? (f.Down ? (f.Fresh <= 30 ? "back" : "lost") : f.Us == 1 ? "away" : "outnumbered")
                : f.ThemEnd > f.UsEnd && f.Short >= 4 ? "stayed" : f.Hp <= 45 ? "hurt" : f.Us > f.Them || f.UsEnd > f.ThemEnd ? "ahead" : "even";
            var gone = Real(m).Where(o => o.Team == p.Team && o.T >= d.T && o.T <= d.T + f.Wait + 1).OrderBy(o => o.T).FirstOrDefault(); if (gone != null) f.Cost = Story.ObjectiveName(gone.Id);
            return f;
        }

        // ---- the grade: 50 is this lobby's average, like impact ----
        public static readonly string[] PartNames = { "Fighting with numbers", "Being where it happens", "Avoiding bad deaths", "Using an advantage", "Staying on the map" };
        static readonly double[] weights = { .28, .16, .24, .16, .16 };
        /// <summary>How far a value has to be from the lobby's average for a part to reach 0 or 100, by mode. About three times the usual spread, so that scores spread out like impact does.</summary>
        static readonly double[][] spread = { new[] { .48, .25, 3.0, .30, .23 }, new[] { .30, .28, 1.7, .16, .185 } };
        /// <summary>The five numbers the grade is made of, higher is better.</summary>
        static double[] Values(Match m, MacroLine l)
        {
            double mins = Math.Max(1, l.Play / 600.0);
            return new[] { l.StrongShare - l.ShortShare, l.NearShare, -l.Falls.Count(f => f.Macro) / mins, l.UseShare, -l.DeadShare };
        }
        static void Grade(Match m, Player p)
        {
            var l = p.Macro; var all = m.Players.Where(q => q.Macro != null).Select(q => q.Macro).ToList(); var v = Values(m, l); var s = spread[m.Brawl ? 0 : 1];
            Func<int, double> usual = i => all.Where(q => i != 2 || !q.Blind).Average(q => Values(m, q)[i]);
            l.Parts = v.Select((x, i) => i == 3 && l.Ahead < 15 || i == 2 && l.Blind ? 50 : Math.Max(0, Math.Min(100, 50 + 50 * (x - usual(i)) / s[i]))).ToArray();
            p.Macro.Score = p.Macro.Parts.Select((x, i) => x * weights[i]).Sum();
        }
        public static string ScoreHelp { get { return "Macro compares where and when you fought with this lobby's average (50 = average): " + string.Join(", ", PartNames.Select((n, i) => n.ToLowerInvariant() + " " + Analysis.Pct(weights[i])).ToArray()) + "."; } }
    }
}
