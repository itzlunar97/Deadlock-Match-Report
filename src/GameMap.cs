using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace DeadlockReport
{
    /// <summary>
    /// The map from above in plain layers, so that any theme can color it. It covers Ground.Half to each side of the middle, with the
    /// first team's base at the bottom. Street: how much of a pixel is open ground, 255 at the foot of a wall. Edge: the thin line around
    /// buildings. Off: outside the map. Real is false for the app's own drawing, which only knows how much people walk somewhere.
    /// </summary>
    class MapPic
    {
        public int Size; public byte[] Street, Edge; public bool[] Off; public bool Real;
        /// <summary>How much of this spot is street, 0 to 255.</summary>
        public int At(double x, double y)
        {
            int px = (int)((x + Ground.Half) / (2 * Ground.Half) * Size), py = (int)((Ground.Half - y) / (2 * Ground.Half) * Size);
            return px < 0 || py < 0 || px >= Size || py >= Size ? 0 : Street[py * Size + px];
        }
    }

    /// <summary>
    /// The game's own minimap, read from the player's Deadlock folder. That way it matches the version they play, and the picture doesn't
    /// have to ship with the app. The files are only read, never changed. Whatever can't be read gives null, and the app shows its own drawing.
    /// </summary>
    static class GameMap
    {
        const string Picture = "panorama/images/minimap/base/minimap_midtown_mid_psd.vtex_c";
        const int Most = 64 << 20;                                          // far larger than any file this needs
        const int Open = 179, Wall = 235;                                   // how solid the game paints a street, in the open and at a wall

        /// <summary>The map from Deadlock's file index (pak01_dir.vpk), or null.</summary>
        public static MapPic Load(string index)
        {
            try
            {
                int w = 0, h = 0; var f = Unpack(index, Picture); var px = f == null ? null : Pixels(f, out w, out h); if (px == null || w != h) return null;
                var m = Layers(px, w); int street = m.Street.Count(v => v > 128); return m.Off[0] && street > w * h / 5 && street < w * h * 3 / 4 ? m : null;    // today it's just under half
            }
            catch (IOException) { return null; }                            // gone, or the game is being updated right now
            catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>One file out of a Valve archive, given its index, or null if it isn't in there.</summary>
        public static byte[] Unpack(string index, string name)
        {
            var b = Read(index, 0, -1); if (b == null || b.Length < 28 || BitConverter.ToUInt32(b, 0) != 0x55AA1234) return null;
            int slash = name.LastIndexOf('/'), dot = name.LastIndexOf('.'), p = BitConverter.ToUInt32(b, 4) == 2 ? 28 : 12; long after = p + (long)BitConverter.ToUInt32(b, 8);
            byte[] ext = Encoding.ASCII.GetBytes(name.Substring(dot + 1)), dir = Encoding.ASCII.GetBytes(name.Substring(0, slash)), file = Encoding.ASCII.GetBytes(name.Substring(slash + 1, dot - slash - 1));
            // the index is a list of extensions, each with a list of folders, each with a list of files; an empty name closes a list
            for (int q; (q = End(b, p)) > p; p++)
            {
                bool e = Is(b, p, q, ext);
                for (p = q + 1; (q = End(b, p)) > p; p++)
                {
                    bool d = e && Is(b, p, q, dir);
                    for (p = q + 1; (q = End(b, p)) > p; )
                    {
                        bool hit = d && Is(b, p, q, file); p = q + 1; if (p + 18 > b.Length) return null;
                        int head = BitConverter.ToUInt16(b, p + 4), part = BitConverter.ToUInt16(b, p + 6); long at = BitConverter.ToUInt32(b, p + 8), len = BitConverter.ToUInt32(b, p + 12); p += 18;
                        if (!hit) { p += head; continue; }
                        if (p + head > b.Length || len > Most) return null; var r = new byte[head + len]; Buffer.BlockCopy(b, p, r, 0, head); if (len == 0) return r;
                        bool here = part == 0x7fff; var rest = Read(here ? index : index.Substring(0, index.Length - 7) + part.ToString("000") + ".vpk", here ? after + at : at, (int)len);
                        if (rest == null) return null; Buffer.BlockCopy(rest, 0, r, head, rest.Length); return r;
                    }
                }
            }
            return null;
        }
        static int End(byte[] b, int p) { int q = p < b.Length ? Array.IndexOf(b, (byte)0, p) : p; return q < 0 ? p : q; }
        static bool Is(byte[] b, int p, int q, byte[] s) { if (q - p != s.Length) return false; for (int i = 0; i < s.Length; i++) if (b[p + i] != s[i]) return false; return true; }
        /// <summary>Part of a file, or all of it for a length of -1. Null if there isn't that much, or far too much. The game may have the file open.</summary>
        static byte[] Read(string path, long at, int len)
        {
            using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (len < 0) { if (s.Length > Most) return null; len = (int)s.Length; }
                if (at + len > s.Length) return null; s.Position = at; var r = new byte[len]; int n = 0, k; while (n < len && (k = s.Read(r, n, len - n)) > 0) n += k; return n < len ? null : r;
            }
        }

        /// <summary>The pixels of one of the game's textures, blue, green, red and opacity. Null unless it's a plain, uncompressed one.</summary>
        public static byte[] Pixels(byte[] f, out int w, out int h)
        {
            w = h = 0; if (f.Length < 16) return null; long at = 8 + (long)BitConverter.ToUInt32(f, 8), body = BitConverter.ToUInt32(f, 0); int parts = BitConverter.ToInt32(f, 12);
            for (int i = 0; i < parts && i < 64 && at + 12 <= f.Length; i++, at += 12)
            {
                int a = (int)at; if (f[a] != 'D' || f[a + 1] != 'A' || f[a + 2] != 'T' || f[a + 3] != 'A') continue;
                long d = at + 4 + BitConverter.ToUInt32(f, a + 4); if (d + 28 > f.Length) return null; int k = (int)d; w = BitConverter.ToUInt16(f, k + 20); h = BitConverter.ToUInt16(f, k + 22); int kind = f[k + 26];
                if (kind != 28 && kind != 4 || w < 8 || h < 8 || w > 4096 || h > 4096 || f.Length - body < w * h * 4) return null;
                var r = new byte[w * h * 4]; Buffer.BlockCopy(f, f.Length - r.Length, r, 0, r.Length); return r;     // the full size comes last, after any smaller copies
            }
            return null;
        }

        /// <summary>Splits the game's picture up. It paints streets black, darker at the walls, and a light line around everything that stands.</summary>
        public static MapPic Layers(byte[] px, int n)
        {
            var m = new MapPic { Size = n, Street = new byte[n * n], Edge = new byte[n * n], Off = new bool[n * n], Real = true };
            for (int i = 0; i < n * n; i++)
            {
                int a = px[i * 4 + 3], light = Math.Min(255, Math.Max(px[i * 4], Math.Max(px[i * 4 + 1], px[i * 4 + 2])) * 255 / 96), line = a * light / 255;
                m.Edge[i] = (byte)Math.Min(255, line * 6); m.Street[i] = (byte)Math.Min(255, (a - line) * 255 / Wall);
            }
            // whatever can be reached from the border without crossing a street isn't part of the map
            var todo = new Stack<int>(); Action<int> look = i => { if (!m.Off[i] && m.Street[i] < 128) { m.Off[i] = true; todo.Push(i); } };
            for (int i = 0; i < n; i++) { look(i); look(n * n - 1 - i); look(i * n); look(i * n + n - 1); }
            while (todo.Count > 0) { int i = todo.Pop(), x = i % n; if (x > 0) look(i - 1); if (x < n - 1) look(i + 1); if (i >= n) look(i - n); if (i < n * (n - 1)) look(i + n); }
            return m;
        }

        /// <summary>
        /// True if these people kept to the streets of this map. They don't if the match is older than the map, or the picture shows another
        /// part of it. On the right map 97 to 99.8% of the seconds fit; 10 metres off it's 90 to 95%, and less at another size.
        /// </summary>
        public static bool Fits(MapPic m, IEnumerable<Track> tracks)
        {
            int on = 0, all = 0; foreach (var t in tracks) for (int s = 0; s < t.Len; s += 3) if (t.Up(s)) { all++; if (m.At(t.X[s], t.Y[s]) > 128) on++; }
            return on >= all * .95;
        }

        /// <summary>The app's own map from assets\map.png: how much people walk where, see tools\MakeMap.cs.</summary>
        public static MapPic Drawn(Stream s)
        {
            using (var b = new Bitmap(s))
            {
                int n = Math.Min(b.Width, b.Height); var px = new byte[n * n * 4]; var d = b.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                for (int y = 0; y < n; y++) Marshal.Copy(d.Scan0 + y * d.Stride, px, y * n * 4, n * 4); b.UnlockBits(d);
                var m = new MapPic { Size = n, Street = new byte[n * n] }; for (int i = 0; i < n * n; i++) m.Street[i] = px[i * 4]; return m;
            }
        }

        /// <summary>
        /// Colors the layers in. back: outside the map. block: buildings. street: open ground. line: the edge of buildings.
        /// turned: seen from the second team's side, whose base is at the top.
        /// </summary>
        public static Bitmap Paint(MapPic m, Color back, Color block, Color street, Color line, bool turned)
        {
            int n = m.Size, all = n * n; var o = new int[all]; double open = Open * 255 / Wall; Color deep = Theme.Mix(street, Color.Black, Theme.Dark ? .4 : .1);
            // the same few levels come back everywhere, so each mix is only worked out once
            var ground = new int[2][]; for (int k = 0; k < 2; k++) ground[k] = Enumerable.Range(0, 256).Select(v => Theme.Mix(k == 1 && m.Real ? back : m.Real ? block : back, Theme.Mix(street, deep, m.Real ? Math.Max(0, v - open) / (255 - open) : 0), m.Real ? Math.Min(1, v / open) : v / 255.0).ToArgb()).ToArray();
            for (int i = 0; i < all; i++)
            {
                int c = ground[m.Real && m.Off[i] ? 1 : 0][m.Street[i]], e = m.Real ? m.Edge[i] : 0;
                if (e > 0) { int r = c >> 16 & 255, g = c >> 8 & 255, b = c & 255; r += (line.R - r) * e / 255; g += (line.G - g) * e / 255; b += (line.B - b) * e / 255; c = unchecked((int)0xFF000000) | r << 16 | g << 8 | b; }
                o[turned ? all - 1 - i : i] = c;
            }
            var pic = new Bitmap(n, n, PixelFormat.Format32bppPArgb); var q = pic.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb); Marshal.Copy(o, 0, q.Scan0, all); pic.UnlockBits(q); return pic;
        }
    }
}
