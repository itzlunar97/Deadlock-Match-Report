using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>One of a player's four abilities in one match: what it did, what that was worth, and when it was upgraded.</summary>
    class Skill
    {
        public int Part; public AbilityInfo Info; public string Name;        // Info is null for a hero that isn't in the list yet
        public long Damage, Rest, Fatal, Blocked, Healed, Mates, Regen, Absorbed, Cut;
        public double Kills;                                    // enemy deaths it gets credit for, see Skills.Worth
        public double[] Curve = new double[0];                  // damage to heroes, healing and regeneration in each stretch, per minute
        public readonly int[] At = { -1, -1, -1, -1 };          // when it was unlocked and when each upgrade came, in seconds, or -1
        public int Held;                                        // seconds of play it was there to use
        public int Rank, Ranked;                                // by damage to heroes among everyone's abilities in the match
        public double Usual, UsualFull; public int UsualN;      // per minute in a lobby like this one, and when it was fully upgraded, for the hero in other saved matches
        public int Verdict; public string Tag = ""; public bool Little;      // Little: it does so little here that more or less than usual says nothing
        public List<KeyValuePair<Player, long>> On = new List<KeyValuePair<Player, long>>();         // enemies it hit, the most damage first
        public List<KeyValuePair<string, long>> Split = new List<KeyValuePair<string, long>>();      // its parts, when it has more than one
        public List<ItemInfo> Into = new List<ItemInfo>();      // items put into it
        public string Also = ""; public long AlsoN;             // what it did besides damage to heroes, for the fourth number of its card
        public readonly List<string> Notes = new List<string>(), Pros = new List<string>(), Cons = new List<string>();
        /// <summary>Everything the game credits to it, as with items.</summary>
        public long Output { get { return Damage + Healed + Regen + Absorbed; } }
        public double PerMin { get { return Output / Math.Max(1.0, Held / 60.0); } }
        /// <summary>How many of its three upgrades it has.</summary>
        public int Level { get { return Array.FindLastIndex(At, t => t >= 0); } }
        public double Stopped { get { return Damage + Blocked <= 0 ? 0 : Blocked / (double)(Damage + Blocked); } }
    }

    /// <summary>A stretch of the match between two of the file's samples, and the minutes of play in it. From and To are places in Match.Samples.</summary>
    class Stretch { public int From, To, A, B; public double Mins; }

    /// <summary>Everything the Abilities tab says about one player.</summary>
    class SkillReport
    {
        public Skill[] Four = new Skill[0];
        public double[] Parts = new double[Kit.Parts];          // damage to heroes by part of the kit, see Kit
        public double[][] Curves = new double[0][];             // the same in each stretch, per minute: abilities, gun, melee and items and the rest
        public List<Stretch> Stretches = new List<Stretch>();
        public double Dealt, Total, Team, Worth, AvgWorth;
        public int TeamKills;
        public List<Skill> Foes = new List<Skill>();            // enemy abilities that hurt the player, the most damage first; On[0] is whose it is
        public List<HeroLine> Lines = new List<HeroLine>();
    }

    /// <summary>One of your abilities over several matches, for the hero page and the home page. Numbers are averages a match; -1 where there is nothing to say.</summary>
    class SkillLine
    {
        public int Hero, Part, Games; public AbilityInfo Info; public string Name; public bool Nothing;      // Nothing: the file has no numbers for it
        public double Damage, Share, Kills, Health, Cut = -1, Wins = -1, Losses = -1, Full = -1;
        public List<double> Each = new List<double>();          // damage and health a minute in each match, newest first
    }

    /// <summary>What abilities did in a match. Everything comes from the match file; other saved matches only say what is usual.</summary>
    static class Skills
    {
        static string N(double v) { return Analysis.N(v); }
        static string Pct(double v) { return Analysis.Pct(v); }
        static string Clock(double s) { return Analysis.Clock((int)Math.Max(0, s)); }
        static string One(double v) { return v.ToString("0.0"); }
        static double Med(IEnumerable<double> v) { var l = v.OrderBy(x => x).ToList(); return l.Count == 0 ? 0 : (l[l.Count / 2] + l[(l.Count - 1) / 2]) / 2; }

        /// <summary>Abilities whose effect isn't in the match file at all: teleports, barriers, stolen stats and the like. "0" would be wrong for them.</summary>
        static readonly HashSet<string> silent = new HashSet<string>
        {
            "citadel_ability_chrono_time_wall", "citadel_ability_void_sphere", "ability_smoke_bomb", "mirage_teleport", "ability_power_jump", "citadel_ability_shiv_defer_damage", "ability_warden_high_alert", "citadel_ability_projectmind",
            "ability_viper_snakedash", "ability_vampirebat_batblink", "ability_bookworm_knightbarrier", "ability_doorman_doorway", "drifter_darkness", "ability_necro_fear", "ability_chessmaster_knightbuff", "ability_nurse_adrenaline_rush"
        };
        public static bool Silent(Skill k) { return k.Output == 0 && k.Rest == 0 && k.Info != null && silent.Contains(k.Info.Class); }

        // ---- numbers of one player, from the match alone ----
        /// <summary>True when the file says which ability did what. Some have only totals.</summary>
        public static bool Known(Match m) { return m.Players.Any(p => Enumerable.Range(0, Kit.Parts).Any(k => p.Sum(Kit.Damage, k) > 0)); }
        static double Sum4(Player p, int kind) { double t = 0; for (int k = 0; k < 4; k++) t += p.Sum(kind, k); return t; }
        /// <summary>Damage to heroes with the four abilities.</summary>
        public static double Dealt(Player p) { return Sum4(p, Kit.Damage); }
        /// <summary>Damage with them to everything that isn't a hero.</summary>
        public static double Rest(Player p) { return p.Rest[0] + p.Rest[1] + p.Rest[2] + p.Rest[3]; }
        /// <summary>Their share of the player's damage to heroes, or -1 without enough damage to say.</summary>
        public static double Share(Player p) { double all = 0; for (int k = 0; k < Kit.Parts; k++) all += p.Sum(Kit.Damage, k); return all < 500 ? -1 : Dealt(p) / all; }
        /// <summary>The share of their damage that enemies' resists, barriers and abilities took off, or -1 without enough of it.</summary>
        public static double Stopped(Player p) { double d = Dealt(p), b = Sum4(p, Kit.Blocked); return d + b < 500 ? -1 : b / (d + b); }
        static long Absorbed(Player p, int part) { long t = 0; foreach (var kv in p.Src[Mx.MitigatedBy]) if (Kit.Part(p, kv.Key) == part) t += kv.Value; return t; }
        /// <summary>True when the app can tell all four abilities apart in the file. It can't for one that is newer than its list and did nothing under its own name.</summary>
        public static bool Sure(Player p) { var f = p.Four; return f != null && f.All(a => a != null && (!a.New || a.Class != "")); }
        /// <summary>Health their abilities restored, to them and to teammates, and damage they absorbed.</summary>
        public static double Health(Player p) { return Sum4(p, Kit.Healed) + Sum4(p, Kit.Regen) + Enumerable.Range(0, 4).Sum(k => Absorbed(p, k)); }
        /// <summary>
        /// What one part of the kit was worth in kills. Every enemy death is shared out by who did the damage in the fight that ended it: an ability
        /// that did a quarter of that damage gets a quarter of the kill.
        /// </summary>
        public static double Worth(Match m, Player p, int part)
        {
            double t = 0; foreach (var q in m.Players) if (q.Team != p.Team && q.Fatal > 0) t += p.To(Kit.Fatal, part, q) / (double)q.Fatal * q.Deaths.Count; return t;
        }
        public static double Worth(Match m, Player p) { double t = 0; for (int k = 0; k < 4; k++) t += Worth(m, p, k); return t; }
        /// <summary>You on the same hero and in the same mode in your other saved matches.</summary>
        public static List<KeyValuePair<Match, Player>> Mine(SteamData s, Match m, Player p)
        {
            return p != s.Me(m) ? new List<KeyValuePair<Match, Player>>() : s.Matches.Values.Where(x => x != m && !Uneven.Skip(x) && Canvas.ModeKey(x) == Canvas.ModeKey(m) && Known(x)).Select(x => new KeyValuePair<Match, Player>(x, s.Me(x))).Where(q => q.Value != null && q.Value.Hero == p.Hero).ToList();
        }
        /// <summary>Seconds enemies were held, by abilities and items together: everything but slows, or only those. Two enemies at once count twice.</summary>
        public static double Holding(Player p, bool slows) { double t = 0; for (int k = 0; k < Kit.Control.Length; k++) if (k == Kit.Slow == slows && p.Held[k] != null) foreach (int v in p.Held[k]) t += v; return t / 1000; }
        /// <summary>The same the other way round: seconds this player was held by enemies.</summary>
        public static double HeldFor(Match m, Player p, bool slows) { double t = 0; for (int k = 0; k < Kit.Control.Length; k++) if (k == Kit.Slow == slows) t += On(m, p, k); return t; }
        /// <summary>Seconds of one kind of control on this player.</summary>
        public static double On(Match m, Player p, int kind) { double t = 0; foreach (var q in m.Players) if (q.Team != p.Team && q.Held[kind] != null) t += q.Held[kind][p.Place]; return t / 1000; }
        /// <summary>Seconds of one kind of control by this player.</summary>
        public static double By(Player p, int kind) { return p.Held[kind] == null ? 0 : p.Held[kind].Sum(v => (double)v) / 1000; }

        /// <summary>The match in stretches between its samples, normally three minutes each. A short one at the end is added to the one before it.</summary>
        public static List<Stretch> Cut(Match m)
        {
            var r = new List<Stretch>(); int from = 0;
            for (int i = 0; i < m.Samples.Count; i++)
            {
                int b = m.Samples[i]; if (b <= from) continue; var last = r.Count == 0 ? null : r[r.Count - 1];
                if (last != null && b - from < 90 && i == m.Samples.Count - 1) { last.To = i; last.B = b; } else r.Add(new Stretch { From = last == null ? -1 : last.To, To = i, A = from, B = b }); from = b;
            }
            foreach (var s in r) s.Mins = Math.Max(m.Brawl ? 30 : 1, m.Played(s.A, s.B)) / 60.0; return r;      // a few seconds of a round say nothing about a minute of it
        }
        /// <summary>How much a running total grew in a stretch.</summary>
        static double Grew(long[] a, Stretch s) { return s.To >= a.Length ? 0 : Math.Max(0, a[s.To] - (s.From < 0 ? 0 : a[s.From])); }

        /// <summary>When an ability was unlocked and upgraded. Street Brawl starts with all of them, and the file sometimes skips a step.</summary>
        static void Upgrades(Match m, Player p, Skill k)
        {
            if (m.Brawl) k.At[0] = 0; if (k.Info == null) return;
            foreach (var b in p.Items.Where(z => z.Id == k.Info.Id && z.Points >= 0).OrderBy(z => z.T)) for (int i = 0; i <= b.Points; i++) if (k.At[i] < 0) k.At[i] = b.T;
        }

        /// <summary>One ability of a player, from the match alone.</summary>
        static Skill Facts(Match m, Player p, int part, List<Stretch> cut)
        {
            var f = p.Four; var a = f == null ? null : f[part]; var k = new Skill { Part = part, Info = a, Name = a == null ? Kit.Names[part] : a.Name };
            k.Damage = p.Sum(Kit.Damage, part); k.Rest = p.Rest[part]; k.Fatal = p.Sum(Kit.Fatal, part); k.Blocked = p.Sum(Kit.Blocked, part); k.Healed = p.Sum(Kit.Healed, part); k.Regen = p.Sum(Kit.Regen, part); k.Absorbed = Absorbed(p, part);
            k.Mates = k.Healed + k.Regen - p.To(Kit.Healed, part, p) - p.To(Kit.Regen, part, p); k.Kills = Worth(m, p, part); foreach (var kv in p.Src[Mx.HealPrevented]) if (Kit.Part(p, kv.Key) == part) k.Cut += kv.Value;
            Upgrades(m, p, k); int end = p.Left > 0 ? Math.Min(p.Left, m.Dur) : m.Dur; k.Held = m.Played(Math.Max(0, k.At[0]), end);
            k.On = m.Players.Where(q => q.Team != p.Team && p.To(Kit.Damage, part, q) > 0).Select(q => new KeyValuePair<Player, long>(q, p.To(Kit.Damage, part, q))).OrderByDescending(z => z.Value).ToList();
            k.Curve = new double[cut.Count];
            foreach (int t in new[] { Mx.Damage, Mx.Healing, Mx.Regen }) foreach (var kv in p.Ser[t]) if (Kit.Part(p, kv.Key) == part) for (int i = 0; i < cut.Count; i++) k.Curve[i] += Grew(kv.Value, cut[i]) / cut[i].Mins;
            var parts = p.Src[Mx.Damage].Where(z => Kit.Part(p, z.Key) == part).GroupBy(z => Label(z.Key, a, p.Hero)).Select(z => new KeyValuePair<string, long>(z.Key, z.Sum(v => v.Value))).Where(z => z.Value > 0).OrderByDescending(z => z.Value).ToList(); if (parts.Count > 1) k.Split = parts;
            if (a != null) k.Into = p.Items.Where(b => b.Sold == 0 && b.Into == a.Id && Assets.Info(b.Id) != null).Select(b => Assets.Info(b.Id)).ToList();
            return k;
        }
        /// <summary>What a part of an ability is called next to its other parts.</summary>
        static string Label(string source, AbilityInfo a, int hero)
        {
            if (a != null && source == a.Class) return "Direct"; var o = Kit.Owner(source); if (o != null && a != null && o.Hero != a.Hero) return "Copied " + o.Name; return Kit.Say(source, hero);
        }

        // ---- the same ability in other saved matches ----
        class Use { public double Pace; public int Full; public long Match; public int Slot; }
        static readonly Dictionary<string, List<Use>> usual = new Dictionary<string, List<Use>>(); static string usualKey;
        /// <summary>Where the results of an ability are kept. One that isn't in the list goes by its own number, because it may have taken the place of another.</summary>
        static string Key(Match m, Player p, int part) { var f = p.Own; return Canvas.ModeKey(m) + ":" + p.Hero + ":" + (f == null || f[part] == null || !f[part].New ? part.ToString() : "n" + f[part].Id); }
        /// <summary>
        /// How much the others in a lobby fought: their damage to heroes a minute. What an ability usually does is measured against this, because
        /// everybody does more a minute in a long match than in a short one.
        /// </summary>
        static double Fighting(Match m, Player p) { var l = m.Players.Where(q => q != p).ToList(); return l.Count == 0 || m.Dur <= 0 ? 0 : l.Average(q => (double)q.Cur(St.Damage)) * 60 / m.Play; }
        static void Baseline(SteamData s)
        {
            string key = s.Matches.Count + ":" + s.Matches.Keys.Sum(k => k % 100000); if (key == usualKey) return; usual.Clear(); usualKey = key; var none = new List<Stretch>();
            foreach (var m in s.Matches.Values.Where(Known)) foreach (var p in m.Players)
                {
                    double pace = Fighting(m, p); if (pace <= 0) continue;
                    for (int i = 0; i < 4; i++)
                    {
                        var k = Facts(m, p, i, none); if (k.Held < 180) continue; string at = Key(m, p, i); List<Use> l; if (!usual.TryGetValue(at, out l)) usual[at] = l = new List<Use>();
                        l.Add(new Use { Pace = k.PerMin / pace, Full = k.At[3], Match = m.Id, Slot = p.Slot });
                    }
                }
        }
        /// <summary>The ability in every other saved match of the same mode, whoever played it.</summary>
        static List<Use> Uses(SteamData s, Match m, Player p, int part)
        {
            Baseline(s); List<Use> l; return usual.TryGetValue(Key(m, p, part), out l) ? l.Where(u => !(u.Match == m.Id && u.Slot == p.Slot)).ToList() : new List<Use>();
        }

        // ---- the report ----
        /// <summary>Everything about one player's abilities. Four is empty when the file has only totals.</summary>
        public static SkillReport For(SteamData s, Match m, Player p)
        {
            var r = new SkillReport(); if (!Known(m)) return r; var cut = r.Stretches = Cut(m); var foes = m.Team(1 - p.Team); var rest = m.Players.Where(q => q != p).ToList();
            r.Four = Enumerable.Range(0, 4).Select(i => Facts(m, p, i, cut)).ToArray(); for (int k = 0; k < Kit.Parts; k++) r.Parts[k] = p.Sum(Kit.Damage, k); r.Dealt = Dealt(p);
            double board = p.Cur(St.Damage); if (board > r.Parts.Sum()) r.Parts[Kit.Other] += board - r.Parts.Sum();                  // a few files leave out a little of the scoreboard's number
            r.Total = r.Parts.Sum(); r.Team = m.Team(p.Team).Sum(q => (double)q.Cur(St.Damage)); r.TeamKills = m.Team(p.Team).Sum(q => q.K); r.Worth = r.Four.Sum(k => k.Kills); r.AvgWorth = rest.Count == 0 ? 0 : rest.Average(q => Worth(m, q));
            r.Curves = Enumerable.Range(0, 3).Select(i => new double[cut.Count]).ToArray();
            foreach (var kv in p.Ser[Mx.Damage]) { int k = Kit.Part(p, kv.Key), c = k < 0 ? -1 : k < 4 ? 0 : k == Kit.Gun ? 1 : 2; if (c >= 0) for (int i = 0; i < cut.Count; i++) r.Curves[c][i] += Grew(kv.Value, cut[i]) / cut[i].Mins; }
            var every = m.Players.SelectMany(q => Enumerable.Range(0, 4).Select(i => q.Sum(Kit.Damage, i))).Where(v => v > 0).ToList(); double other = Math.Max(1, r.Total - r.Dealt), lost = Lost(m, p);
            foreach (var k in r.Four) { if (k.Damage > 0) { k.Rank = 1 + every.Count(v => v > k.Damage); k.Ranked = every.Count; } Judge(s, m, p, k, r, lost); }

            // enemy abilities, by what they did to this player
            foreach (var q in foes) for (int i = 0; i < 4; i++)
                {
                    long d = q.To(Kit.Damage, i, p); if (d <= 0) continue; var f = q.Four; var a = f == null ? null : f[i];
                    r.Foes.Add(new Skill { Part = i, Info = a, Name = a == null ? Kit.Names[i] : a.Name, Damage = d, Fatal = q.To(Kit.Fatal, i, p), Blocked = q.To(Kit.Blocked, i, p), Kills = p.Fatal <= 0 ? 0 : q.To(Kit.Fatal, i, p) / (double)p.Fatal * p.Deaths.Count, On = new List<KeyValuePair<Player, long>> { new KeyValuePair<Player, long>(q, d) } });
                }
            r.Foes = r.Foes.OrderByDescending(k => k.Damage).ToList(); Write(s, m, p, r); return r;
        }
        /// <summary>The share of all the player's damage to heroes that went into fights which ended in a kill.</summary>
        static double Lost(Match m, Player p) { double d = 0, f = 0; for (int k = 0; k < Kit.Parts; k++) { d += p.Sum(Kit.Damage, k); f += p.Sum(Kit.Fatal, k); } return d <= 0 ? 0 : Math.Min(1, f / d); }

        /// <summary>Strong, typical or low next to the hero in other saved matches, and what was good and bad about it here.</summary>
        static void Judge(SteamData s, Match m, Player p, Skill k, SkillReport r, double lost)
        {
            string hero = Assets.Hero(p.Hero); var l = Uses(s, m, p, k.Part); double pace = Fighting(m, p), usual = Items.Typical(l.Select(u => u.Pace).ToList()) * pace;
            if (l.Count >= 3 && usual > 0 && k.Held >= 180)
            {
                k.Usual = usual; k.UsualN = l.Count; k.Little = Math.Max(k.PerMin, usual) < .03 * pace; double x = k.PerMin / usual; k.Verdict = k.Little ? 0 : x >= 1.3 ? 1 : x < .6 ? -1 : 0;
                k.Tag = k.Little ? k.Output == 0 ? "" : "Too little to judge" : x >= 1.3 ? "Strong" : x < .6 ? "Low output" : "Typical";
            }
            var full = l.Where(u => u.Full >= 0).Select(u => (double)u.Full).ToList(); if (full.Count >= 3 && full.Count * 2 >= l.Count) k.UsualFull = Med(full);
            if (k.Into.Count > 0) k.Notes.Add("Imbued with " + And(k.Into.Select(z => z.Name)));
            if (Silent(k)) { k.Tag = "Not recorded"; Timing(m, k, hero); return; } if (k.Tag == "" && k.Output == 0) k.Tag = k.Rest == 0 ? "Nothing recorded" : "No hero damage";

            // what it did, besides the numbers on its card
            if (k.On.Count > 1 && k.Damage >= 500) k.Notes.Add("Hit " + Assets.Hero(k.On[0].Key.Hero) + " hardest, for " + N(k.On[0].Value) + " (" + Pct(k.On[0].Value / (double)k.Damage) + " of it)");
            if (k.Split.Count > 1) { var top = k.Split.Take(3).Where(z => z.Value * 50 >= k.Damage).ToList(); if (top.Count > 1) k.Notes.Add("Its damage: " + And(top.Select(z => Pct(z.Value / (double)k.Damage) + " " + (z.Key == "Direct" ? "direct" : z.Key.StartsWith("Copied") ? z.Key.Substring(7) : char.ToLowerInvariant(z.Key[0]) + z.Key.Substring(1)))) + (k.Split.Count > top.Count ? ", the rest smaller parts" : "")); }
            foreach (var e in new[] { new { T = "Healed", V = k.Healed, S = " health restored" }, new { T = "Regenerated", V = k.Regen, S = " health regenerated" }, new { T = "Absorbed", V = k.Absorbed, S = " damage absorbed" }, new { T = "Other targets", V = k.Rest, S = " damage to troopers, camps and objectives" } })
                if (e.V > 0 && k.AlsoN == 0) { k.Also = e.T; k.AlsoN = e.V; } else if (e.V >= 100) k.Notes.Add(N(e.V) + e.S);
            if (k.Mates > 0 && k.Damage > 0) k.Pros.Add((k.Mates >= k.Healed + k.Regen ? "All" : N(k.Mates)) + " of that health went to teammates"); if (k.Cut > 0) k.Pros.Add("Stopped " + N(k.Cut) + " enemy healing");
            if (k.Verdict > 0) k.Pros.Add((k.PerMin >= 2 * k.Usual ? One(k.PerMin / k.Usual) + "× " : Pct(k.PerMin / k.Usual - 1) + " more than ") + "what " + hero + " usually gets from it");
            else if (k.Verdict < 0) k.Cons.Add("Did " + Pct(1 - k.PerMin / k.Usual) + " less than " + hero + " usually gets from it (" + N(k.PerMin) + " a minute against " + N(k.Usual) + ")");

            // did its damage lead to kills? Next to everything else the player did, because that depends on the match
            double own = k.Damage <= 0 ? 0 : Math.Min(1, k.Fatal / (double)k.Damage), others = r.Total - k.Damage <= 0 ? 0 : Math.Min(1, Math.Max(0, lost * r.Total - k.Fatal) / (r.Total - k.Damage));
            if (k.Damage >= .1 * r.Total && k.Damage >= 800 && r.Total - k.Damage >= 800 && r.TeamKills >= 4)
            {
                if (own >= .2 && own >= others * 1.35 && own - others >= .08) k.Pros.Add(Pct(own) + " of its damage went into fights that ended in a kill, against " + Pct(others) + " of your other damage");
                else if (own <= others * .6 && others - own >= .1) k.Cons.Add("Only " + Pct(own) + " of its damage went into fights that ended in a kill, against " + Pct(others) + " of your other damage");
            }
            if (k.Damage + k.Blocked >= 1500 && k.Stopped >= .45)
            {
                var by = m.Players.Where(q => q.Team != p.Team).OrderByDescending(q => p.To(Kit.Blocked, k.Part, q)).First(); long b = p.To(Kit.Blocked, k.Part, by);
                k.Cons.Add("Enemies stopped " + Pct(k.Stopped) + " of it (" + N(k.Blocked) + ")" + (b * 2 >= k.Blocked ? ", most of it " : ", the most ") + Assets.Hero(by.Hero));
            }
            string quiet = Quiet(m, p, k, r); if (quiet != null) k.Cons.Add(quiet); Timing(m, k, hero);
        }
        /// <summary>Whether it was fully upgraded early or late, next to the hero in other saved matches.</summary>
        static void Timing(Match m, Skill k, string hero)
        {
            int last = k.At[3];
            if (last >= 0 && k.UsualFull > 0) { double d = last - k.UsualFull; if (d <= -90) k.Notes.Add("Fully upgraded at " + Clock(last) + ", " + Clock(-d) + " earlier than usual"); else if (d >= 120) k.Notes.Add("Fully upgraded at " + Clock(last) + ", " + Clock(d) + " later than usual"); }
            else if (last < 0 && k.Info != null && k.At.Any(t => t > 0) && k.UsualFull > 0 && m.Dur > k.UsualFull + 120) k.Notes.Add("Never fully upgraded. " + hero + " usually has it by " + Clock(k.UsualFull));
        }
        /// <summary>The longest stretch in which an ability that otherwise worked did nothing, while the rest of the lobby fought.</summary>
        static string Quiet(Match m, Player p, Skill k, SkillReport r)
        {
            var c = r.Stretches; if (k.Damage < 800 || c.Count < 3 || k.Curve.Count(v => v > 0) * 2 < c.Count) return null; int best = -1, len = 0; var rest = m.Players.Where(q => q != p).ToList();
            for (int i = 0; i < c.Count; i++)
            {
                int n = 0; while (i + n < c.Count && k.Curve[i + n] <= 0 && c[i + n].A >= Math.Max(0, k.At[0]) && rest.Average(q => q.At(St.Damage, c[i + n].B) - q.At(St.Damage, c[i + n].A)) >= 700 * c[i + n].Mins / 3) n++;
                if (n > len) { len = n; best = i; } if (n > 0) i += n - 1;
            }
            return len == 0 ? null : "Did nothing from " + Clock(c[best].A) + " to " + Clock(c[best + len - 1].B) + ", while the lobby kept fighting";
        }

        // ---- in short ----
        static void Write(SteamData s, Match m, Player p, SkillReport r)
        {
            Action<string, string, int> say = (l, t, tone) => r.Lines.Add(new HeroLine { Label = l, Text = t, Tone = tone }); var rest = m.Players.Where(q => q != p).ToList(); var foes = m.Team(1 - p.Team); string hero = Assets.Hero(p.Hero);
            double share = r.Total <= 0 ? 0 : r.Dealt / r.Total, team = r.Team <= 0 ? 0 : r.Dealt / r.Team; bool more = r.Worth >= 1 && r.Worth >= r.AvgWorth * 1.3, less = r.AvgWorth >= 1 && r.Worth <= r.AvgWorth * .6 && Sure(p); double health = Sum4(p, Kit.Healed), all4 = m.Team(p.Team).Sum(q => Enumerable.Range(0, Kit.Parts).Sum(k => (double)q.Sum(Kit.Healed, k)));
            bool heals = health >= 2000 && all4 > 0 && health / all4 >= .15; string also = !heals ? "" : (r.Dealt <= 0 ? " They" : " Your abilities also") + " gave back " + N(health) + " health, " + Pct(health / all4) + " of your team's healing.";
            say("Effect on the game", (r.Dealt <= 0 ? !Sure(p) ? "This version of the app doesn't know all of " + hero + "'s abilities yet, and can't tell from the match file what they did." : "Your abilities did no damage to heroes in this match." : N(r.Dealt) + " damage to heroes: " + Pct(share) + " of yours and " + Pct(team) + " of your team's. It was worth about " + One(r.Worth) + " of the team's " + r.TeamKills + " kills" + (more ? ", well above the " + One(r.AvgWorth) + " the rest of the lobby averaged." : less ? ", well below the " + One(r.AvgWorth) + " the rest of the lobby averaged." : "; the rest of the lobby averaged " + One(r.AvgWorth) + ".")) + also, more || heals && health / all4 >= .35 ? 1 : less && !heals ? -1 : 0);

            var best = r.Four.Where(k => k.Damage > 0).OrderByDescending(k => k.Kills + k.Damage / Math.Max(1, r.Total)).FirstOrDefault(); var helper = r.Four.Where(k => k.Healed + k.Regen + k.Absorbed > 0).OrderByDescending(k => k.Output - k.Damage).FirstOrDefault();
            if (best != null) say("Did the most", best.Name + ": " + N(best.Damage) + " damage" + (best.Kills >= .2 ? ", worth about " + One(best.Kills) + (One(best.Kills) == One(1) ? " kill" : " kills") : "") + "." + (best.On.Count > 1 ? " " + Assets.Hero(best.On[0].Key.Hero) + " took the most of it (" + N(best.On[0].Value) + ")." : "") + (best.Verdict > 0 ? " That's well above what " + hero + " usually gets from it." : ""), 1);
            if (helper != null && (best == null || helper != best || helper.Output - helper.Damage > helper.Damage)) say("Kept people alive", helper.Name + ": " + And(new[] { helper.Healed > 0 ? N(helper.Healed) + " healed" : "", helper.Regen > 0 ? N(helper.Regen) + " regenerated" : "", helper.Absorbed > 0 ? N(helper.Absorbed) + " damage absorbed" : "" }) + (helper.Mates > 0 ? ", " + N(helper.Mates) + " of it for teammates" : "") + ".", 0);
            var worst = r.Four.Where(k => k.Verdict < 0).OrderBy(k => k.PerMin / k.Usual).FirstOrDefault(); string quiet = worst == null ? r.Four.SelectMany(k => k.Cons.Where(c => c.StartsWith("Did nothing")).Select(c => k.Name + " d" + c.Substring(1) + ".")).FirstOrDefault() : null;
            if (worst != null) say("Least from", worst.Name + ": " + N(worst.PerMin) + " a minute, where " + hero + " usually gets " + N(worst.Usual) + "." + (worst.Damage > 0 ? "" : " It hit nobody in this match."), -1); else if (quiet != null) say("Quiet spell", quiet, -1);

            // what enemies took off, and what would help
            double cut = Stopped(p), avg = Aim.Mean(rest, Stopped);
            if (cut >= 0)
            {
                double blocked = Sum4(p, Kit.Blocked); var by = foes.OrderByDescending(q => Enumerable.Range(0, 4).Sum(k => p.To(Kit.Blocked, k, q))).First(); double b = Enumerable.Range(0, 4).Sum(k => (double)p.To(Kit.Blocked, k, by)); bool much = cut >= .45 || avg >= 0 && cut >= avg + .1, little = avg >= 0 && cut <= avg - .1;
                say("Stopped by enemies", Pct(cut) + " of your ability damage (" + N(blocked) + ")" + (avg < 0 ? "" : ", where the rest of the lobby lost " + Pct(avg)) + ". " + Assets.Hero(by.Hero) + " stopped the most, " + N(b) + "." + (!much || !Resisted(p) ? "" : Shreds(p) ? " You had an item against spirit resist, so aim abilities at the others first." : Items.Unsure(m, p) ? "" : Items.Suggest(" It's mostly spirit resist: ", against)), much ? -1 : little ? 1 : 0);
            }

            if (r.Foes.Count > 0)
            {
                var k = r.Foes.OrderByDescending(z => z.Kills + z.Damage / Math.Max(1.0, p.Cur(St.Taken))).First(); var q = k.On[0].Key; double bySpirit = 0, taken = 0; foreach (var d in p.DmgFrom.Values) { bySpirit += d[1]; taken += d.Sum(); }
                bool covered = Items.Unsure(m, p) || p.Items.Any(z => z.Sold == 0 && Assets.Info(z.Id) != null && Assets.Info(z.Id).Gives("Spirit Resist"));
                say("Hurt you most", Assets.Hero(q.Hero) + "'s " + k.Name + ": " + N(k.Damage) + " damage" + (taken > 0 ? ", " + Pct(k.Damage / taken) + " of what heroes did to you" : "") + (k.Kills >= .3 && p.D > 0 ? ", and about " + One(k.Kills) + " of your " + p.D + (p.D == 1 ? " death" : " deaths") : "") + "." + (bySpirit * 2 >= taken && !covered && k.Kills >= .5 ? Items.Suggest(" You had no spirit resist: ", "Spirit Resilience", "Witchmail", "Spellbreaker") : ""), k.Kills >= 1 ? -1 : 0);
            }

            double did = Holding(p, false), got = HeldFor(m, p, false), norm = rest.Count == 0 ? 0 : rest.Average(q => Holding(q, false));
            if (did >= 1 || got >= 1)
            {
                var kinds = Enumerable.Range(0, Kit.Slow).OrderByDescending(k => By(p, k)).ToList(); var by = foes.OrderByDescending(q => Enumerable.Range(0, Kit.Slow).Sum(k => q.Held[k] == null ? 0 : q.Held[k][p.Place])).First(); bool lots = did >= 5 && did >= norm * 1.3;
                say("Control", (did < 1 ? "You held no enemy in place. " : "You held enemies for " + did.ToString("0") + " s (the rest of the lobby averaged " + norm.ToString("0") + " s), most of it " + Doing(kinds[0]) + ". ") + (got < 1 ? "They hardly ever held you." : "They held you for " + got.ToString("0") + " s, " + Assets.Hero(by.Hero) + " the most."), lots ? 1 : 0);
            }

            double mid; if (Idle(m, p, out mid)) say("Points not used", "You kept ability points unspent for a long time: " + p.UnspentPoints + " in all when they are counted once a minute, where the middle of the lobby had " + mid.ToString("0") + ". An upgrade works from the moment you take it.", -1);
        }
        static readonly string[] against = { "Mystic Vulnerability", "Spirit Shredder", "Escalating Exposure" };
        /// <summary>True when most of what enemies took off this player's damage was spirit resist.</summary>
        static bool Resisted(Player p) { double spirit = 0, all = 0; foreach (var d in p.BlockedBy.Values) foreach (var kv in d) { all += kv.Value; if (kv.Key == "Citadel_Graph_Mitigation_SpiritResist") spirit += kv.Value; } return all > 0 && spirit * 2 >= all; }
        /// <summary>True when the final build had something that takes off spirit resist.</summary>
        static bool Shreds(Player p) { return p.Items.Any(z => z.Sold == 0 && Assets.Info(z.Id) != null && Assets.Info(z.Id).Shreds("Spirit Resist")); }
        /// <summary>What stood out about a player's abilities, for the Tips tab. add takes good, key, weight, title and detail.</summary>
        public static void Tips(Match m, Player p, Action<bool, string, double, string, string> add)
        {
            var rest = m.Players.Where(q => q != p).ToList(); double mid; if (Idle(m, p, out mid)) add(false, "points", 1.5 + Math.Min(1, p.UnspentPoints / mid * .3), "Ability points left waiting", "You kept points unspent for a long time: " + p.UnspentPoints + " in all when they are counted once a minute, where the middle of the lobby had " + mid.ToString("0") + ". An upgrade works from the moment you take it.");
            if (!Known(m) || rest.Count == 0) return; int best = Enumerable.Range(0, 4).OrderByDescending(k => Worth(m, p, k)).First(); double worth = Worth(m, p, best), most = rest.Max(q => Enumerable.Range(0, 4).Max(k => Worth(m, q, k))); int kills = m.Team(p.Team).Sum(q => q.K);
            if (worth >= (m.Brawl ? 1.5 : 3) && worth > most) { var f = p.Four; add(true, "finisher", 1.8 + Math.Min(1.2, worth * .2), (f == null || f[best] == null ? Kit.Names[best] : f[best].Name) + " decided fights", "Worth about " + One(worth) + " of your team's " + kills + " kills, by the damage in the fights that ended in one. No other ability in the match did more."); }
            double held = Holding(p, false), avg = rest.Average(q => Holding(q, false)); if (held >= 12 && held >= avg * 1.5 && rest.All(q => Holding(q, false) < held)) add(true, "control", 1.6 + Math.Min(1, held / Math.Max(1, avg) * .2), "Held them in place", "Stuns, roots and other control on enemies for " + held.ToString("0") + " s, the most in the lobby. The others averaged " + avg.ToString("0") + " s.");
            double cut = Stopped(p), usual = Aim.Mean(rest, Stopped); if (cut >= .4 && usual >= 0 && cut >= usual + .08 && Share(p) >= .4 && Resisted(p) && !Shreds(p) && !Items.Unsure(m, p)) add(false, "resist", 1.6 + (cut - usual) * 4, "Abilities into resist", Pct(cut) + " of your ability damage was stopped, where the rest of the lobby lost " + Pct(usual) + "." + Items.Suggest(" Nothing in your build took off spirit resist: ", against));
        }

        // ---- over several matches ----
        /// <summary>Your abilities in a list of matches, by hero and place in the kit. ms is newest first.</summary>
        public static List<SkillLine> Record(List<Match> ms, List<Player> ps)
        {
            var none = new List<Stretch>(); var r = new List<SkillLine>();
            foreach (var h in ms.Select((m, i) => new { M = m, P = ps[i] }).Where(q => Known(q.M)).GroupBy(q => q.P.Hero)) for (int part = 0; part < 4; part++)
                {
                    // an update can put another ability in this place. Then only the matches with the newest one count
                    var l = h.Select(q => new { q.M, q.P, K = Facts(q.M, q.P, part, none) }).ToList(); var first = l[0].K; l.RemoveAll(q => q.K.Info != first.Info); double dealt = l.Sum(q => (double)q.K.Damage), all = l.Sum(q => (double)q.P.Cur(St.Damage)), cut = l.Sum(q => (double)q.K.Blocked);
                    var x = new SkillLine { Hero = h.Key, Part = part, Games = l.Count, Info = first.Info, Name = first.Name, Damage = dealt / l.Count, Share = all <= 0 ? 0 : Math.Min(1, dealt / all), Kills = l.Average(q => q.K.Kills), Health = l.Average(q => (double)(q.K.Healed + q.K.Regen + q.K.Absorbed)), Nothing = l.All(q => q.K.Output + q.K.Rest == 0) };
                    if (dealt + cut >= 500) x.Cut = cut / (dealt + cut); foreach (var q in l) x.Each.Add(q.K.PerMin); var won = l.Where(q => q.M.Won(q.P.Team) == true).ToList(); var lost = l.Where(q => q.M.Won(q.P.Team) == false).ToList();
                    if (won.Count > 0) x.Wins = won.Average(q => q.K.PerMin); if (lost.Count > 0) x.Losses = lost.Average(q => q.K.PerMin); var full = l.Where(q => q.K.At[3] > 0).Select(q => (double)q.K.At[3]).ToList(); if (full.Count * 2 >= l.Count) x.Full = Med(full); r.Add(x);
                }
            return r;
        }
        /// <summary>What such a table shows for one hero, in words.</summary>
        public static string Read(List<SkillLine> l, int games)
        {
            var hits = l.Where(x => x.Damage > 0).ToList(); if (hits.Count == 0) return ""; var a = hits.OrderByDescending(x => x.Damage).First(); var b = hits.OrderByDescending(x => x.Kills).First();
            string t = a.Name + " does the most damage, " + Pct(a.Share) + " of yours" + (b == a ? ", and is worth the most too, about " + One(b.Kills) + " kills a match." : b.Kills >= .3 ? ". " + b.Name + " is worth the most, about " + One(b.Kills) + " kills a match." : ".");
            var gap = games < 4 ? null : l.Where(x => x.Wins > 0 && x.Losses > 0 && x.Damage + x.Health >= 500).OrderByDescending(x => x.Wins / x.Losses).FirstOrDefault(x => x.Wins / x.Losses >= 1.25); if (gap != null) t += " Wins and losses differ the most for " + gap.Name + ": " + N(gap.Wins) + " a minute when you win, " + N(gap.Losses) + " when you lose.";
            var cut = hits.Where(x => x.Cut >= .4).OrderByDescending(x => x.Cut).FirstOrDefault(); return cut == null ? t : t + " Enemies stop " + Pct(cut.Cut) + " of " + cut.Name + ", so look at who has spirit resist before you use it.";
        }

        /// <summary>True when a player left ability points lying around for far longer than the lobby did. Street Brawl hands them out at the start of a round, so it isn't judged there.</summary>
        public static bool Idle(Match m, Player p, out double middle) { middle = Med(m.Players.Where(q => q != p).Select(q => (double)q.UnspentPoints)); return m.Mode == 1 && middle > 0 && p.UnspentPoints >= 45 && p.UnspentPoints >= middle * 1.5; }
        /// <summary>What a kind of control did, in a sentence: "most of it stuns".</summary>
        public static string Doing(int kind) { return new[] { "stuns", "roots", "sleep", "silence", "disarming", "tethers", "fear", "slows" }[kind]; }
        static string And(IEnumerable<string> l) { var a = l.Where(t => t != "").ToList(); return a.Count <= 1 ? string.Join("", a.ToArray()) : string.Join(", ", a.Take(a.Count - 1).ToArray()) + " and " + a[a.Count - 1]; }
    }
}
