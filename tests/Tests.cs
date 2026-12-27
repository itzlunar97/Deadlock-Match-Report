using System;
using System.Collections.Generic;
using System.Drawing;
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
    /// DMR_PART runs only a part of it: made, macro and safety use hand-made data, saved the matches on this PC, and text looks for
    /// colliding text in those. "saved 2/3" is the second third of a part, for those two. No part depends on another, so many can run at once.
    /// </summary>
    static partial class Tests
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

        static int turn, turns = 1;
        /// <summary>Whether this run's share of a part has the i-th piece of it.</summary>
        static bool Turn(int i) { return i % turns == turn; }

        static int Main(string[] a)
        {
            Program.Demo = Environment.GetEnvironmentVariable("DMR_DEMO") == "1";     // anonymised images for the README
            string part = Environment.GetEnvironmentVariable("DMR_PART") ?? ""; if (part.Contains(" ")) { var q = part.Split(' ', '/'); part = q[0]; turn = int.Parse(q[1]) - 1; turns = int.Parse(q[2]); } bool made = part == "" || part == "made", macro = part == "" || part == "macro", safe = part == "" || part == "safety", kit = part == "" || part == "abilities", saves = part == "" || part == "saved", text = part == "" || part == "text";
            if (made) Handmade(a); if (macro) { Movement(); Coaching(); MacroPages(a.Length > 1 ? a[1] : null); Maps(); } if (safe) Safety(); if (kit) Abilities();
            if (saves || text) Saved(a, saves, text);
            Console.WriteLine("\n" + passed + " passed, " + failed + " failed");
            return failed == 0 ? 0 : 1;
        }

        static void Handmade(string[] a)
        {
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
            Shell(); Sidebar();
            Stories();
            Play();
            Events();
            GameUpdates();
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

        }

        static void Saved(string[] a, bool matches, bool text)
        {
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
                Ok(s.Unreadable == 0, "all match files readable"); if (matches && Turn(0)) { AddsUp(s.Matches.Values); RealMap(s); }
                int came = 0; if (matches && Turn(1)) foreach (int h in s.Matches.Values.Where(q => q.Brawl && s.Me(q) != null).Select(q => s.Me(q).Hero).Distinct().ToList()) using (var bmp = new System.Drawing.Bitmap(10, 10)) using (var g = System.Drawing.Graphics.FromImage(bmp)) { var c = new Canvas(g) { Texts = new List<KeyValuePair<string, System.Drawing.RectangleF>>() }; int hero = h; c.Overview(s, new OverviewState { Page = 1, Mode = "brawl", Hero = hero }, () => { }, q => { }); if (c.Texts.Any(q => q.Key.Contains("deaths come late"))) came++; Ok(c.Texts.Count > 40 && !c.Texts.Any(q => q.Key.Contains("Respawns are longest")), "Street Brawl on " + Assets.Hero(hero) + ": respawns start over each round, so late in the match isn't worst"); }
                if (matches && Turn(1)) Console.WriteLine("Hero pages where most deaths come late: " + came);
                var st = new SteamData(SteamData.FindRoot(), store); st.LoadNames(); int sn = st.Scan(true);
                Ok(sn == n && st.Matches.Count == 0 && st.Played.Count == 0, "background scan only stages its finds");
                st.Commit(); Ok(st.Matches.Count == n && st.Played.Count == s.Played.Count, "commit adds them");
                if (matches) foreach (var m in s.Matches.Values.OrderBy(x => x.Start).Where((x, i) => Turn(i)))
                {
                    Ok(m.Players.All(p => p.Score > 0 && p.Score <= 100), m.Id + " scores in range");
                    Ok(m.Players.All(p => p.Deaths.Count == p.D), m.Id + " death list matches scoreboard");
                    var me = s.Me(m) ?? m.Players[0];
                    Console.WriteLine("\n" + m.Id + " " + m.ModeName + " " + Assets.Hero(me.Hero) + " " + me.K + "/" + me.D + "/" + me.A + " impact " + me.Score.ToString("0"));
                    foreach (var i in Analysis.For(m, me)) Console.WriteLine("  " + (i.Good ? "+ " : "- ") + i.Title + ": " + i.Detail);
                    foreach (var p in m.Players) Ok(Analysis.For(m, p).Count > 0, m.Id + " says something about everyone");
                    var rounds = Story.Rounds(m); int dead = m.Players.Where(p => p.Team == me.Team).Sum(p => p.D), killed = m.Players.Where(p => p.Team != me.Team).Sum(p => p.D);
                    Ok(rounds.Count == m.Rounds.Count && rounds.All(q => q.A >= 0 && q.A <= q.B && q.B <= m.Dur) && rounds.Skip(1).Select((q, i) => q.A >= rounds[i].B).All(q => q), m.Id + " rounds are in order");
                    if (m.Brawl) { var mk = Story.Marks(m, me.Team); Ok(mk.Count(q => q.For) <= m.RoundWins(me.Team) && mk.Count(q => !q.For) <= m.RoundWins(1 - me.Team), m.Id + " no more objectives than rounds"); }
                    Ok(Story.Lead(m, me.Team).Last().Value == killed - dead, m.Id + " kill lead ends at the scoreboard difference");
                    Ok(Story.Fights(m, me).All(q => q.Mine + q.Theirs >= 3 && q.B >= q.A), m.Id + " fights");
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
                if (matches && a.Length > 1 && Turn(2))
                {
                    foreach (var mode in new[] { "all", "brawl", "standard" })
                    {
                        var hits = new List<Hit>(); string md = mode;
                        using (var b = Canvas.ToBitmap(1, c => c.Overview(s, new OverviewState { Mode = md }, () => { }, x => { }), hits)) { b.Save(Path.Combine(a[1], "overview-" + mode + ".png")); Ok(hits.Count(h => h.Click != null) > 0, "overview " + mode + " clickable"); }
                    }
                    for (int t = 1; t < Canvas.HomeNames.Length; t++) { int pg = t; using (var b = Canvas.ToBitmap(1, c => c.Overview(s, new OverviewState { Page = pg }, () => { }, x => { }), null)) b.Save(Path.Combine(a[1], "home" + t + ".png")); }
                    var big = s.Matches.Values.OrderByDescending(x => x.Players.Count).First(); var who = s.Me(big) ?? big.Players[0]; int k = 0;
                    foreach (var p in Look.Presets)
                    {
                        Theme.Apply(new Look { C = p.C, Corners = k % 3, Density = (k + 1) % 3, Font = Look.Fonts()[k % Look.Fonts().Count] }); k++;
                        using (var b = Canvas.ToBitmap(.8f, c => c.Report(s, big, who, null), null)) b.Save(Path.Combine(a[1], "theme-" + p.Name + ".png"));
                    }
                }
                if (matches) foreach (var m in s.Matches.Values.Take(3).Where((x, i) => Turn(i))) for (int t = 0; t < Canvas.TabNames.Length; t++)
                {
                    int tab = t; var hits = new List<Hit>(); var who = s.Me(m) ?? m.Players[0];
                    using (var b = Canvas.ToBitmap(1, c => { c.Still = true; return c.Report(s, m, who, null, tab, x => { }); }, hits))
                    { Ok(b.Height > 150 && hits.All(h => h.Click == null), "copied page has nothing to click"); if (a.Length > 1) b.Save(Path.Combine(a[1], "page" + t + ".png")); }
                }
                // no text runs into other text or off the page, in any font and size
                int turned = 0; if (text) foreach (string font in Look.Fonts()) for (int z = 0; z < 3; z++)
                {
                    if (!Turn(turned++)) continue;
                    Theme.Apply(new Look { Font = font, Size = z }); int bad = 0; string first = "";
                    Action<Func<Canvas, float>> look = draw => bad += Clashes(draw, ref first);
                    foreach (var m in s.Matches.Values.OrderByDescending(q => q.Dur).Take(8))
                    {
                        var who = s.Me(m) ?? m.Players[0]; look(c => c.Report(s, m, who, null));
                        for (int t = 0; t < Canvas.TabNames.Length; t++) { int tab = t; look(c => c.Report(s, m, who, q => { }, tab, q => { })); }
                    }
                    foreach (var q in HeroReport.Played(s, Canvas.Mine(s, new OverviewState())))
                    { int hero = q.Key; look(c => c.Overview(s, new OverviewState { Page = Canvas.HeroPageIndex, Hero = hero }, () => { }, v => { })); look(c => c.Overview(s, new OverviewState { Page = Canvas.HeroPageIndex, Hero = hero }, null, null)); }
                    for (int t = 0; t < Canvas.HomeNames.Length; t++) { int pg = t; look(c => c.Overview(s, new OverviewState { Page = pg }, () => { }, q => { })); }
                    var fk = Focus.Key; var newest = s.Matches.Values.OrderByDescending(q => q.Start).ToList(); if (newest.Count > 6)
                    {
                        Focus.Key = "deadobj"; Focus.Since = newest[6].Start.AddMinutes(-1); look(c => c.Overview(s, new OverviewState { Period = "session" }, () => { }, q => { })); look(c => c.Overview(s, new OverviewState { Page = Canvas.HeroPageIndex }, () => { }, q => { }));
                        Focus.Key = "nemesis"; foreach (var m in newest.Take(4)) { var who = s.Me(m) ?? m.Players[0]; look(c => { c.OpenHero = h => { }; return c.Report(s, m, who, q => { }, 0, q => { }); }); } Focus.Key = fk;
                    }
                    Ok(bad == 0, font + " size " + z + ": " + bad + " text overlaps, such as " + first);
                }
                if (!matches) return;
                foreach (var p in Look.Presets) { Theme.Apply(new Look { C = p.C }); Ok(Look.Contrast(Theme.Dim, Theme.Card) >= 7, p.Name + " small text contrast " + Look.Contrast(Theme.Dim, Theme.Card).ToString("0.0")); }
                Theme.Apply(new Look());
                // every section and column can be switched off without breaking the drawing
                foreach (var m in s.Matches.Values.Where((x, i) => Turn(i)))
                {
                    var l = new Look(); foreach (var q in Look.SectionKeys) l.Hidden.Add(q); foreach (var q in Look.ColumnKeys) l.NoCols.Add(q);
                    Theme.Apply(l); using (var b = Canvas.ToBitmap(1, c => c.Report(s, m, m.Players[0], null), null)) Ok(b.Height < 300, "all sections hidden, " + b.Height + " high");
                    l.Hidden.Clear(); using (var b = Canvas.ToBitmap(1, c => c.Report(s, m, m.Players[0], null), null)) Ok(b.Height > 500, "no columns");
                }
            }
            finally { Directory.Delete(store, true); }
        }

        static Match Made(long id, int mode, int day, int kills)
        {
            var m = new Match { Id = id, Mode = mode, MatchMode = 1, Dur = 600, Winner = 0, Start = new DateTime(2026, 1, day) };
            for (int i = 0; i < 4; i++) m.Players.Add(new Player { Slot = i + 1, Team = i / 2, Account = 100 + i, Hero = i + 1, Score = 50, K = i == 0 ? kills : 0 });
            return m;
        }
        /// <summary>Timeline, players and personal bests on hand-made matches, so they are checked without any saved ones.</summary>
        static void Stories()
        {
            var m = Made(1, 1, 1, 3); var me = m.Players[0]; Player ally = m.Players[1], e1 = m.Players[2], e2 = m.Players[3];
            Action<Player, int, int, float> die = (p, t, by, x) => p.Deaths.Add(new Death { T = t, Killer = by, Dur = 10, X = x });
            die(e1, 100, 1, 0); die(e2, 110, 1, 500); die(ally, 124, 3, 900);           // a chain: each within 15 s of the one before
            die(me, 300, 3, 0); die(ally, 305, 4, 100); die(e1, 310, 1, 9000);          // the third death is far away
            m.Objectives.Add(new Objective { T = 130, Id = 5, Team = 1 }); m.Objectives.Add(new Objective { T = 1, Id = 6, Team = 0 }); m.MidBosses.Add(new MidBoss { T = 400, Team = 1 });
            var f = Story.Fights(m, me);
            Ok(f.Count == 1 && f[0].Mine == 2 && f[0].Theirs == 1 && f[0].MyKills == 2 && !f[0].Died && f[0].Then == "Took a Walker", "one fight on the big map, with the walker it led to");
            m.Mode = 4; f = Story.Fights(m, me); Ok(f.Count == 2 && f[1].DiedFirst && f[1].Net == -1 && f[1].Then == "", "in Street Brawl distance doesn't split a fight");
            Ok(Story.Fights(m, e1)[0].Net == -1 && Story.Fights(m, e1)[0].DiedFirst, "the same fight from the other side");
            var marks = Story.Marks(m, 0); Ok(marks.Count == 2 && marks[0].For && !marks[1].For && marks[1].Name == "Mid boss", "objectives never in play are left out, and the mid boss goes to who claimed it");
            Ok(Story.Lead(m, 0).Select(k => k.Value).SequenceEqual(new[] { 0, 1, 2, 1, 0, -1, 0 }), "kill lead");
            m.Rounds.Add(new Round { Dur = 200, Winner = 0 }); m.Rounds.Add(new Round { Dur = 150, Winner = 1 }); m.Rounds.Add(new Round { Dur = 100, Winner = 0 });
            m.Objectives.Add(new Objective { T = 460, Id = 1, Team = 0 });
            var r = Story.Rounds(m); Ok(r.Count == 3 && r[2].A == 500 && r[2].B == 600 && r[1].B == 460 && r[1].A == 310 && r[0].B == 255 && r[0].A == 55, "rounds end when an objective falls, or after a break as long as the others");
            m.Objectives.Add(new Objective { T = 463, Id = 1, Team = 1 }); marks = Story.Marks(m, 0); Ok(marks.Count(k => k.T == 460 && !k.For) == 1 && marks.All(k => k.T != 463), "the arena reset after a round is not an objective taken");

            string dir = Path.Combine(Path.GetTempPath(), "dmr-story-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); bool demo = Program.Demo; Program.Demo = false;
            try
            {
                var s = new SteamData(null, dir) { MyAccounts = new List<long> { 100 } }; s.Names[101] = "Pal"; int[] kills = { 3, 5, 5, 2, 4, 5, 9 };
                s.Matches[1] = m; for (int i = 1; i < 7; i++) { var x = Made(i + 1, 4, i + 1, kills[i]); if (i == 6) x.Players[1].Account = 999; x.Players[2].Deaths.Add(new Death { T = 50, Killer = 1, Dur = 5 }); s.Matches[i + 1] = x; }
                var ms = s.Matches.Values.OrderBy(x => x.Start).ToList(); m.Rounds.Clear();
                var mates = People.Mates(s, ms); Ok(mates.Count == 2 && mates[0].Name == "Pal" && mates[0].Games == 6 && mates[0].W == 6 && mates[1].Name == null && mates[1].Games == 1, "friends are counted, strangers are not named");
                Program.Demo = true; Ok(People.Mates(s, ms)[0].Name == "Friend 1", "demo hides friends' names"); Program.Demo = false;
                var foe = People.Foes(s, ms).First(v => v.Hero == 3); Ok(foe.Games == 7 && foe.Kills == 8 && foe.Deaths == 1 && foe.W == 7, "record against an enemy hero");
                var most = Records.All(s, ms).First(b => b.Label == "Most kills"); Ok(most.Value == 9 && most.Was == 5 && most.M == ms[6], "personal best and what it beat");
                Ok(Records.All(s, ms.Take(6).ToList()).First(b => b.Label == "Most kills").M == ms[1], "a tie keeps the earlier match");
                Ok(Records.Set(s, ms[4]).Count == 0 && Records.Set(s, ms[6]).Any(b => b.Label == "Most kills") && !Records.Set(s, ms[5]).Any(b => b.Label == "Most kills"), "records need five earlier matches and a better number");
                Ok(Records.All(s, ms).All(b => b.Label != "Most last hits"), "no farm records in Street Brawl");
                string text = Discord.Summary(s, ms[6], s.Me(ms[6])); Ok(text.Contains("best KDA ratio (") && text.Contains("most kills (9)") && !Discord.Summary(s, ms[6], ms[6].Players[1]).Contains("personal best"), "bests in the Discord text, for you only");
                foreach (int page in new[] { 0, 1, 2, 3 }) { int k = page; using (var b = Canvas.ToBitmap(1, c => c.Overview(s, new OverviewState { Page = k }, () => { }, q => { }), null)) Ok(b.Height > 300, "home page " + k + " from few matches"); }
                using (var b = Canvas.ToBitmap(1, c => c.Report(s, ms[6], s.Me(ms[6]), q => { }, Canvas.TimelineTab, q => { }), null)) Ok(b.Height > 300, "timeline with no fights");
                ms[6].Players[2].Deaths.Clear(); using (var b = Canvas.ToBitmap(1, c => c.Report(s, ms[6], s.Me(ms[6]), q => { }, Canvas.TimelineTab, q => { }), null)) Ok(b.Height > 200, "timeline with no deaths");
                var hits = new List<Hit>(); int opened = 0; using (Canvas.ToBitmap(1, c => c.Overview(s, new OverviewState { Page = 3 }, () => { }, q => opened++), hits)) { hits.Last(h => h.Click != null).Click(); Ok(opened == 1, "clicking a best opens its match"); }
                hits.Clear(); using (Canvas.ToBitmap(1, c => c.Overview(s, new OverviewState { Page = 3 }, null, null), hits)) Ok(hits.All(h => h.Click == null), "the shared bests page has nothing to click");
                HeroPages(s, ms);
                Work(s);
                for (int i = 0; i < 2000; i++) { var x = Made(1000 + i, 4, 1 + i % 28, 1 + i % 9); s.Matches[x.Id] = x; }
                var w = System.Diagnostics.Stopwatch.StartNew(); Records.Set(s, s.Matches[2999]); Console.WriteLine("Personal bests over 2,000 matches: " + w.ElapsedMilliseconds + " ms"); Ok(w.ElapsedMilliseconds < 1000, "personal bests stay quick with many matches");
                w.Restart(); var lots = HeroReport.For(s, Canvas.Mine(s, new OverviewState()), 1); Console.WriteLine("Hero report over 2,000 matches: " + w.ElapsedMilliseconds + " ms"); Ok(lots.Games > 1900 && w.ElapsedMilliseconds < 3000, "hero report stays quick with many matches");
            }
            finally { Program.Demo = demo; Directory.Delete(dir, true); }
        }

        static void Stat(Player p, int field, long v) { if (p.Snaps.Count == 0) p.Snaps.Add(new Snap { T = 600 }); p.Snaps[0].V[field] = v; }
        /// <summary>The hero page's judgements: against the lobby, against others on the hero, and how it counts patterns.</summary>
        static void HeroPages(SteamData s, List<Match> few)
        {
            // hero 1 is "me", dealing 1,000 where the lobby deals 3,000; other people on hero 1 deal the same
            Func<int, bool, bool, List<Match>> make = (n, othersToo, win) => Enumerable.Range(0, n).Select(i =>
            {
                var m = Made(500 + i, 4, i + 1, 2); m.Winner = win || i % 2 == 0 ? 0 : 1;
                foreach (var p in m.Players) { Stat(p, St.Damage, 3000); Stat(p, St.Boss, 1000); p.K = 2; }
                Stat(m.Players[0], St.Damage, 1000); if (othersToo) { m.Players[3].Hero = 1; Stat(m.Players[3], St.Damage, 1000); }
                Stat(m.Players[0], St.Boss, m.Winner == 0 ? 4000 : 1000);
                return m;
            }).ToList();
            var r = HeroReport.For(s, make(6, false, false), 1); var dmg = r.Stats.First(x => x.Name.StartsWith("Hero damage")); var boss = r.Stats.First(x => x.Name.StartsWith("Objective"));
            Ok(r.Games == 6 && r.W == 3 && r.L == 3 && r.Others == 0, "hero record");
            Ok(Math.Abs(dmg.Mine - 100) < .01 && Math.Abs(dmg.Lobby - 300) < .01 && dmg.Verdict == -1 && dmg.Theirs < 0, "low damage is something to work on");
            Ok(boss.Verdict == 1 && Math.Abs(boss.Wins - 400) < .01 && Math.Abs(boss.Losses - 100) < .01, "averages in wins and in losses");
            Ok(r.Lines.Any(l => l.Label == "Weakest at" && l.Text.StartsWith("Hero damage: 100 a minute")) && r.Lines.Any(l => l.Label == "Wins vs losses" && l.Text.Contains("objective damage")), "the summary names the weakest number and what differs in losses");
            Ok(r.Habits.Any(h => h.Key == "damage" && !h.Good && h.Games == 6 && h.Of == 6 && h.W == 3 && h.L == 3), "a mistake in every game is counted once per game");
            var norm = HeroReport.For(s, make(6, true, false), 1); dmg = norm.Stats.First(x => x.Name.StartsWith("Hero damage"));
            Ok(norm.Others == 6 && dmg.Verdict == 2 && norm.Lines.Any(l => l.Label == "Don't worry about") && !norm.Lines.Any(l => l.Label == "Fix first" && l.Text.StartsWith("Low hero damage")), "low damage that others on the hero share is not blamed on the player");
            var part = make(6, true, false); foreach (var m in part) { Stat(m.Players[0], St.Damage, 300); m.Players[3].Snaps[0].V[St.Damage] = 1500; }
            var pr = HeroReport.For(s, part, 1); Ok(pr.Stats.First(x => x.Name.StartsWith("Hero damage")).Verdict == -1 && pr.PartHero("damage") != null && pr.PartHero("kp") == null, "a weakness partly down to the hero says so");
            var two = HeroReport.For(s, make(2, false, true), 1); Ok(two.Stats.All(x => x.Verdict == -2) && two.Lines.Count == 2 && two.Lines[1].Label == "Read with care", "two games are not judged");
            var mixed = make(6, false, true); foreach (var m in mixed.Take(2)) { m.Mode = 1; m.Dur = 900; m.Players[0].Net = 1000; foreach (var p in m.Players.Skip(1)) p.Net = 9000; }
            var std = HeroReport.For(s, mixed, 1).Habits.First(h => h.Key == "souls"); Ok(std.Games == 2 && std.Of == 2 && std.Where == "Standard games" && std.OtherW == 0, "farm patterns are counted against Standard games only");
            Ok(HeroReport.For(s, mixed, 1).Stats.All(x => !x.Name.StartsWith("Souls")) && HeroReport.For(s, mixed.Take(2).ToList(), 1).Stats.Any(x => x.Name.StartsWith("Souls")), "income is only shown for Standard games");
            foreach (string k in new[] { "damage", "kp", "deaths", "nemesis", "burst", "objectives", "antiheal", "lane", "creeps", "camps", "souls", "deathloss", "alone", "deadobj", "quiet", "resist", "points" })
                Ok(HeroReport.Advice(k, false).All(t => t.Length > 10) && Canvas.Label(k, false) != k, k + " is explained with something to try");
            var st = new OverviewState(); var hits = new List<Hit>(); int redraws = 0;
            using (Canvas.ToBitmap(1, c => c.Overview(s, st, () => redraws++, q => { }), hits)) { }
            hits.First(h => h.Tip != null && h.Tip.EndsWith("Click for a full breakdown")).Click(); Ok(redraws == 1 && st.Page == Canvas.HeroPageIndex && st.Hero == s.Me(few[0]).Hero, "clicking a hero on the overview opens its page");
            using (Canvas.ToBitmap(1, c => c.Overview(s, st, null, null), hits)) Ok(hits.All(h => h.Click == null), "the shared hero picture has nothing to click");
            Ok(Discord.OverviewSummary(s, st).Contains("**Results:**"), "hero page as text");
        }

        /// <summary>The focus, sessions, time filters and a match against your usual.</summary>
        static void Work(SteamData real)
        {
            string key = Focus.Key; var since = Focus.Since; var saved = Focus.Changed; int saves = 0; var s = new SteamData(null, real.Store) { MyAccounts = new List<long> { 100 } }; var now = DateTime.Now;
            try
            {
                // ten matches: five in one sitting an hour ago, two on the day before, three last month; the player's damage is low in every other one
                double[] hoursAgo = { 1, 1.5, 2, 2.5, 3, 26, 27, 900, 901, 902 };
                for (int i = 0; i < 10; i++)
                {
                    var m = Made(i + 1, i == 1 ? 1 : 4, 1, 2); m.Start = now.AddHours(-hoursAgo[i]); m.Winner = i % 2;
                    foreach (var p in m.Players) { Stat(p, St.Damage, 3000); p.K = 2; } if (i % 2 == 0) Stat(m.Players[0], St.Damage, 600); m.Players[0].Score = i % 2 == 0 ? 40 : 60; s.Matches[m.Id] = m;
                }
                var all = Canvas.Mine(s, new OverviewState());
                var x = Session.For(s, all); Ok(x.Ms.Count == 5 && x.W == 3 && x.L == 2 && x.Earlier == 5 && x.Best.Id == 2 && x.Length.TotalMinutes > 49 && x.Length.TotalMinutes < 51, "a session is a run of matches without a long break, and its time leaves the breaks out");
                Ok(Canvas.Mine(s, new OverviewState { Period = "session" }).Count == 5 && Canvas.Mine(s, new OverviewState { Period = "7" }).Count == 7 && Canvas.Mine(s, new OverviewState { Period = "30" }).Count == 7 && Canvas.Mine(s, new OverviewState { Period = "7", Mode = "standard" }).Count == 1, "time and mode filters");
                using (var bmp = new System.Drawing.Bitmap(10, 10)) using (var g = System.Drawing.Graphics.FromImage(bmp)) { var c = new Canvas(g) { Texts = new List<KeyValuePair<string, System.Drawing.RectangleF>>() }; c.Overview(s, new OverviewState { Period = "session" }, () => { }, q => { }); Ok(c.Texts.Any(q => q.Key == "All modes  5"), "mode buttons count only the chosen time"); }
                foreach (var m in s.Matches.Values) m.Start = m.Start.AddDays(-60); Ok(Canvas.Mine(s, new OverviewState { Period = "7" }).Count == 10, "a filter that leaves nothing is ignored"); foreach (var m in s.Matches.Values) m.Start = m.Start.AddDays(60);
                Ok(Discord.OverviewSummary(s, new OverviewState { Period = "session" }).Contains("in one session on") && Discord.OverviewSummary(s, new OverviewState { Period = "7" }).Contains("last 7 days") && !Discord.OverviewSummary(s, new OverviewState()).Contains("session"), "the text says which matches it covers");

                Focus.Changed = () => saves++; Focus.Set("damage"); Ok(saves == 1 && Focus.Results(s, false).Count == 0 && Focus.Results(s, true).Count == 10, "a new focus starts from now");
                Focus.Since = now.AddHours(-2.75); var after = Focus.Results(s, false); var before = Focus.Results(s, true);
                Ok(after.Count == 4 && after.Count(r => r.CameUp) == 2 && after[0].CameUp && !after[1].CameUp && before.Count == 6 && before.Count(r => r.CameUp) == 3, "the focus is checked in every match since it was chosen");
                Focus.Key = "lane"; Ok(Focus.Results(s, false).Count == 1 && Focus.Of(s, s.Matches[1]) == null, "a lane focus only counts Standard matches"); Focus.Key = "damage";
                string code = Focus.Encode(); Focus.Key = ""; Focus.Decode(code); Ok(Focus.Key == "damage" && Math.Abs((Focus.Since - now.AddHours(-2.75)).TotalSeconds) < 1, "the focus is remembered");
                foreach (string bad in new[] { "", "damage", "damage|x", "damage|-5", "nonsense|638000000000000000", "a|b|c", null }) { Focus.Decode(bad); Ok(Focus.Key == "", "a damaged focus setting is ignored: " + bad); }

                var hits = new List<Hit>(); int redraws = 0; Action home = () => { using (Canvas.ToBitmap(1, c => c.Overview(s, new OverviewState(), () => redraws++, q => { }), hits)) { } };
                home(); hits.First(h => h.Tip != null && h.Tip.StartsWith(HeroReport.Advice("damage", false)[0]) && h.Click != null).Click(); Ok(Focus.Key == "damage" && redraws == 1, "a mistake can be picked from the home page");
                Focus.Since = now.AddHours(-2.75); home(); Ok(hits.Count(h => h.Tip != null && h.Tip.EndsWith("avoided")) == 2, "the focus card marks each match"); hits.First(h => h.Tip != null && h.Tip.StartsWith("Clears this focus")).Click(); Ok(Focus.Key == "", "a focus can be cleared");
                Focus.Set("damage"); using (Canvas.ToBitmap(1, c => c.Overview(s, new OverviewState(), null, null), hits)) Ok(hits.All(h => h.Click == null && (h.Tip == null || !h.Tip.Contains("focus"))), "a shared overview keeps your focus to yourself");

                int n; var us = HeroReport.Against(s, s.Matches[1], out n); var dmg = us.First(z => z.Name.StartsWith("Hero damage")); Ok(n == 8 && us[0].Name == "Impact" && dmg.Verdict == -1 && Math.Abs(dmg.Mine - 60) < .01 && Math.Abs(dmg.Lobby - 180) < .01, "a match against your usual, in the same mode");
                Ok(HeroReport.Against(s, s.Matches[2], out n) == null && n == 0, "no comparison without three other games"); int opened = 0;
                using (Canvas.ToBitmap(1, c => { c.OpenHero = h => opened = h; return c.Report(s, s.Matches[1], s.Matches[1].Players[0], q => { }, 0, q => { }); }, hits)) { } hits.Where(h => h.Click != null).ToList().ForEach(h => { if (h.R.Width < 220 && h.R.Height == 24) h.Click(); }); Ok(opened == 1, "the match page leads to the hero page");
            }
            finally { Focus.Key = key; Focus.Since = since; Focus.Changed = saved; }
        }

        /// <summary>Settings and match files: safe writes, a damaged file, removing and restoring, and search.</summary>
        static void Files()
        {
            string dir = Path.Combine(Path.GetTempPath(), "dmr-files-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); bool demo = Program.Demo; Program.Demo = false; string log = ErrorLog.Dir; ErrorLog.Dir = dir;
            try
            {
                var set = new Settings(dir) { SkipTag = "v9.9.9", Updates = 2, Goal = "kp|638000000000000000", Leavers = true, Compare = 2, Auto = "1|2|3|4,5", Webhook = "https://discord.com/api/webhooks/1/abc" }; bool failed = false; set.Failed = () => failed = true;
                set.Save(); set.OnlineOk = true; set.Save(); var back = new Settings(dir);
                Ok(!failed && back.SkipTag == "v9.9.9" && back.Goal == set.Goal && back.Updates == 2 && back.OnlineOk && back.Leavers && back.Compare == 2 && back.Auto == "1|2|3|4,5" && back.Webhook == set.Webhook, "settings round trip");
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
                // a long list is read on several cores and must give the same result; damaged ones must fail in a way the app handles
                var many = Directory.GetFiles(saved, "*.meta").Take(14).ToList();
                if (many.Count > 9)
                {
                    string wide = Path.Combine(dir, "wide"); Directory.CreateDirectory(wide); foreach (var f in many) File.Copy(f, Path.Combine(wide, Path.GetFileName(f))); File.WriteAllBytes(Path.Combine(wide, Path.GetFileName(many[3])), good.Take(700).ToArray());
                    var fast = new SteamData(null, wide); Ok(fast.Scan(true) == many.Count - 1 && fast.Matches.Count == 0 && fast.Unreadable == 1, "reading many files at once"); fast.Commit(); Ok(fast.Scan() == 0 && fast.Matches.Values.All(q => q.Players.All(p2 => p2.Score > 0)), "each is scored and read once");
                    var rnd = new Random(7); var plain = Decompress.Auto(good); int odd = 0, fine = 0;
                    for (int i = 0; i < 1500; i++) { var d = (byte[])plain.Clone(); for (int k = 0; k < 3; k++) d[rnd.Next(i % 2 == 0 ? 400 : d.Length)] = (byte)rnd.Next(256); try { Match.Parse(d); fine++; } catch (InvalidDataException) { } catch (Exception e) { odd++; Console.WriteLine(e); } }
                    Ok(odd == 0 && fine > 50, "damaged match data is refused cleanly (" + odd + " unexpected errors, " + fine + " still readable)");
                }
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

        static string Hex(Look l) { return Look.Hex(l.C[2]) + " " + l.Size; }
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
            // the text size used to be saved under the same name as the text color
            Ok(Look.Decode("DMR1;text=2").Size == 2 && Look.Decode("DMR1;text=EDEFF3").Size == 1 && Hex(Look.Decode("DMR1;text=EDEFF3;size=0")) == "EDEFF3 0" && Hex(Look.Decode("DMR1;text=EDEFF3;text=0")) == "EDEFF3 0", "text size and text color don't get mixed up");
            for (int i = 0; i < 3; i++) { x.Size = i; Ok(Look.Decode(x.Encode()).Size == i && Look.Decode(x.Encode()).C[2] == x.C[2], "text size " + i + " survives"); }
            Ok(Look.Sized("DMR1;text=1") && Look.Sized("DMR1;size=1") && !Look.Sized("DMR1;text=EDEFF3") && !Look.Sized("DMR1;bg=000000"), "a code from before 1.3 has no text size");
            Ok(string.Join(",", Look.Decode("DMR1;order=tips,summary,foes,mates,impact,build,chart").Order.ToArray()) == "highlights,tips,macro,summary,everyone,foes,mates,impact,build,chart,abilities", "a section that is new goes behind the one it belongs to: " + string.Join(",", Look.Decode("DMR1;order=tips,summary,foes,mates,impact,build,chart").Order.ToArray()));
            foreach (var bad in new[] { null, "", "hello", "dmr1;bg=000000" }) Ok(Look.Decode(bad) == null, "rejects non-code");
            Ok(Look.Decode("DMR1;bg=zzz;density=9;order=chart,chart,nope;hide=x;font=Nope;;=;a").Encode() == Look.Decode("DMR1;order=chart").Encode(), "damaged code keeps defaults");
            Ok(Look.Decode("DMR1;order=chart").Order.Count == Look.SectionKeys.Length, "missing sections are added back");
            // people who never chose a look get the new one; everyone else keeps theirs
            string carbon = "DMR1;bg=0A0B0E;panel=14161B;text=EDEFF3;muted=9097A6;accent=4CC2FF;compare=FF9F5A;win=3FD486;loss=FF5F6B;award=F6C453;density=1;corners=1;font=Bahnschrift;text=1";
            Ok(Look.OldDefault(carbon), "the untouched old look is recognised"); Ok(!Look.OldDefault(carbon.Replace("accent=4CC2FF", "accent=E6E6E6")), "a changed color counts as a choice");
            Ok(!Look.OldDefault(carbon.Replace("Bahnschrift", "Georgia")), "a changed font counts as a choice"); Ok(!Look.OldDefault(new Look { C = (Color[])Look.Presets.First(p => p.Name == "Carbon").C.Clone(), Font = "Bahnschrift" }.Encode()), "choosing Carbon again sticks"); Ok(!Look.OldDefault(null) && !Look.OldDefault("x"), "no saved look");
        }

        /// <summary>Art and font that come with the app, and the list of matches.</summary>
        static void Shell()
        {
            // heroes Valve hasn't released have no art; the page then goes without
            var drawn = Assets.HeroIds.Where(i => "cwl".Any(k => Assets.Portrait(i, k) != null)).ToList(); Ok(drawn.Count >= 44, "portraits for the heroes in the game: " + drawn.Count);
            foreach (int id in drawn)
                foreach (char mood in "cwl")
                {
                    var b = Assets.Portrait(id, mood) as Bitmap; Ok(b != null, Assets.Hero(id) + " portrait " + mood); if (b == null) continue;
                    Ok(b.GetPixel(0, b.Height / 2).A == 0 && b.GetPixel(b.Width - 1, b.Height / 2).A == 0 && b.GetPixel(b.Width / 2, b.Height * 2 / 3).A > 200, Assets.Hero(id) + " portrait " + mood + " fades at the sides and is solid in the middle");
                }
            Ok(Assets.Portrait(987654, 'c') == null, "unknown hero has no portrait"); Ok(Ui.Font(10).Name == Look.DefaultFont, "the app's own font loads: " + Ui.Font(10).Name);
            using (var tip = new System.Windows.Forms.ToolTip()) using (var l = new MatchList(m => null, tip) { Size = new Size(280, 400) })
            {
                var rows = Enumerable.Range(0, 9).Select(i => new Match { Id = i + 1, Start = DateTime.Today.AddHours(12 - i * 11) }).ToList(); l.Rows = rows; int full = l.Total, days = rows.Select(m => m.Start.Date).Distinct().Count();
                Ok(full > rows.Count * 40 + days * 20, "list has a row per match and a heading per day"); l.Slim = true; Ok(l.Total < full, "slim list is shorter"); l.Slim = false; Ok(l.Total == full, "and back");
                Match got = null; l.Picked = m => got = m; l.On = rows[3]; Ok(got == null && l.On == rows[3], "marking a match doesn't open it"); l.Rows = new List<Match>(); Ok(l.Total < 40, "empty list");
            }
            // the sidebar in windows of every height, from the smallest one with the sidebar on the right (400)
            foreach (bool slim in new[] { false, true })
            {
                bool shown; int n = Canvas.HomeNames.Length, least = int.MaxValue; Func<int, int> free = room => { int step = MainForm.Rows(room, n, slim, out shown); return step < 32 || step > 40 ? -1 : room - 68 - n * step - (slim ? 0 : shown ? 80 : 44); };
                for (int room = 400; room < 1500; room++) { least = Math.Min(least, free(room)); if (room >= 600 && (MainForm.Rows(room, n, slim, out shown) != 40 || shown == slim)) least = -1; }
                Ok(least >= (slim ? 2 * 56 : 28 + 66), "there is room for matches below the pages in every window, and nothing moves in a normal one: " + least + (slim ? " slim" : ""));
            }
        }

        /// <summary>The sidebar and the matches in it turn slim and full together, however the window came to its width. The window is never shown.</summary>
        static void Sidebar()
        {
            if (System.Windows.Forms.Screen.PrimaryScreen.WorkingArea.Width < 1400) return;      // Windows doesn't let a window grow past the screen
            string dir = Path.Combine(Path.GetTempPath(), "dmr-window-" + Guid.NewGuid().ToString("N")); bool demo = Program.Demo, count = Uneven.Count; int state = Everyone.State; Action a = Uneven.Changed, b = Everyone.Changed, c = Focus.Changed; string key = Focus.Key; var since = Focus.Since; var look = Theme.Look; float dpi = Ui.Dpi; Program.Demo = true;
            try
            {
                using (var f = new MainForm(dir, "0,0,900,700,0"))
                {
                    var saw = new List<string>(); Action note = () => saw.Add(f.SideSlim == null ? "mixed" : f.SideSlim.Value ? "slim" : "full"); Action<int, int> to = (w, h) => { f.Size = new Size(w, h); note(); };
                    note(); to(1300, 700); to(900, 700); to(1300, 900); to(900, 600); Same(saw, "slim full slim full slim", "sidebar while the window gets wider, narrower, larger and smaller");
                    foreach (int w in new[] { 1060, 1300, 1380 }) { saw.Clear(); to(w, 800); f.ShowCustom(true); bool agree = f.SideSlim != null; f.ShowCustom(false); note(); Same(saw, "full full", "sidebar after the panel for the look was open, in a window of " + w); Ok(agree && f.Width == w, "and while it is open"); }
                    saw.Clear(); to(900, 700); f.ShowCustom(true); note(); f.ShowCustom(false); note(); Same(saw, "slim slim slim", "a narrow window keeps the slim one");
                    // its button: for now in a narrow window, for good in a wide one
                    Func<System.Windows.Forms.Control, IEnumerable<System.Windows.Forms.Control>> all = null; all = c1 => c1.Controls.Cast<System.Windows.Forms.Control>().SelectMany(q => new[] { q }.Concat(all(q)));
                    var burger = all(f).First(q => q.Text == "Full sidebar"); Action press = () => { burger.AccessibilityObject.DoDefaultAction(); note(); };
                    saw.Clear(); press(); f.ShowCustom(true); note(); f.ShowCustom(false); note(); to(1300, 700); to(900, 700); Same(saw, "full full full full slim", "the full one, opened by hand in a narrow window, stays while the panel comes and goes");
                    saw.Clear(); to(1300, 700); press(); to(900, 700); to(1300, 700); press(); Same(saw, "full slim slim slim full", "and what was picked in a wide window counts there");
                    // a maximized window can't make room for the panel
                    saw.Clear(); f.WindowState = System.Windows.Forms.FormWindowState.Maximized; f.ShowCustom(true); note(); f.ShowCustom(false); note(); Same(saw, "slim full", "the panel takes the room of the sidebar where the window can't grow, and gives it back");
                }
                using (var f = new MainForm(dir, "0,0,1300,900,0")) { Ok(f.SideSlim == false, "a full sidebar in a window that starts wide"); f.Size = new Size(900, 900); Ok(f.SideSlim == true, "and a slim one once it is narrow"); }
            }
            finally { Program.Demo = demo; Uneven.Count = count; Everyone.State = state; Uneven.Changed = a; Everyone.Changed = b; Focus.Changed = c; Focus.Key = key; Focus.Since = since; Everyone.Load(null); Theme.Apply(look); Ui.Dpi = dpi; Disk(() => { Directory.Delete(dir, true); return 0; }); }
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
            int again; Ok(Discord.Send("http://localhost:48123/api", "line \"1\"\n– @everyone", new byte[] { 137, 80, 78, 71, 0, 255 }, out again) == null, "a post arrives");
            t.Join(); l.Stop();
            Ok(type.StartsWith("multipart/form-data; boundary="), "multipart type");
            Ok(body.Contains("{\"content\":\"line \\\"1\\\"\\u000a\\u2013 @everyone\",\"allowed_mentions\":{\"parse\":[]}}"), "payload json");
            Ok(body.Contains("name=\"files[0]\"; filename=\"deadlock-report.png\"") && body.Contains("\u0089PNG\0ÿ\r\n--"), "png part");
        }
    }
}
