using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace DeadlockReport
{
    /// <summary>One number on an item's card. Neg: a price its buyer pays. Enemy: what it takes from them. Brawl: the amount in Street Brawl, or "" if it's the same.</summary>
    class ItemStat
    {
        public string Label, Value, Brawl = ""; public bool Neg, Enemy;
        /// <summary>From the item list: label~amount~whose~amount in Street Brawl. Null when there is nothing to show.</summary>
        public static ItemStat Read(string line)
        {
            var q = line.Split('~'); string v = q.Length > 1 ? Amount(q[1]) : ""; if (v.Length == 0 || q[0].IndexOf('!') >= 0) return null;
            return new ItemStat { Label = q[0], Value = v, Neg = q.Length > 2 && q[2] == "1", Enemy = q.Length > 2 && q[2] == "2", Brawl = q.Length > 3 ? Amount(q[3]) : "" };
        }
        /// <summary>
        /// An amount as it is written on the card, or "" for nothing. The list writes some of them with their unit already, so meters are in it twice:
        /// "2mm" is 2 m and "4m m/s" is 4 m/s. It also has bonuses of 0, and a test entry that isn't a number.
        /// </summary>
        public static string Amount(string value)
        {
            string v = Regex.Replace(value ?? "", @"^([-+]?[\d.,]+)m ?m", "$1m"); return !Regex.IsMatch(v, @"^[-+]?[\d.]*\d") || Regex.IsMatch(v, @"^[-+]?0+([.,]0+)?(?![\d.,])") ? "" : v;
        }
        /// <summary>As the game writes it, and whose it is: "+8% Spirit Resist", "Enemies: -24% Move Speed". "-30% Damage Penalty" would say the opposite, so that is "-30% Damage".</summary>
        public string Say(bool brawl)
        {
            string v = brawl && Brawl.Length > 0 ? Brawl : Value; return (Enemy ? "Enemies: " : "") + v + " " + (v[0] == '-' ? Regex.Replace(Label, " (Penalty|Reduction)$", "") : Label);
        }
    }
    /// <summary>Shop data for one item: cost, slot, the stats it gives and its own drawbacks.</summary>
    class ItemInfo
    {
        public int Id, Cost, Tier; public string Name, Slot = "", Class = "", Desc = ""; public bool Active, AntiHeal;
        /// <summary>New: an update of the game brought it after the list was made, so there is no price or anything else for it, see Fresh. Proper: its name is the game's, and not made from its code name.</summary>
        public bool New, Proper;
        public readonly List<ItemStat> Stats = new List<ItemStat>();
        public readonly List<string> Parts = new List<string>();      // class names of the items it upgrades from
        /// <summary>Slot as 0 weapon, 1 vitality, 2 spirit, or -1.</summary>
        public int SlotIndex { get { return Slot == "weapon" ? 0 : Slot == "vitality" ? 1 : Slot == "spirit" ? 2 : -1; } }
        public bool Gives(string label) { return Gives(label, 99); }
        /// <summary>True for items that lower an enemy stat, such as Mystic Vulnerability's -8% Spirit Resist.</summary>
        public bool Shreds(string label) { foreach (var s in Stats) if (s.Enemy && s.Label.IndexOf(label, StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }
        /// <summary>Items that can't be bought in the shop list a placeholder price.</summary>
        public bool Special { get { return Cost >= 9999; } }
        /// <summary>True if one of the first few bonuses its buyer gets matches.</summary>
        public bool Gives(string label, int top)
        {
            int n = 0;
            foreach (var s in Stats)
            {
                if (s.Neg || s.Enemy) continue;
                if (n++ >= top) break;
                if (!s.Value.StartsWith("-") && s.Label.IndexOf(label, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }
    }

    /// <summary>One of a hero's four abilities (Slot 1 to 4), or a move the hero only has during the ultimate (Slot 0), such as Silver's as a werewolf.</summary>
    class AbilityInfo
    {
        public int Id, Hero, Slot; public string Name, Class = "", Desc = ""; public bool Ult, New, Proper;      // the last two as for items
        /// <summary>What each of the three upgrades changes, or "" where the list doesn't say.</summary>
        public readonly string[] Tiers = { "", "", "" };
        /// <summary>From the ability list: a, id, name, class, hero, slot, "ult" or nothing, description, and the three upgrades. Null if it isn't one.</summary>
        public static AbilityInfo Read(string[] c)
        {
            uint id, hero; int slot; if (c.Length < 7 || !uint.TryParse(c[1], out id) || !uint.TryParse(c[4], out hero) || !int.TryParse(c[5], out slot) || slot < 0 || slot > 4 || c[2] == "" || c[3] == "") return null;
            var a = new AbilityInfo { Id = unchecked((int)id), Name = c[2], Class = c[3], Hero = unchecked((int)hero), Slot = slot, Ult = c[6] == "ult", Desc = c.Length > 7 ? c[7] : "" };
            for (int i = 0; i < 3; i++) if (c.Length > 8 + i) a.Tiers[i] = c[8 + i]; return a;
        }
    }

    /// <summary>Names and icons of heroes, items and abilities, embedded in the exe by build.ps1 from assets\pack.zip.</summary>
    static class Assets
    {
        static readonly Dictionary<int, string> heroes = new Dictionary<int, string>(), items = new Dictionary<int, string>();
        static readonly Dictionary<int, string> slots = new Dictionary<int, string>();
        static readonly Dictionary<int, Color> hues = new Dictionary<int, Color>();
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
                    if (c[0] == "h") { heroes[id] = c[2]; Color q; if (c.Length > 3 && Look.TryHex(c[3], out q)) hues[id] = q; }
                    else if (c[0] == "a")
                    {
                        var a = AbilityInfo.Read(c); if (a == null) continue; abilities[a.Id] = a; abilityByClass[a.Class] = a;
                        AbilityInfo[] f; if (!four.TryGetValue(a.Hero, out f)) four[a.Hero] = f = new AbilityInfo[4]; if (a.Slot > 0) f[a.Slot - 1] = a;
                    }
                    else if (c[0] == "i")
                    {
                        items[id] = Readable(c[2]); slots[id] = c.Length > 3 ? c[3] : ""; if (c.Length > 4 && c[4] == "antiheal") antiHeal.Add(id);
                        var x = new ItemInfo { Id = id, Name = items[id], Slot = slots[id], AntiHeal = antiHeal.Contains(id) };
                        int n;
                        if (c.Length > 5 && int.TryParse(c[5], out n)) x.Cost = n;
                        if (c.Length > 6 && int.TryParse(c[6], out n)) x.Tier = n;
                        if (c.Length > 7) x.Class = c[7];
                        if (c.Length > 8) x.Active = c[8] == "active";
                        if (c.Length > 9)
                            foreach (var st in c[9].Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
                            {
                                var v = ItemStat.Read(st); if (v != null) x.Stats.Add(v);
                            }
                        if (c.Length > 10) x.Desc = c[10];
                        if (c.Length > 11) x.Parts.AddRange(c[11].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                        info[id] = x;
                        if (!string.IsNullOrEmpty(x.Class)) byClass[x.Class] = x;
                        if (!x.Special && !byName.ContainsKey(c[2])) byName[c[2]] = x;          // by the name in the list, so a made-up one never stands in for a real item
                    }
                }
            }
        }
        /// <summary>
        /// The game's own name for an item, or words made from its code when the list has no name for it yet. That happens to items of an
        /// event: "upgrade_yule_log" becomes "Yule Log".
        /// </summary>
        public static string Readable(string name)
        {
            if (name == null || !name.StartsWith("upgrade_", StringComparison.Ordinal)) return name;
            var b = new StringBuilder();
            foreach (var w in name.Substring(8).Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string s = b.Length > 0 && Array.IndexOf(new[] { "a", "and", "at", "for", "in", "of", "on", "the", "to" }, w) >= 0 ? w : char.ToUpperInvariant(w[0]) + w.Substring(1);
                if (Array.IndexOf(new[] { "santas", "scrooges", "winters", "years" }, w) >= 0) s = s.Substring(0, s.Length - 1) + "'s";
                b.Append(b.Length > 0 ? " " : "").Append(s);
            }
            return b.Length == 0 ? name : b.ToString();
        }
        static readonly Dictionary<int, ItemInfo> info = new Dictionary<int, ItemInfo>();
        static readonly Dictionary<string, ItemInfo> byClass = new Dictionary<string, ItemInfo>(), byName = new Dictionary<string, ItemInfo>();
        public static ItemInfo ByName(string name) { ItemInfo x; return byName.TryGetValue(name, out x) ? x : null; }
        static readonly Dictionary<int, AbilityInfo> abilities = new Dictionary<int, AbilityInfo>(); static readonly Dictionary<int, AbilityInfo[]> four = new Dictionary<int, AbilityInfo[]>();
        static readonly Dictionary<string, AbilityInfo> abilityByClass = new Dictionary<string, AbilityInfo>();
        public static IEnumerable<AbilityInfo> Abilities { get { return abilities.Values; } }
        /// <summary>An ability by the number that upgrades and the match site use, or null.</summary>
        public static AbilityInfo Ability(int id) { AbilityInfo a; return abilities.TryGetValue(id, out a) ? a : Fresh.Ability(id); }
        public static AbilityInfo AbilityByClass(string cls) { AbilityInfo a; return cls == null ? null : abilityByClass.TryGetValue(cls, out a) ? a : Fresh.AbilityOf(cls); }
        /// <summary>A hero's four abilities in the game's order, or null for a hero that isn't in the list yet. One of them can be missing too.</summary>
        public static AbilityInfo[] Four(int hero) { AbilityInfo[] f; return four.TryGetValue(hero, out f) ? f : null; }
        /// <summary>A white picture on a clear background, or null.</summary>
        public static Image AbilityIcon(int id) { return Icon("a/" + (uint)id + ".png"); }
        /// <summary>Shop data for an item, or null for ability upgrades and unknown ids.</summary>
        public static ItemInfo Info(int id) { ItemInfo x; return info.TryGetValue(id, out x) ? x : Fresh.Item(id); }
        public static ItemInfo ByClass(string cls) { ItemInfo x; return cls == null ? null : byClass.TryGetValue(cls, out x) ? x : Fresh.ItemOf(cls); }
        public static IEnumerable<int> HeroIds { get { return heroes.Keys; } }
        /// <summary>Whether a hero is in the list. The others only have a name if the game on this PC says so.</summary>
        public static bool Knows(int hero) { return heroes.ContainsKey(hero); }
        public static string Hero(int id) { string n; return heroes.TryGetValue(id, out n) ? n : Fresh.Hero(id) ?? "Hero " + id; }
        public static bool IsItem(int id) { return Info(id) != null; }
        public static string Item(int id) { var x = Info(id); return x == null ? "Item" : x.Name; }
        public static string Slot(int id) { string n; return slots.TryGetValue(id, out n) ? n : ""; }
        public static bool IsAntiHeal(int id) { return antiHeal.Contains(id); }
        public static Image HeroIcon(int id) { return Icon("h/" + (uint)id + ".png"); }
        public static Image ItemIcon(int id) { return Icon("i/" + (uint)id + ".png"); }
        /// <summary>The hero's own color, or grey for heroes without one.</summary>
        public static Color Hue(int id) { Color c; return hues.TryGetValue(id, out c) ? c : Color.FromArgb(120, 124, 134); }
        /// <summary>
        /// A half-length portrait on a clear background, or null. mood: 'c' calm, 'w' gloating, 'l' beaten.
        /// Stored as a color JPEG and a transparency JPEG; the sides are faded because the art is cut off there.
        /// </summary>
        public static Image Portrait(int id, char mood)
        {
            string key = "p/" + (uint)id + mood; Image had; if (cache.TryGetValue(key, out had)) return had;
            Bitmap b = null; var pic = Icon(key + ".jpg") as Bitmap; var mask = Icon(key + "a.jpg") as Bitmap;
            if (pic != null && mask != null && pic.Size == mask.Size)
            {
                int w = pic.Width, h = pic.Height, n = w * h * 4; var c = new byte[n]; var a = new byte[n]; var all = new Rectangle(0, 0, w, h);
                var d = pic.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); Marshal.Copy(d.Scan0, c, 0, n); pic.UnlockBits(d);
                d = mask.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); Marshal.Copy(d.Scan0, a, 0, n); mask.UnlockBits(d);
                for (int i = 0; i < n; i += 4)
                {
                    int x = i / 4 % w; float side = Math.Min(1, Math.Min(x, w - 1 - x) / (w * .16f)); side = side * side * (3 - 2 * side);
                    int t = Math.Max(0, (a[i] - 36) * 255 / 219); float keep = a[i] == 0 ? 0 : side * Math.Min(1, t / (float)a[i]); t = (int)(t * side);          // the art has a faint glow around it
                    for (int k = 0; k < 3; k++) c[i + k] = (byte)Math.Min(t, c[i + k] * keep); c[i + 3] = (byte)t;
                }
                b = new Bitmap(w, h, PixelFormat.Format32bppPArgb); d = b.LockBits(all, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb); Marshal.Copy(c, 0, d.Scan0, n); b.UnlockBits(d);
            }
            cache[key] = b; return b;
        }
        static volatile MapPic gameMap; static string gameStamp; static MapPic ownMap, mapOf; static Bitmap map; static string mapLook;
        /// <summary>
        /// Takes the map out of Deadlock's file index (pak01_dir.vpk), or null when the game isn't on this PC. True if that changed the map. Meant for
        /// every scan: it only reads a game that has changed since. If it can't, because it is being updated right now, the last map stays.
        /// </summary>
        public static bool ReadMap(string index)
        {
            string stamp = index == null ? null : index + File.GetLastWriteTimeUtc(index).Ticks; if (stamp == gameStamp) return false;
            var g = index == null ? null : GameMap.Load(index); if (g == null && index != null) return false; gameMap = g; gameStamp = stamp; return true;
        }
        /// <summary>The map a match was played on: the game's own, or the app's drawing (assets\map.png) without the game or for a match that doesn't fit it.</summary>
        public static MapPic Land(IEnumerable<Track> tracks)
        {
            var g = gameMap; if (g != null && GameMap.Fits(g, tracks)) return g;
            if (ownMap == null) using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("map.png")) ownMap = s == null ? new MapPic { Size = 1, Street = new byte[1] } : GameMap.Drawn(s);
            return ownMap;
        }
        /// <summary>A map in these colors, see GameMap.Paint. The last one is kept, because a replay draws it over and over.</summary>
        public static Bitmap Map(MapPic of, Color back, Color block, Color street, Color line, bool turned)
        {
            string look = back.ToArgb() + "," + block.ToArgb() + "," + street.ToArgb() + "," + line.ToArgb() + "," + turned; if (of == mapOf && look == mapLook) return map;
            if (map != null) map.Dispose(); map = GameMap.Paint(of, back, block, street, line, turned); mapOf = of; mapLook = look; return map;
        }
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
