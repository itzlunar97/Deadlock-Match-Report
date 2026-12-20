using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;

namespace DeadlockReport
{
    /// <summary>Hero and item names and icons, embedded in the exe by build.ps1 from assets\pack.zip.</summary>
    static class Assets
    {
        static readonly Dictionary<int, string> heroes = new Dictionary<int, string>(), items = new Dictionary<int, string>();
        static readonly Dictionary<int, string> slots = new Dictionary<int, string>();
        static readonly HashSet<int> antiHeal = new HashSet<int>();
        static readonly Dictionary<string, Image> cache = new Dictionary<string, Image>();
        static readonly ZipArchive zip;

        static Assets()
        {
            var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("pack.zip");
            if (s == null) return;
            zip = new ZipArchive(s, ZipArchiveMode.Read);
            using (var r = new StreamReader(zip.GetEntry("names.tsv").Open()))
            {
                string l;
                while ((l = r.ReadLine()) != null)
                {
                    var c = l.Split('\t');
                    if (c.Length < 3) continue;
                    int id = unchecked((int)uint.Parse(c[1]));
                    if (c[0] == "h") heroes[id] = c[2];
                    else { items[id] = c[2]; slots[id] = c.Length > 3 ? c[3] : ""; if (c.Length > 4 && c[4] == "antiheal") antiHeal.Add(id); }
                }
            }
        }
        public static string Hero(int id) { string n; return heroes.TryGetValue(id, out n) ? n : "Hero " + id; }
        public static bool IsItem(int id) { return items.ContainsKey(id); }
        public static string Item(int id) { string n; return items.TryGetValue(id, out n) ? n : "Item"; }
        public static string Slot(int id) { string n; return slots.TryGetValue(id, out n) ? n : ""; }
        public static bool IsAntiHeal(int id) { return antiHeal.Contains(id); }
        public static Image HeroIcon(int id) { return Icon("h/" + (uint)id + ".png"); }
        public static Image ItemIcon(int id) { return Icon("i/" + (uint)id + ".png"); }
        static Image Icon(string name)
        {
            Image i;
            if (cache.TryGetValue(name, out i)) return i;
            var e = zip == null ? null : zip.GetEntry(name);
            if (e != null)
                using (var s = e.Open())
                {
                    var m = new MemoryStream();                 // GDI+ needs the stream to stay open
                    s.CopyTo(m);
                    i = Image.FromStream(m);
                }
            cache[name] = i;
            return i;
        }
    }
}
