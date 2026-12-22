using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace DeadlockReport
{
    /// <summary>
    /// Usage: dmr-tests.exe [fixtures folder] [image output folder]
    /// Fixtures are pairs of NAME.in (compressed) and NAME.out (expected bytes), used to check the decompressors.
    /// </summary>
    static class Tests
    {
        static int failed, passed;
        static void Ok(bool c, string what) { if (c) passed++; else { failed++; Console.WriteLine("FAIL " + what); } }

        /// <summary>Updater: release parsing, version checks, the swap, and with DMR_NET=1 a real download of the latest release.</summary>
        static void Updates()
        {
            Ok(Updater.ParseTag("v1.2.3").Equals(new Version(1, 2, 3)) && Updater.ParseTag("1.4").Equals(new Version(1, 4, 0)), "version tags parse");
            Ok(Updater.ParseTag("latest") == null && Updater.ParseTag("v1.2.3-beta") == null, "odd tags are ignored");
            Ok(Updater.Current >= new Version(1, 2, 0), "this build is at least 1.2.0");
            string dl = "https://github.com/" + Updater.Repo + "/releases/download/v9.0.0/";
            Func<string, string, string> json = (extra, asset) => "{\"tag_name\":\"v9.0.0\",\"html_url\":\"https://github.com/x\",\"body\":\"## New\\n- **Big** [thing](https://x)\"" + extra + ",\"assets\":[" + asset + "]}";
            string good = "{\"name\":\"" + Updater.Asset + "\",\"size\":5,\"browser_download_url\":\"" + dl + Updater.Asset + "\",\"digest\":\"sha256:" + new string('A', 64) + "\"}";
            var r = Updater.Parse(json("", good));
            Ok(r != null && r.Ver.Equals(new Version(9, 0, 0)) && r.Sha256 == new string('a', 64) && r.Size == 5 && Updater.Newer(r), "release parsed with checksum");
            Ok(Updater.Plain(r.Notes, 500) == "New" + Environment.NewLine + "• Big thing", "release notes as plain text");
            Ok(Updater.Parse(json(",\"draft\":true", good)) == null && Updater.Parse(json(",\"prerelease\":true", good)) == null, "drafts and pre-releases ignored");
            Ok(Updater.Parse(json("", good.Replace(dl, "https://evil.example/"))) == null, "exe from another site ignored");
            Ok(Updater.Parse(json("", good.Replace(Updater.Asset + "\"", "Other.exe\""))) == null, "release without the exe ignored");

            string dir = Path.Combine(Path.GetTempPath(), "dmr-up-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string exe = Path.Combine(dir, "app.exe"), fresh = exe + ".new";
                File.WriteAllText(exe, "old"); File.WriteAllText(fresh, "new");
                Ok(Updater.CanWrite(exe), "temp folder is writable");
                Updater.Swap(exe, fresh);
                Ok(File.ReadAllText(exe) == "new" && File.ReadAllText(exe + ".old") == "old" && !File.Exists(fresh), "swap puts the new exe in place");
                File.WriteAllText(fresh, "newer");
                using (File.Open(exe + ".old", FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    bool threw = false;
                    try { Updater.Swap(exe, fresh); } catch (IOException) { threw = true; }
                    Ok(threw && File.ReadAllText(exe) == "new", "failed swap leaves the current exe alone");
                }
                if (Environment.GetEnvironmentVariable("DMR_NET") == "1")
                {
                    var live = Updater.Latest();
                    Ok(live != null && live.Sha256.Length == 64, "latest release found with checksum: " + (live == null ? "none" : live.Tag));
                    if (live != null)
                    {
                        string got = Updater.Download(live, exe, null);
                        using (var h = SHA256.Create()) Ok(BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(got))).Replace("-", "").ToLowerInvariant() == live.Sha256, "downloaded exe matches its checksum");
                        File.Delete(got);
                        var bad = Updater.Latest(); bad.Sha256 = new string('0', 64);
                        bool threw = false;
                        try { Updater.Download(bad, exe, null); } catch (InvalidDataException) { threw = true; }
                        Ok(threw && !File.Exists(exe + ".new"), "download with the wrong checksum is refused and deleted");
                    }
                }
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        static int Main(string[] a)
        {
            Program.Demo = Environment.GetEnvironmentVariable("DMR_DEMO") == "1";     // anonymised images for the README
            if (a.Length > 0)
                foreach (var f in Directory.GetFiles(a[0], "*.in"))
                {
                    string r;
                    try { r = Decompress.Auto(File.ReadAllBytes(f)).SequenceEqual(File.ReadAllBytes(Path.ChangeExtension(f, ".out"))) ? "" : "different bytes"; }
                    catch (Exception e) { r = e.Message; }
                    Ok(r == "", Path.GetFileName(f) + ": " + r);
                }

            Ok(Discord.IsWebhook("https://discord.com/api/webhooks/1/abc"), "real webhook accepted");
            foreach (var u in new[] { "http://discord.com/api/webhooks/1/a", "https://discord.com.evil.example/api/webhooks/1/a", "https://x@discord.com/api/webhooks/1/a", "https://discord.com/other", "", "junk" })
                Ok(!Discord.IsWebhook(u), "rejects " + u);
            Webhook();
            Looks();
            Files();
            Updates();
            // icon from a picture: loads in .NET at small and large sizes, and from the real Steam avatar if there is one
            using (var pic = new System.Drawing.Bitmap(184, 120)) using (var g = System.Drawing.Graphics.FromImage(pic))
            {
                g.Clear(System.Drawing.Color.Red); var ico = Ui.IconFile(pic);
                using (var i16 = new System.Drawing.Icon(new MemoryStream(ico), 16, 16)) Ok(i16.Width == 16, "icon has 16 px");
                using (var i256 = new System.Drawing.Icon(new MemoryStream(ico), 256, 256)) using (var b = i256.ToBitmap()) Ok(b.Width >= 128 && b.GetPixel(b.Width / 2, b.Height / 2).R > 200 && b.GetPixel(0, 0).A == 0, "large icon with rounded corners");   // .NET stops at 128; Explorer reads the 256 entry
            }
            string av = SteamData.AvatarFile(SteamData.FindRoot());
            Console.WriteLine("Avatar: " + (av ?? "none"));
            if (av != null) using (var img = System.Drawing.Image.FromFile(av)) using (var i = new System.Drawing.Icon(new MemoryStream(Ui.IconFile(img)))) Ok(i.Width > 0, "icon from Steam avatar");

            string store = Path.Combine(Path.GetTempPath(), "dmr-" + Guid.NewGuid().ToString("N"));
            try
            {
                // also check matches the app has saved, from a copy so the originals are never touched
                string saved = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"DeadlockMatchReport\matches");
                Directory.CreateDirectory(store);
                if (Directory.Exists(saved)) foreach (var f in Directory.GetFiles(saved, "*.meta")) File.Copy(f, Path.Combine(store, Path.GetFileName(f)));
                var s = new SteamData(SteamData.FindRoot(), store);
                s.LoadNames();
                var w = System.Diagnostics.Stopwatch.StartNew();
                int n = s.Scan();
                Console.WriteLine("Scan: " + n + " matches in " + w.ElapsedMilliseconds + " ms, unreadable " + s.Unreadable + ", missing " + s.Missing().Count);
                w.Restart(); Ok(s.Scan() == 0, "second scan finds nothing new"); Console.WriteLine("Rescan: " + w.ElapsedMilliseconds + " ms");
                Ok(s.Unreadable == 0, "all match files readable");
                var st = new SteamData(SteamData.FindRoot(), store); st.LoadNames(); int sn = st.Scan(true);
                Ok(sn == n && st.Matches.Count == 0 && st.Played.Count == 0, "background scan only stages its finds");
                st.Commit(); Ok(st.Matches.Count == n && st.Played.Count == s.Played.Count, "commit adds them");
                foreach (var m in s.Matches.Values.OrderBy(x => x.Start))
                {
                    Ok(m.Players.All(p => p.Score > 0 && p.Score <= 100), m.Id + " scores in range");
                    Ok(m.Players.All(p => p.Deaths.Count == p.D), m.Id + " death list matches scoreboard");
                    var me = s.Me(m) ?? m.Players[0];
                    Console.WriteLine("\n" + m.Id + " " + m.ModeName + " " + Assets.Hero(me.Hero) + " " + me.K + "/" + me.D + "/" + me.A + " impact " + me.Score.ToString("0"));
                    foreach (var i in Analysis.For(m, me)) Console.WriteLine("  " + (i.Good ? "+ " : "- ") + i.Title + ": " + i.Detail);
                    foreach (var p in m.Players) Ok(Analysis.For(m, p).Count > 0, m.Id + " says something about everyone");
                    Ok(m.HasMatrix, m.Id + " has damage records");
                    Ok(m.Players.All(p => p.Got(Mx.Damage, "Bullet") + p.Got(Mx.Damage, "Ability") <= p.Cur(St.Damage) * 1.25 + 500), m.Id + " damage records agree with the scoreboard");
                    foreach (var p in m.Players)
                    {
                        var br = Items.For(s, m, p);
                        Ok(br.Items.All(l => l.Info != null && l.Held >= 0 && l.Buy.Sold == 0), m.Id + " item report for slot " + p.Slot);
                        Ok(br.Items.Count == p.Items.Count(i => i.Sold == 0 && Assets.Info(i.Id) != null), m.Id + " every final item has a card, slot " + p.Slot);
                    }
                    var mine = Items.For(s, m, me);
                    Console.WriteLine("  build: " + string.Join(", ", mine.Items.Select(l => l.Info.Name + (l.Tag.Length > 0 ? " [" + l.Tag + "]" : "")).ToArray()));
                    if (a.Length > 1) using (var b = Canvas.ToBitmap(1.6f, c => c.Report(s, m, me, null), null)) b.Save(Path.Combine(a[1], m.Id + ".png"));
                    for (int t = 0; t < Canvas.TabNames.Length; t++)
                    {
                        var hits = new List<Hit>(); int tab = t;
                        using (var b = Canvas.ToBitmap(1, c => c.Report(s, m, me, q => { }, tab, x => { }), hits))
                        {
                            Ok(b.Height > 300, m.Id + " tab " + t + " drawn");
                            Ok(hits.Count(h => h.Click != null) >= Canvas.TabNames.Length, m.Id + " tab " + t + " has clickable tabs");
                            if (a.Length > 1 && m == s.Matches.Values.OrderByDescending(x => x.Start).First()) b.Save(Path.Combine(a[1], "tab" + t + ".png"));
                        }
                    }
                }
                if (a.Length > 1)
                {
                    foreach (var mode in new[] { "all", "brawl", "standard" })
                    {
                        var hits = new List<Hit>(); string md = mode;
                        using (var b = Canvas.ToBitmap(1, c => c.Overview(s, new OverviewState { Mode = md }, () => { }, x => { }), hits)) { b.Save(Path.Combine(a[1], "overview-" + mode + ".png")); Ok(hits.Count(h => h.Click != null) > 0, "overview " + mode + " clickable"); }
                    }
                    var big = s.Matches.Values.OrderByDescending(x => x.Players.Count).First(); var who = s.Me(big) ?? big.Players[0]; int k = 0;
                    foreach (var p in Look.Presets)
                    {
                        Theme.Apply(new Look { C = p.C, Corners = k % 3, Density = (k + 1) % 3, Font = Look.Fonts()[k % Look.Fonts().Count] }); k++;
                        using (var b = Canvas.ToBitmap(.8f, c => c.Report(s, big, who, null), null)) b.Save(Path.Combine(a[1], "theme-" + p.Name + ".png"));
                    }
                }
                foreach (var m in s.Matches.Values.Take(3)) for (int t = 0; t < Canvas.TabNames.Length; t++)
                {
                    int tab = t; var hits = new List<Hit>(); var who = s.Me(m) ?? m.Players[0];
                    using (var b = Canvas.ToBitmap(1, c => { c.Still = true; return c.Report(s, m, who, null, tab, x => { }); }, hits))
                    { Ok(b.Height > 150 && hits.All(h => h.Click == null), "copied page has nothing to click"); if (a.Length > 1) b.Save(Path.Combine(a[1], "page" + t + ".png")); }
                }
                // no text runs into other text or off the page, in any font and size
                foreach (string font in Look.Fonts()) for (int z = 0; z < 3; z++)
                {
                    Theme.Apply(new Look { Font = font, Size = z }); int bad = 0; string first = "";
                    Action<Func<Canvas, float>> look = draw =>
                    {
                        using (var b = new System.Drawing.Bitmap(1, 1)) using (var g = System.Drawing.Graphics.FromImage(b))
                        {
                            var c = new Canvas(g) { Texts = new List<KeyValuePair<string, System.Drawing.RectangleF>>() }; draw(c);
                            var t = c.Texts.Where(q => q.Key.Trim() != "").OrderBy(q => q.Value.Y).ToList();
                            for (int i = 0; i < t.Count; i++)
                            {
                                if (t[i].Value.X < 22 || t[i].Value.Right > 980) { bad++; first = t[i].Key; }
                                for (int j = i + 1; j < t.Count && t[j].Value.Y < t[i].Value.Bottom; j++)
                                { var o = System.Drawing.RectangleF.Intersect(t[i].Value, t[j].Value); if (o.Width > 1 && o.Height > 1.5f) { bad++; first = t[i].Key + " / " + t[j].Key; } }
                            }
                        }
                    };
                    foreach (var m in s.Matches.Values.OrderByDescending(q => q.Dur).Take(8))
                    {
                        var who = s.Me(m) ?? m.Players[0]; look(c => c.Report(s, m, who, null));
                        for (int t = 0; t < Canvas.TabNames.Length; t++) { int tab = t; look(c => c.Report(s, m, who, q => { }, tab, q => { })); }
                    }
                    look(c => c.Overview(s, new OverviewState(), () => { }, q => { }));
                    Ok(bad == 0, font + " size " + z + ": " + bad + " text overlaps, such as " + first);
                }
                foreach (var p in Look.Presets) { Theme.Apply(new Look { C = p.C }); Ok(Look.Contrast(Theme.Dim, Theme.Card) >= 7, p.Name + " small text contrast " + Look.Contrast(Theme.Dim, Theme.Card).ToString("0.0")); }
                Theme.Apply(new Look());
                // every section and column can be switched off without breaking the drawing
                foreach (var m in s.Matches.Values)
                {
                    var l = new Look(); foreach (var q in Look.SectionKeys) l.Hidden.Add(q); foreach (var q in Look.ColumnKeys) l.NoCols.Add(q);
                    Theme.Apply(l); using (var b = Canvas.ToBitmap(1, c => c.Report(s, m, m.Players[0], null), null)) Ok(b.Height < 250, "all sections hidden");
                    l.Hidden.Clear(); using (var b = Canvas.ToBitmap(1, c => c.Report(s, m, m.Players[0], null), null)) Ok(b.Height > 500, "no columns");
                }
            }
            finally { Directory.Delete(store, true); }
            Console.WriteLine("\n" + passed + " passed, " + failed + " failed");
            return failed == 0 ? 0 : 1;
        }

        /// <summary>Settings and match files: safe writes, a damaged file, removing and restoring, and search.</summary>
        static void Files()
        {
            string dir = Path.Combine(Path.GetTempPath(), "dmr-files-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); bool demo = Program.Demo; Program.Demo = false; string log = ErrorLog.Dir; ErrorLog.Dir = dir;
            try
            {
                var set = new Settings(dir) { SkipTag = "v9.9.9", Updates = 2, Webhook = "https://discord.com/api/webhooks/1/abc" }; bool failed = false; set.Failed = () => failed = true;
                set.Save(); set.OnlineOk = true; set.Save(); var back = new Settings(dir);
                Ok(!failed && back.SkipTag == "v9.9.9" && back.Updates == 2 && back.OnlineOk && back.Webhook == set.Webhook, "settings round trip");
                Ok(!File.ReadAllText(Path.Combine(dir, "settings.txt")).Contains("webhooks/1/abc") && !File.Exists(Path.Combine(dir, "settings.txt.tmp")), "webhook is encrypted and no temporary file is left");
                string sf = Path.Combine(dir, "settings.txt"), kept = File.ReadAllText(sf);
                File.WriteAllText(sf, "look=DMR1;bg=000000;font=Segoe UI;side=left"); var up = new Settings(dir); Ok(up.Look.Font == Look.DefaultFont && up.Look.C[0].R == 0, "an old look gets the new font and keeps its colors");
                File.WriteAllText(sf, "look=DMR1;font=Segoe UI;text=1"); Ok(new Settings(dir).Look.Font == "Segoe UI", "choosing Segoe UI is remembered");
                File.WriteAllText(sf, "look=DMR1;font=Georgia"); Ok(new Settings(dir).Look.Font == "Georgia" || !Look.Fonts().Contains("Georgia"), "another chosen font is kept"); File.WriteAllText(sf, kept);
                using (File.Open(Path.Combine(dir, "settings.txt"), FileMode.Open, FileAccess.Read, FileShare.None)) set.Save();
                Ok(failed && new Settings(dir).SkipTag == "v9.9.9", "a failed save is reported and keeps the old settings"); Ok(File.Exists(Path.Combine(dir, "errors.txt")), "a failed save is logged");
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                Ok(!ErrorLog.Clean("Could not open " + home.ToUpperInvariant() + "\\x").ToLowerInvariant().Contains(home.ToLowerInvariant()), "error log leaves out the user folder");

                Ok(Items.Typical(new List<double> { 0, 0, 0, 90, 80 }) == 0, "an item that mostly reads zero is not judged");
                Ok(Items.Typical(new List<double> { 10, 20, 30, 900 }) == 25, "one huge game doesn't move the usual output");
                Ok(Items.Typical(new List<double> { 10, 20 }) == 0, "two builds are too few to compare");
                Ok(Updater.IssuesPage.EndsWith("&version=" + Updater.Show(Updater.Current)), "feedback form gets the version");

                string saved = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"DeadlockMatchReport\matches"), store = Path.Combine(dir, "m");
                Directory.CreateDirectory(store);
                var files = Directory.Exists(saved) ? Directory.GetFiles(saved, "*.meta").Take(3).ToList() : new List<string>();
                if (files.Count < 3) { Console.WriteLine("No saved matches: skipped the match file checks"); return; }
                foreach (var f in files) File.Copy(f, Path.Combine(store, Path.GetFileName(f)));
                string bad = Path.Combine(store, Path.GetFileName(files[0])); byte[] good = File.ReadAllBytes(bad); File.WriteAllBytes(bad, good.Take(500).ToArray());
                var s = new SteamData(null, store); Ok(s.Scan() == 2 && s.Unreadable == 1, "a damaged file doesn't stop the others");
                Ok(s.Add(good, true) && s.Unreadable == 0 && File.ReadAllBytes(bad).SequenceEqual(good), "a good copy replaces the damaged file");
                using (File.Open(bad, FileMode.Open, FileAccess.Read, FileShare.None)) { var locked = new SteamData(null, store); Ok(locked.Scan() == 2 && locked.Unreadable == 0, "a locked file is skipped, not called damaged"); }
                var m = s.Matches.Values.First(); long id = m.Id;
                s.Remove(id); Ok(!s.Matches.ContainsKey(id) && s.Scan() == 0, "a removed match stays away");
                Ok(!s.Add(good, true) || m.Id != id, "adding a removed match again is refused");
                var next = new SteamData(null, store); next.Scan(); Ok(next.Matches.Count == 2, "removal survives a restart");
                next.Restore(null); Ok(next.Scan() == 1 && next.Matches.Count == 3 && next.Removed.Count == 0, "restore brings it back");

                next.MyAccounts = new List<long> { m.Players[0].Account }; var p = m.Players[0]; bool? w = m.Won(p.Team);
                string hero = Assets.Hero(p.Hero), won = w == true ? "won" : "lost", not = w == true ? "lost" : "won";
                if (p.Account != 0)
                {
                    Ok(next.Fits(m, "") && next.Fits(m, hero.ToUpperInvariant() + " " + won) && next.Fits(m, id.ToString()), "search finds hero, result and match number");
                    Ok(!next.Fits(m, hero + " " + not) && !next.Fits(m, "zzzz"), "search needs every word to fit");
                    Ok(Discord.OverviewSummary(next, new OverviewState()).Contains("average grade"), "overview as text");
                }
            }
            finally { Program.Demo = demo; ErrorLog.Dir = log; Directory.Delete(dir, true); }
        }

        static void Looks()
        {
            foreach (var p in Look.Presets)
            {
                var l = new Look { C = p.C }; Ok(l.Problem() == null, p.Name + ": " + l.Problem());
                Ok(Look.Contrast(p.C[3], p.C[1]) >= 4.5, p.Name + " secondary text contrast " + Look.Contrast(p.C[3], p.C[1]).ToString("0.0"));
            }
            var x = new Look { Density = 2, Corners = 0, SideRight = true, Bars = false, Font = "Verdana" }; x.C[4] = System.Drawing.Color.FromArgb(1, 2, 3);
            x.Order.Reverse(); x.Hidden.Add("chart"); x.NoCols.Add("kp");
            Ok(Look.Decode(x.Encode()).Encode() == x.Encode(), "theme code round trip");
            foreach (var bad in new[] { null, "", "hello", "dmr1;bg=000000" }) Ok(Look.Decode(bad) == null, "rejects non-code");
            Ok(Look.Decode("DMR1;bg=zzz;density=9;order=chart,chart,nope;hide=x;font=Nope;;=;a").Encode() == Look.Decode("DMR1;order=chart").Encode(), "damaged code keeps defaults");
            Ok(Look.Decode("DMR1;order=chart").Order.Count == Look.SectionKeys.Length, "missing sections are added back");
        }

        /// <summary>Posts to a throwaway local server and checks what arrives. Nothing leaves the PC.</summary>
        static void Webhook()
        {
            var l = new HttpListener(); l.Prefixes.Add("http://localhost:48123/"); l.Start();
            string body = null, type = null;
            var t = new Thread(() =>
            {
                var c = l.GetContext(); type = c.Request.ContentType;
                using (var r = new StreamReader(c.Request.InputStream, Encoding.GetEncoding(28591))) body = r.ReadToEnd();
                c.Response.StatusCode = 200; c.Response.Close();
            });
            t.Start();
            Discord.Post("http://localhost:48123/api", "line \"1\"\n– @everyone", new byte[] { 137, 80, 78, 71, 0, 255 });
            t.Join(); l.Stop();
            Ok(type.StartsWith("multipart/form-data; boundary="), "multipart type");
            Ok(body.Contains("{\"content\":\"line \\\"1\\\"\\u000a\\u2013 @everyone\",\"allowed_mentions\":{\"parse\":[]}}"), "payload json");
            Ok(body.Contains("name=\"files[0]\"; filename=\"deadlock-report.png\"") && body.Contains("\u0089PNG\0ÿ\r\n--"), "png part");
        }
    }
}
