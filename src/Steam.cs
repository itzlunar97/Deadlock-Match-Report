using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Rx = System.Text.RegularExpressions.Match;

namespace DeadlockReport
{
    /// <summary>Reads what Steam and Deadlock already keep on this PC. Never writes to the Steam folder.</summary>
    class SteamData
    {
        const string App = "1422450";
        const long IdBase = 76561197960265728L;
        public readonly string Root;
        public readonly string Store;                           // our own copy, because Steam eventually clears its cache
        public List<long> MyAccounts = new List<long>();        // these two are replaced whole, never edited, so a background reload is safe
        public Dictionary<long, string> Names = new Dictionary<long, string>();
        public HashSet<long> Removed = new HashSet<long>();     // taken off the list by the user; replaced whole too
        public readonly Dictionary<long, Match> Matches = new Dictionary<long, Match>();
        public readonly HashSet<long> Played = new HashSet<long>();
        public int Unreadable { get { return broken.Count; } }
        readonly Dictionary<string, long> seen = new Dictionary<string, long>();
        readonly HashSet<string> broken = new HashSet<string>();
        readonly Dictionary<long, Match> staged = new Dictionary<long, Match>(); readonly HashSet<long> playedStaged = new HashSet<long>();
        static readonly Regex Url = new Regex(@"/" + App + @"/(\d+)_\d+\.meta", RegexOptions.Compiled);
        static readonly Encoding L1 = Encoding.GetEncoding(28591);

