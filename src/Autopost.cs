using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>
    /// What goes to the player's Discord channel by itself: every new match, and last week's recap. Both are off until the player switches
    /// them on. This only decides what is due and remembers what was sent; the window does the sending.
    /// </summary>
    class Autopost
    {
        /// <summary>After a break without the app at most this many matches are posted, the newest, so that a channel is never flooded.</summary>
        public const int Few = 3;
        /// <summary>Since when new matches are posted (UTC). Empty while that is off.</summary>
        public DateTime Since;
        /// <summary>The Monday of the last week that needs no recap any more. Empty while that is off.</summary>
        public DateTime Week;
        /// <summary>The highest match number known when it was switched on. Anything above it is new.</summary>
        public long Above;
        readonly List<long> done = new List<long>();

        public bool Matches { get { return Since != default(DateTime); } }
        public bool Weeks { get { return Week != default(DateTime); } }
        public bool On { get { return Matches || Weeks; } }

        /// <summary>From now on: matches that are already over are never posted.</summary>
        public void SetMatches(bool on, SteamData s) { if (on == Matches) return; Newest(s); Since = on ? DateTime.UtcNow : default(DateTime); }
        /// <summary>The first recap is the one of the week it was switched on in.</summary>
        public void SetWeeks(bool on, SteamData s, DateTime now) { if (on == Weeks) return; Newest(s); Week = on ? DeadlockReport.Week.Monday(now).AddDays(-7) : default(DateTime); }
        void Newest(SteamData s) { if (!On) Above = s.Matches.Keys.Concat(s.Played).DefaultIfEmpty(0).Max(); }

        static DateTime End(Match m) { return m.Start.ToUniversalTime().AddSeconds(m.Dur); }
        /// <summary>New matches that still have to be posted, the oldest first. None is older than a day.</summary>
        public List<Match> Waiting(SteamData s, DateTime utc)
        {
            if (!Matches) return new List<Match>();
            var l = s.Matches.Values.Where(m => s.Me(m) != null && !m.Empty && !done.Contains(m.Id) && End(m) >= Since && End(m) > utc.AddHours(-24) && End(m) < utc.AddHours(1)).OrderByDescending(m => m.Start).ToList();
            foreach (var m in l.Skip(Few)) Done(m.Id); return l.Take(Few).Reverse().ToList();
        }
        public void Done(long id) { if (done.Contains(id)) return; done.Add(id); if (done.Count > 200) done.RemoveAt(0); }

        /// <summary>
        /// Last week's Monday when its recap is due, otherwise empty. missing are matches the app knows of and has no file for. While some
        /// may belong to that week the recap waits for them, but not past Tuesday noon.
        /// </summary>
        public DateTime Recap(SteamData s, DateTime now, List<long> missing)
        {
            var monday = DeadlockReport.Week.Monday(now); var last = monday.AddDays(-7); if (!Weeks || last <= Week) return default(DateTime); var w = DeadlockReport.Week.For(s, last); if (w == null) return default(DateTime);
            long first = w.Ms.Min(m => m.Id); return now < monday.AddHours(36) && missing.Any(id => id > first) ? default(DateTime) : last;
        }

        // ---- saved with the settings ----
        public string Encode() { return !On ? "" : string.Join("|", new[] { Since.Ticks, Above, Week.Ticks }.Select(v => v.ToString(CultureInfo.InvariantCulture)).ToArray()) + "|" + string.Join(",", done.Select(v => v.ToString(CultureInfo.InvariantCulture)).ToArray()); }
        public void Decode(string t)
        {
            Since = Week = default(DateTime); Above = 0; done.Clear(); var f = (t ?? "").Split('|'); if (f.Length != 4) return; var v = new long[3];
            for (int i = 0; i < 3; i++) if (!long.TryParse(f[i], NumberStyles.None, CultureInfo.InvariantCulture, out v[i]) || i != 1 && v[i] > DateTime.MaxValue.AddDays(-30).Ticks) return;
            Above = v[1]; if (v[0] > 0) Since = new DateTime(v[0], DateTimeKind.Utc); if (v[2] > 0) Week = DeadlockReport.Week.Monday(new DateTime(Math.Max(v[2], TimeSpan.TicksPerDay * 30)));
            long id; foreach (var d in f[3].Split(',')) if (long.TryParse(d, NumberStyles.None, CultureInfo.InvariantCulture, out id)) Done(id);
        }
    }
}
