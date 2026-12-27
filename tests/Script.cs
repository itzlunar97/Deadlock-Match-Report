using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DeadlockReport
{
    /// <summary>Writes protobuf messages: the counterpart of Msg.</summary>
    class Pb
    {
        readonly MemoryStream o = new MemoryStream();
        void Var(ulong v) { while (v > 127) { o.WriteByte((byte)(v & 127 | 128)); v >>= 7; } o.WriteByte((byte)v); }
        Pb Raw(int n, byte[] d) { Var((ulong)n << 3 | 2); Var((ulong)d.Length); o.Write(d, 0, d.Length); return this; }
        public Pb U(int n, long v) { Var((ulong)n << 3); Var((ulong)v); return this; }
        public Pb F(int n, double v) { Var((ulong)n << 3 | 5); o.Write(BitConverter.GetBytes((float)v), 0, 4); return this; }
        public Pb Sub(int n, Pb m) { return Raw(n, m.Done()); }
        public Pb Str(int n, string s) { return Raw(n, Encoding.UTF8.GetBytes(s)); }
        public Pb Nums(int n, IEnumerable<int> v) { var q = new Pb(); foreach (int x in v) q.Var((uint)x); return Raw(n, q.Done()); }
        public byte[] Done() { return o.ToArray(); }
    }

    /// <summary>
    /// A made-up match, written out the way the game writes its files: who stood where, doing what, second by second. It lets the
    /// macro numbers be checked against ones worked out by hand, on any PC and without anyone's real match.
    /// Slots 1 to Side are the first team, whose base is at the bottom of the map; the rest are the second.
    /// </summary>
    class Script
    {
        public const int Hero = 1, Npc = 2, Jungle = 3, Zip = 6;
        class Out { public int T, Killer, Dur; public double X, Y; }
        class Line { public int From, Type, To, Start, End; public string Name; public long Total; }
        class Path { public double[] X, Y; public int[] Hp, Fight, Move; public readonly HashSet<int> Jumps = new HashSet<int>(), Cut = new HashSet<int>(); public readonly List<Out> Outs = new List<Out>(); public int End; public bool Missing; }

        public readonly int Mode, Side, Dur, Winner; public long Id = 1;
        /// <summary>Souls carried on average, by slot. Standard only.</summary>
        public readonly Dictionary<int, int> Unspent = new Dictionary<int, int>();
        /// <summary>Team numbers that make no sense, as in a damaged file, by slot.</summary>
        public readonly Dictionary<int, long> OddTeam = new Dictionary<int, long>();
        /// <summary>True for a file without the game's own counts of shots, parries and distances.</summary>
        public bool Uncounted;
        /// <summary>Two ways an update might change how movement is written: a dead player keeps their place and health, or there are fewer samples than seconds.</summary>
        public bool Unblanked; public int Every = 1;
        readonly Dictionary<int, long> counts = new Dictionary<int, long>(), quits = new Dictionary<int, long>(); readonly Dictionary<int, int> heroes = new Dictionary<int, int>();
        readonly List<Line> lines = new List<Line>(); readonly List<long[]> buys = new List<long[]>(), earned = new List<long[]>();
        readonly Path[] ps; readonly List<int[]> objectives = new List<int[]>(), rounds = new List<int[]>();

        public Script(int mode, int side, int dur, int winner)
        {
            Mode = mode; Side = side; Dur = dur; Winner = winner; ps = new Path[2 * side + 1];
            for (int i = 1; i <= 2 * side; i++)
            {
                ps[i] = new Path { X = new double[dur + 1], Y = new double[dur + 1], Hp = new int[dur + 1], Fight = new int[dur + 1], Move = new int[dur + 1], End = dur };
                Home(i, 0, dur);
            }
        }
        public int Team(int slot) { return slot <= Side ? 0 : 1; }
        /// <summary>A quiet corner behind the player's own base, far from everyone else.</summary>
        Script Home(int slot, int from, int to) { int k = (slot - 1) % Side; double x = new[] { -9000, -5000, 5000, 9000 }[k % 4], y = k % 4 == 0 || k % 4 == 3 ? -7500 : -9000; return Team(slot) == 0 ? Stand(slot, from, to, x, y) : Stand(slot, from, to, -x, -y); }

        /// <summary>Puts a player somewhere for a stretch, both ends included.</summary>
        public Script Stand(int slot, int from, int to, double x, double y, int fight = 0, int hp = 100, int move = 0)
        {
            var p = ps[slot]; for (int s = Math.Max(0, from); s <= to && s <= Dur; s++) { p.X[s] = x; p.Y[s] = y; p.Fight[s] = fight; p.Hp[s] = hp; p.Move[s] = move; } return this;
        }
        /// <summary>Marks the step into a second as a teleport, which the game writes as two extra samples.</summary>
        public Script Jump(int slot, params int[] at) { foreach (int t in at) ps[slot].Jumps.Add(t); return this; }
        /// <summary>A death: out from the second after it, back at the spawn when the wait is over, and three seconds later on the way.</summary>
        public Script Die(int slot, int t, int killer, int wait)
        {
            var p = ps[slot]; p.Outs.Add(new Out { T = t, Killer = killer, Dur = wait, X = p.X[t], Y = p.Y[t] }); Stand(slot, t + 1, t + wait, 0, 0, 0, 0); int back = t + wait + 1; if (back > Dur) return this;
            Stand(slot, back, back + 2, 200, Team(slot) == 0 ? -9900 : 9900); Jump(slot, back); return Home(slot, back + 3, Dur);
        }
        /// <summary>Moves the place the file gives for a player's last death, as damage might.</summary>
        public Script Where(int slot, double x, double y) { var o = ps[slot].Outs.Last(); o.X = x; o.Y = y; return this; }
        /// <summary>The player's recording stops early, as it does when someone leaves.</summary>
        public Script Leave(int slot, int t) { ps[slot].End = t; return this; }
        /// <summary>The player's connection is gone for a stretch, both ends included. The recording has nothing for it and goes straight on.</summary>
        public Script Cut(int slot, int from, int to) { for (int t = from; t <= to; t++) ps[slot].Cut.Add(t); return this; }
        /// <summary>The player leaves the match: the recording stops, and the file says when.</summary>
        public Script Quit(int slot, long t) { quits[slot] = t; ps[slot].End = (int)Math.Max(0, Math.Min(Dur, t)); return this; }
        /// <summary>Sets one of the game's own counts for a player, by its place in Aim.V.</summary>
        public Script Count(int slot, int what, long v) { counts[slot * 1000 + what] = v; return this; }
        /// <summary>What the file says for a count: what the test set, or something ordinary.</summary>
        public long Counted(int slot, int what)
        {
            long v; if (counts.TryGetValue(slot * 1000 + what, out v)) return v; if (what == Aim.Unspent) { int souls; return Mode == 1 && Unspent.TryGetValue(slot, out souls) ? souls * (long)Dur / 60 : 0; }
            if (what < Aim.Gun) return new long[] { 300 + 10 * slot, 90 + 5 * slot, 15 + slot, 400, 100 + 4 * slot, 1, 1, 40, 30, 20 }[what];
            if (what == Aim.UnspentPoints) return 0;
            int row = (what - Aim.Gun) % 8, part = (what - Aim.Gun) / 8, foe = Team(slot) == 0 ? Side : 0; long all = part < 2 ? Hits(slot, Dur) * Side : Enumerable.Range(foe + 1, Side).Sum(q => Hits(q, Dur));
            return all * (part % 2 == 0 ? 2 : 1) * new[] { 20, 30, 20, 10, 10, 5, 3, 2 }[row] / 300;
        }
        /// <summary>The number a file gives a count. The game doesn't keep to an order either.</summary>
        static int Tag(int what) { return what == Aim.Unspent ? 7 : what == Aim.UnspentPoints ? 8 : 400 - 3 * what; }

        /// <summary>Gives a player a hero. Otherwise everyone has another one.</summary>
        public Script As(int slot, int hero) { heroes[slot] = hero; return this; }
        public int HeroOf(int slot) { int h; return heroes.TryGetValue(slot, out h) ? h : new[] { 1, 2, 3, 4, 6, 7, 8, 10, 11, 12, 13, 14 }[(slot - 1) % 12]; }
        /// <summary>The file's name for one of a player's four abilities, 0 to 3, with something behind it for a part of it.</summary>
        public string Of(int slot, int part, string end = "") { return Assets.Four(HeroOf(slot))[part].Class + end; }
        /// <summary>What one source of a player did to another, growing evenly between two moments. From 0 is the game itself, and to 0 everything that isn't a hero.</summary>
        public Script Did(int from, int type, string name, int to, long total, int start = 0, int end = 0) { lines.Add(new Line { From = from, Type = type, Name = name, To = to, Total = total, Start = start, End = end == 0 ? Dur : end }); return this; }
        /// <summary>An ability unlocked (level 0) or upgraded.</summary>
        public Script Point(int slot, int t, int part, int level) { return Learn(slot, t, Assets.Four(HeroOf(slot))[part].Id, level); }
        /// <summary>The same by its number. Abilities are in one list with the items, but where an item has its mark they have nothing, or a number as long as their own.</summary>
        public Script Learn(int slot, int t, int id, int level = 0) { return Buy(slot, t, id, 0, level, mark: level == 0 ? 0 : id & 0xFFFFFF | 1 << 24); }
        /// <summary>
        /// A purchase, with the ability it was put into if there is one. The game marks items like an unlocked ability. Its other mark says how they came: 1 bought, 3 bought
        /// and enhanced, 385 from the Broker, 257 out of another item. Its lists are in the order things were bought; first is for an item whose time was overwritten later.
        /// An item that is gone was either sold or used for another one.
        /// </summary>
        public Script Buy(int slot, int t, int id, int into = 0, int level = 0, int sold = 0, int mark = 1, int first = -1, bool used = false) { buys.Add(new long[] { slot, t, (uint)id, sold, (uint)into, 1 << (16 + level) | 5, mark, first < 0 ? t : first, used ? 1 : 0 }); return this; }
        /// <summary>Souls from one of the game's sources, evenly over the match. Standard only, and on top of what everyone gets from the first four.</summary>
        public Script Earn(int slot, int source, long souls) { earned.Add(new[] { slot, source, souls }); return this; }

        /// <summary>
        /// Something ordinary for everybody to have done with what they have. Of the damage to each enemy, a third is from abilities (40, 30, 20 and
        /// 10% of it), the rest from the gun, with a little melee; enemies take a fifth off the abilities. All of it adds up to the scoreboard.
        /// </summary>
        public Script Kits()
        {
            foreach (int slot in Enumerable.Range(1, 2 * Side))
            {
                int foe = Team(slot) == 0 ? Side + 1 : 1; bool known = Assets.Four(HeroOf(slot)) != null; Func<int, string> name = k => known ? Of(slot, k) : "ability_of_nobody_" + k;
                for (int e = foe; e < foe + Side; e++)
                {
                    long all = Hits(slot, Dur), spirit = all / 3; long[] part = { spirit * 4 / 10, spirit * 3 / 10, spirit * 2 / 10, 0 }; part[3] = spirit - part.Sum(); long melee = (all - spirit) / 10;
                    for (int k = 0; k < 4; k++) Did(slot, Mx.Damage, name(k), e, part[k]).Did(e, Mx.Mitigated, name(k), slot, part[k] / 4);
                    Did(slot, Mx.Damage, "ability_melee_" + slot, e, melee).Did(slot, Mx.Damage, "citadel_weapon_" + slot, e, all - spirit - melee).Did(e, Mx.MitigatedBy, "Citadel_Graph_Mitigation_SpiritResist", slot, spirit / 4);
                }
                Did(slot, Mx.Damage, name(0), 0, 40 * slot).Did(slot, Mx.Damage, "citadel_weapon_" + slot, 0, 9000).Did(slot, Mx.Healing, name(1), slot, 300).Did(slot, Mx.Regen, name(2), slot, 50);
                Did(slot, Mx.CrowdControl, "Citadel_Graph_CrowdControl_Stun", foe, 1000 * slot).Did(slot, Mx.CrowdControl, "Citadel_Graph_CrowdControl_Slow", foe, 20000);
                foreach (var o in ps[slot].Outs) if (o.Killer > 0) Did(o.Killer, Mx.Lethal, Assets.Four(HeroOf(o.Killer)) == null ? "ability_of_nobody_0" : Of(o.Killer, 0), slot, 400).Did(o.Killer, Mx.Lethal, "citadel_weapon_" + o.Killer, slot, 600);
                if (known) for (int k = 0; k < 4; k++) for (int n = Mode == 4 ? 1 : 0; n < 4; n++) if (30 + 40 * k + Dur * n / 5 < Dur) Point(slot, 30 + 40 * k + Dur * n / 5, k, n);
            }
            return this;
        }
        /// <summary>The player's movement isn't in the file at all.</summary>
        public Script Lose(int slot) { ps[slot].Missing = true; return this; }
        public Script Fell(int t, int id, int team) { objectives.Add(new[] { t, id, team }); return this; }
        /// <summary>The same with somebody there who takes it, which is how it usually goes.</summary>
        public Script Take(int slot, int t, int id, int team) { double x, y; Ground.Spot(team, id, out x, out y); return Stand(slot, t - 6, t, x + 100, y + 100, Npc).Fell(t, id, team); }
        public Script Round(int dur, int winner) { rounds.Add(new[] { dur, winner }); return this; }

        /// <summary>Where a player really is, to compare with what was read back.</summary>
        public double X(int slot, int s) { return ps[slot].X[s]; }
        public double Y(int slot, int s) { return ps[slot].Y[s]; }
        public bool Up(int slot, int s) { return ps[slot].Hp[s] > 0 && s <= ps[slot].End && !ps[slot].Cut.Contains(s); }

        Pb Samples(int slot)
        {
            const double Edge = 11000; const int Res = 16383; var p = ps[slot]; var x = new List<int>(); var y = new List<int>(); var hp = new List<int>(); var fight = new List<int>(); var move = new List<int>();
            Action<int, int> put = (s, how) => { x.Add((int)Math.Round((p.X[s] + Edge) / (2 * Edge) * Res)); y.Add((int)Math.Round((p.Y[s] + Edge) / (2 * Edge) * Res)); hp.Add(Unblanked && p.Hp[s] == 0 ? 100 : p.Hp[s]); fight.Add(p.Fight[s]); move.Add(how); };
            for (int s = 0; s <= p.End; s += Every) { if (p.Cut.Contains(s)) continue; if (p.Jumps.Contains(s)) { put(s - 1, Track.Ability); put(s, Track.Ability); } put(s, p.Move[s]); }
            return new Pb().U(1, slot).F(2, -Edge).F(3, -Edge).F(4, Edge).F(5, Edge).Nums(6, x).Nums(7, y).Nums(9, hp).Nums(10, fight).Nums(11, move);
        }

        /// <summary>The match as the game's message.</summary>
        public byte[] Bytes()
        {
            var times = Enumerable.Range(1, Dur / 180).Select(k => k * 180).Where(t => t < Dur - 20).Concat(new[] { Dur }).ToList(); int foe;
            var i = new Pb().U(1, Dur).U(2, 0).U(3, Winner).U(5, 1767225600 + Id * 3600).U(6, Id).U(9, Mode).U(10, 1);
            for (int slot = 1; slot <= 2 * Side; slot++)
            {
                var p = ps[slot]; int k = ps.Skip(1).Sum(q => q.Outs.Count(o => o.Killer == slot)), net = Dur * (9 + slot);
                long side; if (!OddTeam.TryGetValue(slot, out side)) side = Team(slot);
                var q1 = new Pb().U(1, 100 + slot).U(2, slot).U(6, side).U(8, k).U(9, p.Outs.Count).U(10, 2 + slot % 3).U(11, net).U(12, HeroOf(slot)).U(13, 40 + slot).U(17, 1); long quit; if (quits.TryGetValue(slot, out quit)) q1.U(23, quit);
                foreach (var o in p.Outs.OrderBy(z => z.T)) q1.Sub(3, new Pb().U(1, o.T).F(2, 4).U(9, o.Killer).Sub(10, new Pb().F(1, o.X).F(2, o.Y)).U(12, o.Dur));
                foreach (var b in buys.Where(z => z[0] == slot).OrderBy(z => z[7])) q1.Sub(4, new Pb().U(1, b[1]).U(2, b[2]).U(3, b[6]).U(4, b[3]).U(5, b[8]).U(6, b[4]).U(7, b[5]));
                foreach (int t in times)
                {
                    var s = new Pb().U(1, t).U(St.Net, net * (long)t / Dur).U(St.Creeps, t / 20).U(St.Camps, t / 90).U(St.Damage, Hits(slot, t) * Side).U(St.Boss, t * 3).U(St.Healing, t * 2).U(St.Taken, t * 20).U(St.Hit, t).U(St.Miss, t).U(St.HeroHit, t / 2).U(St.Crit, t / 9);
                    if (Mode == 1) { for (int g = 1; g <= 4; g++) s.Sub(40, new Pb().U(1, g).U(4, t * (long)g).U(5, t / 10)); foreach (var g in earned.Where(z => z[0] == slot)) s.Sub(40, new Pb().U(1, g[1]).U(4, g[2] * t / Dur)); }
                    for (int c = 0; c < Aim.Names.Length; c++) if (Counted(slot, c) != 0 && (c >= Aim.Unspent || !Uncounted)) s.Sub(41, new Pb().U(2, Counted(slot, c) * t / Dur).U(3, Tag(c))); s.Sub(41, new Pb().U(2, 12345).U(3, 900));
                    q1.Sub(5, s);
                }
                i.Sub(4, q1);
            }
            if (objectives.Count == 0) Fell(0, 0, 0).Fell(0, 0, 1);                  // every match has some, at least the two Patrons
            foreach (var o in objectives) i.Sub(11, new Pb().U(2, o[0]).U(9, o[1]).U(10, o[2]));
            var all = new Pb().F(2, 1).U(3, 16383).U(4, 16383); for (int slot = 1; slot <= 2 * Side; slot++) if (!ps[slot].Missing) all.Sub(5, Samples(slot)); i.Sub(12, all);
            // every kind of number has a list of its sources, and the tables say which of them they are about
            var kinds = lines.Select(z => new { z.Type, z.Name }).Distinct().ToList(); var list = new Pb().Nums(1, new[] { Mx.Damage, Mx.Damage }.Concat(kinds.Select(z => z.Type))).Str(2, "Bullet").Str(2, "Ability"); foreach (var z in kinds) list.Str(2, z.Name); var dm = new Pb().Nums(2, times).Sub(3, list);
            Action<Pb, int> more = (d, from) =>
            {
                foreach (var g in lines.Where(z => z.From == from).GroupBy(z => new { z.Type, z.Name }))
                {
                    // running totals. A source that starts later has fewer numbers than there are times, and they belong to the last ones
                    var s = new Pb().U(4, 2 + kinds.IndexOf(g.Key)); foreach (var l in g) s.Sub(2, new Pb().U(1, l.To).Nums(2, times.Select(t => t <= l.Start ? 0 : t >= l.End ? (int)l.Total : (int)(l.Total * (t - l.Start) / (l.End - l.Start))).SkipWhile((v, k) => v == 0 && k < times.Count - 1))); d.Sub(2, s);
                }
            };
            if (lines.Any(z => z.From == 0)) { var d = new Pb().U(1, 0); more(d, 0); dm.Sub(1, d); }
            for (int slot = 1; slot <= 2 * Side; slot++)
            {
                var d = new Pb().U(1, slot); for (int g = 0; g < 2; g++) { var s = new Pb().U(4, g); for (int n = 1; n <= Side; n++) { foe = Team(slot) == 0 ? Side + n : n; int share = g == 0 ? 2 : 1, who = slot; s.Sub(2, new Pb().U(1, foe).Nums(2, times.Select(t => (int)(Hits(who, t) * share / 3)))); } d.Sub(2, s); } more(d, slot); dm.Sub(1, d);
            }
            i.Sub(13, dm).Sub(15, new Pb().Str(1, "Something new").U(2, 900)); for (int c = 0; c < Aim.Names.Length; c++) if (c == Aim.Unspent ? Mode == 1 : c == Aim.UnspentPoints || !Uncounted) i.Sub(15, new Pb().Str(1, Aim.Names[c]).U(2, Tag(c)));
            foreach (var r in rounds) i.Sub(33, new Pb().U(1, r[0]).U(2, r[1]));
            return new Pb().Sub(2, new Pb().Sub(2, i)).Done();
        }
        /// <summary>Damage to each enemy by a moment.</summary>
        static long Hits(int slot, int t) { return t * (4 + slot % 5); }

        /// <summary>The match as a file from the game's cache: a zstd frame, here with plain blocks.</summary>
        public byte[] File() { return Pack(Bytes()); }
        public static byte[] Pack(byte[] d)
        {
            var o = new MemoryStream(); foreach (byte b in new byte[] { 0x28, 0xB5, 0x2F, 0xFD, 0xA0 }) o.WriteByte(b); o.Write(BitConverter.GetBytes(d.Length), 0, 4);
            for (int at = 0; at < d.Length; at += 1 << 17) { int n = Math.Min(1 << 17, d.Length - at), head = n << 3 | (at + n == d.Length ? 1 : 0); o.WriteByte((byte)head); o.WriteByte((byte)(head >> 8)); o.WriteByte((byte)(head >> 16)); o.Write(d, at, n); }
            return o.ToArray();
        }

        /// <summary>
        /// 25 minutes of Standard, four against four. Slot 1 dies once in each of the eight ways the coach tells apart, a minute or more
        /// between them; then the enemy loses two players twice, and the first team takes a Walker the first time and nothing the second.
        /// </summary>
        public static Script Standard()
        {
            var s = new Script(1, 4, 1500, 0) { Id = 7001 };
            // 1:50 alone against two, deep in the left lane
            s.Stand(1, 98, 110, -8000, 4000).Stand(1, 100, 110, -8000, 4000, Hero); foreach (int e in new[] { 5, 6 }) s.Stand(e, 98, 114, -8000 + 300 * (e - 5), 4300).Stand(e, 100, 114, -8000 + 300 * (e - 5), 4300, Hero);
            s.Die(1, 110, 5, 10);
            // 3:30 two against three
            foreach (int e in new[] { 1, 2, 5, 6, 7 }) s.Stand(e, 200, 210, 8000 + 60 * e, -4000, Hero); s.Die(1, 210, 6, 10);
            // 5:12 stays 12 seconds after a teammate falls
            foreach (int e in new[] { 1, 2, 5, 6 }) s.Stand(e, 290, e == 2 ? 300 : 312, -3000 + 60 * e, 500, Hero); s.Die(2, 300, 5, 30).Die(1, 312, 5, 10);
            // 7:00 starts a fight while a teammate is out, and 7:20 walks straight back into it
            s.Die(3, 400, 7, 45); foreach (int e in new[] { 1, 5, 6 }) s.Stand(e, 410, 420, -3000 + 60 * e, 500, Hero); s.Die(1, 420, 6, 10);
            foreach (int e in new[] { 1, 5, 6 }) s.Stand(e, 434, 440, -3000 + 60 * e, 500, Hero); s.Die(1, 440, 6, 10);
            // 8:30 one against one on 40% health
            s.Stand(1, 500, 510, -3000, 500, Hero, 40).Stand(5, 500, 510, -2900, 500, Hero).Die(1, 510, 5, 10);
            // 10:10 three against one
            foreach (int e in new[] { 1, 2, 3, 5 }) s.Stand(e, 600, 610, -3000 + 60 * e, 500, Hero); s.Die(1, 610, 5, 10);
            // 11:50 a fair duel, and a Guardian falls during the wait
            s.Stand(1, 700, 710, -3000, 500, Hero).Stand(5, 700, 710, -2900, 500, Hero).Die(1, 710, 5, 20).Fell(720, 1, 0);
            // 13:20 two enemies down: two players walk to the Walker, which falls half a minute later
            s.Die(5, 800, 1, 60).Die(6, 805, 2, 60); s.Stand(1, 810, 840, -5680, 4000, Npc).Stand(2, 810, 840, -5500, 4000, Npc).Fell(840, 5, 1);
            // 16:40 two enemies down for a minute and a half, and nobody goes anywhere
            s.Die(5, 1000, 1, 95).Die(6, 1005, 1, 95);
            // the rest of slot 1's time
            s.Stand(1, 1200, 1219, -7000, -4000, 0, 100, Zip).Stand(1, 1230, 1259, 4000, -3000, Jungle).Stand(1, 1300, 1339, -8000, -1000, Npc);
            foreach (int id in new[] { 0, 3, 4, 5, 7, 8 }) s.Fell(0, id, 0); foreach (int id in new[] { 0, 1, 3, 4, 7, 8 }) s.Fell(0, id, 1); s.Fell(1, 2, 0).Fell(1, 2, 1);
            for (int k = 1; k <= 8; k++) s.Unspent[k] = k == 1 ? 4000 : 1000;
            return s;
        }

        /// <summary>A short match with any number of players: slot 1 dies twice to the first enemy and once takes someone along. In Street Brawl the last enemy is there when an objective falls.</summary>
        public static Script Small(int mode, int side)
        {
            var s = new Script(mode, side, 700, 1) { Id = 7100 + 10 * mode + side }; int foe = side + 1;
            foreach (int t in new[] { 100, 300, 500 }) s.Stand(1, t, t + 10, 0, 300, Hero).Stand(foe, t, t + 10, 200, 300, Hero).Die(1, t + 10, foe, 30); s.Die(foe, 512, 1, 40);
            s.Fell(0, 0, 0).Fell(0, 0, 1); if (mode == 4) s.Round(200, 1).Round(180, 1).Round(180, 1).Take(2 * side, 200, 3, 0).Take(2 * side, 450, 4, 0).Take(2 * side, 690, 8, 0); else s.Fell(690, 3, 0); return s;
        }

        /// <summary>Four rounds of Street Brawl, one lane each. The first team wins 3 to 1 and needs the Walker in the last.</summary>
        public static Script Brawl()
        {
            var s = new Script(4, 4, 540, 0) { Id = 7002 }; int[] a = { 20, 170, 320, 450 }, b = { 120, 270, 400, 540 }, lane = { -7600, 0, 7600, -7600 }; int[] low = { -800, -900, -800, -800 }, high = { 900, 800, 900, 900 };
            for (int r = 0; r < 4; r++) for (int p = 1; p <= 8; p++) { s.Stand(p, a[r], b[r], lane[r] + 40 * p, p <= 4 ? low[r] : high[r]).Stand(p, a[r] + 20, a[r] + 45, lane[r] + 40 * p, p <= 4 ? low[r] : high[r], Hero).Jump(p, a[r]); }
            Action<int, int> back = (p, r) => { var o = s.ps[p].Outs.Last(); s.Stand(p, o.T + o.Dur + 4, b[r], lane[r] + 40 * p, p <= 4 ? low[r] : high[r]); for (int q = r + 1; q < 4; q++) s.Stand(p, a[q], b[q], lane[q] + 40 * p, p <= 4 ? low[q] : high[q]).Stand(p, a[q] + 20, a[q] + 45, lane[q] + 40 * p, p <= 4 ? low[q] : high[q], Hero); };
            // round 1: two enemies fall early and nobody goes to the Guardian; two more fall at the end and three players do
            s.Die(5, 60, 1, 20); back(5, 0); s.Die(6, 62, 2, 30); back(6, 0); s.Die(7, 100, 1, 20).Die(8, 105, 1, 20); back(7, 0); back(8, 0);
            foreach (int p in new[] { 1, 2, 3 }) s.Stand(p, 101, 120, -7100 + 40 * p, 1000, Npc); s.Fell(120, 1, 1).Fell(123, 1, 0);
            // round 2: slot 1 falls first, comes back while a teammate is still out, falls again, and is out when the round ends
            s.Die(1, 200, 5, 15); s.Die(2, 205, 5, 40); back(2, 1); s.Stand(1, 220, 228, 300, 500, Hero); foreach (int p in new[] { 5, 6 }) s.Stand(p, 220, 228, 40 * p, 800, Hero); foreach (int p in new[] { 3, 4 }) s.Stand(p, 216, 232, 100 * p, -3500);
            s.Die(1, 228, 5, 20); back(1, 1); s.Stand(1, 256, 262, 40, -900, Hero).Stand(5, 256, 262, 200, 0, Hero); s.Die(1, 262, 5, 20); back(1, 1); s.Take(8, 270, 3, 0).Fell(273, 3, 1);
            // rounds 3 and 4 go to the first team without another death on its side. In the last nobody is near the Walker when it falls
            s.Die(6, 350, 2, 25); back(6, 2); s.Take(4, 400, 4, 1).Fell(403, 4, 0); s.Die(7, 480, 3, 25); back(7, 3); s.Fell(540, 5, 1);
            return s.Round(100, 0).Round(100, 1).Round(80, 0).Round(90, 0);
        }
    }
}
