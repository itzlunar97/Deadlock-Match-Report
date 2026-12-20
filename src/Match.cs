using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>Minimal protobuf reader: keeps field positions and decodes on demand.</summary>
    class Msg
    {
        struct Fld { public int Num, Wt, Off, Len; public ulong Val; }
        readonly byte[] b; readonly List<Fld> f = new List<Fld>();

        public Msg(byte[] data) : this(data, 0, data.Length) { }
        Msg(byte[] data, int from, int len)
        {
            b = data;
            int i = from, end = from + len;
            while (i < end)
            {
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
        public IEnumerable<Msg> Subs(int n) { foreach (var x in f) if (x.Num == n && x.Wt == 2) yield return new Msg(b, x.Off, x.Len); }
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
        public IEnumerable<KeyValuePair<int, long>> Ints() { foreach (var x in f) if (x.Wt == 0) yield return new KeyValuePair<int, long>(x.Num, (long)x.Val); }
    }

    /// <summary>Field numbers of the cumulative per-player stat snapshots.</summary>
    static class St
    {
        public const int Net = 2, DeathLoss = 11, Creeps = 17, Camps = 18, Possible = 19, Damage = 21, Boss = 23, Healing = 25,
            Taken = 28, Hit = 32, Miss = 33, HeroHit = 36, Crit = 37, MateHeal = 45, MateBarrier = 46;
    }

    class Death { public int T, Killer, Dur; public float Ttk, X, Y; }
    class ItemBuy { public int T, Id, Sold; }
    class Snap { public int T; public readonly long[] V = new long[64]; }

    class Player
    {
        public long Account; public int Slot, Team, K, D, A, Net, Hero, LastHits, Denies, Lane, Mvp;
        public List<Death> Deaths = new List<Death>();
        public List<ItemBuy> Items = new List<ItemBuy>();
        public List<Snap> Snaps = new List<Snap>();
        public float X0, Y0, X1, Y1; public List<int> Px, Py;
        public double Score;                                    // filled in by Analysis.ScoreAll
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

    class Objective { public int T, Team, Id; }
    class Round { public int Dur, Winner; }

    class Match
    {
        public long Id; public int Dur, Outcome, Winner, Mode, MatchMode; public DateTime Start;
        public List<Player> Players = new List<Player>();
        public List<Objective> Objectives = new List<Objective>();
        public List<Round> Rounds = new List<Round>();
        public float PathStep, PathRes;

        public bool Brawl { get { return Mode == 4; } }
        public string ModeName
        {
            get
            {
                string s = Brawl ? "Street Brawl" : Mode == 1 ? "Standard" : "Other mode";
                return s + (MatchMode == 4 ? " (Ranked)" : MatchMode == 2 ? " (Private)" : MatchMode == 3 ? " (Bots)" : "");
            }
        }
        public bool? Won(int team) { return Outcome == 0 ? (bool?)(Winner == team) : null; }
        public List<Player> Team(int t) { return Players.Where(p => p.Team == t).ToList(); }
        public int RoundWins(int t) { return Rounds.Count(r => r.Winner == t); }

        public static Match Load(byte[] compressed)
        {
            var body = new Msg(Decompress.Auto(compressed)).Sub(2);     // match_details is itself a message
            var i = body == null ? null : body.Sub(2);
            if (i == null) throw new InvalidDataException("No match info");
            var m = new Match
            {
                Dur = (int)i.U(1), Outcome = (int)i.U(2), Winner = (int)i.U(3), Id = i.U(6), Mode = (int)i.U(9), MatchMode = (int)i.U(10),
                Start = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(i.U(5)).ToLocalTime()
            };
            foreach (var q in i.Subs(4))
            {
                var p = new Player
                {
                    Account = q.U(1), Slot = (int)q.U(2), Team = (int)q.U(6), K = (int)q.U(8), D = (int)q.U(9), A = (int)q.U(10), Net = (int)q.U(11),
                    Hero = (int)q.U(12), LastHits = (int)q.U(13), Denies = (int)q.U(14), Lane = (int)q.U(17), Mvp = (int)q.U(28)
                };
                foreach (var d in q.Subs(3))
                {
                    var x = new Death { T = (int)d.U(1), Ttk = d.F(2), Killer = (int)d.U(9), Dur = (int)d.U(12) };
                    var at = d.Sub(10);
                    if (at != null) { x.X = at.F(1); x.Y = at.F(2); }
                    p.Deaths.Add(x);
                }
                foreach (var t in q.Subs(4)) p.Items.Add(new ItemBuy { T = (int)t.U(1), Id = unchecked((int)t.U(2)), Sold = (int)t.U(4) });
                foreach (var s in q.Subs(5))
                {
                    var x = new Snap { T = (int)s.U(1) };
                    foreach (var kv in s.Ints()) if (kv.Key < 64) x.V[kv.Key] = kv.Value;
                    p.Snaps.Add(x);
                }
                if (p.Team <= 1) m.Players.Add(p);              // 16 = spectator
            }
            if (m.Dur <= 0 || m.Team(0).Count == 0 || m.Team(1).Count == 0) throw new InvalidDataException("Match has no player data");
            foreach (var o in i.Subs(11)) m.Objectives.Add(new Objective { T = (int)o.U(2), Id = (int)o.U(9), Team = (int)o.U(10) });
            foreach (var r in i.Subs(33)) m.Rounds.Add(new Round { Dur = (int)r.U(1), Winner = (int)r.U(2) });
            var paths = i.Sub(12);
            if (paths != null && !m.Brawl)
            {
                m.PathStep = paths.F(2); m.PathRes = paths.U(3);
                foreach (var q in paths.Subs(5))
                {
                    var p = m.Players.FirstOrDefault(z => z.Slot == q.U(1));
                    if (p == null) continue;
                    p.X0 = q.F(2); p.Y0 = q.F(3); p.X1 = q.F(4); p.Y1 = q.F(5); p.Px = q.Nums(6); p.Py = q.Nums(7);
                }
            }
            return m;
        }

        /// <summary>Recorded map position of a player, or false if not known.</summary>
        public bool Pos(Player p, int t, out double x, out double y)
        {
            x = y = 0;
            if (p.Px == null || PathStep <= 0 || PathRes <= 0) return false;
            int i = (int)Math.Round(t / PathStep);
            if (i < 0 || i >= p.Px.Count || i >= p.Py.Count) return false;
            x = p.X0 + (p.X1 - p.X0) * (double)p.Px[i] / PathRes;
            y = p.Y0 + (p.Y1 - p.Y0) * (double)p.Py[i] / PathRes;
            return true;
        }
    }
}
