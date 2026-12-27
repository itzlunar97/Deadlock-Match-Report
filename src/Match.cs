using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>
    /// Minimal protobuf reader: keeps field positions and decodes on demand. A few kilobytes can describe a file that needs gigabytes, so
    /// everything read from one file comes out of one budget, and lists have a limit. Real matches stay far below both.
    /// </summary>
    class Msg
    {
        /// <summary>Fields read and numbers kept, for one file.</summary>
        public const int Budget = 3000000;
        struct Fld { public int Num, Wt, Off, Len; public ulong Val; }
        readonly byte[] b; readonly List<Fld> f = new List<Fld>(); readonly int[] left;

        public Msg(byte[] data) : this(data, 0, data.Length, new[] { Budget }) { }
        Msg(byte[] data, int from, int len, int[] left)
        {
            b = data; this.left = left; Spend(1);
            int i = from, end = from + len;
            while (i < end)
            {
                Spend(1);
                ulong tag = Var(b, ref i, end);
                var x = new Fld { Num = (int)(tag >> 3), Wt = (int)(tag & 7) };
                if (x.Wt == 0) x.Val = Var(b, ref i, end);
                else
                {
                    ulong n = x.Wt == 1 ? 8UL : x.Wt == 5 ? 4UL : x.Wt == 2 ? Var(b, ref i, end) : ulong.MaxValue;
                    if (n > (ulong)(end - i)) throw new InvalidDataException("Corrupt match data");
                    x.Off = i; x.Len = (int)n; i += x.Len;
                }
                f.Add(x);
            }
        }
        /// <summary>Takes something the file asks for out of its budget, and refuses the file when there is nothing left.</summary>
        public void Spend(int n) { if (n < 0 || n > left[0]) throw new InvalidDataException("Corrupt match data"); left[0] -= n; }
        /// <summary>What reading the file has cost so far.</summary>
        public int Spent { get { return Budget - left[0]; } }
        static ulong Var(byte[] b, ref int i, int end)
        {
            ulong v = 0;
            for (int sh = 0; sh < 70; sh += 7)
            {
                if (i >= end) break;
                byte c = b[i++];
                v |= (ulong)(c & 127) << sh;
                if (c < 128) return v;
            }
            throw new InvalidDataException("Corrupt match data");
        }
        public long U(int n) { foreach (var x in f) if (x.Num == n && x.Wt == 0) return (long)x.Val; return 0; }
        public float F(int n) { foreach (var x in f) if (x.Num == n && x.Wt == 5) return BitConverter.ToSingle(b, x.Off); return 0; }
        /// <summary>The messages in a list. One that is longer than a real match could make it means the file is damaged.</summary>
        public IEnumerable<Msg> Subs(int n, int most = int.MaxValue)
        {
            foreach (var x in f) if (x.Num == n && x.Wt == 2) { if (--most < 0) throw new InvalidDataException("Corrupt match data"); yield return new Msg(b, x.Off, x.Len, left); }
        }
        public Msg Sub(int n) { return Subs(n).FirstOrDefault(); }
        /// <summary>Repeated numbers, packed or not.</summary>
        public List<int> Nums(int n)
        {
            var r = new List<int>();
            foreach (var x in f)
            {
                if (x.Num != n) continue;
                if (x.Wt == 0) r.Add((int)x.Val);
                else if (x.Wt == 2) { int i = x.Off, e = x.Off + x.Len; while (i < e) r.Add((int)Var(b, ref i, e)); }
            }
            return r;
        }
        public List<string> Strs(int n)
        {
            var r = new List<string>();
            foreach (var x in f) if (x.Num == n && x.Wt == 2) r.Add(System.Text.Encoding.UTF8.GetString(b, x.Off, x.Len));
            return r;
        }
        public IEnumerable<KeyValuePair<int, long>> Ints() { foreach (var x in f) if (x.Wt == 0) yield return new KeyValuePair<int, long>(x.Num, (long)x.Val); }
    }

    /// <summary>Field numbers of the cumulative per-player stat snapshots.</summary>
    static class St
    {
        public const int Net = 2, DeathLoss = 11, Creeps = 17, Camps = 18, Possible = 19, Damage = 21, Boss = 23, Healing = 25,
            Taken = 28, Hit = 32, Miss = 33, HeroHit = 36, Crit = 37, MateHeal = 45, MateBarrier = 46;
    }

    class Death
    {
        public int T, Killer, Dur; public float Ttk, X, Y;
        /// <summary>The file says where it was. Nobody dies in the exact middle of the map.</summary>
        public bool Placed { get { return X != 0 || Y != 0; } }
    }
    /// <summary>
    /// A purchase, or points spent on an ability: Points says how far it was then (0 unlocked, 1 to 3 upgrades), and is -1 for items. Into: the ability an item was put into.
    /// Free: an item that cost nothing, from the Broker or, without Broker, out of another item. Back: an enemy took it for a while, see Match.Swaps.
    /// Used: it wasn't sold but went into another item.
    /// </summary>
    class ItemBuy { public int T, Id, Sold, Into, Points = -1; public bool Free, Broker, Back, Used; }
    class Snap { public int T; public readonly long[] V = new long[64]; }

    class Player
    {
        public long Account; public int Slot, Team, K, D, A, Net, Hero, LastHits, Denies, Lane, Mvp;
        public int Place;                                       // where this player is in Match.Players
        public int Left;                                        // the second this player left the match, or 0 if they stayed to the end
        public List<Death> Deaths = new List<Death>();
        public List<ItemBuy> Items = new List<ItemBuy>();
        public List<Snap> Snaps = new List<Snap>();
        /// <summary>The four abilities, when the list doesn't have all of them for this hero, see Fresh. Otherwise null.</summary>
        public AbilityInfo[] Own;
        /// <summary>The four abilities in the game's order, or null for a hero nobody knows anything about. One of them can be missing.</summary>
        public AbilityInfo[] Four { get { return Own ?? Assets.Four(Hero); } }
        public double Score;                                    // filled in by Analysis.ScoreAll
        public MacroLine Macro;                                 // filled in by Macro.Build, or null when movement wasn't recorded
        public long UnspentMinutes, UnspentPoints;              // the game's own counts: unspent souls and ability points, added up once a minute
        public Aim Aim;                                         // shots, parries and distances, or null when the file has none
        /// <summary>Souls earned by source (Standard): the numbers are the game's, see Canvas.sourceIds. The first one is for sources this version doesn't know.</summary>
        public readonly long[] Income = new long[18];
        public List<Insight> Tips;                              // filled in by Analysis.For
        /// <summary>
        /// End-of-match totals from the damage matrix, by stat type (see Src) and source name, such as
        /// "upgrade_vampire" or the groups "Bullet" and "Ability". Damage counts hits on heroes only.
        /// </summary>
        public readonly Dictionary<string, long>[] Src = Enumerable.Range(0, 8).Select(i => new Dictionary<string, long>()).ToArray();
        /// <summary>Damage taken from enemy heroes, by group: Bullet, Ability, Melee, Misc, UnknownAbility.</summary>
        public readonly Dictionary<string, long> In = new Dictionary<string, long>();
        public long Got(int type, string source) { long v; return Src[type].TryGetValue(source, out v) ? v : 0; }
        /// <summary>The same totals as cumulative series at Match.Samples, for damage, healing, healing stopped, lethal damage and regen.</summary>
        public readonly Dictionary<string, long[]>[] Ser = Enumerable.Range(0, 8).Select(i => new Dictionary<string, long[]>()).ToArray();
        /// <summary>Hero damage to and from each enemy slot, split bullets, spirit, melee and other.</summary>
        public readonly Dictionary<int, double[]> DmgTo = new Dictionary<int, double[]>(), DmgFrom = new Dictionary<int, double[]>();
        /// <summary>Of this player's damage, how much each enemy slot mitigated, by mitigation source.</summary>
        public readonly Dictionary<int, Dictionary<string, long>> BlockedBy = new Dictionary<int, Dictionary<string, long>>();
        /// <summary>Of this player's healing, how much each enemy slot prevented, by item or ability.</summary>
        public readonly Dictionary<int, Dictionary<string, long>> CutBy = new Dictionary<int, Dictionary<string, long>>();
        /// <summary>What each part of the kit did to each player, by their Place; null where that's nothing. See Kit for the parts and kinds.</summary>
        public readonly int[][] Did = new int[Kit.Kinds * Kit.Parts][];
        /// <summary>Damage to everything that isn't a hero, by part of the kit.</summary>
        public readonly long[] Rest = new long[Kit.Parts];
        /// <summary>For how long each enemy was held, by kind of control and Place, in thousandths of a second. Several enemies at once add up.</summary>
        public readonly int[][] Held = new int[Kit.Control.Length][];
        /// <summary>Damage from enemies and troopers in the fights this player died in.</summary>
        public long Fatal;
        public long To(int kind, int part, Player q) { var a = Did[kind * Kit.Parts + part]; return a == null || q.Place >= a.Length ? 0 : a[q.Place]; }
        public long Sum(int kind, int part) { var a = Did[kind * Kit.Parts + part]; long t = 0; if (a != null) foreach (int v in a) t += v; return t; }
        public long Cur(int field) { return Snaps.Count == 0 ? 0 : Snaps[Snaps.Count - 1].V[field]; }
        /// <summary>Cumulative stat at a moment, interpolated between snapshots.</summary>
        public double At(int field, double t)
        {
            double pt = 0, pv = 0;
            foreach (var s in Snaps)
            {
                if (t <= s.T) return s.T > pt ? pv + (s.V[field] - pv) * (t - pt) / (s.T - pt) : s.V[field];
                pt = s.T; pv = s.V[field];
            }
            return pv;
        }
    }

    /// <summary>Stat types in the damage matrix.</summary>
    static class Mx
    {
        public const int Damage = 0, Healing = 1, HealPrevented = 2, Mitigated = 3, Lethal = 4, Regen = 5, CrowdControl = 6, MitigatedBy = 7;
        public static readonly string[] Groups = { "Bullet", "Ability", "Melee", "Misc", "UnknownAbility" };
    }

    class Objective { public int T, Team, Id; }
    /// <summary>A mid boss kill; Team is the side that got the reward.</summary>
    class MidBoss { public int T, Team; }
    class Round { public int Dur, Winner; }

    class Match
    {
        /// <summary>Eleven hours, in seconds. Several lists have an entry for every second, so a longer match is refused as damaged.</summary>
        public const int Longest = 40000;
        public long Id; public int Dur, Outcome, Winner, Mode, MatchMode; public DateTime Start;
        public List<Player> Players = new List<Player>();
        public List<Objective> Objectives = new List<Objective>();
        public List<MidBoss> MidBosses = new List<MidBoss>();
        public List<Round> Rounds = new List<Round>();
        public List<Edge> Edges = new List<Edge>();             // these two are filled in by Macro.Build
        public List<Bout> Bouts = new List<Bout>();
        /// <summary>The map isn't the one this version of the app knows, so there is no macro. See Macro.Moved.</summary>
        public bool Moved;

        public bool Brawl { get { return Mode == 4; } }
        public string ModeName
        {
            get
            {
                string s = Brawl ? "Street Brawl" : Mode == 1 ? "Standard" : "Other mode";
                return s + (MatchMode == 4 ? " (Ranked)" : MatchMode == 2 ? " (Private)" : MatchMode == 3 ? " (Bots)" : "");
            }
        }
        /// <summary>Called off before it began, for example because someone never got in. The file still has players and often a winner, but nobody did anything.</summary>
        public bool Empty { get { return Players.All(p => p.K + p.D + p.A == 0 && p.Cur(St.Damage) == 0); } }
        /// <summary>Null when there is no result: a draw, a match that was called off, or a winner that isn't one of the teams.</summary>
        public bool? Won(int team) { return Outcome == 0 && !Empty && Players.Any(p => p.Team == Winner) ? (bool?)(Winner == team) : null; }
        public List<Player> Team(int t) { return Players.Where(p => p.Team == t).ToList(); }
        public int RoundWins(int t) { return Rounds.Count(r => r.Winner == t); }
        /// <summary>
        /// Seconds of play, which is what everything "a minute" is divided by. In Street Brawl that's the rounds: nobody can fight in the breaks between them, and
        /// updates change how long those are. The one of December 2026 made them so much longer that the same play came out 10 to 15% weaker with them than before.
        /// </summary>
        public int Play
        {
            get { if (!Brawl || Rounds.Count == 0) return Math.Max(1, Dur); int n = 0; foreach (var r in Rounds) n += r.Dur; return Math.Max(1, Math.Min(Dur, n)); }
        }
        /// <summary>How many of those seconds lie between two moments.</summary>
        public int Played(int from, int to)
        {
            if (!Brawl || Rounds.Count == 0) return Math.Max(0, to - from); if (spans == null) spans = Story.Rounds(this);
            int n = 0; foreach (var s in spans) n += Math.Max(0, Math.Min(to, s.B) - Math.Max(from, s.A)); return n;
        }
        List<Span> spans;
        /// <summary>Players who left with a real part of the match still to go, the first one first. Leaving in the last moments changes nothing.</summary>
        public List<Player> Leavers { get { return Players.Where(p => p.Left > 0 && Dur - p.Left > Math.Max(60, Dur / 20)).OrderBy(p => p.Left).ToList(); } }

        /// <summary>Reads a match file and scores its players. Anything wrong with the file comes out as InvalidDataException, so one bad file never stops a scan.</summary>
        public static Match Load(byte[] compressed)
        {
            try { return Parse(Decompress.Auto(compressed)); }
            catch (IndexOutOfRangeException e) { throw new InvalidDataException("Damaged match file", e); }
            catch (ArgumentException e) { throw new InvalidDataException("Damaged match file", e); }
        }
        public static Match Parse(byte[] data)
        {
            try { var m = Read(data); Analysis.ScoreAll(m); return m; }
            catch (InvalidDataException) { throw; }
            catch (OutOfMemoryException) { throw; }
            catch (Exception e) { throw new InvalidDataException("Damaged match file", e); }
        }
        /// <summary>A number from the file, held to a range that every page can add up and draw. Real ones stay below a million.</summary>
        static long Held(long v) { return v < 0 ? 0 : Math.Min(v, 100000000); }
        /// <summary>A moment or a stretch of time in seconds, held to the longest match.</summary>
        static int Time(long v) { return v < 0 ? 0 : (int)Math.Min(v, Longest); }
        /// <summary>The file has a bit for unlocking an ability and one more for each upgrade, above sixteen others.</summary>
        static int Points(long v) { int n = -1; for (int bit = 0; bit < 4; bit++) if ((v >> (16 + bit) & 1) != 0) n = bit; return n; }
        static Match Read(byte[] data)
        {
            var body = new Msg(data).Sub(2);     // match_details is itself a message
            var i = body == null ? null : body.Sub(2);
            if (i == null) throw new InvalidDataException("No match info");
            long dur = i.U(1), began = i.U(5);                  // seconds; the second one since 1970, and up to 2100
            if (dur <= 0 || dur > Longest || began < 0 || began > 4102444800L || i.U(6) <= 0) throw new InvalidDataException("Corrupt match data");
            var m = new Match
            {
                Dur = (int)dur, Outcome = (int)i.U(2), Winner = (int)i.U(3), Id = i.U(6), Mode = (int)i.U(9), MatchMode = (int)i.U(10),
                Start = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(began).ToLocalTime()
            };
            // the file numbers its extra statistics itself, and says which is which
            var named = new Dictionary<long, int>();
            foreach (var q in i.Subs(15, 1000)) { int at = Array.IndexOf(Aim.Names, q.Strs(1).FirstOrDefault()); if (at >= 0 && q.U(2) > 0 && !named.ContainsValue(at)) named[q.U(2)] = at; }
            foreach (var q in i.Subs(4, 64))
            {
                var p = new Player
                {
                    Account = q.U(1), Slot = (int)q.U(2), Team = (int)q.U(6), K = (int)Held(q.U(8)), D = (int)Held(q.U(9)), A = (int)Held(q.U(10)), Net = (int)Held(q.U(11)),
                    Hero = (int)q.U(12), LastHits = (int)Held(q.U(13)), Denies = (int)Held(q.U(14)), Lane = (int)q.U(17), Mvp = (int)q.U(28), Left = Time(q.U(23))
                };
                foreach (var d in q.Subs(3, 1000))
                {
                    var x = new Death { T = Time(d.U(1)), Ttk = d.F(2), Killer = (int)d.U(9), Dur = Time(d.U(12)) }; if (!(x.Ttk >= -1 && x.Ttk <= Longest)) x.Ttk = -1;     // -1: not timed
                    var at = d.Sub(10);
                    if (at != null && Math.Abs(at.F(1)) < 32000 && Math.Abs(at.F(2)) < 32000) { x.X = at.F(1); x.Y = at.F(2); }     // anything further out is damage
                    p.Deaths.Add(x);
                }
                foreach (var t in q.Subs(4, 2000))
                {
                    var b = new ItemBuy { T = Time(t.U(1)), Id = unchecked((int)t.U(2)), Sold = Time(t.U(4)), Into = unchecked((int)t.U(6)), Used = (t.U(5) & 1) != 0 }; p.Items.Add(b);
                    // a small mark says how an item came; for an ability it's 0, or a number as long as its own. So an item that the list doesn't have yet still counts as one
                    long mark = t.U(3); if (mark > 0 && mark < 65536 && !Assets.IsItem(b.Id) && Assets.Ability(b.Id) == null) Fresh.Meet(b.Id);
                    if (!Assets.IsItem(b.Id)) b.Points = Points(t.U(7));
                    else { b.Broker = (mark & 0x180) == 0x180; b.Free = (mark & 0x100) != 0 || Assets.Info(b.Id).Class == "upgrade_white_elephant_gift"; }          // the last one stands in for an item that was taken
                }
                Msg last = null;
                foreach (var s in q.Subs(5, 2000))
                {
                    s.Spend(64); var x = new Snap { T = Time(s.U(1)) }; last = s;
                    foreach (var kv in s.Ints()) if (kv.Key < 64) x.V[kv.Key] = Held(kv.Value);
                    p.Snaps.Add(x);
                }
                if (last != null && named.Count > 0)
                {
                    var a = new Aim(); int at; foreach (var s in last.Subs(41, 2000)) if (named.TryGetValue(s.U(3), out at)) a.V[at] = Held(s.U(2));
                    if (a.V.Take(Aim.Unspent).Any(v => v > 0)) p.Aim = a; if (m.Mode == 1) { p.UnspentMinutes = a.V[Aim.Unspent]; p.UnspentPoints = a.V[Aim.UnspentPoints]; }
                }
                if (last != null && m.Mode == 1) foreach (var s in last.Subs(40)) { long k = s.U(1); p.Income[k > 0 && k < p.Income.Length ? k : 0] += Held(s.U(4)) + Held(s.U(5)); }
                if (p.Team == 0 || p.Team == 1) m.Players.Add(p);          // 16 = spectator
            }
            if (m.Team(0).Count == 0 || m.Team(1).Count == 0) throw new InvalidDataException("Match has no player data");
            for (int k = 0; k < m.Players.Count; k++) m.Players[k].Place = k;
            Whole(m);
            Swaps(m);
            // the ones a match doesn't use are cleared away in its first second, or a few seconds later when it starts slowly
            foreach (var o in i.Subs(11, 1000)) { int at = Time(o.U(2)); m.Objectives.Add(new Objective { T = at > 1 && at < 30 ? 1 : at, Id = (int)o.U(9), Team = (int)o.U(10) }); }
            foreach (var o in i.Subs(19, 1000)) m.MidBosses.Add(new MidBoss { Team = (int)o.U(2), T = Time(o.U(3)) });
            foreach (var r in i.Subs(33, 100)) m.Rounds.Add(new Round { Dur = Time(r.U(1)), Winner = (int)r.U(2) });
            Matrix(m, i.Sub(13));
            // the rest of the report doesn't need the movement, so a match where it's damaged still opens
            try { Macro.Build(m, Track.Read(i.Sub(12), m)); }
            catch (OutOfMemoryException) { throw; }
            catch (Exception) { m.Edges.Clear(); m.Bouts.Clear(); foreach (var p in m.Players) p.Macro = null; }
            return m;
        }
        /// <summary>
        /// An update of the game could move a part of the file to where nothing looks for it yet, and then every page would be wrong: ten kills, and
        /// nobody did any damage. So a file that contradicts itself like that counts as one the app can't read. The first few kills don't count.
        /// </summary>
        static void Whole(Match m)
        {
            double table = m.Players.Sum(p => (double)p.K + p.D), list = m.Players.Sum(p => p.Deaths.Count); if (Math.Max(table, list) < 10) return;
            if (table == 0 || list == 0 || m.Players.All(p => p.Cur(St.Damage) == 0)) throw new InvalidDataException("Part of the match is missing");
        }
        /// <summary>
        /// A White Elephant swaps itself for an enemy's item and gives it back after a while. Both items then have that moment as the time they were
        /// bought, but keep their place in the list, which is in the order things were bought. So they were bought no later than the next one in it.
        /// An item that is still away at the end of the match wasn't sold.
        /// </summary>
        static void Swaps(Match m)
        {
            var taken = new Dictionary<long, ItemBuy>(); Func<int, int, long> key = (team, id) => ((long)(uint)id << 1) + team;
            foreach (var p in m.Players) foreach (var b in p.Items) if (b.Free && !b.Broker) taken[key(1 - p.Team, b.Id)] = b;
            if (taken.Count == 0) return;
            foreach (var p in m.Players)
            {
                int next = int.MaxValue;
                for (int i = p.Items.Count - 1; i >= 0; i--)
                {
                    var b = p.Items[i]; if (b.Points >= 0 || !Assets.IsItem(b.Id)) continue;
                    ItemBuy away = null; int by = next; if (!b.Free && taken.TryGetValue(key(p.Team, b.Id), out away) && Math.Abs(away.Sold - b.T) <= 1) by = Math.Min(by, away.T);
                    if (away != null && away.Sold == 0 && Math.Abs(away.T - b.Sold) <= 1) b.Sold = 0;
                    if (by < b.T && (b.Broker || away != null)) { b.Back = true; b.T = by; }
                    next = Math.Min(next, b.T);
                }
            }
        }
        /// <summary>Every player's movement, read again from the match's own file. Empty if the file is damaged or belongs to another match.</summary>
        public Dictionary<int, Track> Movement(byte[] compressed)
        {
            try
            {
                var body = new Msg(Decompress.Auto(compressed)).Sub(2); var i = body == null ? null : body.Sub(2);
                if (i != null && i.U(6) == Id) return Track.Read(i.Sub(12), this);
            }
            catch (OutOfMemoryException) { throw; }
            catch (Exception e) { if (!(e is InvalidDataException || e is IndexOutOfRangeException || e is ArgumentException || e is OverflowException)) throw; }
            return new Dictionary<int, Track>();
        }

        public bool HasMatrix;
        public List<int> Samples = new List<int>();

        static int Group(string name) { return name == "Bullet" ? 0 : name == "Ability" || name == "UnknownAbility" ? 1 : name == "Melee" || name == "Misc" ? 2 : -1; }
        static void AddTo<K>(Dictionary<K, Dictionary<string, long>> d, K k, string name, long v)
        {
            Dictionary<string, long> x; if (!d.TryGetValue(k, out x)) d[k] = x = new Dictionary<string, long>();
            long was; x.TryGetValue(name, out was); x[name] = was + v;
        }
        static void AddTo(Dictionary<int, double[]> d, int k, int g, long v)
        {
            double[] x; if (!d.TryGetValue(k, out x)) d[k] = x = new double[3];
            x[g] += v;
        }

        /// <summary>Adds to one row of a table with a number for every player. Rows come out of the file's budget, and numbers are held to a range that adds up.</summary>
        static void Add(int[][] table, int row, Player to, long v, Match m, Msg dm)
        {
            if (table[row] == null) { dm.Spend(m.Players.Count); table[row] = new int[m.Players.Count]; }
            table[row][to.Place] = (int)Held(table[row][to.Place] + v);
        }

        /// <summary>
        /// Reads who did what with which source. Each series is cumulative, so its last value is the match total.
        /// Damage, healing and the rest are kept by dealer; damage is also kept by target, to show what hit each player.
        /// For mitigation the target is the attacker whose damage was reduced.
        /// </summary>
        static void Matrix(Match m, Msg dm)
        {
            var sd = dm == null ? null : dm.Sub(3); var names = sd == null ? new List<string>() : sd.Strs(2); if (names.Any(z => z.Length > 200)) throw new InvalidDataException("Corrupt match data");
            Fresh.Learn(m, names); if (sd == null) return; var types = sd.Nums(1);
            m.Samples = dm.Nums(2).Select(t => Time(t)).ToList();
            int ns = m.Samples.Count; if (ns > 2000) throw new InvalidDataException("Corrupt match data");
            var bySlot = new Dictionary<int, Player>();
            foreach (var p in m.Players) bySlot[p.Slot] = p;
            foreach (var d in dm.Subs(1))
            {
                Player p; bySlot.TryGetValue((int)d.U(1), out p);
                foreach (var s in d.Subs(2))
                {
                    int idx = (int)s.U(4);
                    if (idx < 0 || idx >= types.Count || idx >= names.Count) continue;
                    int t = types[idx]; string name = names[idx];
                    if (t < 0 || t > 7) continue;
                    int part = p == null || t == Mx.Mitigated || t == Mx.CrowdControl ? -1 : Kit.Part(p, name);
                    foreach (var to in s.Subs(2))
                    {
                        int target = (int)to.U(1); var v = to.Nums(2);
                        if (v.Count == 0) continue;
                        long total = (uint)v[v.Count - 1];
                        if (total == 0) continue;
                        if (p != null && !(t == Mx.Damage && target == 0))
                        {
                            long was; p.Src[t].TryGetValue(name, out was); p.Src[t][name] = was + total;
                            m.HasMatrix = true;
                            if (ns > 0 && t != Mx.Mitigated && t != Mx.MitigatedBy && t != Mx.CrowdControl)
                            {
                                // series are right-aligned to the sample times: a short one started late
                                long[] a; if (!p.Ser[t].TryGetValue(name, out a)) { dm.Spend(ns); p.Ser[t][name] = a = new long[ns]; }
                                int len = Math.Min(v.Count, ns);
                                for (int k = 0; k < len; k++) a[ns - len + k] += (uint)v[v.Count - len + k];
                            }
                        }
                        Player q; if (part >= 0 && t == Mx.Damage && target == 0) p.Rest[part] += total;
                        if (!bySlot.TryGetValue(target, out q)) continue;
                        if (part >= 0 && t == Mx.Healing) Add(p.Did, Kit.Healed * Kit.Parts + part, q, total, m, dm); else if (part >= 0 && t == Mx.Regen) Add(p.Did, Kit.Regen * Kit.Parts + part, q, total, m, dm);
                        if (t == Mx.Lethal && Array.IndexOf(Mx.Groups, name) < 0 && (p == null || p.Team != q.Team)) q.Fatal += total;
                        if (p == null || q.Team == p.Team) continue;
                        if (part >= 0 && t == Mx.Damage) Add(p.Did, Kit.Damage * Kit.Parts + part, q, total, m, dm); else if (part >= 0 && t == Mx.Lethal) Add(p.Did, Kit.Fatal * Kit.Parts + part, q, total, m, dm);
                        else if (t == Mx.Mitigated) { int by = Kit.Part(q, name); if (by >= 0) Add(q.Did, Kit.Blocked * Kit.Parts + by, p, total, m, dm); }       // p's defences took it off what q's ability would have done
                        else if (t == Mx.CrowdControl) { int kind = Kit.ControlOf(name); if (kind >= 0) Add(p.Held, kind, q, total, m, dm); }
                        int grp = Group(name);
                        if (t == Mx.Damage && grp >= 0)
                        {
                            long was; q.In.TryGetValue(name, out was); q.In[name] = was + total;
                            AddTo(p.DmgTo, q.Slot, grp, total); AddTo(q.DmgFrom, p.Slot, grp, total);
                        }
                        else if (t == Mx.MitigatedBy) AddTo(q.BlockedBy, p.Slot, name, total);      // p's defences reduced q's damage
                        else if (t == Mx.HealPrevented) AddTo(q.CutBy, p.Slot, name, total);        // p's healing cut hit q
                    }
                }
            }
        }
    }
}
