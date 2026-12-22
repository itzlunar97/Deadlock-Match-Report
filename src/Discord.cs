using System;
using System.Drawing;
using System.Drawing.Imaging;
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
            string nm = s.NameOf(p), who = Assets.Hero(p.Hero) + (nm == null ? "" : " (" + Escape(nm) + ")");
            return "**" + (w == null ? "No result" : w.Value ? "Victory" : "Defeat") + "** · " + m.ModeName
                + (m.Rounds.Count > 0 ? " " + m.RoundWins(p.Team) + "–" + m.RoundWins(1 - p.Team) : "") + " · " + Analysis.Clock(m.Dur) + "\n"
                + who + ": **" + p.K + "/" + p.D + "/" + p.A + "**, " + Analysis.N(p.Cur(St.Damage)) + " damage, "
                + Analysis.Pct(Analysis.KillPart(m, p)) + " kill participation, impact " + p.Score.ToString("0") + (p.Macro == null ? "" : ", macro " + p.Macro.Score.ToString("0")) + Bests(s, m, p);
        }
        /// <summary>The home page as a short message: record, win rate and most played heroes.</summary>
        public static string OverviewSummary(SteamData s, OverviewState st)
        {
            var ms = Canvas.Mine(s, st); var ps = ms.Select(s.Me).ToList();
            if (ms.Count == 0) return "No matches yet";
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

        public static void Post(string url, string text, byte[] png)
        {
            string edge = "----report" + Guid.NewGuid().ToString("N");
            var rq = Net.Request(new Uri(url), 30000);          // never redirected: the report goes to Discord or nowhere
            rq.Method = "POST"; rq.ContentType = "multipart/form-data; boundary=" + edge;
            using (var m = new MemoryStream())
            {
                Action<string> w = t => { var b = Encoding.UTF8.GetBytes(t); m.Write(b, 0, b.Length); };
                w("--" + edge + "\r\nContent-Disposition: form-data; name=\"payload_json\"\r\nContent-Type: application/json\r\n\r\n");
                w("{\"content\":" + Json(text) + ",\"allowed_mentions\":{\"parse\":[]}}\r\n");
                w("--" + edge + "\r\nContent-Disposition: form-data; name=\"files[0]\"; filename=\"deadlock-report.png\"\r\nContent-Type: image/png\r\n\r\n");
                m.Write(png, 0, png.Length);
                w("\r\n--" + edge + "--\r\n");
                rq.ContentLength = m.Length;
                using (var s = rq.GetRequestStream()) m.WriteTo(s);
            }
            using (var rs = (HttpWebResponse)rq.GetResponse())
                if ((int)rs.StatusCode >= 300) throw new WebException("Discord answered " + (int)rs.StatusCode);
        }
    }
}
