using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;

namespace DeadlockReport
{
    /// <summary>The weekly recap, and what the app sends to Discord by itself: only when asked to, only what is new, and each thing once.</summary>
    static partial class Tests
    {
        /// <summary>A match of the player that ended that many hours before now.</summary>
        static Match Ended(long id, double hours, DateTime utc) { var m = Made(id, 4, 1, 3); m.Start = utc.AddHours(-hours).AddSeconds(-m.Dur).ToLocalTime(); return m; }
        static string Ids(IEnumerable<Match> l) { return string.Join(" ", l.Select(m => m.Id.ToString()).ToArray()); }
        /// <summary>The same with the settings of another region.</summary>
        static T In<T>(string region, Func<T> f) { var was = Thread.CurrentThread.CurrentCulture; try { Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo(region); return f(); } finally { Thread.CurrentThread.CurrentCulture = was; } }

        static void PostRules()
        {
            var mon = new DateTime(2026, 12, 14); Ok(Enumerable.Range(0, 7).All(d => Week.Monday(mon.AddDays(d).AddHours(23.9)) == mon) && Week.Monday(mon.AddDays(7)) == mon.AddDays(7) && Week.Monday(new DateTime(2026, 1, 1)) == new DateTime(2025, 12, 29), "a week runs from Monday to Sunday, also over the new year");
            Same(new[] { Week.Dates(new DateTime(2020, 3, 2)), Week.Dates(new DateTime(2020, 3, 30)), Week.Dates(new DateTime(2019, 12, 30), true), Week.Name(mon, mon.AddDays(5)), Week.Name(mon, mon.AddDays(7)), Week.Name(new DateTime(2020, 3, 2), mon) }, "2 – 8 March 2020 30 March – 5 April 2020 30 Dec – 5 Jan 2020 This week Last week 2 – 8 Mar 2020", "what a week is called");
            var end = new DateTime(2020, 3, 30); Ok(In("de-DE", () => Week.Dates(end)) == "30 März – 5 April 2020" && In("ar-SA", () => Week.Dates(end) == end.ToString("%d") + " – " + end.AddDays(6).ToString("%d MMMM yyyy")), "and in other regions, also where the month is another one: " + In("ar-SA", () => Week.Dates(end)));

            var now = DateTime.UtcNow; var a = new Autopost(); var s = Saves(100, Ended(1, 1, now), Ended(2, 30, now), Ended(3, 50, now)); s.Played.Add(9); Ok(!a.On && a.Waiting(s, now).Count == 0 && a.Recap(s, DateTime.Now, new List<long>()) == default(DateTime) && a.Encode() == "", "nothing is posted until it is switched on");
            a.SetMatches(true, s); now = DateTime.UtcNow; Ok(a.Matches && !a.Weeks && a.Above == 9 && a.Waiting(s, now).Count == 0, "switching it on posts nothing old"); var late = Ended(4, 0, now.AddSeconds(2)); s.Matches[4] = late; Ok(late.Start.ToUniversalTime() < a.Since && Ids(a.Waiting(s, now)) == "4", "a match that was running counts, because it ends afterwards");
            a.Since = now.AddDays(-9); Ok(Ids(a.Waiting(s, now)) == "1 4", "the oldest first, and nothing from before yesterday"); a.Done(1); Ok(Ids(a.Waiting(s, now)) == "4", "each match once"); s.Matches[5] = Ended(5, -3, now); Ok(Ids(a.Waiting(s, now)) == "4", "a wrong clock doesn't post the future"); s.Matches.Remove(5);
            var other = Ended(6, 1, now); other.Players[0].Account = 555; s.Matches[6] = other; var left = Ended(7, 2, now); left.Players[2].Left = 100; s.Matches[7] = left; Ok(left.Leavers.Count == 1 && Ids(a.Waiting(s, now)) == "7 4", "a match without you stays here, one that someone left is a match like any other"); var b = new Autopost(); b.Decode(a.Encode()); Ok(b.Since == a.Since && b.Since.Kind == DateTimeKind.Utc && b.Above == a.Above && !b.Weeks && Ids(b.Waiting(s, now)) == "7 4", "and it is remembered");
            for (int i = 0; i < 6; i++) s.Matches[20 + i] = Ended(20 + i, 1.9 - i * .3, now); Ok(Ids(a.Waiting(s, now)) == "24 25 4" && Ids(a.Waiting(s, now)) == "24 25 4", "after a break only the last three"); foreach (long id in new[] { 24, 25, 4 }) a.Done(id); Ok(a.Waiting(s, now).Count == 0, "and the ones before them don't follow later"); a.SetMatches(false, s); Ok(a.Encode() == "" && a.Waiting(s, now).Count == 0, "off is off");
            for (int i = 0; i < 500; i++) b.Done(1000 + i); Ok(b.Encode().Length < 1200, "the list of posted matches stays short"); foreach (var junk in new[] { null, "", "|||", "a|b|c|d", "1|2|3", "-1|0|0|", "9999999999999999999|0|0|", "0|0|" + long.MaxValue + "|", long.MaxValue + "|0|0|", "1|2|3|4|5" }) { b.Decode(junk); Ok(!b.On && b.Encode() == "", "an odd setting is off: " + junk); }
            b.Decode("5|0|7|x,,9,-3"); Ok(b.Matches && b.Weeks && b.Week.DayOfWeek == DayOfWeek.Monday && b.Encode().EndsWith("|9"), "and odd parts of one are skipped");

            // the recap: switched on on a Wednesday, so the first one is about that week and comes the Monday after
            Func<int, DateTime, Match> on = (id, at) => { var m = Made(id, 4, 1, 2); m.Start = at; return m; }; var none = new List<long>(); var wed = mon.AddDays(2).AddHours(20); var w = Saves(100, on(50, mon.AddDays(-3)), on(60, mon.AddDays(1)), on(61, mon.AddDays(6).AddHours(22))); var c = new Autopost(); c.SetWeeks(true, w, wed); var next = mon.AddDays(7).AddHours(9);
            Ok(c.Weeks && !c.Matches && c.Above == 61 && c.Recap(w, wed, none) == default(DateTime) && c.Recap(w, mon.AddDays(6).AddHours(23), none) == default(DateTime), "no recap before the week is over"); Ok(c.Recap(w, next, none) == mon && c.Recap(w, next.AddDays(4), none) == mon, "then it is due, whenever the app is opened"); Ok(c.Recap(w, next.AddDays(7), none) == default(DateTime), "but not a week too late");
            Ok(c.Recap(w, next, new List<long> { 62 }) == default(DateTime) && c.Recap(w, next, new List<long> { 55 }) == mon && c.Recap(w, next.AddHours(30), new List<long> { 62 }) == mon, "it waits a day for matches that may belong to it"); c.Week = mon; Ok(c.Recap(w, next, none) == default(DateTime), "once"); var empty = Saves(100, on(50, mon.AddDays(-3))); c.Week = mon.AddDays(-7); Ok(c.Recap(empty, next, none) == default(DateTime), "and not about a week without matches");
            b.Decode(c.Encode()); Ok(b.Week == c.Week && !b.Matches && b.Above == 61, "remembered too"); c.SetWeeks(false, w, next); Ok(c.Encode() == "", "off");
        }

