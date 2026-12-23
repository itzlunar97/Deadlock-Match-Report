using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>Something a match report pointed out, with the reworded and filler tips folded into one key.</summary>
    class Flag { public string Key, Detail; public bool Good; }

    /// <summary>Patterns over several matches: what counts as one, and how often it could have come up.</summary>
    static class Patterns
    {
        static readonly string[] standard = { "lane", "creeps", "camps", "souls", "deathloss", "unspent", "points" }, moves = { "numbers", "regroup", "lostfight", "alone", "hurt", "firstdown", "late", "advantage", "deadobj", "unspent", "clean" }, skills = { "finisher", "control", "resist" };
        /// <summary>
        /// Lane and farm patterns can only come up in Standard, so they are counted against those matches alone. Macro patterns need a
        /// file that says where everyone was, parries one that counts them, and abilities one that says which of them did what.
        /// </summary>
        public static bool Counts(string key, Match m)
        {
            if (standard.Contains(key) && m.Mode != 1 || key == "late" && !m.Brawl || key == "parry" && m.Players.All(p => p.Aim == null) || skills.Contains(key) && !Skills.Known(m)) return false;
            return !moves.Contains(key) || key == "deadobj" && m.Mode == 1 || m.Players.All(p => p.Macro != null);
        }

        /// <summary>A "next step" in a good match is not a mistake, so of those only the ones below average count.</summary>
        public static List<Flag> Flags(Match m, Player p)
        {
            return Analysis.For(m, p).Where(z => !z.Key.StartsWith("gap-") || z.Title.StartsWith("Below"))
                .Select(z => new Flag { Key = z.Key.Replace("gap-", ""), Good = z.Good, Detail = First(z.Detail) }).ToList();
        }
        /// <summary>The first sentence of a tip: what happened, without the advice after it.</summary>
        public static string First(string t) { int i = t.IndexOf(". "); return i < 0 ? t : t.Substring(0, i + 1); }

        /// <summary>What shows up in at least two matches (or in one, when there are only one or two), the most frequent first. ms is newest first.</summary>
        public static List<HeroHabit> Find(List<Match> ms, List<Player> ps)
        {
            int n = ms.Count; var won = ms.Select((m, i) => m.Won(ps[i].Team)).ToList(); var r = new List<HeroHabit>();
            foreach (var q in ms.SelectMany((m, i) => Flags(m, ps[i]).Select(z => new { I = i, z.Key, z.Good, z.Detail })).GroupBy(z => new { z.Key, z.Good }))
            {
                var on = new HashSet<int>(q.Select(z => z.I)); if (on.Count < 2 && n > 2) continue;
                var could = Enumerable.Range(0, n).Where(i => Counts(q.Key.Key, ms[i])).ToList(); var last = q.OrderBy(z => z.I).First();
                r.Add(new HeroHabit
                {
                    Key = q.Key.Key, Good = q.Key.Good, Games = on.Count, Of = could.Count, Where = could.Count < n && standard.Contains(q.Key.Key) ? "Standard games" : "games", W = on.Count(i => won[i] == true), L = on.Count(i => won[i] == false),
                    OtherW = could.Count(i => !on.Contains(i) && won[i] == true), OtherL = could.Count(i => !on.Contains(i) && won[i] == false), Last = ms[last.I], Example = last.Detail
                });
            }
            return r.OrderByDescending(h => h.Games / (double)h.Of).ThenByDescending(h => h.Games).ThenByDescending(h => h.L).ToList();
        }
    }

    /// <summary>The one mistake the player chose to work on, and whether it came up in the matches since.</summary>
    static class Focus
    {
        public class Result { public Match M; public bool CameUp; public string Detail; }
        public static string Key = ""; public static DateTime Since;
        /// <summary>Set by the window to save the choice.</summary>
        public static Action Changed;

        public static void Set(string key) { Key = key ?? ""; Since = DateTime.Now; if (Changed != null) Changed(); }
        public static string Encode() { return Key == "" ? "" : Key + "|" + Since.ToUniversalTime().Ticks; }
        public static void Decode(string t)
        {
            var a = (t ?? "").Split('|'); long k; Key = "";
            if (a.Length != 2 || !long.TryParse(a[1], out k) || k <= 0 || k >= DateTime.MaxValue.Ticks || Canvas.Label(a[0], false) == a[0]) return;
            Key = a[0]; Since = new DateTime(k, DateTimeKind.Utc).ToLocalTime();
        }
        /// <summary>How a match went for the focus, or null if it doesn't count: another mode, played before the focus was chosen, or left early by someone.</summary>
        public static Result Of(SteamData s, Match m, bool before = false)
        {
            var me = s.Me(m); if (Key == "" || me == null || Uneven.Skip(m) || !Patterns.Counts(Key, m) || m.Start >= Since == before) return null;
            var f = Patterns.Flags(m, me).FirstOrDefault(z => !z.Good && z.Key == Key);
            return new Result { M = m, CameUp = f != null, Detail = f == null ? "" : f.Detail };
        }
        /// <summary>Matches since the focus was chosen, newest first; with before, the last 20 from earlier.</summary>
        public static List<Result> Results(SteamData s, bool before)
        {
            return s.Matches.Values.OrderByDescending(m => m.Start).Select(m => Of(s, m, before)).Where(r => r != null).Take(before ? 20 : 1000).ToList();
        }
    }

    /// <summary>The matches played in one sitting.</summary>
    class Session
    {
        public List<Match> Ms; public List<Player> Ps; public int W, L; public double Score, Before; public int Earlier; public Match Best; public HeroHabit Habit;
        /// <summary>Time spent in matches, without the breaks between them.</summary>
        public TimeSpan Length { get { return TimeSpan.FromSeconds(Ms.Sum(m => (double)m.Dur)); } }

        /// <summary>The newest run of matches with less than three hours between them. ms is newest first.</summary>
        public static List<Match> Latest(List<Match> ms)
        {
            var r = new List<Match>();
            foreach (var m in ms) { if (r.Count > 0 && (r[r.Count - 1].Start - m.Start.AddSeconds(m.Dur)).TotalHours > 3) break; r.Add(m); }
            return r;
        }
        public static Session For(SteamData s, List<Match> all)
        {
            var x = new Session { Ms = Latest(all) }; if (x.Ms.Count == 0) return null; x.Ps = x.Ms.Select(s.Me).ToList();
            x.W = x.Ms.Where((m, i) => m.Won(x.Ps[i].Team) == true).Count(); x.L = x.Ms.Where((m, i) => m.Won(x.Ps[i].Team) == false).Count(); x.Score = x.Ps.Average(p => p.Score);
            var old = all.Skip(x.Ms.Count).Take(30).ToList(); x.Earlier = old.Count; x.Before = old.Count == 0 ? 0 : old.Average(m => s.Me(m).Score);
            x.Best = x.Ms.OrderByDescending(m => s.Me(m).Score).First(); x.Habit = x.Ms.Count < 3 ? null : Patterns.Find(x.Ms, x.Ps).FirstOrDefault(h => !h.Good);
            return x;
        }
    }
}
