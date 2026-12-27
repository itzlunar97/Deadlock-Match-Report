using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Rx = System.Text.RegularExpressions.Match;

namespace DeadlockReport
{
    /// <summary>
    /// Items, abilities and heroes that an update of the game brought after this version's list was made. A match file only has numbers for them.
    /// The game makes the number of an item or an ability out of its code name, such as "upgrade_vampire", so any text with code names in it can
    /// say which is which. There are two: the match's own records of damage and healing, and the text files of the Deadlock on this PC, which
    /// have the proper names as well. Prices, pictures and descriptions have to wait for an update of the app.
    /// </summary>
    static class Fresh
    {
        const int Most = 400;                                   // a damaged file can make up any number of them
        static readonly ConcurrentDictionary<int, ItemInfo> items = new ConcurrentDictionary<int, ItemInfo>();
        static readonly ConcurrentDictionary<int, AbilityInfo> abilities = new ConcurrentDictionary<int, AbilityInfo>();
        static readonly ConcurrentDictionary<int, string> heroes = new ConcurrentDictionary<int, string>();         // "" until there is a name

        /// <summary>The number the game gives an item or an ability: a MurmurHash2 of its code name.</summary>
        public static int Number(string code)
        {
            const uint m = 0x5bd1e995; byte[] d = Encoding.ASCII.GetBytes(code.ToLowerInvariant()); int n = d.Length, i = 0;
            unchecked
            {
                uint h = 0x31415926 ^ (uint)n;
                for (; n >= 4; i += 4, n -= 4) { uint k = BitConverter.ToUInt32(d, i) * m; k = (k ^ k >> 24) * m; h = h * m ^ k; }
                if (n > 2) h ^= (uint)d[i + 2] << 16; if (n > 1) h ^= (uint)d[i + 1] << 8; if (n > 0) h = (h ^ d[i]) * m;
                h = (h ^ h >> 13) * m; return (int)(h ^ h >> 15);
            }
        }

        // ---- what is known so far; null for anything that hasn't been in a match ----
        public static ItemInfo Item(int id) { ItemInfo x; return items.TryGetValue(id, out x) ? x : null; }
        public static ItemInfo ItemOf(string code) { var x = items.IsEmpty ? null : Item(Number(code)); return x != null && x.Class == code ? x : null; }
        public static AbilityInfo Ability(int id) { AbilityInfo a; return abilities.TryGetValue(id, out a) ? a : null; }
        public static AbilityInfo AbilityOf(string code) { var a = abilities.IsEmpty ? null : Ability(Number(code)); return a != null && a.Class == code ? a : null; }
        public static IEnumerable<AbilityInfo> Abilities { get { return abilities.IsEmpty ? Enumerable.Empty<AbilityInfo>() : abilities.Values; } }
        public static string Hero(int id) { string n; return heroes.TryGetValue(id, out n) && n != "" ? n : null; }

        /// <summary>Takes note of an item that isn't in the list.</summary>
        public static void Meet(int id) { if (items.Count < Most) items.TryAdd(id, new ItemInfo { Id = id, Name = "New item", New = true }); }

        /// <summary>Words made from a code name, for as long as there is no proper one: "ability_yule_log" becomes "Yule Log". Null if there is nothing readable in it.</summary>
        public static string Words(string code) { string s = Plain(Assets.Readable("upgrade_" + Regex.Replace(code, "^(upgrade_|(citadel_)?(ability_)?)", ""))); return s == "" ? null : s; }

