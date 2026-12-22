using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;

namespace DeadlockReport
{
    /// <summary>
    /// The map on the Macro tab: taking it out of the game's files, where things stand on it, and seeing it from either side.
    /// The game's files are made up here, so this works on any PC. RealMap checks the real ones when Deadlock is installed.
    /// </summary>
    static partial class Tests
    {
        const string MapFile = "panorama/images/minimap/base/minimap_midtown_mid_psd.vtex_c"; const int Px = 64;

        /// <summary>A picture like the game's: nothing outside, dark streets, and one building with a light line around it, up and to the right.</summary>
        static byte[] Picture()
        {
            var p = new byte[Px * Px * 4]; Action<int, int, int, int, int, int> dot = (x, y, b, g, r, a) => { int i = (y * Px + x) * 4; p[i] = (byte)b; p[i + 1] = (byte)g; p[i + 2] = (byte)r; p[i + 3] = (byte)a; };
            for (int y = 4; y < 60; y++) for (int x = 4; x < 60; x++) { bool wall = x == 4 || y == 4 || x == 59 || y == 59; dot(x, y, 0, 0, 0, wall ? 235 : 179); }
            for (int y = 10; y < 20; y++) for (int x = 40; x < 50; x++) { bool line = x == 40 || y == 10 || x == 49 || y == 19; dot(x, y, line ? 83 : 0, line ? 113 : 0, line ? 89 : 0, line ? 43 : 0); }
            return p;
        }
        /// <summary>A texture file around it, with a block before the one that matters and a smaller copy before the full size.</summary>
        static byte[] Texture(byte[] pixels, int w, int h, int kind = 28)
        {
            var o = new MemoryStream(); var b = new BinaryWriter(o); const int Head = 128;
            b.Write(Head); b.Write((short)12); b.Write((short)1); b.Write(8); b.Write(2);                                       // size without the pixels, versions, where the blocks are, how many
            b.Write(Encoding.ASCII.GetBytes("RED2")); b.Write(20); b.Write(4); b.Write(Encoding.ASCII.GetBytes("DATA")); b.Write(8); b.Write(40);          // each block: kind, how far on from here, size
            b.Write((short)1); b.Write((short)0); b.Write(new byte[16]); b.Write((short)w); b.Write((short)h); b.Write((short)1); b.Write((byte)kind); b.Write((byte)2);
            b.Write(new byte[Head - (int)o.Length]); b.Write(new byte[pixels.Length / 4]); b.Write(pixels); return o.ToArray();
        }
        /// <summary>
        /// An archive the way Valve writes them, the index in pak01_dir.vpk: folders grouped by extension, files by folder. A file is stored in
        /// a numbered part, or in the index itself when part is 0x7fff; its first bytes can stand right in the list.
        /// </summary>
        static string Archive(string dir, int version, int part, int early, params KeyValuePair<string, byte[]>[] files)
        {
            var tree = new MemoryStream(); var t = new BinaryWriter(tree); var data = new MemoryStream(); Action<string> name = s => { t.Write(Encoding.ASCII.GetBytes(s)); t.Write((byte)0); };
            foreach (var e in files.GroupBy(f => f.Key.Substring(f.Key.LastIndexOf('.') + 1)))
            {
                name(e.Key);
                foreach (var d in e.GroupBy(f => f.Key.Substring(0, f.Key.LastIndexOf('/'))))
                {
                    name(d.Key);
                    foreach (var f in d)
                    {
                        int n = Math.Min(early, f.Value.Length); name(Path.GetFileNameWithoutExtension(f.Key)); t.Write(0); t.Write((short)n); t.Write((ushort)part); t.Write((int)data.Length); t.Write(f.Value.Length - n); t.Write((ushort)0xffff);
                        t.Write(f.Value, 0, n); data.Write(f.Value, n, f.Value.Length - n);
                    }
                    t.Write((byte)0);
                }
                t.Write((byte)0);
            }
            t.Write((byte)0);
            var o = new MemoryStream(); var b = new BinaryWriter(o); b.Write(0x55AA1234); b.Write(version); b.Write((int)tree.Length); if (version == 2) b.Write(new byte[16]); b.Write(tree.ToArray()); if (part == 0x7fff) b.Write(data.ToArray());
            string index = Path.Combine(dir, "pak01_dir.vpk"); Put(index, o.ToArray()); if (part != 0x7fff) Put(Path.Combine(dir, "pak01_" + part.ToString("000") + ".vpk"), data.ToArray()); return index;
        }
        static KeyValuePair<string, byte[]> Entry(string name, byte[] b) { return new KeyValuePair<string, byte[]>(name, b); }
        /// <summary>Does something with a file, and tries again while a virus scanner is still looking at what was there before.</summary>
        static T Disk<T>(Func<T> f) { for (int i = 0; ; i++) try { return f(); } catch (IOException) { if (i == 150) throw; System.Threading.Thread.Sleep(20); } }
        static void Put(string path, byte[] b) { Disk(() => { File.WriteAllBytes(path, b); return 0; }); }
        static void Date(string path, int year) { Disk(() => { File.SetLastWriteTimeUtc(path, new DateTime(year, 1, 1)); return 0; }); }