        static void PostSends()
        {
            const string at = "http://localhost:48125/"; var l = new HttpListener(); l.Prefixes.Add(at); l.Start(); string body = ""; int again;
            var t = new Thread(() =>
            {
                while (true)
                {
                    HttpListenerContext c; try { c = l.GetContext(); } catch (HttpListenerException) { return; } catch (InvalidOperationException) { return; }
                    string p = c.Request.Url.AbsolutePath.Substring(1); body = new StreamReader(c.Request.InputStream, Encoding.UTF8).ReadToEnd(); if (p == "cut") { c.Response.Abort(); continue; } int code = int.Parse(p.Substring(0, 3)); c.Response.StatusCode = code; if (p.Length > 3) c.Response.Headers["Retry-After"] = p.Substring(4); try { c.Response.Close(); } catch (HttpListenerException) { }
                }
            }) { IsBackground = true }; t.Start();
            Func<string, string> send = p => { string err = Discord.Send(at + p, "text", new byte[] { 1, 2 }, out again); return again + " " + (err ?? "arrived"); };
            try
            {
                Same(new[] { send("204"), send("200") }, "0 arrived 0 arrived", "a post that arrived"); Same(new[] { send("404"), send("401") }, "-1 that webhook no longer exists -1 that webhook no longer exists", "a webhook that is gone"); Same(new[] { send("400"), send("413"), send("302") }, "-2 Discord didn't accept it (400) -2 Discord didn't accept it (413) -2 Discord answered 302", "one Discord won't take isn't sent twice");
                Same(new[] { send("429"), send("429/2"), send("429/120.5"), send("429/99999"), send("429/junk") }.Select(q => q.Split(' ')[0]), "30 30 120 3600 30", "it waits as long as Discord asks, up to an hour"); Ok(send("500").StartsWith("300 Discord has a problem") && send("503").StartsWith("300 "), "a problem on their side: later"); Ok(send("cut").StartsWith("-2 "), "a connection that breaks after everything was sent: it may have arrived, so not again");
                Ok(Discord.Send(at + "204", "only text", null, out again) == null && body.Contains("{\"content\":\"only text\"") && !body.Contains("filename"), "a message without a picture"); Discord.Send(at + "204", new string('a', 1500) + "\n" + new string('b', 1500), null, out again); Ok(body.Contains("aaa\",\"allowed_mentions\"") && !body.Contains("bbb"), "a text too long for Discord ends at a line"); Discord.Send(at + "204", new string('c', 5000), null, out again); Ok(body.Contains(new string('c', 1900) + "\"") && !body.Contains(new string('c', 1901)), "or at its limit");
            }
            finally { l.Stop(); }
            Ok(Discord.Send("http://127.0.0.1:9/", "text", null, out again) == "no connection to Discord" && again == 300, "without a connection it is tried again");
        }