        // ---- from the match ----
        /// <summary>
        /// What a match says about the things in it that aren't in the list. names: the sources in its records of damage and healing. This has to
        /// come before those are read, because they are split up by ability.
        /// </summary>
        public static void Learn(Match m, List<string> names)
        {
            foreach (var p in m.Players) { if (!Assets.Knows(p.Hero) && heroes.Count < Most) heroes.TryAdd(p.Hero, ""); Place(p, names); }
            if (items.Values.All(x => x.Class != "") && abilities.Values.All(a => a.Class != "")) return; bool more = false;
            foreach (string name in names)
            {
                ItemInfo x; AbilityInfo a;
                if (name.StartsWith("upgrade_", StringComparison.Ordinal)) { if (items.TryGetValue(Number(name), out x) && x.Class == "") { if (!x.Proper) x.Name = Words(name) ?? x.Name; x.Class = name; } continue; }
                // the parts of an ability go by its code name with something behind it, such as _dot for the damage over time
                for (string s = name; s != ""; s = s.Substring(0, Math.Max(0, s.LastIndexOf('_'))))
                    if (abilities.TryGetValue(Number(s), out a)) { if (a.Class == "") { if (!a.Proper) a.Name = Words(s) ?? a.Name; a.Class = s; more = true; } break; }
            }
            if (more) Kit.Forget();
        }
        /// <summary>
        /// Points went into abilities that the list doesn't have for this hero: the hero is new, or one of its abilities was replaced. Each of them gets one of the hero's
        /// four places. A place is free when nobody put points into the ability the list has there, and no damage or healing goes by its name. They are filled in the order
        /// the abilities were unlocked, which in Standard puts the ultimate last. Every match uses the same places, so that an ability is compared with itself.
        /// </summary>
        static void Place(Player p, List<string> names)
        {
            var ids = p.Items.Where(b => !Assets.IsItem(b.Id)).OrderBy(b => b.T).Select(b => b.Id).Distinct().ToList(); var list = Assets.Four(p.Hero);
            var more = ids.Where(id => { var a = Assets.Ability(id); return a == null || a.New || a.Hero != p.Hero; }).Take(4).ToList(); if (more.Count == 0) return;
            lock (abilities)
            {
                if (abilities.Count > Most) return; var own = list == null ? new AbilityInfo[4] : (AbilityInfo[])list.Clone(); var rest = new List<AbilityInfo>();
                var free = Enumerable.Range(0, 4).Where(i => own[i] == null || !ids.Contains(own[i].Id) && !names.Any(n => Kit.Is(n, own[i].Class))).ToList(); if (free.Count == 0) return;
                foreach (int id in more)
                {
                    var a = Assets.Ability(id) ?? abilities.GetOrAdd(id, new AbilityInfo { Id = id, Hero = p.Hero, Name = "New ability", New = true });
                    if (a.New && a.Slot > 0 && free.Remove(a.Slot - 1)) own[a.Slot - 1] = a; else rest.Add(a);
                }
                for (int i = 0; i < rest.Count && i < free.Count; i++) { own[free[i]] = rest[i]; if (rest[i].New && rest[i].Slot == 0) rest[i].Slot = free[i] + 1; }
                p.Own = own;
            }
        }

        // ---- from the game's text files ----
        static readonly Regex line = new Regex("^[ \\t]*\"([^\"\\\\\\r\\n:]{3,120})(?::[a-z]+)?\"[ \\t]+\"((?:[^\"\\\\\\r\\n]|\\\\.)*)\"", RegexOptions.Multiline | RegexOptions.CultureInvariant);
        /// <summary>A name with nothing in it but what names are made of. It comes from a text file, where a mod can put anything, or from a match that someone else sent, and it can end up on Discord.</summary>
        static string Plain(string s) { s = Regex.Replace(Regex.Replace(s, @"\\(.)|<[^>]*>", "$1"), @"[^\p{L}\p{M}\p{Nd} '’&.,!:+%()-]", "").Trim(); return s.Length <= 40 ? s : s.Substring(0, 40).Trim(); }

        /// <summary>The numbers of everything that still has no proper name, in a row. Empty when there is nothing to look up.</summary>
        public static string Wanted()
        {
            return string.Join(",", items.Values.Where(x => !x.Proper).Select(x => x.Id).Concat(abilities.Values.Where(a => !a.Proper).Select(a => a.Id)).Concat(heroes.Where(h => h.Value == "").Select(h => h.Key)).OrderBy(id => id).Select(id => id.ToString()).ToArray());
        }
        /// <summary>Takes the proper names out of the game's text files, which are long lists of code names and what each is called: "upgrade_vampire" "Vampire".</summary>
        public static void Name(IEnumerable<string> texts)
        {
            var codes = new Dictionary<int, string>(); var people = new Dictionary<string, string>();
            foreach (string t in texts) foreach (Rx q in line.Matches(t))
                {
                    string code = q.Groups[1].Value.ToLowerInvariant(); int id = Number(code); ItemInfo x; AbilityInfo a; string say;
                    if (code.StartsWith("hero_", StringComparison.Ordinal)) { if ((say = Plain(q.Groups[2].Value)) != "") people[code.Substring(5)] = say; }
                    else if (items.TryGetValue(id, out x)) { if (!x.Proper && (say = Plain(q.Groups[2].Value)) != "") { x.Name = say; x.Proper = true; } }
                    else if (abilities.TryGetValue(id, out a)) { codes[id] = code; if (!a.Proper && (say = Plain(q.Groups[2].Value)) != "") { a.Name = say; a.Proper = true; } }
                }
            // heroes just have a number. But their abilities have the hero's code name in theirs: "ability_unicorn_prismblast" is one of "hero_unicorn"
            foreach (int id in heroes.Where(h => h.Value == "").Select(h => h.Key).ToList())
            {
                var mine = abilities.Values.Where(a => a.Hero == id).Select(a => { string c; return codes.TryGetValue(a.Id, out c) ? c : a.Class.ToLowerInvariant(); });
                var fit = mine.SelectMany(c => c.Split('_').Distinct()).GroupBy(w => w).Where(g => g.Count() > 1 && people.ContainsKey(g.Key)).Select(g => people[g.Key]).Distinct().ToList(); if (fit.Count == 1) heroes[id] = fit[0];
            }
        }
    }
}