        public SteamData(string root, string store)
        {
            Root = root; Store = store;
            Directory.CreateDirectory(store);
            try { if (File.Exists(RemovedFile)) foreach (var l in File.ReadAllLines(RemovedFile)) { long id; if (long.TryParse(l, out id)) Removed.Add(id); } }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        string RemovedFile { get { return Path.Combine(Store, "removed.txt"); } }

        /// <summary>Writes beside the target and then swaps it in, so a crash, a full disk or a power cut can't leave half a file.</summary>
        public static void WriteSafely(string file, byte[] data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)); string tmp = file + ".tmp";      // the folder may have been deleted while the app was open
            using (var s = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None)) { s.Write(data, 0, data.Length); s.Flush(true); }      // on the disk itself, before the swap
            if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
        }
        static void WriteLines(string file, IEnumerable<string> lines) { WriteSafely(file, Encoding.UTF8.GetBytes(string.Join("\r\n", lines.ToArray()) + "\r\n")); }

        /// <summary>Takes a match off the list and out of every total. Its file stays, so Restore can bring it back.</summary>
        public void Remove(long id)
        {
            var next = new HashSet<long>(Removed) { id };
            WriteLines(RemovedFile, next.Select(x => x.ToString(CultureInfo.InvariantCulture)));
            Removed = next; Matches.Remove(id);
        }
        /// <summary>Brings one removed match back, or all of them. The next scan loads their files again.</summary>
        public void Restore(long? id)
        {
            var next = new HashSet<long>(id == null ? Enumerable.Empty<long>() : Removed.Where(x => x != id.Value));
            WriteLines(RemovedFile, next.Select(x => x.ToString(CultureInfo.InvariantCulture)));
            Removed = next;
        }

        public static string FindRoot()
        {
            foreach (var k in new[] { @"HKEY_CURRENT_USER\Software\Valve\Steam|SteamPath", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam|InstallPath" })
            {
                var a = k.Split('|');
                var v = Registry.GetValue(a[0], a[1], null) as string;
                if (!string.IsNullOrEmpty(v) && Directory.Exists(v)) return Path.GetFullPath(v);
            }
            return null;
        }

        static FileStream Open(string path) { return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }
        /// <summary>A match file is a few hundred KB, and nothing larger than this is read as one.</summary>
        const int Most = 16 << 20;
        static string ReadText(string path) { return ReadText(path, long.MaxValue); }
        /// <summary>The text of a file, or its end when it is longer than that.</summary>
        static string ReadText(string path, long most)
        {
            using (var s = Open(path)) { if (s.Length > most) s.Seek(-most, SeekOrigin.End); using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd(); }
        }
        static byte[] ReadBytes(string path, int max)
        {
            using (var s = Open(path))
            {
                var d = new byte[(int)Math.Min(s.Length, max)]; int n = 0, r;
                while (n < d.Length && (r = s.Read(d, n, d.Length - n)) > 0) n += r;
                if (n < d.Length) Array.Resize(ref d, n);
                return d;
            }
        }
        static string Unesc(string s) { return Regex.Replace(s, @"\\(.)", "$1"); }
        /// <summary>A name fit to be shown and shared: on one line, not endless, and without the invisible characters that turn around the text after them.</summary>
        public static string Tidy(string name)
        {
            name = Regex.Replace(Regex.Replace(name, @"[\u202A-\u202E\u2066-\u2069]", ""), @"[\p{Cc}\p{Zl}\p{Zp}]+", " ").Trim();
            return name.Length <= 64 ? name : name.Substring(0, char.IsHighSurrogate(name[63]) ? 63 : 64);
        }
        static void Put(Dictionary<long, string> names, long id, string name) { name = Tidy(Unesc(name)); if (name != "") names[id] = name; }
        const string Str = "\"((?:[^\"\\\\]|\\\\.)*)\"";

        string nameStamp;
        static string Stamp(string f) { var i = new FileInfo(f); return i.Exists ? i.LastWriteTimeUtc.Ticks + ":" + i.Length : "-"; }

        /// <summary>
        /// Accounts signed in on this PC and the names of their Steam friends. Cheap to repeat: files that haven't changed
        /// aren't read again. Returns true if anything the report shows is different.
        /// </summary>
        public bool LoadNames()
        {
            if (Root == null) return false;
            var MyAccounts = new List<long>(); var Names = new Dictionary<long, string>(); string stamp;
            try
            {
                stamp = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", 0) + "|" + Stamp(Path.Combine(Root, @"config\loginusers.vdf"))
                    + string.Join("|", this.MyAccounts.OrderBy(x => x).Select(x => Stamp(Path.Combine(Root, "userdata", x.ToString(), @"config\localconfig.vdf"))).ToArray());
                if (stamp == nameStamp) return false;
                foreach (Rx m in Regex.Matches(ReadText(Path.Combine(Root, @"config\loginusers.vdf")), @"""(7656\d{13})""\s*\{(.*?)\n\t\}", RegexOptions.Singleline))
                {
                    long id = long.Parse(m.Groups[1].Value) - IdBase;
                    MyAccounts.Add(id);
                    var n = Regex.Match(m.Groups[2].Value, "\"PersonaName\"\\s+" + Str);
                    if (n.Success) Put(Names, id, n.Groups[1].Value);
                }
                object active = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", 0);
                long a = active is int ? (uint)(int)active : 0;
                if (MyAccounts.Remove(a)) MyAccounts.Insert(0, a);
            }
            catch (IOException) { return false; }               // Steam is writing it: keep what we have and try again next time
            catch (UnauthorizedAccessException) { return false; }
            foreach (long me in MyAccounts)
            {
                try
                {
                    string t = ReadText(Path.Combine(Root, "userdata", me.ToString(), @"config\localconfig.vdf"));
                    int i = t.IndexOf("\n\t\"friends\"", StringComparison.Ordinal);
                    int e = i < 0 ? -1 : t.IndexOf("\n\t}", i, StringComparison.Ordinal);
                    if (e < 0) continue;
                    foreach (Rx m in Regex.Matches(t.Substring(i, e - i + 1), @"\n\t\t""(\d+)""\s*\{(.*?)\n\t\t\}", RegexOptions.Singleline))
                    {
                        var n = Regex.Match(m.Groups[2].Value, "\\n\\t\\t\\t\"name\"\\s+" + Str);
                        long id;
                        if (n.Success && long.TryParse(m.Groups[1].Value, out id) && !Names.ContainsKey(id)) Put(Names, id, n.Groups[1].Value);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            foreach (var kv in this.Names) if (!Names.ContainsKey(kv.Key)) Names[kv.Key] = kv.Value;     // someone unfriended keeps their name in old matches
            bool changed = !MyAccounts.SequenceEqual(this.MyAccounts) || Names.Count != this.Names.Count || Names.Any(kv => { string was; return !this.Names.TryGetValue(kv.Key, out was) || was != kv.Value; });
            nameStamp = stamp; this.Names = Names; this.MyAccounts = MyAccounts;
            return changed;
        }

        /// <summary>
        /// Looks for new matches and returns how many were found. Cheap to repeat: unchanged files are skipped.
        /// With stage, finds wait for Commit, so a scan on another thread never changes lists the window is reading.
        /// </summary>
        public int Scan(bool stage = false)
        {
            int added = 0; Directory.CreateDirectory(Store);
            var fresh = Directory.GetFiles(Store, "*.meta").Where(f => { long id; return !broken.Contains(f) && !(long.TryParse(Path.GetFileNameWithoutExtension(f), out id) && (Matches.ContainsKey(id) || staged.ContainsKey(id) || Removed.Contains(id))); }).ToList();
            // reading is the slow part and each file stands alone, so a long list is read on a few cores; anything that fails is tried again below, where errors are handled
            var done = new System.Collections.Concurrent.ConcurrentDictionary<string, Match>();
            if (fresh.Count > 8)
                System.Threading.Tasks.Parallel.ForEach(fresh, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(4, Environment.ProcessorCount - 1)) }, f =>
                { try { done[f] = Match.Load(ReadBytes(f, Most)); } catch (Exception) { } });
            foreach (var f in fresh)
            {
                string path = f; Match m;
                if (!done.TryGetValue(f, out m)) added += TryAdd(f, () => ReadBytes(path, Most), false, stage);
                else if (Take(m, stage)) added++;
            }
            string cache = Root == null ? null : Path.Combine(Root, @"appcache\httpcache");
            try
            {
                if (cache != null && Directory.Exists(cache)) foreach (var fi in new DirectoryInfo(cache).EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    string f = fi.FullName; long stamp = fi.LastWriteTimeUtc.Ticks ^ fi.Length, old;
                    if (seen.TryGetValue(f, out old) && old == stamp) continue;
                    if (fi.Length > 1024 && fi.Length < Most)
                    {
                        try { if (Url.IsMatch(L1.GetString(ReadBytes(f, 600)))) added += TryAdd(f + "|" + stamp, () => Payload(ReadBytes(f, Most)), true, stage); }
                        catch (IOException) { continue; }       // still being written: try again next time
                        catch (UnauthorizedAccessException) { continue; }
                    }
                    seen[f] = stamp;
                }
            }
            catch (IOException) { }                             // Steam cleared a folder mid-scan: the next scan picks up the rest
            catch (UnauthorizedAccessException) { }
            FindPlayed(); FindNames();
            if (!stage) Commit();
            return added;
        }
        /// <summary>Moves what a staged scan found into Matches and Played. Call on the thread that reads them.</summary>
        public void Commit()
        {
            foreach (var m in staged.Values) if (!Removed.Contains(m.Id)) Matches[m.Id] = m;
            staged.Clear();
            Played.UnionWith(playedStaged); playedStaged.Clear();
        }

        /// <summary>A Steam cache entry is request and response headers followed by the body.</summary>
        static byte[] Payload(byte[] d)
        {
            for (int i = 0; i < Math.Min(d.Length - 10, 16384); i++)
                if ((d[i] == 0x28 && d[i + 1] == 0xB5 && d[i + 2] == 0x2F && d[i + 3] == 0xFD) ||
                    (d[i] == 'B' && d[i + 1] == 'Z' && d[i + 2] == 'h' && d[i + 4] == '1' && d[i + 5] == 'A' && d[i + 6] == 'Y'))
                { var b = new byte[d.Length - i]; Buffer.BlockCopy(d, i, b, 0, b.Length); return b; }
            throw new InvalidDataException("No match data in cache entry");
        }

        int TryAdd(string key, Func<byte[]> get, bool keep, bool stage)
        {
            if (broken.Contains(key)) return 0;
            try { return Add(get(), keep, stage) ? 1 : 0; }
            catch (InvalidDataException) { broken.Add(key); }
            catch (IOException) { if (keep) throw; }            // one of our files is locked: skip it this time
            catch (UnauthorizedAccessException) { if (keep) throw; }
            catch (OutOfMemoryException) { }                    // the PC is short of memory right now: go on with the others
            return 0;
        }

        /// <summary>Adds a match file; returns false if that match is already here. With a number, any other match is refused.</summary>
        public bool Add(byte[] raw, bool keep, long id = 0) { bool r = Add(raw, keep, false, id); FindNames(); return r; }
        bool Add(byte[] raw, bool keep, bool stage, long id = 0)
        {
            var m = Match.Load(raw); if (id != 0 && m.Id != id) throw new InvalidDataException("This is another match");
            string file = Path.Combine(Store, m.Id + ".meta");
            if (keep && (!File.Exists(file) || broken.Contains(file))) { WriteSafely(file, raw); broken.Remove(file); }     // a good copy replaces a damaged one
            return Take(m, stage);
        }
        bool Take(Match m, bool stage)
        {
            if (Removed.Contains(m.Id) || Matches.ContainsKey(m.Id) || staged.ContainsKey(m.Id)) return false;
            if (stage) staged[m.Id] = m; else Matches[m.Id] = m;
            return true;
        }

        readonly List<KeyValuePair<long, Dictionary<int, Track>>> moves = new List<KeyValuePair<long, Dictionary<int, Track>>>();
        /// <summary>
        /// Where everyone was in a match, second by second, read from our copy of its file. The last few are kept, because they are
        /// too big to hold for every match. Empty when the file is gone or has no movement.
        /// </summary>
        public Dictionary<int, Track> Movement(Match m)
        {
            int at = moves.FindIndex(x => x.Key == m.Id); if (at >= 0) return moves[at].Value; Dictionary<int, Track> r;
            try { r = m.Movement(ReadBytes(Path.Combine(Store, m.Id + ".meta"), Most)); }
            catch (IOException) { return new Dictionary<int, Track>(); }           // locked or gone: ask again next time
            catch (UnauthorizedAccessException) { return new Dictionary<int, Track>(); }
            if (moves.Count == 4) moves.RemoveAt(0); moves.Add(new KeyValuePair<long, Dictionary<int, Track>>(m.Id, r)); return r;
        }

        readonly Dictionary<string, string> logs = new Dictionary<string, string>();
        /// <summary>Match numbers from the game's session log, so the app can say which matches it has no file for. A log that hasn't changed isn't read again.</summary>
        void FindPlayed()
        {
            string list = Path.Combine(Store, "played.txt");
            long id; var all = new HashSet<long>(Played); all.UnionWith(playedStaged);
            try { if (File.Exists(list)) foreach (var l in File.ReadAllLines(list)) if (long.TryParse(l, out id)) all.Add(id); }
            catch (IOException) { return; }                     // locked: rewriting it now could lose match numbers
            catch (UnauthorizedAccessException) { return; }
            int before = all.Count;
            foreach (var lib in Libraries())
            {
                string log = Path.Combine(lib, @"steamapps\common\Deadlock\game\citadel\console.log");
                try
                {
                    string stamp = Stamp(log), was; if (stamp == "-" || logs.TryGetValue(log, out was) && was == stamp) continue;
                    foreach (Rx m in Regex.Matches(ReadText(log, 32 << 20), @"^[\d/:. -]*Lobby \d+ for Match (\d+) destroyed", RegexOptions.Multiline)) if (long.TryParse(m.Groups[1].Value, out id) && id > 0) all.Add(id);
                    logs[log] = stamp;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            try { if (all.Count != before || !File.Exists(list)) WriteLines(list, all.Select(x => x.ToString(CultureInfo.InvariantCulture))); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            all.ExceptWith(Played); playedStaged.UnionWith(all);
        }
        public List<long> Missing() { return Played.Where(x => !Matches.ContainsKey(x) && !Removed.Contains(x)).OrderByDescending(x => x).Take(20).ToList(); }

        /// <summary>The index of Deadlock's own files, or null when the game isn't on this PC. The Macro tab takes the map from there.</summary>
        public string GameFiles() { return Libraries().Select(l => Path.Combine(l, @"steamapps\common\Deadlock\game\citadel\pak01_dir.vpk")).FirstOrDefault(File.Exists); }

        string named;
        /// <summary>
        /// Looks up what new items, abilities and heroes are called, in the text files of the game on this PC. They are only read when a match has something that isn't in the
        /// app's list, and only again when they have changed or there is something else to look up.
        /// </summary>
        void FindNames()
        {
            if (Fresh.Wanted() == "") return;
            foreach (var lib in Libraries())
                try
                {
                    var dir = new DirectoryInfo(Path.Combine(lib, @"steamapps\common\Deadlock\game\citadel\resource\localization")); if (!dir.Exists) continue;
                    // each kind of thing has a file of its own, and an event can bring another. The largest one has everything heroes say, and no names
                    var files = dir.GetFiles("*_english.txt", SearchOption.AllDirectories).Where(f => f.Length < 4 << 20).OrderBy(f => f.FullName, StringComparer.Ordinal).Take(60).ToList();
                    string stamp = string.Join("|", files.Select(f => f.LastWriteTimeUtc.Ticks + ":" + f.Length).ToArray()) + "|"; if (named == stamp + Fresh.Wanted()) return;
                    Fresh.Name(files.Select(f => ReadText(f.FullName))); named = stamp + Fresh.Wanted(); return;
                }
                catch (IOException) { }                         // the game is being updated right now: the next scan tries again
                catch (UnauthorizedAccessException) { }
        }

        IEnumerable<string> Libraries()
        {
            var r = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Root == null) return r;
            r.Add(Root);
            try
            {
                foreach (Rx m in Regex.Matches(ReadText(Path.Combine(Root, @"steamapps\libraryfolders.vdf")), "\"path\"\\s+" + Str))
                    try { r.Add(Path.GetFullPath(Unesc(m.Groups[1].Value))); } catch (ArgumentException) { } catch (NotSupportedException) { }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return r;
        }

        /// <summary>Optional: asks the community Deadlock API for a match file. Sends the match number and nothing about you.</summary>
        public static byte[] Download(long id)
        {
            return Net.Read("https://api.deadlock-api.com/v1/matches/" + id.ToString(CultureInfo.InvariantCulture) + "/metadata/raw", 45000, Most);
        }

        /// <summary>The Steam profile picture of the signed-in (or most recent) account, as Steam caches it, or null.</summary>
        public static string AvatarFile(string root)
        {
            if (root == null) return null;
            try
            {
                object active = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", 0);
                long id = active is int ? (uint)(int)active : 0;
                if (id == 0)
                    foreach (Rx m in Regex.Matches(ReadText(Path.Combine(root, @"config\loginusers.vdf")), @"""(7656\d{13})""\s*\{(.*?)\n\t\}", RegexOptions.Singleline))
                        if (id == 0 || Regex.IsMatch(m.Groups[2].Value, "\"MostRecent\"\\s+\"1\"")) id = long.Parse(m.Groups[1].Value) - IdBase;
                string f = Path.Combine(root, @"config\avatarcache", (id + IdBase).ToString(CultureInfo.InvariantCulture) + ".png");
                return id != 0 && File.Exists(f) ? f : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        public Player Me(Match m)
        {
            foreach (long a in MyAccounts) { var p = m.Players.FirstOrDefault(x => x.Account == a); if (p != null) return p; }
            return null;
        }
        /// <summary>True if every word typed in the search box starts a word of the match: hero, mode, won or lost, grade, month, friends, match number, or "left" when someone did.</summary>
        public bool Fits(Match m, string search)
        {
            var want = (search ?? "").ToLowerInvariant().Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (want.Length == 0) return true;
            var p = Me(m); var have = new List<string> { m.ModeName, m.Brawl ? "brawl" : "", m.Start.ToString("d MMMM yyyy") };
            if (!Program.Demo) have.Add(m.Id.ToString(CultureInfo.InvariantCulture));
            if (p != null)
            {
                bool? w = m.Won(p.Team);
                have.Add(Assets.Hero(p.Hero)); have.Add(m.Empty ? "called off" : Analysis.Grade(p.Score)); if (w != null) have.Add(w.Value ? "won win victory" : "lost loss defeat");
            }
            if (m.Leavers.Count > 0) have.Add("left early leaver"); if (p != null) have.AddRange(Highlights.Of(m, p).Select(h => h.Title));
            foreach (var q in m.Players) if (q != p) { string n = NameOf(q); if (n != null) have.Add(n); }
            var words = string.Join(" ", have.ToArray()).ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return want.All(t => words.Any(x => x.StartsWith(t, StringComparison.Ordinal)));
        }
        public string NameOf(Player p)
        {
            if (Program.Demo) return p.Account != 0 && MyAccounts.Count > 0 && p.Account == MyAccounts[0] ? "Lunar" : null;      // one person, even when another account from this PC was in the match
            string n; return p.Account != 0 && Names.TryGetValue(p.Account, out n) ? n : null;
        }
    }
}