        static void Maps()
        {
            string dir = Path.Combine(Path.GetTempPath(), "dmr-map-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
            try
            {
                var tex = Texture(Picture(), Px, Px); byte[] other = Encoding.ASCII.GetBytes("something else"), icon = Encoding.ASCII.GetBytes("an icon");
                foreach (int version in new[] { 1, 2 }) foreach (int part in new[] { 0, 7, 123, 0x7fff }) foreach (int early in new[] { 0, 5, 1 << 14 })
                {
                    string index = Archive(dir, version, part, early, Entry("scripts/a.txt", other), Entry("panorama/images/minimap/base/minimap_midtown_mid_psd.txt", other), Entry("panorama/images/minimap/icon.vtex_c", icon), Entry(MapFile, tex), Entry("panorama/images/minimap/base/zz.vtex_c", icon)), n = "archive version " + version + ", part " + part + ", " + early + " bytes in the list: ";
                    Ok(GameMap.Unpack(index, MapFile).SequenceEqual(tex) && GameMap.Unpack(index, "panorama/images/minimap/base/zz.vtex_c").SequenceEqual(icon) && GameMap.Unpack(index, "scripts/a.txt").SequenceEqual(other), n + "files come out as they went in");
                    Ok(GameMap.Unpack(index, "scripts/b.txt") == null && GameMap.Unpack(index, "panorama/a.txt") == null && GameMap.Unpack(index, "scripts/a.vtex_c") == null, n + "and others aren't there"); var g = GameMap.Load(index); Ok(g != null && g.Real && g.Size == Px, n + "the map");
                }

                // the layers of the picture, and both teams' views of it
                string at = Archive(dir, 2, 3, 0, Entry(MapFile, tex)); var m = GameMap.Load(at); Func<int, int, int> i = (x, y) => y * Px + x; if (m == null) { Ok(false, "no map to look at"); return; }
                Ok(m.Street[i(20, 30)] == 194 && m.Street[i(4, 30)] == 255 && m.Street[i(45, 15)] == 0 && m.Street[i(1, 1)] == 0, "streets, darker at walls: " + m.Street[i(20, 30)] + ", " + m.Street[i(4, 30)]);
                Ok(m.Edge[i(40, 15)] > 200 && m.Edge[i(20, 30)] == 0 && m.Edge[i(45, 15)] == 0, "the line around a building: " + m.Edge[i(40, 15)]); Ok(m.Off[0] && m.Off[i(62, 62)] && !m.Off[i(45, 15)] && !m.Off[i(20, 30)], "outside is not a building");
                double u = 2 * Ground.Half / Px; Ok(m.At(12.5 * u, 16.5 * u) == 0 && m.At(-12.5 * u, -16.5 * u) == 194 && m.At(-12.5 * u, 16.5 * u) == 194 && m.At(99999, 0) == 0 && m.At(0, -99999) == 0, "map units: right is right and up is up");
                foreach (bool turned in new[] { false, true }) using (var b = GameMap.Paint(m, Color.Red, Color.Blue, Color.Green, Color.White, turned))
                {
                    Func<int, int, Color> c = (x, y) => turned ? b.GetPixel(Px - 1 - x, Px - 1 - y) : b.GetPixel(x, y); string n = turned ? "turned: " : "";
                    Ok(c(1, 1).ToArgb() == Color.Red.ToArgb() && c(45, 15).ToArgb() == Color.Blue.ToArgb() && c(20, 30).ToArgb() == Color.Green.ToArgb() && c(40, 15).R > 180 && c(40, 15).B > 180, n + "each layer in its color: " + c(1, 1) + c(45, 15) + c(20, 30) + c(40, 15));
                }

                // when it is read, and what happens when it can't be
                Assets.ReadMap(null); var walk = new[] { Walk(0, 0), Walk(-3000, 2000) }; Ok(!Assets.Land(walk).Real, "without the game the app draws its own map"); Ok(Assets.ReadMap(at) && Assets.Land(walk).Real, "with it, it's the game's"); Ok(!Assets.ReadMap(at), "and it is only read once"); var had = Assets.Land(walk);
                Date(at, 2030); Ok(Assets.ReadMap(at) && !ReferenceEquals(had, Assets.Land(walk)), "an updated game is read again"); Put(at, new byte[5000]); Date(at, 2031); Ok(!Assets.ReadMap(at) && Assets.Land(walk).Real, "during an update the last map stays");
                at = Archive(dir, 2, 3, 0, Entry(MapFile, tex)); Date(at, 2031); Ok(Assets.ReadMap(at), "and the next scan tries again"); using (Disk(() => File.Open(at, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))) Ok(GameMap.Load(at) != null, "a file the game has open can be read"); using (Disk(() => File.Open(at, FileMode.Open, FileAccess.Read, FileShare.None))) Ok(GameMap.Load(at) == null, "a locked one can't");
                Ok(!Assets.Land(new[] { Walk(12.5 * u, 15 * u), Walk(0, 0) }).Real, "a match whose players walk through buildings was played on another map"); Ok(Assets.Land(new Track[0]).Real, "a match without movement gets the game's map");
                Ok(GameMap.Load(Path.Combine(dir, "none_dir.vpk")) == null && GameMap.Load(Path.Combine(dir, "no", "folder_dir.vpk")) == null, "no file"); Put(Path.Combine(dir, "pak01_003.vpk"), new byte[9]); Ok(GameMap.Load(at) == null, "a part that isn't all there"); at = Archive(dir, 2, 0x7fff, 0, Entry(MapFile, tex)); byte[] whole = File.ReadAllBytes(at); Put(at, whole.Take(whole.Length - 1).ToArray()); Ok(GameMap.Load(at) == null, "nor an index with its end missing");
                foreach (var odd in new[] { Texture(Picture(), Px, Px, 20), Texture(Picture(), Px, Px * 2), Texture(Picture(), Px * 2, Px / 2), Texture(new byte[Px * Px * 4], Px, Px), Texture(Enumerable.Repeat((byte)255, Px * Px * 4).ToArray(), Px, Px), Texture(new byte[0], 0, 0), new byte[0], new byte[15], new byte[200] }) Ok(GameMap.Load(Archive(dir, 2, 0x7fff, 0, Entry(MapFile, odd))) == null, "a picture that isn't a map, " + odd.Length + " bytes");

                // damaged files of every kind: no map is fine, an exception isn't
                Archive(dir, 2, 3, 9, Entry("scripts/a.txt", other), Entry(MapFile, tex)); byte[] fi = File.ReadAllBytes(at), fd = File.ReadAllBytes(Path.Combine(dir, "pak01_003.vpk")); var rnd = new Random(5); int read = 0, none = 0; string broke = "";
                for (int k = 0; k < 400; k++)
                {
                    var x = (byte[])fi.Clone(); var y = (byte[])fd.Clone(); bool first = k % 2 == 0; var z = first ? x : y; for (int j = rnd.Next(1, 9); j > 0; j--) z[first ? rnd.Next(z.Length) : rnd.Next(120)] = (byte)(rnd.Next(3) == 0 ? 255 : rnd.Next(256));
                    if (k % 5 == 0) { if (first) Array.Resize(ref x, rnd.Next(x.Length)); else Array.Resize(ref y, rnd.Next(y.Length)); } Put(at, x); Put(Path.Combine(dir, "pak01_003.vpk"), y);
                    try { if (GameMap.Load(at) != null) read++; else none++; } catch (Exception e) { broke = e.GetType().Name + " " + e.Message; }
                }
                Console.WriteLine("Damaged game files: " + read + " readable, " + none + " not"); Ok(broke == "" && read > 0 && none > 0, "damaged game files: " + read + " still readable, " + none + " not" + (broke == "" ? "" : ", " + broke));

                // the page itself: the building is where it belongs from either side, with your own base at the bottom
                at = Archive(dir, 2, 3, 0, Entry(MapFile, tex)); Date(at, 2032); Assets.ReadMap(at); var file = Script.Standard(); File.WriteAllBytes(Path.Combine(dir, file.Id + ".meta"), file.File()); var s = new SteamData(null, dir) { MyAccounts = new List<long> { 101 } }; s.Scan(); var std = s.Matches[file.Id];
                foreach (var p in new[] { std.Players[0], std.Players[7] })
                {
                    Canvas.Replay.Id = 0; using (var b = Canvas.ToBitmap(1, c => c.Report(s, std, p, q => { }, Canvas.MacroTab, q => { }), null))
                    {
                        var l = Lens.Of(new RectangleF(40, Canvas.Replay.MapY + 50, 440, 440), p.Team, 0, 0, Ground.Half); Func<double, double, int> lit = (x, y) => { var q = l.At(x, y); var c = b.GetPixel((int)q.X, (int)q.Y); return c.R + c.G + c.B; };
                        double bx = 12.5 * u, by = 16.5 * u; Ok(lit(bx, by) > lit(bx, by - 5 * u - 900) + 30 && lit(bx, by) > lit(-bx, -by) + 30, "team " + p.Team + " sees the building where it is: " + lit(bx, by) + " against " + lit(-bx, -by)); PointF own = l.At(0, p.Team == 0 ? -8000 : 8000); Ok(own.Y > l.R.Y + 300, "with their own base at the bottom");
                    }
                }
            }
            finally { Assets.ReadMap(null); Canvas.Replay.Id = 0; Disk(() => { if (Directory.Exists(dir)) Directory.Delete(dir, true); return 0; }); }
            Places();
        }
        /// <summary>A player who stays in one place for a while.</summary>
        static Track Walk(double x, double y) { const int n = 300; return new Track { X = Enumerable.Repeat((short)x, n).ToArray(), Y = Enumerable.Repeat((short)y, n).ToArray(), Hp = Enumerable.Repeat((byte)100, n).ToArray(), Act = new byte[n] }; }

        /// <summary>Metres from a spot to a lane.</summary>
        static double ToLane(double x, double y, int lane)
        {
            var w = Ground.Lines[lane]; double best = 1e9;
            for (int i = 0; i + 3 < w.Length; i += 2) { double dx = w[i + 2] - w[i], dy = w[i + 3] - w[i + 1], k = Math.Max(0, Math.Min(1, ((x - w[i]) * dx + (y - w[i + 1]) * dy) / (dx * dx + dy * dy))); best = Math.Min(best, Track.Apart(x, y, w[i] + k * dx, w[i + 1] + k * dy)); }
            return best;
        }
        /// <summary>Objectives stand on their lanes, and the app's own drawing agrees with both.</summary>
        static void Places()
        {
            double x, y; double most = 0;
            for (int team = 0; team < 2; team++)
            {
                int[][] ids = { new[] { 1, 5, 12 }, new[] { 3, 7, 14 }, new[] { 4, 8, 15 } };
                for (int lane = 0; lane < 3; lane++) foreach (int id in ids[lane]) { Ground.Spot(team, id, out x, out y); double d = ToLane(x, y, lane); most = Math.Max(most, d); Ok(d < 12 && Enumerable.Range(0, 3).All(k => k == lane || ToLane(x, y, k) > d) && y < 0 == (team == 0), "team " + team + " objective " + id + " stands on its lane, " + d.ToString("0.0") + " m off"); }
                Ground.Spot(team, 10, out x, out y); Ok(ToLane(x, y, 2) < ToLane(x, y, 0), "team " + team + ": the first shrine is on the green side"); Ground.Spot(team, 11, out x, out y); Ok(ToLane(x, y, 0) < ToLane(x, y, 2), "team " + team + ": and the second on the yellow one");
                Ground.Spot(team, 0, out x, out y); Ok(ToLane(x, y, 1) < 1 && Ground.Deep(y, team) < -7500, "team " + team + ": the Patron");
            }
            foreach (var l in Ground.Lines) Ok(l.Length % 2 == 0 && l[1] == -10300 && l[l.Length - 1] == 10300, "a lane runs from base to base");
            // the two halves of the map look alike, so only the stretches that have no lane across from them tell which way up it is
            var own = Assets.Land(new Track[0]); Ok(!own.Real && own.Size > 500, "the app's own map"); double all = own.Street.Average(v => (double)v), here = 0, across = 0; int spots = 0;
            foreach (var l in Ground.Lines) for (int k = 0; k < l.Length - 2; k += 2) for (double f = 0; f < 1; f += .05)
            {
                x = l[k] + f * (l[k + 2] - l[k]); y = l[k + 1] + f * (l[k + 3] - l[k + 1]); if (Math.Abs(y) < 6000 && Enumerable.Range(0, 3).All(q => ToLane(-x, -y, q) > 9)) { spots++; here += own.At(x, y); across += own.At(-x, -y); }
            }
            Console.WriteLine("Own map: " + (here / spots).ToString("0") + " on lanes, " + (across / spots).ToString("0") + " across, " + spots + " spots"); Ok(spots > 40 && here > spots * all * 3 && here > across * 1.5, "people walk along the lanes on it, as seen from the first team: " + (here / spots).ToString("0") + " at " + spots + " spots, " + (across / spots).ToString("0") + " across from them, " + all.ToString("0") + " everywhere");
        }

        /// <summary>The game on this PC, if it's here: its map can be read, the objectives stand on its streets, and so did everyone in the saved matches.</summary>
        static void RealMap(SteamData s)
        {
            string index = s.GameFiles(); Console.WriteLine("Deadlock's own files: " + (index == null ? "none" : "found")); if (index == null) return;
            var w = System.Diagnostics.Stopwatch.StartNew(); var g = GameMap.Load(index); Ok(g != null, "the game's map can be read"); if (g == null) return; Console.WriteLine("Map: " + g.Size + " px in " + w.ElapsedMilliseconds + " ms");
            for (int team = 0; team < 2; team++) foreach (int id in new[] { 0, 1, 3, 4, 5, 7, 8, 12, 14, 15 }) { double x, y; Ground.Spot(team, id, out x, out y); Ok(g.At(x, y) > 128, "team " + team + " objective " + id + " stands on open ground"); }
            foreach (var l in Ground.Lines) for (int k = 0; k < l.Length; k += 2) Ok(g.At(l[k], l[k + 1]) > 128, "a lane at " + l[k] + ", " + l[k + 1] + " runs over a street");
            foreach (var m in s.Matches.Values) Ok(GameMap.Fits(g, s.Movement(m).Values), m.Id + " was played on this map");
            var own = Assets.Land(new Track[0]); double lit = 0, off = 0; if (!own.Real) for (int y = 0; y < own.Size; y++) for (int x = 0; x < own.Size; x++) { int v = own.Street[y * own.Size + x]; lit += v; if (g.At(((x + .5) / own.Size * 2 - 1) * Ground.Half, (1 - (y + .5) / own.Size * 2) * Ground.Half) <= 128) off += v; } Ok(off < lit * .12, "the app's own map agrees with it: " + (100 * off / Math.Max(1, lit)).ToString("0.0") + "% is drawn over buildings");
        }
    }
}
