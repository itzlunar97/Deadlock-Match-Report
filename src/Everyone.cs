using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace DeadlockReport
{
    /// <summary>
    /// How everyone on one hero did in one mode over the last 30 days, a result for each player in each match. Marks has nine values for every
    /// number: the ones that 1, 5, 10, 25, 50, 75, 90, 95 and 99 in 100 of those results stay under.
    /// </summary>
    class Crowd { public int Hero; public bool Brawl; public DateTime At; public readonly Dictionary<string, double[]> Marks = new Dictionary<string, double[]>(); }

    /// <summary>A number the match site has for everyone. Plain ones are neither good nor bad, and Farm ones only mean something in Standard.</summary>
    class Measure { public string Site, Name, Word; public bool Farm, Plain; public Func<Match, Player, double> V; public Func<double, string> Fmt; }

    /// <summary>One of those numbers for the player: Mine is the middle of their matches, Beat how many in 100 it was better than, on average.</summary>
    class Standing { public Measure What; public double Mine, Beat; public double[] Marks; }

    /// <summary>
    /// The player against everyone on the same hero. The numbers come from deadlock-api.com, a community site, and only once the player said
    /// yes: a request has the hero and the mode in it and nothing else. Answers are kept for a week.
    /// </summary>
    static class Everyone
    {
        /// <summary>0: the player hasn't been asked, 1: on, 2: they said no.</summary>
        public static int State;
        /// <summary>Set by the window to save the answer.</summary>
        public static Action Changed;
        public static void Set(int state) { State = state; if (Changed != null) Changed(); }
        /// <summary>What a page would like to show and doesn't have, or has only from a while ago. The window asks the site for it.</summary>
        public static string Want;
        /// <summary>What the page that was drawn last is about, if it has the comparison on it.</summary>
        public static string Shown;
        /// <summary>More than the answer could need; a hero's is about 7 KB.</summary>
        public const int Most = 256 << 10;
        public const string Terms = "The app can ask deadlock-api.com, a community site not run by Valve, how everyone did on your heroes in the last 30 days. It sends the hero and the mode and nothing about you, though like any website it sees your IP address.";

        static readonly int[] parts = { 1, 5, 10, 25, 50, 75, 90, 95, 99 };
        static readonly Dictionary<string, Crowd> kept = new Dictionary<string, Crowd>(); static readonly Dictionary<string, DateTime> failed = new Dictionary<string, DateTime>(); static string file;

        /// <summary>The whole match, because the site counts that way. Everywhere else the breaks of Street Brawl are left out, see Match.Play.</summary>
        static double Mins(Match m) { return Math.Max(1, m.Dur) / 60.0; }
        public const string Breaks = "The site counts the breaks between rounds too, so what's per minute is lower here than elsewhere in the app.";
        static Measure M(string site, string name, string word, Func<double, string> fmt, Func<Match, Player, double> v) { return new Measure { Site = site, Name = name, Word = word, Fmt = fmt, V = v }; }
        /// <summary>
        /// The numbers in the order they matter. All are ratios or per minute: totals such as deaths and last hits grow with the length of the
        /// match, and would tell a player in a long match that they did worse than they did.
        /// </summary>
        public static readonly Measure[] All = Build();
        static Measure[] Build()
        {
            var l = new[]
            {
                M("player_damage_per_min", "Damage / min", "damage", Analysis.N, (m, p) => p.Cur(St.Damage) / Mins(m)),
                M("kda", "K/D/A ratio", "K/D/A ratio", v => v.ToString("0.0"), (m, p) => (p.K + p.A) / (double)Math.Max(1, p.D)),
                M("boss_damage_per_min", "Objective damage / min", "objective damage", Analysis.N, (m, p) => p.Cur(St.Boss) / Mins(m)),
                M("net_worth_per_min", "Souls / min", "souls", Analysis.N, (m, p) => p.Net / Mins(m)),
                M("crit_shot_rate", "Headshots", "headshots", Analysis.Pct, (m, p) => p.Cur(St.HeroHit) < 20 ? -1 : p.Cur(St.Crit) / (double)p.Cur(St.HeroHit)),
                M("accuracy", "Accuracy", "accuracy", Analysis.Pct, (m, p) => Analysis.Accuracy(p)),
                M("player_healing_per_min", "Healing / min", "healing", Analysis.N, (m, p) => p.Cur(St.Healing) / Mins(m))
            };
            l[3].Farm = true; l[6].Plain = true; return l;
        }

        // ---- what is known ----
        public static string Key(int hero, bool brawl) { return hero.ToString(CultureInfo.InvariantCulture) + (brawl ? "|brawl" : "|standard"); }
        /// <summary>The site has the two modes people play; anything else has nobody to compare with.</summary>
        public static bool Has(Match m) { return m.Brawl || m.Mode == 1; }
        /// <summary>The numbers for a hero, or null. When they are missing or old, the window is told to get them.</summary>
        public static Crowd For(int hero, bool brawl)
        {
            var c = Known(hero, brawl); if (State != 1) return null; string k = Key(hero, brawl); var now = DateTime.UtcNow; DateTime t;
            bool old = c == null || c.At > now.AddDays(1) || (now - c.At).TotalDays > (c.Marks.Count == 0 ? 1 : 7); if (old && !(failed.TryGetValue(k, out t) && (now - t).TotalHours < 1)) Want = k; return c;
        }
        /// <summary>The same without asking for anything.</summary>
        public static Crowd Known(int hero, bool brawl) { Crowd c; return State == 1 && kept.TryGetValue(Key(hero, brawl), out c) ? c : null; }
        /// <summary>True while the site has let the app down for this hero in the last hour.</summary>
        public static bool Silent(int hero, bool brawl) { return failed.ContainsKey(Key(hero, brawl)); }
        /// <summary>Takes the site's answer, or null when there was none, and saves it.</summary>
        public static void Answer(string key, Crowd c)
        {
            if (c == null) { failed[key] = DateTime.UtcNow; return; } failed.Remove(key); kept[key] = c; if (file == null) return;
            try { SteamData.WriteSafely(file, Encoding.UTF8.GetBytes(string.Join("\r\n", kept.Values.Select(Line).ToArray()) + "\r\n")); } catch (IOException e) { ErrorLog.Add(e); } catch (UnauthorizedAccessException e) { ErrorLog.Add(e); }
        }
        public static void Retry(int hero, bool brawl) { failed.Remove(Key(hero, brawl)); }
        /// <summary>Starts with what was saved. Lines that make no sense are left out, and fetched again.</summary>
        public static void Load(string path)
        {
            file = path; kept.Clear(); failed.Clear(); Want = null; if (path == null) return;
            try { var i = new FileInfo(path); if (!i.Exists || i.Length > 4 << 20) return; foreach (var l in File.ReadAllLines(path)) { var c = Unline(l); if (c != null) kept[Key(c.Hero, c.Brawl)] = c; } }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        static string Line(Crowd c)
        {
            return Key(c.Hero, c.Brawl) + "|" + c.At.Ticks.ToString(CultureInfo.InvariantCulture) + string.Concat(c.Marks.Select(q => "|" + q.Key + "=" + string.Join(",", q.Value.Select(v => v.ToString("R", CultureInfo.InvariantCulture)).ToArray())).ToArray());
        }
        static Crowd Unline(string l)
        {
            var f = l.Split('|'); int hero; long t; if (f.Length < 3 || !int.TryParse(f[0], NumberStyles.None, CultureInfo.InvariantCulture, out hero) || f[1] != "brawl" && f[1] != "standard" || !long.TryParse(f[2], NumberStyles.None, CultureInfo.InvariantCulture, out t) || t > DateTime.MaxValue.Ticks) return null;
            var c = new Crowd { Hero = hero, Brawl = f[1] == "brawl", At = new DateTime(t, DateTimeKind.Utc) };
            foreach (var q in f.Skip(3))
            {
                int e = q.IndexOf('='); if (e < 0) return null; var v = q.Substring(e + 1).Split(','); var marks = new double[parts.Length]; if (v.Length != marks.Length) return null;
                for (int i = 0; i < v.Length; i++) if (!double.TryParse(v[i], NumberStyles.Float, CultureInfo.InvariantCulture, out marks[i])) return null; if (Fine(marks) && All.Any(z => z.Site == q.Substring(0, e))) c.Marks[q.Substring(0, e)] = marks;
            }
            return c;
        }
        /// <summary>
        /// Rising numbers in a believable range that tell players apart. When the middle half all have the same one, the game doesn't really count
        /// it for this hero: most people on Graves have no headshots at all, so a single one would put a player above nearly everyone.
        /// </summary>
        static bool Fine(double[] v)
        {
            for (int i = 0; i < v.Length; i++) if (double.IsNaN(v[i]) || v[i] < 0 || v[i] > 1e9 || i > 0 && v[i] < v[i - 1]) return false; return v[5] > v[3];
        }

        // ---- the site ----
        /// <summary>Everything that is sent: which hero, and which mode.</summary>
        public static string Address(int hero, bool brawl) { return "https://api.deadlock-api.com/v1/analytics/player-stats/metrics?hero_ids=" + hero.ToString(CultureInfo.InvariantCulture) + "&game_mode=" + (brawl ? "street_brawl" : "normal"); }
        /// <summary>Asks the site about a hero. Runs in the background.</summary>
        public static Crowd Ask(string key)
        {
            var f = key.Split('|'); int hero = int.Parse(f[0], CultureInfo.InvariantCulture); bool brawl = f[1] == "brawl"; return Parse(Encoding.UTF8.GetString(Net.Read(Address(hero, brawl), 30000, Most, "application/json")), hero, brawl);
        }
        /// <summary>Takes the numbers the app knows out of the answer. One that is missing or makes no sense is left out.</summary>
        public static Crowd Parse(string json, int hero, bool brawl)
        {
            Dictionary<string, object> o; try { o = new JavaScriptSerializer { MaxJsonLength = Most }.DeserializeObject(json) as Dictionary<string, object>; } catch (ArgumentException) { o = null; } catch (InvalidOperationException) { o = null; } if (o == null) throw new InvalidDataException("the match site sent something unexpected");
            var c = new Crowd { Hero = hero, Brawl = brawl, At = DateTime.UtcNow };
            foreach (var q in All)
            {
                object v, n; var d = o.TryGetValue(q.Site, out v) ? v as Dictionary<string, object> : null; if (d == null) continue; var marks = new double[parts.Length]; bool ok = true;
                for (int i = 0; i < parts.Length; i++) if (d.TryGetValue("percentile" + parts[i], out n) && (n is int || n is long || n is decimal || n is double)) marks[i] = Convert.ToDouble(n, CultureInfo.InvariantCulture); else ok = false; if (ok && Fine(marks)) c.Marks[q.Site] = marks;
            }
            return c;
        }

        // ---- comparing ----
        /// <summary>How many in 100 results are below a value: read off the marks, in a straight line between two of them.</summary>
        static double Under(double[] m, double v)
        {
            int n = m.Length; if (v < m[0]) return 0; if (v > m[n - 1]) return 100; int a = Array.FindIndex(m, x => x >= v), b = Array.FindLastIndex(m, x => x <= v);
            return a <= b ? (parts[a] + parts[b]) / 2.0 : parts[b] + (parts[a] - parts[b]) * (v - m[b]) / (m[a] - m[b]);
        }
        /// <summary>How many in 100 results a value is better than, from 1 to 99.</summary>
        public static double Beaten(double[] marks, double v) { return Math.Max(1, Math.Min(99, Under(marks, v))); }
        /// <summary>The player's matches on the hero against everyone's. ps has their player in each match.</summary>
        public static List<Standing> Compare(Crowd c, List<Match> ms, List<Player> ps)
        {
            var r = new List<Standing>();
            foreach (var q in All)
            {
                double[] marks; if (q.Farm && c.Brawl || !c.Marks.TryGetValue(q.Site, out marks)) continue;
                var v = ms.Select((m, i) => ps[i].Snaps.Count == 0 ? -1 : q.V(m, ps[i])).Where(x => x >= 0).OrderBy(x => x).ToList(); if (v.Count == 0 || v.Count * 2 < ms.Count) continue;     // not counted for this hero's weapon
                r.Add(new Standing { What = q, Mine = (v[v.Count / 2] + v[(v.Count - 1) / 2]) / 2, Beat = v.Average(x => Beaten(marks, x)), Marks = marks });
            }
            return r;
        }
        /// <summary>All of them in one: how many in 100 the player was better than, averaged over the numbers that say something about play. -1 without any.</summary>
        public static double Overall(List<Standing> l) { var q = l.Where(x => !x.What.Plain).ToList(); return q.Count == 0 ? -1 : q.Average(x => x.Beat); }
        /// <summary>For the text on Discord: "better than 64% of everyone on Solomon", or nothing.</summary>
        public static string Say(Match m, Player p)
        {
            var c = Has(m) ? Known(p.Hero, m.Brawl) : null; double all = c == null ? -1 : Overall(Compare(c, new List<Match> { m }, new List<Player> { p })); return all < 0 ? "" : ", better than " + all.ToString("0") + "% of everyone on " + Assets.Hero(p.Hero);
        }
    }

    partial class Canvas
    {
        /// <summary>
        /// The player's matches on one hero and in one mode against everyone's. Asks first; again draws the page once more, and is null in a
        /// picture, which only has the card when there are numbers for it.
        /// </summary>
        float CrowdCard(List<Match> ms, List<Player> ps, float y, Action again)
        {
            if (ms.Count == 0 || !Everyone.Has(ms[0]) || Everyone.State == 2) return y; bool live = again != null && !Still && !Program.Demo; int id = ps[0].Hero; bool brawl = ms[0].Brawl;
            if (Everyone.State == 0) return live ? CrowdAsk(id, y, again) : y; string hero = Assets.Hero(id), mode = brawl ? "Street Brawl" : "Standard"; float x0 = Pad + 16, tw = W - 2 * Pad - 32;
            var c = Everyone.For(id, brawl); if (live) Everyone.Shown = Everyone.Key(id, brawl); var l = c == null ? new List<Standing>() : Everyone.Compare(c, ms, ps); double all = Everyone.Overall(l);
            const float LW = 180, CH = 64; int cols = l.Count > 6 ? 4 : l.Count == 4 ? 2 : 3, rows = Math.Max(2, (l.Count + cols - 1) / cols); float gx = Pad + LW, cw = (W - Pad - 16 - gx) / cols, H = 50 + rows * CH + (brawl ? 56 : 36);
            if (all < 0 && !live) return y; bool silent = c == null && Everyone.Silent(id, brawl);
            if (all < 0 && (c != null || silent))
            {
                string t = c != null ? "The match site has no numbers for " + hero + " in " + mode + " yet." : "The match site didn't answer when asked how everyone did on " + hero + ". The app tries again later.";
                Card(y, 58); if (silent) tw -= Link("Try now", W - Pad - 16, y + 29, () => { Everyone.Retry(id, brawl); again(); }, null, 1) + 16; Text(t, x0, y + 29, Fit(t, 13.5f, false, tw), false, Theme.Dim, -1, tw); return y + 58;
            }
            Card(y, H); Header(Pad, y, W - 2 * Pad, "Against everyone on " + hero, (ms.Count == 1 ? "All " + mode + " matches" : "Your " + ms.Count + " " + mode + " matches against all") + " of the last 30 days, every rank");
            if (all < 0) { Text("Asking the match site…", W / 2f, y + H / 2 + 12, 13.5f, false, Theme.Dim, 0); return y + H; }      // as tall as the numbers will be, so the page doesn't jump
            Text("Better than", x0, y + 64, 13, false, Theme.Dim); Text(all.ToString("0") + "%", x0 - 1, y + 95, 42, true, Tone(all)); Wrapped("of everyone on " + hero + ", averaged over these numbers", x0, y + 121, LW - 36, 12.5f, Theme.Dim);
            for (int i = 0; i < l.Count; i++)
            {
                var q = l[i]; var f = q.What; float x = gx + i % cols * cw, cy = y + 50 + i / cols * CH, w = cw - 22, vw = Width(f.Fmt(q.Mine), 14.5f, true); Color t = f.Plain ? Theme.Dim : Tone(q.Beat);
                string label = cols == 4 ? f.Name.Replace("damage /", "dmg /") : f.Name; Text(label, x, cy + 12, Fit(label, 12.5f, false, w - vw - 8), false, Theme.Dim, -1, w - vw - 8); Text(f.Fmt(q.Mine), x + w, cy + 12, 14.5f, true, Theme.Ink, 1);
                Box(x, cy + 25, w, 7, 3.5f, Theme.Raised); Box(x, cy + 25, Math.Max(7, w * (float)q.Beat / 100), 7, 3.5f, t); Box(x + w / 2 - 1, cy + 22, 2, 13, 1, Theme.Ink);
                Text((f.Plain ? "Higher than " : "Better than ") + q.Beat.ToString("0") + "%", x, cy + 45, 12, false, f.Plain ? Theme.Dim : t);
                Hot(x - 6, cy, w + 12, CH - 6, f.Name + ": " + f.Fmt(q.Mine) + (ms.Count == 1 ? "" : " in the middle one of your matches") + "\nHalf of all " + hero + " results are between " + f.Fmt(q.Marks[3]) + " and " + f.Fmt(q.Marks[5]) + ", with " + f.Fmt(q.Marks[4]) + " in the middle." + (f.Plain ? "\nIt depends on your items, so it isn't judged." : ""), null);
            }
            var judged = l.Where(q => !q.What.Plain).OrderByDescending(q => q.Beat).ToList(); string line = "The mark in each bar is the middle of everyone." + (judged.Count < 3 ? "" : " Strongest here: " + judged[0].What.Word + ". Weakest: " + judged[judged.Count - 1].What.Word + ".");
            Text(line, x0, y + H - (brawl ? 41 : 21), Fit(line, 12.5f, false, tw), false, Theme.Soft, -1, tw); if (brawl) Text(Everyone.Breaks, x0, y + H - 20, Fit(Everyone.Breaks, 12.5f, false, tw), false, Theme.Dim, -1, tw); return y + H;
        }
        static Color Tone(double beat) { return beat >= 60 ? Theme.Win : beat <= 40 ? Theme.Loss : Theme.Ink; }

        /// <summary>Offers the comparison once, and says what it sends before anything is sent.</summary>
        float CrowdAsk(int hero, float y, Action again)
        {
            const string yes = "Compare me", no = "No thanks"; float bw = Width(yes, 13.5f, true) + 36, nw = Width(no, 12.5f, true), x0 = Pad + 16, tw = W - 2 * Pad - 32 - bw - nw - 56, H = 52 + Tall(Everyone.Terms, tw, 13) + 18, x = W - Pad - 16 - bw, mid = y + H / 2;
            Card(y, H); Text("How do you compare with everyone on " + Assets.Hero(hero) + "?", x0, y + 28, 15.5f, true, Theme.Ink, -1, tw); Wrapped(Everyone.Terms, x0, y + 48, tw, 13, Theme.Soft);
            Box(x, mid - 19, bw, 38, Math.Min(12, R), Theme.Accent); Text(yes, x + bw / 2, mid, 13.5f, true, Theme.OnAccent, 0); Hot(x, mid - 19, bw, 38, null, () => { Everyone.Set(1); again(); }, 12);
            Link(no, x - 22, mid, () => { Everyone.Set(2); again(); }, "Hides this card. More > Compare with everyone brings it back.", 1); return y + H;
        }
    }
}
