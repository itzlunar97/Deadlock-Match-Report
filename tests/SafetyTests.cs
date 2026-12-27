using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace DeadlockReport
{
    /// <summary>
    /// What the app does with things it can't trust: files made to use up the PC, numbers that make no sense, names written to cause
    /// trouble, and answers from the internet that lead elsewhere. The Steam folder and the website are made up, so this works on any PC.
    /// </summary>
    static partial class Tests
    {
        static void Safety() { Bombs(); Nonsense(); Extremes(); Names(); Log(); Addresses(); Downloads(); Folder(); }

        static bool Refuses(Action a) { try { a(); return false; } catch (InvalidDataException) { return true; } }

        /// <summary>A match around these details, with twelve players unless the details bring their own.</summary>
        static byte[] Around(long dur, Action<Pb> more, bool players = true, long began = 1767225600, long id = 77)
        {
            var i = new Pb().U(1, dur).U(2, 0).U(3, 0).U(5, began).U(6, id).U(9, 1).U(10, 1);
            if (players) for (int s = 1; s <= 12; s++) i.Sub(4, new Pb().U(1, 100 + s).U(2, s).U(6, s <= 6 ? 0 : 1).U(12, s).Sub(5, new Pb().U(1, 600).U(2, 9000)));
            if (more != null) more(i); return Script.Pack(new Pb().Sub(2, new Pb().Sub(2, i)).Done());
        }
        /// <summary>Small files that describe something enormous. Each has to be refused at once, before it takes memory or time.</summary>
        static void Bombs()
        {
            AppDomain.MonitoringIsEnabled = true; Func<int, Pb> player = s => new Pb().U(1, 100 + s).U(2, s).U(6, s % 2).U(12, 1).Sub(5, new Pb().U(1, 600).U(2, 9000));
            Func<int, int, Pb> table = (samples, longest) => { var p = new Pb().Nums(1, new int[400]); for (int k = 0; k < 400; k++) p.Str(2, "source" + k + new string('x', longest)); var dm = new Pb().Nums(2, Enumerable.Range(0, samples)).Sub(3, p); for (int s = 1; s <= 12; s++) { var d = new Pb().U(1, s); for (int g = 0; g < 400; g++) d.Sub(2, new Pb().U(4, g).Sub(2, new Pb().U(1, s % 12 + 1).Nums(2, new[] { 5, 9 }))); dm.Sub(1, d); } return dm; };
            var rle = new MemoryStream(); foreach (byte b in new byte[] { 0x28, 0xB5, 0x2F, 0xFD, 0x00, 0x58 }) rle.WriteByte(b); for (int k = 0; k < 8192; k++) { int h = 1 << 20 | 2 | (k == 8191 ? 1 : 0); rle.WriteByte((byte)h); rle.WriteByte((byte)(h >> 8)); rle.WriteByte((byte)(h >> 16)); rle.WriteByte(8); }
            var files = new List<KeyValuePair<string, byte[]>>(); Action<string, byte[]> add = (n, f) => files.Add(new KeyValuePair<string, byte[]>(n, f));
            add("a file that unpacks to a gigabyte", rle.ToArray()); foreach (long dur in new long[] { 0, -5, Match.Longest + 1, 20000000, int.MaxValue, (long)uint.MaxValue + 700 }) add("a match of " + dur + " seconds", Around(dur, null));
            foreach (long began in new[] { -1, 4102444801, 250000000000, long.MaxValue, long.MinValue }) add("a match " + began + " seconds after 1970", Around(700, null, true, began)); foreach (long id in new[] { 0, -7, long.MinValue }) add("match number " + id, Around(700, null, true, 1767225600, id));
            add("a table with 300,000 samples", Around(700, i => i.Sub(13, table(300000, 0)))); add("a source with a name as long as a book", Around(700, i => i.Sub(13, table(4, 5000))));
            add("60,000 players", Around(700, i => { for (int s = 0; s < 60000; s++) i.Sub(4, player(s)); }, false)); add("40,000 deaths", Around(700, i => { var q = player(13); for (int s = 0; s < 40000; s++) q.Sub(3, new Pb().U(1, s % 700).U(9, 8).U(12, 20)); i.Sub(4, q); }));
            add("40,000 purchases", Around(700, i => { var q = player(13); for (int s = 0; s < 40000; s++) q.Sub(4, new Pb().U(1, s % 700).U(2, 1)); i.Sub(4, q); })); add("40,000 snapshots", Around(700, i => { var q = player(13); for (int s = 0; s < 40000; s++) q.Sub(5, new Pb().U(1, s)); i.Sub(4, q); }));
            add("40,000 objectives", Around(700, i => { for (int s = 0; s < 40000; s++) i.Sub(11, new Pb().U(2, s % 700)); })); add("40,000 rounds", Around(700, i => { for (int s = 0; s < 40000; s++) i.Sub(33, new Pb().U(1, 3)); })); add("four million tiny fields", Around(700, i => { for (int s = 0; s < 4000000; s++) i.U(60, 1); }));
            foreach (var f in files)
            {
                long before = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize; var w = System.Diagnostics.Stopwatch.StartNew(); bool no = Refuses(() => Match.Load(f.Value)); long mb = (AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - before) >> 20;
                Ok(no && mb < 300 && w.ElapsedMilliseconds < 3000, f.Key + " is refused: " + no + ", " + mb + " MB, " + w.ElapsedMilliseconds + " ms");
            }
            var fine = Match.Load(Around(700, i => i.Sub(13, table(15, 0)))); Ok(fine.Players.Count == 12 && fine.Samples.Count == 15 && fine.HasMatrix, "an ordinary match of the same kind is read"); Ok(Match.Load(Around(Match.Longest, null)).Dur == Match.Longest && Match.Load(Around(700, null, true, 4102444800, long.MaxValue)).Id == long.MaxValue && Match.Load(Around(700, null, true, 0, 1)).Id == 1, "and so are ones that only just make sense");
        }

        /// <summary>Numbers changed at random in a match: it is refused, or every page can be drawn.</summary>
        static void Nonsense()
        {
            string dir = Path.Combine(Path.GetTempPath(), "dmr-odd-" + Guid.NewGuid().ToString("N")); var rnd = new Random(11); int read = 0, no = 0; string broke = "";
            try
            {
                foreach (var plain in new[] { Script.Small(4, 3).Bytes(), Script.Small(1, 2).Bytes(), Script.Small(4, 2).Kits().Bytes(), Script.Small(1, 1).Kits().Bytes() }) for (int k = 0; k < 150; k++)
                {
                    var d = (byte[])plain.Clone(); for (int j = 0; j < 4; j++) d[rnd.Next(k % 2 == 0 ? 300 : d.Length)] = (byte)rnd.Next(256);
                    try
                    {
                        var m = Match.Parse(d); read++; if (read % 12 != 0) continue;
                        var s = new SteamData(null, dir) { MyAccounts = new List<long> { m.Players[0].Account } }; s.Matches[m.Id] = m; Canvas.Replay.Id = 0;
                        for (int t = 0; t < Canvas.TabNames.Length; t++) using (Canvas.ToBitmap(.2f, c => c.Report(s, m, m.Players[0], q => { }, t, q => { }), null)) { }
                        for (int p = 0; p < Canvas.HomeNames.Length; p++) using (Canvas.ToBitmap(.2f, c => c.Overview(s, new OverviewState { Page = p }, () => { }, q => { }), null)) { }
                        Discord.Summary(s, m, m.Players[0]);
                    }
                    catch (InvalidDataException) { no++; }
                    catch (Exception e) { broke = e.ToString(); }
                }
            }
            finally { Canvas.Replay.Id = 0; if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            Console.WriteLine("Matches with random numbers: " + read + " readable, " + no + " not"); Ok(broke == "" && read > 50 && no > 20, "matches with random numbers: " + read + " readable, " + no + " refused " + broke);
        }
        /// <summary>Numbers at the edge of what can be written down, one kind at a time, in a dozen matches of twelve players. No page may stumble over them, or over their sum.</summary>
        static void Extremes()
        {
            string dir = Path.Combine(Path.GetTempPath(), "dmr-edge-" + Guid.NewGuid().ToString("N")), broke = ""; int drawn = 0, tabs = Canvas.TabNames.Length;
            var kinds = new[] { "totals", "times", "times of the numbers", "numbers" };
            try
            {
                foreach (int mode in new[] { 1, 4 }) foreach (long v in new[] { long.MinValue, int.MinValue, -1, 1L << 31, long.MaxValue }) for (int part = 0; part < 4; part++)
                {
                    string what = "\n    " + kinds[part] + " at " + v + (mode == 4 ? ", Street Brawl, " : ", Standard, "); var d = new SteamData(null, dir) { MyAccounts = new List<long> { 101 } }; Match m = null; Canvas.Replay.Id = 0;
                    try { for (int id = 1; id <= 12; id++) { m = Match.Parse(Edge(mode, v, part, id)); d.Matches[m.Id] = m; } }
                    catch (Exception e) { broke += what + "reading: " + (e.InnerException ?? e).GetType().Name; continue; }
                    Func<int, bool> never = t => t < 0 || t > Match.Longest; var all = d.Matches.Values.SelectMany(x => x.Players).ToList();
                    if (all.Any(p => p.Deaths.Count != 1 || p.Deaths.Any(x => never(x.T) || never(x.Dur) || x.Ttk != (part == 1 ? -1 : 4)) || p.Items.Any(x => never(x.T) || never(x.Sold)) || p.Snaps.Any(x => never(x.T)))) broke += what + "a time that can't be";
                    for (int t = -1; t < tabs + Canvas.HomeNames.Length; t++)
                    {
                        int page = t; drawn++;
                        try
                        {
                            if (page < 0) Discord.SummaryWithTips(d, m, m.Players[0]);
                            using (Canvas.ToBitmap(.5f, c => page < 0 ? c.Report(d, m, m.Players[0], null) : page < tabs ? c.Report(d, m, m.Players[0], q => { }, page, q => { }) : c.Overview(d, new OverviewState { Page = page - tabs }, () => { }, q => { }), null)) { }
                        }
                        catch (Exception e) { broke += what + (page < 0 ? "Discord" : page < tabs ? Canvas.TabNames[page] : Canvas.HomeNames[page - tabs]) + ": " + e.GetType().Name; }
                    }
                }
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            Ok(broke == "" && drawn == 40 * (1 + tabs + Canvas.HomeNames.Length), "every page copes with impossible numbers (" + drawn + " drawn)" + broke);
        }
        /// <summary>A made-up match in which one kind of number is v: 0 totals, 1 moments and lengths, 2 the times of the numbers over the match, 3 those numbers.</summary>
        static byte[] Edge(int mode, long v, int part, int id)
        {
            int who = 0; Func<int, long, long> at = (k, usual) => part == k && !(who == 12 && k % 3 == 0) ? v : usual; var i = new Pb().U(1, 600).U(3, 0).U(5, 1767225600 + id * 3600).U(6, id).U(9, mode).U(10, 1);
            for (int s = 1; s <= 12; s++)
            {
                who = s;                                            // the last one is ordinary: a match where nobody has any kills or damage at all isn't read
                var p = new Pb().U(1, 100 + s).U(2, s).U(6, s <= 6 ? 0 : 1).U(8, at(0, 3)).U(9, at(0, 2)).U(10, at(0, 4)).U(11, at(0, 9000)).U(12, s).U(13, at(0, 20)).U(14, at(0, 1)).U(17, 1);
                p.Sub(3, new Pb().U(1, at(1, 200)).F(2, part != 1 ? 4 : v < 0 ? double.NaN : double.PositiveInfinity).U(9, s <= 6 ? 7 : 1).Sub(10, new Pb().F(1, 500).F(2, 500)).U(12, at(1, 20))).Sub(4, new Pb().U(1, at(1, 100)).U(2, 1).U(4, at(1, 0)));
                // an item from the Broker, and one that slot 7 took from slot 1
                var it = Assets.ByName("Healbane"); if (it != null) p.Sub(4, new Pb().U(1, at(1, 150)).U(2, (uint)it.Id).U(3, at(0, 385)).U(4, at(1, 0))).Sub(4, new Pb().U(1, at(1, 160)).U(2, (uint)it.Id).U(3, s == 7 ? 257 : 1).U(4, at(1, s == 7 ? 0 : 160)));
                var kit = Assets.Four(s); if (kit != null) for (int k = 0; k < 4; k++) p.Sub(4, new Pb().U(1, at(1, 50 + 60 * k)).U(2, (uint)kit[k].Id).U(7, at(0, 1 << (16 + k))));
                foreach (int t in new[] { 180, 360, 600 }) { var n = new Pb().U(1, at(2, t)); foreach (int f in new[] { 2, 11, 17, 18, 19, 21, 23, 25, 28, 32, 33, 36, 37, 45, 46 }) n.U(f, at(3, t * f)); p.Sub(5, n.Sub(40, new Pb().U(1, 1).U(4, at(3, 50)).U(5, at(3, 5))).Sub(40, new Pb().U(1, at(3, 14)).U(4, at(3, 50)))); }
                i.Sub(4, p);
            }
            who = 0; i.Sub(11, new Pb().U(2, at(1, 300)).U(9, 1)).Sub(19, new Pb().U(3, at(1, 300))); if (mode == 4) i.Sub(33, new Pb().U(1, at(1, 200)));
            // everybody's second ability in every kind of number there is; read as unsigned, so -1 is the largest one
            var kinds = new List<int> { Mx.Damage }; var list = new Pb().Str(2, "Bullet"); var dm = new Pb().Nums(2, part == 2 ? new[] { int.MinValue, -1, int.MaxValue } : new[] { 180, 360, 600 });
            for (int s = 1; s <= 12; s++)
            {
                var d = new Pb().U(1, s); int foe = s <= 6 ? 7 : 1; string mine = Assets.Four(s) == null ? "ability_x" : Assets.Four(s)[1].Class, theirs = Assets.Four(foe)[1].Class; Action<int, string, int> did = (kind, name, to) => { kinds.Add(kind); list.Str(2, name); d.Sub(2, new Pb().U(4, kinds.Count - 1).Sub(2, new Pb().U(1, to).Nums(2, new[] { 5, 50, part == 3 ? -1 : 500 }))); };
                d.Sub(2, new Pb().Sub(2, new Pb().U(1, foe).Nums(2, new[] { 5, 50, part == 3 ? -1 : 500 }))); foreach (int kind in new[] { Mx.Damage, Mx.Healing, Mx.HealPrevented, Mx.Lethal, Mx.Regen, Mx.MitigatedBy }) did(kind, mine, kind == Mx.Healing || kind == Mx.Regen ? s : foe);
                did(Mx.Damage, mine, 0); did(Mx.Mitigated, theirs, foe); did(Mx.CrowdControl, Stun, foe); did(Mx.CrowdControl, Slowed, foe); dm.Sub(1, d);
            }
            i.Sub(13, dm.Sub(3, list.Nums(1, kinds)));
            return new Pb().Sub(2, new Pb().Sub(2, i)).Done();
        }

        /// <summary>Steam lets people call themselves anything. A name must stay a name on the screen and in Discord.</summary>
        static void Names()
        {
            Ok(SteamData.Tidy("  Lunar\r\n\tCS ") == "Lunar CS" && SteamData.Tidy("a\u202Eb\u2067c") == "abc" && SteamData.Tidy("\u202E\u0007 ") == "" && SteamData.Tidy("ünï 🌙 код") == "ünï 🌙 код", "names stay on one line and can't turn text around");
            string moon = "\uD83C\uDF19"; Ok(SteamData.Tidy(new string('W', 500)).Length == 64 && SteamData.Tidy(new string('W', 63) + moon + "x") == new string('W', 63) && SteamData.Tidy(new string('W', 62) + moon + "x") == new string('W', 62) + moon, "nor go on forever, and an emoji isn't cut in half");
            foreach (string name in new[] { "[free skins](https://evil.example)", "@everyone", "<@123456>", "discord.gg/abc", "**big**", "||spoiler||", "`code`", "# heading", "> quote", "~~gone~~", "_under_", "https://evil.example/x", ":skull:", "back\\slash", "Plain Name 7" })
            {
                string e = Discord.Escape(name); bool safe = !Regex.IsMatch(e, @"(?<!\\)(\\\\)*[*_~`|<>\[\]()#:/]") && !Regex.IsMatch(e, "@(?!\u200B)");
                Ok(safe && Regex.Replace(e, @"\\(.)", "$1").Replace("\u200B", "") == name, "in Discord this is only a name: " + name + " as " + e);
            }
            Ok(Discord.Escape("Plain Name 7") == "Plain Name 7", "an ordinary name is left alone");
        }

        /// <summary>People attach errors.txt to public reports, so it must not say who they are.</summary>
        static void Log()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), user = Environment.UserName;
            string t = ErrorLog.Clean("Could not find '" + home + "\\AppData\\x.txt' or 'C:\\Users\\SOMEON~1\\y' in C:\\Steam\\userdata\\123456789\\config, 76561198000000001, matches\\54321098.meta, /1422450/54321098_77.meta, https://discord.com/api/webhooks/11223344/s3cret-Token_x at line 42");
            Ok(!t.Contains(home) && !t.Contains("SOMEON~1") && !t.Contains("123456789") && !t.Contains("76561198000000001") && !t.Contains("54321098") && !t.Contains("s3cret") && !t.Contains("11223344"), "the error log hides accounts, matches, the webhook and the Windows name: " + t);
            Ok(t.Contains("%USERPROFILE%\\AppData\\x.txt") && t.Contains("(user)\\y") && t.Contains("userdata\\(account)\\config") && t.EndsWith(" at line 42"), "and keeps what helps to fix it: " + t);
            const string plain = "System.ArgumentException: Index 17 was out of range.\r\n   at DeadlockReport.Canvas.Report(SteamData s, Match m)"; Ok(ErrorLog.Clean(plain) == plain, "an ordinary error isn't changed");
        }

        /// <summary>What an update may point at.</summary>
        static void Addresses()
        {
            string own = "https://github.com/" + Updater.Repo; Ok(Updater.Ours(own + "/releases/tag/v9.0.0", "/") == own + "/releases/tag/v9.0.0", "a page of this project");
            foreach (string u in new[] { "https://evil.example/x", "http://github.com/" + Updater.Repo + "/releases", "https://github.com.evil.example/" + Updater.Repo + "/", own + "-evil/releases", own + "/../../evil/x", own + "/%2e%2e/%2e%2e/evil/x", "https://x@github.com/" + Updater.Repo + "/", "https://github.com:444/" + Updater.Repo + "/", "file:///C:/Windows/notepad.exe", @"C:\Windows\notepad.exe", @"\\evil\share\x.exe", "javascript:alert(1)", "", null }) Ok(Updater.Ours(u, "/") == null, "not a page of this project: " + u);
            Ok(!(Updater.Ours(own + "/x\" --run y", "/") ?? "").Contains("\"") && !(Updater.Ours(own + "/x y", "/") ?? "").Contains(" "), "nothing the browser could take for an option");
            Func<string, string, Release> parse = (page, file) => Updater.Parse("{\"tag_name\":\"v9.0.0\",\"html_url\":\"" + page + "\",\"assets\":[{\"name\":\"" + Updater.Asset + "\",\"size\":5,\"browser_download_url\":\"" + file + "\"}]}"); string exe = own + "/releases/download/v9.0.0/" + Updater.Asset;
            Ok(parse(own + "/releases/tag/v9.0.0", exe).Page == own + "/releases/tag/v9.0.0" && parse("file:///C:/Windows/notepad.exe", exe).Page == Updater.ReleasesPage, "What's new only opens this project's page"); Ok(parse(own, own + "/releases/download/../../../../evil/x/" + Updater.Asset) == null, "a download that leaves the project is ignored");
            foreach (string tag in new[] { "v1.2.3\n", "v1.2.3\nupdates=1", "v99999999999.0.0", "v1.99999999999", "v\u0661.\u0662.\u0663", " v1.2.3", "" }) Ok(Updater.ParseTag(tag) == null, "not a version: " + tag.Replace("\n", "\\n"));
            var w = System.Diagnostics.Stopwatch.StartNew(); foreach (string part in new[] { "![", "[x](", "**", "\n", " - ", "[" }) Updater.Plain(string.Concat(Enumerable.Repeat(part, 200000).ToArray()), 6000); Ok(w.ElapsedMilliseconds < 1000, "endless release notes don't hold the app up: " + w.ElapsedMilliseconds + " ms");
        }

        /// <summary>Downloads from a website on this PC that misbehaves, and what the app tells a website about you.</summary>
        static void Downloads()
        {
            var from = new Uri("https://github.com/a/b"); Ok(Net.Next(from, "https://files.example/x").Host == "files.example" && Net.Next(from, "/c").AbsoluteUri == "https://github.com/c" && Net.Next(from, "//files.example/x").Scheme == "https", "a redirect to another encrypted address is followed");
            foreach (string to in new[] { "http://github.com/a", "file:///C:/Windows/win.ini", "ftp://x/y", "https://me@x.example/", "", null }) Ok(Refuses(() => Net.Next(from, to)), "and to nothing else: " + to);
            const string at = "http://localhost:48124/"; var l = new HttpListener(); l.Prefixes.Add(at); l.Start(); var asked = new List<string>(); string headers = "";
            var t = new Thread(() =>
            {
                while (true)
                {
                    HttpListenerContext c; try { c = l.GetContext(); } catch (HttpListenerException) { return; } catch (InvalidOperationException) { return; }     // stopped, before or while waiting
                    string p = c.Request.Url.AbsolutePath; asked.Add(p); if (p == "/ok") headers = string.Join("; ", c.Request.Headers.AllKeys.OrderBy(k => k).Select(k => k + "=" + c.Request.Headers[k]).ToArray()); new StreamReader(c.Request.InputStream).ReadToEnd();
                    try { if (p == "/go") { c.Response.StatusCode = 302; c.Response.RedirectLocation = at + "target"; } else { var b = new byte[p == "/big" ? 3 << 20 : 10]; c.Response.OutputStream.Write(b, 0, b.Length); } c.Response.Close(); } catch (HttpListenerException) { }
                }
            }) { IsBackground = true }; t.Start();
            try
            {
                Ok(Net.Read(at + "ok", 5000, 10).Length == 10, "an answer that is just small enough"); Ok(Refuses(() => Net.Read(at + "ok", 5000, 9)) && Refuses(() => Net.Read(at + "big", 5000, 1 << 20)), "one that is too large is cut off"); Ok(Refuses(() => Net.Read(at + "go", 5000, 100)), "a redirect to an address without encryption is refused");
                int again; Ok(Discord.Send(at + "go", "text", new byte[4], out again) != null && !asked.Contains("/target"), "a report is never passed on to another address"); Ok(ServicePointManager.SecurityProtocol == (SecurityProtocolType)3072, "TLS 1.2 and nothing older");
                Ok(headers == "Host=localhost:48124; User-Agent=DeadlockMatchReport" || headers == "Connection=Keep-Alive; Host=localhost:48124; User-Agent=DeadlockMatchReport", "a website learns nothing but the app's name: " + headers);
            }
            finally { l.Stop(); }
        }

        /// <summary>A whole made-up Steam folder: names, cached matches and the game's log, with things in it that don't belong there.</summary>
        static void Folder()
        {
            string dir = Path.Combine(Path.GetTempPath(), "dmr-steam-" + Guid.NewGuid().ToString("N")), root = Path.Combine(dir, "Steam"), lib = Path.Combine(dir, "Other library"), store = Path.Combine(dir, "store"); bool demo = Program.Demo; Program.Demo = false;
            Action<string, string> text = (path, s) => { Directory.CreateDirectory(Path.GetDirectoryName(path)); Put(path, new UTF8Encoding(false).GetBytes(s)); }; string logs = @"steamapps\common\Deadlock\game\citadel\console.log";
            Action<string, string, byte[]> cache = (name, url, body) => { string p = Path.Combine(root, @"appcache\httpcache", name); Directory.CreateDirectory(Path.GetDirectoryName(p)); Put(p, Encoding.ASCII.GetBytes("http://replay1.valve.net" + url + "\0HTTP/1.1 200 OK\0\0").Concat(body).ToArray()); };
            Func<string> all = () => string.Join("\n", Directory.GetFileSystemEntries(root, "*", SearchOption.AllDirectories).OrderBy(f => f).Select(f => f + File.GetLastWriteTimeUtc(f).Ticks + (File.Exists(f) ? ":" + new FileInfo(f).Length : "")).ToArray());
            try
            {
                text(Path.Combine(root, @"config\loginusers.vdf"), "\"users\"\n{\n\t\"76561197960265829\"\n\t{\n\t\t\"AccountName\"\t\t\"secret_login\"\n\t\t\"PersonaName\"\t\t\"Me \\\"quoted\\\"\"\n\t}\n\t\"76561197960265999\"\n\t{\n\t\t\"PersonaName\"\t\t\"Second\"\n\t}\n}\n");
                text(Path.Combine(root, @"userdata\101\config\localconfig.vdf"), "\"UserLocalConfigStore\"\n{\n\t\"friends\"\n\t{\n\t\t\"102\"\n\t\t{\n\t\t\t\"name\"\t\t\"Pal\u202E\"\n\t\t}\n\t\t\"103\"\n\t\t{\n\t\t\t\"name\"\t\t\"[x](https://evil.example)\"\n\t\t}\n\t\t\"104\"\n\t\t{\n\t\t\t\"name\"\t\t\"\u202E\"\n\t\t}\n\t\t\"99999999999999999999999\"\n\t\t{\n\t\t\t\"name\"\t\t\"Nobody\"\n\t\t}\n\t}\n}\n");
                text(Path.Combine(root, @"steamapps\libraryfolders.vdf"), "\"libraryfolders\"\n{\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"" + lib.Replace("\\", "\\\\") + "\"\n\t}\n\t\"2\"\n\t{\n\t\t\"path\"\t\t\"Q:\\\\no<such>:folder\"\n\t}\n}\n");
                text(Path.Combine(root, logs), "12/20 16:41:57 Lobby 5 for Match 9001 destroyed\n12/20 16:42:00 Pal: Lobby 5 for Match 9002 destroyed\nLobby 5 for Match 99999999999999999999 destroyed\n"); text(Path.Combine(lib, logs), "[x]\r\n12/20 16:41:57 Lobby 7 for Match 9003 destroyed\r\n12/20 16:41:57 Lobby 7 for Match 7143 destroyed\r\n");
                var brawl = Script.Small(4, 3); cache(@"aa\one", "/1422450/7143_123.meta.bz2", brawl.File()); cache(@"bb\two", "/1422450/7144_123.meta.bz2", brawl.File().Take(3000).ToArray()); cache(@"cc\other", "/730/7145_123.dem.bz2", new byte[5000]); cache(@"cc\empty", "/1422450/7146_1.meta.bz2", new byte[5000]); string before = all();
                var s = new SteamData(root, store); Ok(s.LoadNames() && s.MyAccounts.Count == 2 && s.Names[101] == "Me \"quoted\"" && s.Names[102] == "Pal" && s.Names[271] == "Second" && !s.Names.ContainsKey(104) && s.Names.Count == 4, "names from Steam's files: " + string.Join(", ", s.Names.Select(q => q.Key + " " + q.Value).ToArray()));
                Ok(s.Scan() == 1 && s.Matches.ContainsKey(7143) && s.Unreadable == 2 && File.Exists(Path.Combine(store, "7143.meta")) && Directory.GetFiles(store, "*.meta").Length == 1, "the one good match is found and kept, and damaged ones are counted: " + s.Matches.Count + ", " + s.Unreadable);
                Ok(s.Missing().SequenceEqual(new long[] { 9003, 9001 }), "matches played but not saved, from both libraries: " + string.Join(", ", s.Missing().Select(q => q.ToString()).ToArray())); var m = s.Matches[7143]; string say = Discord.Summary(s, m, m.Players[2]); Ok(say.Contains(@"(\[x\]\(https\:\/\/evil.example\))"), "a friend's name can't put a link into the Discord text: " + say);
                string log = Path.Combine(lib, logs); var time = File.GetLastWriteTimeUtc(log); Put(log, Encoding.ASCII.GetBytes(File.ReadAllText(log).Replace("9003", "9004"))); Disk(() => { File.SetLastWriteTimeUtc(log, time); return 0; }); Ok(s.Scan() == 0 && s.Missing().Count == 2, "a log with the same date and size isn't read again");
                Disk(() => { File.SetLastWriteTimeUtc(log, time.AddMinutes(1)); return 0; }); before = all(); s.Scan(); Ok(s.Missing().SequenceEqual(new long[] { 9004, 9003, 9001 }), "a changed one is");
                Ok(Refuses(() => s.Add(Script.Small(1, 2).File(), true, 9001)) && !File.Exists(Path.Combine(store, "7112.meta")) && !s.Matches.ContainsKey(7112), "a download that turns out to be another match is refused"); Ok(s.Add(Script.Small(1, 2).File(), true, 7112), "and the right one is added");
                using (var f = File.Create(Path.Combine(store, "5.meta"))) f.SetLength(40 << 20); var again = new SteamData(root, store); Ok(again.Scan() == 2 && again.Unreadable == 3, "an oversized file doesn't stop the rest"); Directory.Delete(store, true); Ok(s.Scan() == 0 && s.Matches.Count == 2 && File.Exists(Path.Combine(store, "played.txt")), "deleting the app's folder while it's open does no harm"); s.Remove(7143); Ok(File.ReadAllText(Path.Combine(store, "removed.txt")).Trim() == "7143", "and it is used again");
                Ok(MainForm.PictureName(null) == "deadlock-overview.png" && MainForm.PictureName(m) == "deadlock-7143.png", "names for saved pictures"); Program.Demo = true; Ok(!MainForm.PictureName(m).Contains("7143"), "the demo keeps the match number out of them"); Program.Demo = false; Ok(all() == before, "nothing in the Steam folder was changed");
                Ok(!Directory.GetFiles(store).Any(f => Path.GetExtension(f) != ".meta" && File.ReadAllText(f).Contains("secret_login")) && !s.Names.Values.Any(v => v.Contains("secret_login")), "the Steam login name is never used");
            }
            finally { Program.Demo = demo; Disk(() => { if (Directory.Exists(dir)) Directory.Delete(dir, true); return 0; }); }
        }
    }
}
