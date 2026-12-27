using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>
    /// Where a player was, how healthy they were and what they were doing, for every second of the match clock.
    /// The file samples each player once a second, but writes two extra samples each time one is teleported (abilities,
    /// round resets, being put on the zip line), and none while a player's connection is gone, so sample 900 is not always second 900.
    /// Read puts them back on the clock.
    /// </summary>
    class Track
    {
        public const int Hero = 1, Npc = 2, Jungle = 3;                     // Fight: what was hitting the player. Someone who hits without being hit has none
        public const int Ability = 1, Zip = 6;                              // Move: kinds that matter here
        const double Metre = 39.37;

        public short[] X, Y; public byte[] Hp, Act;                         // Act: fight type in the low 4 bits, movement in the high 4
        public int Len { get { return Hp.Length; } }
        public int Fight(int t) { return Act[t] & 15; }
        public int Move(int t) { return Act[t] >> 4; }
        /// <summary>Alive and recorded at this second. The file blanks a player's samples while they are dead.</summary>
        public bool Up(int t) { return t >= 0 && t < Hp.Length && Hp[t] > 0; }
        public double Far(int t, double x, double y) { double a = X[t] - x, b = Y[t] - y; return Math.Sqrt(a * a + b * b) / Metre; }
        public double Far(int t, Track o) { return Far(t, o.X[t], o.Y[t]); }

        /// <summary>Metres between two points on the map.</summary>
        public static double Apart(double x, double y, double a, double b) { return Math.Sqrt((x - a) * (x - a) + (y - b) * (y - b)) / Metre; }

        /// <summary>Tracks by player slot. Anything incomplete is left out, so callers must cope with a missing player.</summary>
        public static Dictionary<int, Track> Read(Msg paths, Match m)
        {
            var r = new Dictionary<int, Track>();
            if (paths == null) return r;
            float step = paths.F(2); double res = paths.U(3), resY = paths.U(4);
            if (Math.Abs(step - 1) > .01 || res <= 0) return r;             // every file seen so far has one sample a second
            if (resY <= 0) resY = res;
            foreach (var q in paths.Subs(5))
            {
                var p = m.Players.FirstOrDefault(z => z.Slot == q.U(1));
                if (p == null || r.ContainsKey(p.Slot)) continue;
                List<int> px = q.Nums(6), py = q.Nums(7), hp = q.Nums(9), fight = q.Nums(10), move = q.Nums(11);
                int n = Math.Min(Math.Min(px.Count, py.Count), Math.Min(hp.Count, Math.Min(fight.Count, move.Count)));
                if (n < 30 || n > Match.Longest) continue;
                double x0 = q.F(2), y0 = q.F(3), x1 = q.F(4), y1 = q.F(5);
                if (!(Math.Abs(x0) < 32000 && Math.Abs(y0) < 32000 && Math.Abs(x1) < 32000 && Math.Abs(y1) < 32000)) continue;
                var x = new double[n]; var y = new double[n];
                for (int i = 0; i < n; i++) { x[i] = x0 + (x1 - x0) * Part(px[i], res); y[i] = y0 + (y1 - y0) * Part(py[i], resY); }
                var at = Clock(x, y, hp, move, n, p, m);
                var t = new Track { X = new short[m.Dur + 1], Y = new short[m.Dur + 1], Hp = new byte[m.Dur + 1], Act = new byte[m.Dur + 1] };
                for (int s = 0; s <= m.Dur; s++)
                {
                    int i = at[s]; if (i < 0) continue;
                    t.X[s] = (short)x[i]; t.Y[s] = (short)y[i]; t.Hp[s] = (byte)Math.Max(0, Math.Min(100, hp[i]));
                    t.Act[s] = (byte)((fight[i] & 15) | (move[i] & 15) << 4);
                }
                r[p.Slot] = t;
            }
            return r;
        }
        static double Part(int v, double res) { return Math.Max(0, Math.Min(1, v / res)); }

        /// <summary>
        /// The sample for each second, or -1 where nothing was recorded. The player's own deaths fix the clock at known samples;
        /// between two of them, the samples there are too many of are the likeliest teleports, and where there are too few the
        /// player was gone for a while.
        /// </summary>
        static int[] Clock(double[] x, double[] y, List<int> hp, List<int> move, int n, Player p, Match m)
        {
            var extra = new int[n]; for (int k = 1; k < n; k++) extra[k] = extra[k - 1] + (move[k] == Ability && move[k - 1] == Ability ? 2 : 0);      // no more samples than that came on top
            // samples at known times: the start, each death (its first blank sample is a second after it) and the end
            var ks = new List<int> { 0 }; var ts = new List<int> { 0 }; int from = 1;
            foreach (var d in p.Deaths.OrderBy(z => z.T))
            {
                int hit = -1; if (d.T + 1 <= ts[ts.Count - 1] || d.T + 1 > m.Dur) continue;
                for (int k = from; k < n && (hit < 0 || k <= hit + 15); k++)
                {
                    if (hp[k] != 0 || hp[k - 1] == 0 || k - d.T > extra[k] + 4 || (d.Placed ? Apart(x[k - 1], y[k - 1], d.X, d.Y) > 20 : k < d.T)) continue;
                    if (Waited(hp, k, n, d.Dur)) { hit = k; break; }
                    if (hit < 0 && k >= d.T) hit = k;                       // up again at once: often the real one follows a few seconds later
                }
                if (hit >= 0) { ks.Add(hit); ts.Add(d.T + 1); from = hit + 1; }
            }
            int last = ks.Count - 1; bool whole = n - 1 - ks[last] >= m.Dur - ts[last] - 3;     // someone who left has too few samples after their last death
            if (whole && ks[last] < n - 1 && ts[last] < m.Dur) { ks.Add(n - 1); ts.Add(m.Dur); }

            var at = new int[m.Dur + 1]; for (int i = 0; i < at.Length; i++) at[i] = -1;
            var skip = new bool[n];
            for (int a = 0; a < ks.Count; a++)
            {
                bool open = a == ks.Count - 1;                              // a player who left early has no known end
                int k0 = ks[a], t0 = ts[a], k1 = open ? n - 1 : ks[a + 1], t1 = open ? m.Dur : ts[a + 1];
                bool gone = t1 - t0 - (k1 - k0) > 3;                        // samples are missing, so only what is surely a teleport is left out
                int spare = gone ? int.MaxValue : (k1 - k0 - (t1 - t0) + 1) / 2;
                var found = new List<KeyValuePair<double, int>>();
                for (int k = k0 + 1; k <= k1; k++) if (move[k] == Ability && move[k - 1] == Ability) found.Add(new KeyValuePair<double, int>(Jump(x, y, move, k, n), k));
                foreach (var f in found.OrderByDescending(z => z.Key).ThenBy(z => z.Value))
                {
                    if (spare <= 0 || gone && f.Key < 1000) break;
                    if (skip[f.Value] || skip[f.Value - 1]) continue;
                    skip[f.Value] = skip[f.Value - 1] = true; spare--;
                }
                var keep = Enumerable.Range(k0, k1 - k0 + 1).Where(k => k == k0 || k == k1 || !skip[k]).ToList();
                int span = open ? Math.Min(m.Dur - t0, keep.Count - 1) : t1 - t0;
                if (gone)
                {
                    int miss = span - keep.Count + 1, back = Return(x, y, hp, move, keep);
                    for (int s = 0; s <= span; s++) if (s < back) at[t0 + s] = keep[s]; else if (s >= back + miss) at[t0 + s] = keep[s - miss];
                    continue;
                }
                for (int s = 0; s <= span; s++) at[t0 + s] = keep[span == 0 ? 0 : (int)Math.Round(s * (keep.Count - 1.0) / span)];
            }
            return at;
        }

        /// <summary>Whether the blank samples from k on last as long as a wait to respawn. The end of the recording can cut them short.</summary>
        static bool Waited(List<int> hp, int k, int n, int wait) { int e = k; while (e < n && hp[e] == 0) e++; return e - k <= wait + 3 && (e == n || e - k >= wait - 3); }
        /// <summary>
        /// The place in keep of the first sample after a lost connection. Nobody walks 60 m in a second, so the longest such step is where the
        /// recording went on. Without one, the player was gone from the start, as when they were slow to join.
        /// </summary>
        static int Return(double[] x, double[] y, List<int> hp, List<int> move, List<int> keep)
        {
            int r = 0; double far = 60;
            for (int i = 1; i < keep.Count; i++)
            {
                int a = keep[i - 1], b = keep[i]; if (hp[a] == 0 || hp[b] == 0 || move[b] == Ability) continue;
                double step = Apart(x[a], y[a], x[b], y[b]); if (step > far) { far = step; r = i; }
            }
            return r;
        }

        /// <summary>
        /// How much the step into sample k looks like a teleport and not a dash or flight: a lone pair of samples,
        /// far longer than the steps around it, or one that starts or ends at the team's spawn.
        /// </summary>
        static double Jump(double[] x, double[] y, List<int> move, int k, int n)
        {
            double jump = Apart(x[k - 1], y[k - 1], x[k], y[k]);
            double before = k > 1 ? Apart(x[k - 2], y[k - 2], x[k - 1], y[k - 1]) : 0, after = k + 1 < n ? Apart(x[k], y[k], x[k + 1], y[k + 1]) : 0;
            bool lone = (k < 2 || move[k - 2] != Ability) && (k + 1 >= n || move[k + 1] != Ability);
            return (lone ? 1000 : 0) + jump - Math.Min(before, 40) - Math.Min(after, 40) + (Base(x[k - 1], y[k - 1]) || Base(x[k], y[k]) ? 500 : 0);
        }
        /// <summary>Near either team's spawn room.</summary>
        public static bool Base(double x, double y) { return Math.Abs(y) > 9300 && Math.Abs(x) < 2600; }
    }
}
