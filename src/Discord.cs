using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace DeadlockReport
{
    static class Discord
    {
        /// <summary>Only real Discord webhook addresses are accepted, so a report can't be sent elsewhere by mistake.</summary>
        public static bool IsWebhook(string url)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" && u.UserInfo == "" && u.IsDefaultPort
                && new[] { "discord.com", "discordapp.com", "ptb.discord.com", "canary.discord.com" }.Contains(u.Host.ToLowerInvariant())
                && u.AbsolutePath.StartsWith("/api/webhooks/", StringComparison.Ordinal);
        }

        /// <summary>Short message in Discord markdown.</summary>
        public static string Summary(SteamData s, Match m, Player p)
        {
            bool? w = m.Won(p.Team);
            string nm = s.NameOf(p), who = Assets.Hero(p.Hero) + (nm == null ? "" : " (" + Escape(nm) + ")"); if (m.Empty) return "**Called off before it began** · " + m.ModeName + " · " + Analysis.Clock(m.Dur) + "\n" + who;
            return "**" + (w == null ? "No result" : w.Value ? "Victory" : "Defeat") + "** · " + m.ModeName
                + (m.Rounds.Count > 0 ? " " + m.RoundWins(p.Team) + "–" + m.RoundWins(1 - p.Team) : "") + " · " + Analysis.Clock(m.Dur) + Left(m, p) + "\n"
                + who + ": **" + p.K + "/" + p.D + "/" + p.A + "**, " + Analysis.N(p.Cur(St.Damage)) + " damage, "
                + Analysis.Pct(Analysis.KillPart(m, p)) + " kill participation, impact " + p.Score.ToString("0") + (p.Macro == null ? "" : ", macro " + p.Macro.Score.ToString("0")) + Everyone.Say(m, p) + High(m, p) + Bests(s, m, p);
        }
        /// <summary>The match's two best moments.</summary>
        static string High(Match m, Player p)
        {
            var l = Highlights.Top(Highlights.Of(m, p), 2); return l.Count == 0 ? "" : "\n⭐ " + string.Join(", ", l.Select((h, i) => (i == 0 ? h.Title : char.ToLowerInvariant(h.Title[0]) + h.Title.Substring(1)) + " (" + h.Sub.Replace("  ·  ", ", ") + ")").ToArray());
        }
        /// <summary>Who left early, if anyone did: it changes how the result reads.</summary>
        static string Left(Match m, Player p)
        {
            var l = m.Leavers; if (l.Count == 0) return ""; if (l.Count > 1) return " · " + l.Count + " players left early";
            return " · " + (l[0] == p ? "left" : l[0].Team == p.Team ? "a teammate left" : "an enemy left") + " at " + Analysis.Clock(l[0].Left);
        }
        /// <summary>The home page as a short message: record, win rate and most played heroes.</summary>
        public static string OverviewSummary(SteamData s, OverviewState st)
        {
            var ms = Canvas.Mine(s, st); var ps = ms.Select(s.Me).ToList();
            if (ms.Count == 0) return "No matches yet";
            if (st.Page == Canvas.WeekPageIndex) { var weeks = Week.All(s); return WeekSummary(s, Week.For(s, weeks[Math.Max(0, Math.Min(weeks.Count - 1, st.Week))])); }
            if (st.Page == Canvas.HeroPageIndex)
            {
                var played = HeroReport.Played(s, ms); var r = HeroReport.For(s, ms, played.Any(q => q.Key == st.Hero) ? st.Hero : played[0].Key); string me = s.NameOf(r.Ps[0]);
                return "**" + (me == null ? r.Name : Escape(me) + " on " + r.Name) + "** · " + r.Games + " match" + (r.Games == 1 ? "" : "es") + (st.Mode == "all" ? "" : " of " + Canvas.ModeLabel(st.Mode)) + Span(s, st, ms) + "\n"
                    + string.Join("\n", r.Lines.Select(q => (q.Tone > 0 ? "✅ " : q.Tone < 0 ? "🔸 " : "▫️ ") + "**" + q.Label + ":** " + q.Text).ToArray());
            }
            int w = ms.Where((m, i) => m.Won(ps[i].Team) == true).Count(), l = ms.Where((m, i) => m.Won(ps[i].Team) == false).Count();
            string nm = s.NameOf(ps[0]); double imp = ps.Average(p => p.Score); var mac = ps.Where(p => p.Macro != null).Select(p => p.Macro.Score).ToList();
            return "**" + (nm == null ? "Overview" : Escape(nm)) + "** · " + ms.Count + " match" + (ms.Count == 1 ? "" : "es") + (st.Mode == "all" ? "" : " of " + Canvas.ModeLabel(st.Mode)) + Span(s, st, ms) + "\n"
                + "**" + w + "–" + l + "**" + (w + l > 0 ? " (" + Analysis.Pct(w / (double)(w + l)) + " won)" : "") + ", average grade " + Analysis.Grade(imp) + " (" + imp.ToString("0") + ")" + (mac.Count == 0 ? "" : ", macro " + Analysis.Grade(mac.Average()) + " (" + mac.Average().ToString("0") + ")") + ". Most played: "
                + string.Join(", ", ps.GroupBy(p => p.Hero).OrderByDescending(g => g.Count()).Take(3).Select(g => Assets.Hero(g.Key) + " ×" + g.Count()).ToArray());
        }
        /// <summary>A week as a short message.</summary>
        public static string WeekSummary(SteamData s, Week w)
        {
            string nm = s.NameOf(w.Ps[0]); var top = Highlights.Best(s, w.Ms, 2); var b = w.Before;
            return "**" + (nm == null ? "The week of " : Escape(nm) + "'s week, ") + Week.Dates(w.From) + "** · " + w.Ms.Count + " match" + (w.Ms.Count == 1 ? "" : "es") + " · " + w.Time + " in matches\n"
                + "**" + w.W + "–" + w.L + "**" + (w.W + w.L > 0 ? " (" + w.Rate + " won" + (b == null || b.W + b.L == 0 ? "" : ", " + b.Rate + " the week before") + ")" : "") + ", average grade " + Analysis.Grade(w.Score) + " (" + w.Score.ToString("0") + "). Most played: "
                + string.Join(", ", w.Heroes.Take(3).Select(g => Assets.Hero(g.Key) + " ×" + g.Count() + " (" + w.Record(g) + ")").ToArray())
                + (top.Count == 0 ? "" : "\n⭐ " + string.Join(", ", top.Select((h, i) => (i == 0 ? h.Title : char.ToLowerInvariant(h.Title[0]) + h.Title.Substring(1)) + " on " + Assets.Hero(s.Me(h.M).Hero) + " (" + h.Sub.Replace("  ·  ", ", ") + ")").ToArray()))
                + (w.Bests.Count == 0 ? "" : "\n🏆 New personal best" + (w.Bests.Count == 1 ? "" : "s") + ": " + string.Join(", ", w.Bests.Take(3).Select(q => char.ToLowerInvariant(q.Label[0]) + q.Label.Substring(1) + " (" + q.Show + ")").ToArray()) + (w.Bests.Count > 3 ? " and " + (w.Bests.Count - 3) + " more" : ""));
        }
        /// <summary>Which stretch of time the numbers cover, when it isn't everything.</summary>
        static string Span(SteamData s, OverviewState st, System.Collections.Generic.List<Match> ms)
        {
            return st.Period == "all" || ms.Count == Canvas.Mine(s, new OverviewState { Mode = st.Mode }).Count ? "" : st.Period == "session" ? " in one session on " + ms[ms.Count - 1].Start.ToString("d MMM") : ", " + Canvas.PeriodLabel(st.Period).ToLowerInvariant();
        }
        static string Bests(SteamData s, Match m, Player p)
        {
            var l = p == s.Me(m) ? Records.Set(s, m) : new System.Collections.Generic.List<Best>();
            return l.Count == 0 ? "" : "\n🏆 New personal best" + (l.Count == 1 ? "" : "s") + ": " + string.Join(", ", l.Take(3).Select(b => char.ToLowerInvariant(b.Label[0]) + b.Label.Substring(1) + " (" + b.Show + ")").ToArray()) + (l.Count > 3 ? " and " + (l.Count - 3) + " more" : "");
        }
        public static string SummaryWithTips(SteamData s, Match m, Player p)
        {
            var sb = new StringBuilder(Summary(s, m, p));
            foreach (var i in Analysis.For(m, p).Where(i => i.Good).Take(2)) sb.Append("\n✅ " + i.Title + ": " + i.Detail);
            foreach (var i in Analysis.For(m, p).Where(i => !i.Good).Take(3)) sb.Append("\n🔸 " + i.Title + ": " + i.Detail);
            return sb.ToString();
        }
        /// <summary>
        /// A Steam name can be anything its owner likes. This keeps one from becoming bold text, a link, a picture or an invite, and the
        /// invisible space after an @ keeps it from calling everyone, also when the text is pasted by hand.
        /// </summary>
        public static string Escape(string s) { foreach (char c in "\\*_~`|<>[]()#:/") s = s.Replace(c.ToString(), "\\" + c); return s.Replace("@", "@\u200B"); }

        public static byte[] Png(Bitmap b) { using (var m = new MemoryStream()) { b.Save(m, ImageFormat.Png); return m.ToArray(); } }

        static string Json(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char c in s)
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 32 || c > 126) b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            return b.Append('"').ToString();
        }

        /// <summary>Another try makes no sense: the webhook is gone, or Discord won't take this post or may already have it.</summary>
        public const int Gone = -1, Never = -2;
        /// <summary>Posts a text, with a picture unless png is empty. Nothing comes back when it arrived, otherwise what went wrong, and in again after how many seconds another try makes sense.</summary>
        public static string Send(string url, string text, byte[] png, out int again)
        {
            bool sent = false; again = 300;
            try { Post(url, text, png, () => sent = true); again = 0; return null; }
            catch (WebException e)
            {
                var r = e.Response as HttpWebResponse; int code = r == null ? 0 : (int)r.StatusCode; double s;
                if (code == 401 || code == 404) { again = Gone; return "that webhook no longer exists"; }
                if (code == 429) { again = double.TryParse(r.Headers["Retry-After"], NumberStyles.Float, CultureInfo.InvariantCulture, out s) && s > 30 ? (int)Math.Min(3600, s) : 30; return "Discord asked to slow down, try again shortly"; }
                if (code >= 500) return "Discord has a problem right now, try again later"; if (code > 0) { again = Never; return "Discord didn't accept it (" + code + ")"; }
                if (sent) again = Never; return e.Status == WebExceptionStatus.NameResolutionFailure || e.Status == WebExceptionStatus.ConnectFailure || e.Status == WebExceptionStatus.ProxyNameResolutionFailure ? "no connection to Discord" : e.Message;      // cut off after everything was sent: it may well be there, and twice is worse than not at all
            }
            catch (IOException e) { if (sent) again = Never; return e.Message; }
        }
        static void Post(string url, string text, byte[] png, Action sent)
        {
            if (text.Length > 1900) { int cut = text.LastIndexOf('\n', 1900); text = text.Substring(0, cut > 0 ? cut : 1900); }      // Discord takes 2,000 characters
            string edge = "----report" + Guid.NewGuid().ToString("N");
            var rq = Net.Request(new Uri(url), 30000);          // never redirected: the report goes to Discord or nowhere
            rq.Method = "POST"; rq.ContentType = "multipart/form-data; boundary=" + edge;
            using (var m = new MemoryStream())
            {
                Action<string> w = t => { var b = Encoding.UTF8.GetBytes(t); m.Write(b, 0, b.Length); };
                w("--" + edge + "\r\nContent-Disposition: form-data; name=\"payload_json\"\r\nContent-Type: application/json\r\n\r\n");
                w("{\"content\":" + Json(text) + ",\"allowed_mentions\":{\"parse\":[]}}\r\n");
                if (png != null)
                {
                    w("--" + edge + "\r\nContent-Disposition: form-data; name=\"files[0]\"; filename=\"deadlock-report.png\"\r\nContent-Type: image/png\r\n\r\n");
                    m.Write(png, 0, png.Length); w("\r\n");
                }
                w("--" + edge + "--\r\n");
                rq.ContentLength = m.Length;
                using (var s = rq.GetRequestStream()) m.WriteTo(s);
            }
            sent();
            using (var rs = (HttpWebResponse)rq.GetResponse())
                if ((int)rs.StatusCode >= 300) throw new WebException("Discord answered " + (int)rs.StatusCode);
        }
    }
}
