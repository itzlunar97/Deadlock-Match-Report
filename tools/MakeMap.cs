using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace DeadlockReport
{
    /// <summary>
    /// Draws assets/map.png, the background of the Macro tab, from where players walked in the saved matches on this PC.
    /// Nobody can be picked out of it: every match and every player is added together. Run tools/make-map.ps1 after the game's map changes.
    /// </summary>
    static class MakeMap
    {
        const int N = 1000;                                             // pixels across Ground.Half * 2
        static void Main(string[] a)
        {
            var walk = new double[N, N]; var rail = new double[N, N]; int used = 0;
            foreach (var f in Directory.GetFiles(a[0], "*.meta"))
            {
                Match m; Dictionary<int, Track> tracks; var raw = File.ReadAllBytes(f);
                try { m = Match.Load(raw); tracks = m.Movement(raw); } catch (InvalidDataException) { continue; }
                used++;
                foreach (var t in tracks.Values)
                    for (int s = 1; s < t.Len; s++)
                    {
                        if (!t.Up(s) || !t.Up(s - 1)) continue;
                        bool zip = t.Move(s) == Track.Zip && t.Move(s - 1) == Track.Zip; if (!zip && (t.Move(s) == Track.Zip || t.Move(s - 1) == Track.Zip)) continue;
                        if (t.Far(s, t.X[s - 1], t.Y[s - 1]) > (zip ? 45 : 14)) continue;       // teleports, dashes and flight don't show where the ground is
                        for (int k = 0; k < 2; k++) { int g = k == 0 ? 1 : -1; Line(zip ? rail : walk, g * t.X[s - 1], g * t.Y[s - 1], g * t.X[s], g * t.Y[s]); }     // the map is the same after half a turn
                    }
            }
            walk = Blur(walk, 2); rail = Blur(rail, 3); var top = walk.Cast<double>().Where(v => v > 0).OrderBy(v => v).ToList(); double hi = Math.Log(1 + top[(int)(top.Count * .985)]);
            using (var b = new Bitmap(N, N, PixelFormat.Format8bppIndexed))
            {
                var pal = b.Palette; for (int i = 0; i < 256; i++) pal.Entries[i] = Color.FromArgb(i, i, i); b.Palette = pal;
                var d = b.LockBits(new Rectangle(0, 0, N, N), ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed); var row = new byte[d.Stride];
                for (int y = 0; y < N; y++)
                {
                    for (int x = 0; x < N; x++)
                    {
                        double g = Math.Max(0, Math.Min(1, (Math.Log(1 + walk[x, y]) / hi - .1) / .9)), r = 0;
                        if (rail[x, y] > used * .4)                                  // a zip line: only the middle of the band that riders leave
                        {
                            double most = 0; for (int i = -7; i <= 7; i++) for (int j = -7; j <= 7; j++) if (x + i >= 0 && y + j >= 0 && x + i < N && y + j < N) most = Math.Max(most, rail[x + i, y + j]);
                            r = Math.Max(0, (rail[x, y] / most - .72) / .28);
                        }
                        row[x] = (byte)(Math.Round(Math.Max(g * 170, r > 0 ? 170 + 85 * r : 0) / 8.5) * 8.5);     // 30 steps keep the file small
                    }
                    Marshal.Copy(row, 0, d.Scan0 + y * d.Stride, d.Stride);
                }
                b.UnlockBits(d); b.Save(a[1], ImageFormat.Png);
            }
            Console.WriteLine(used + " matches, " + new FileInfo(a[1]).Length / 1024 + " KB");
        }
        static void Line(double[,] g, double x0, double y0, double x1, double y1)
        {
            double k = N / (2 * Ground.Half); x0 = (x0 + Ground.Half) * k; x1 = (x1 + Ground.Half) * k; y0 = (Ground.Half - y0) * k; y1 = (Ground.Half - y1) * k; int n = Math.Max(1, (int)Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)));
            for (int i = 0; i < n; i++) { int x = (int)(x0 + (x1 - x0) * i / n), y = (int)(y0 + (y1 - y0) * i / n); if (x >= 0 && y >= 0 && x < N && y < N) g[x, y]++; }
        }
        static double[,] Blur(double[,] g, int times)
        {
            for (int k = 0; k < times; k++)
            {
                var r = new double[N, N];
                for (int y = 1; y < N - 1; y++) for (int x = 1; x < N - 1; x++)
                    r[x, y] = (4 * g[x, y] + 2 * (g[x - 1, y] + g[x + 1, y] + g[x, y - 1] + g[x, y + 1]) + g[x - 1, y - 1] + g[x + 1, y - 1] + g[x - 1, y + 1] + g[x + 1, y + 1]) / 16;
                g = r;
            }
            return g;
        }
    }
}