        static void WeekPages()
        {
            bool demo = Program.Demo, count = Uneven.Count; Program.Demo = false; Uneven.Count = false;
            try
            {
                // 5 to 11 January 2026 is a week. Three matches in it, six the week before, one long ago, and one that someone left
                int id = 800; Func<int, int, int, bool, Match> make = (day, hero, kills, won) => { var m = Made(id++, 4, 1, kills); m.Start = new DateTime(2026, 1, 5).AddDays(day).AddHours(18 + id % 5); m.Players[0].Hero = hero; m.Players[0].Score = 40 + kills; m.Players[0].D = 2; Stat(m.Players[0], St.Damage, 9000 + kills); if (!won) m.Winner = 1; return m; };
                var l = new List<Match> { make(0, 1, 9, true), make(2, 1, 4, false), make(6, 2, 1, true) }; for (int i = 0; i < 6; i++) l.Add(make(-7 + i, 3, 5, i < 2)); l.Add(make(-40, 4, 1, true)); var gone = make(3, 1, 30, true); gone.Players[2].Left = 100; l.Add(gone); var s = Saves(100, l.ToArray()); var mon = new DateTime(2026, 1, 5); var w = Week.For(s, mon);
                Ok(Week.All(s).SequenceEqual(new[] { mon, mon.AddDays(-7), Week.Monday(mon.AddDays(-40)) }) && Week.For(s, mon.AddDays(7)) == null, "the weeks with matches, newest first"); Ok(w.Ms.Count == 3 && !w.Ms.Contains(gone) && w.W == 2 && w.L == 1 && w.Rate == "67%" && w.Time == "30 min" && w.Kda == "4.7 / 2.0 / 0.0" && w.Heroes[0].Key == 1 && w.Record(w.Heroes[0]) == "1–1" && w.Ms[w.Best] == l[0], "the numbers of a week, without the match someone left");
                Ok(w.Before.Ms.Count == 6 && w.Before.W == 2 && w.Before.Before == null && w.Before.Bests.Count == 0, "and the week before"); Ok(w.Bests.Any(b => b.Label == "Most kills" && b.Value == 9 && b.Was == 5) && w.Bests.All(b => b.M == l[0]) && Week.For(s, mon.AddDays(-7)).Bests.Count == 0, "bests that beat what was there before, and none in the first week");
                Uneven.Count = true; Ok(Week.For(s, mon).Ms.Count == 4, "unless those matches count"); Uneven.Count = false;

                var hits = new List<Hit>(); Match opened = null; int drawn = 0; var st = new OverviewState { Page = Canvas.WeekPageIndex }; Ok(Canvas.HomeNames[Canvas.WeekPageIndex] == "Weekly recap" && Canvas.HomeNames[Canvas.GuidePageIndex] == "Guide" && Canvas.HomeNames.Length == 6, "the pages are where they are looked for");
                Func<Canvas, float> page = c => { c.OpenDiscord = () => drawn += 100; return c.Overview(s, st, () => drawn++, m => opened = m); }; var t = Words(page, hits); string dates = Week.Dates(mon); Ok(t.Contains("Weekly recap") && t.Contains(dates) && t.Contains("2–1") && t.Contains("67%") && t.Contains("2–4 the week before") && t.Contains("from 33%") && t.Contains("Best match") && Any(t, "New personal best") && t.Contains("Mon 5") && t.Contains("Sun 11"), "the page: " + string.Join(" / ", t.Take(14).ToArray()));
                hits.First(h => (h.Tip ?? "").StartsWith(Assets.Hero(2) + ", won\n1 / 2 / 0")).Click(); Ok(opened == l[2], "a click on a match opens it"); On(page, "Open this match  →").Click(); Ok(opened == l[0], "and the best one has a link"); On(page, Week.Dates(mon.AddDays(-7), true)).Click(); Ok(st.Week == 1 && drawn == 1 && Any(Words(page), "Average K / D / A") && Words(page).Contains(Week.Dates(mon.AddDays(-7))), "the week before is one click away");
                On(page, "Post it to Discord every week").Click(); Ok(drawn == 101 && Words(c => { c.RecapPosts = true; return page(c); }).Contains("Posts itself to Discord every week"), "so is posting it by itself"); st.Week = 99; Ok(Words(page).Contains(Week.Dates(Week.Monday(mon.AddDays(-40)))), "a week that is gone shows the oldest"); st.Week = 0;
                t = Words(c => c.Overview(s, st, null, null), hits); Ok(t.Contains(dates) && !t.Contains("Weekly recap") && !Any(t, "→") && !Any(t, "Discord") && !Any(t, "Click") && !hits.Any(h => h.Click != null), "the picture has only the week"); string say = Discord.OverviewSummary(s, st); Ok(say.StartsWith("**The week of " + dates + "** · 3 matches · 30 min in matches\n**2–1** (67% won, 33% the week before), average grade") && say.Contains("Most played: " + Assets.Hero(1) + " ×2 (1–1), " + Assets.Hero(2) + " ×1 (1–0)") && say.Contains("\n🏆 New personal bests: ") && say.Contains("most kills (9)"), "and the text for Discord: " + say);
                s.Names[100] = "Me_*"; Ok(Discord.OverviewSummary(s, st).StartsWith("**Me\\_\\*'s week, " + dates + "**"), "with the name kept harmless"); Program.Demo = true; Ok(Words(c => c.Overview(s, st, null, null)).Any(q => q.StartsWith("Lunar's week  ·  3 matches")), "and hidden in demo mode"); Program.Demo = false;
                st.Week = 0; const string note = "1 match that someone left early isn't counted here."; Ok(Words(page).Contains(note) && !Any(Words(c => c.Overview(s, st, null, null)), "left early"), "the page says what it leaves out"); st.Week = 1; Ok(!Any(Words(page), "left early"), "only in that week"); st.Week = 0;
                var only = make(9, 1, 1, true); only.Players[2].Left = 100; s.Matches[only.Id] = only; On(page, "Count it").Click(); Ok(Uneven.Count && st.Week == 1 && Words(page).Contains("Includes 1 match that someone left early.") && Any(Words(page), "4 matches"), "one click counts it, and the week stays the same"); Uneven.Count = false; st.Week = 0; s.Matches.Remove(only.Id);

                // a day with more matches than fit, and seven weeks to page through
                for (int i = 0; i < 14; i++) { var m = make(1, 5 + i % 7, 1, i % 2 == 0); m.Start = mon.AddDays(1).AddHours(1 + i); s.Matches[m.Id] = m; } for (int i = 8; i < 13; i++) { var m = make(-7 * i, 1, 1, true); s.Matches[m.Id] = m; } t = Words(page); Ok(t.Contains("and 2 more") && Any(t, " other heroes") && t.Contains("Older") && !t.Contains("Newer"), "a long day, many heroes, and more weeks"); On(page, "Older").Click(); Ok(st.Week == 4 && Words(page).Contains("Newer") && Words(page).Contains("Older") == (Week.All(s).Count > 8), "further back"); On(page, "Newer").Click(); Ok(st.Week == 3, "and forward again");
            }
            finally { Program.Demo = demo; Uneven.Count = count; }
        }
    }
}
