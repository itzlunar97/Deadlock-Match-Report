using System;
using System.IO;
using System.Net;

namespace DeadlockReport
{
    /// <summary>
    /// Every connection the app makes starts here. It talks to three places: GitHub for updates, deadlock-api.com for matches and for how
    /// everyone did on a hero, and the player's own Discord webhook. Each is used only after the player asked for it or agreed to it.
    /// </summary>
    static class Net
    {
        /// <summary>A request that uses TLS 1.2 and nothing older. Left alone, .NET would still accept SSL 3 and TLS 1.0 here.</summary>
        public static HttpWebRequest Request(Uri to, int timeout)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            var rq = (HttpWebRequest)WebRequest.Create(to);
            rq.UserAgent = "DeadlockMatchReport"; rq.Timeout = rq.ReadWriteTimeout = timeout; rq.AllowAutoRedirect = false;
            return rq;
        }

        /// <summary>Opens a download. Files on GitHub are handed on to its storage, so a few redirects are followed.</summary>
        public static HttpWebResponse Open(string url, int timeout, string accept = null)
        {
            var at = new Uri(url);
            for (int hops = 0; ; hops++)
            {
                var rq = Request(at, timeout); if (accept != null) rq.Accept = accept;
                var rs = (HttpWebResponse)rq.GetResponse(); int code = (int)rs.StatusCode;
                if (code < 300 || code > 399) return rs;
                string to = rs.Headers["Location"]; rs.Close();
                if (hops == 5) throw new InvalidDataException("the site keeps passing the download on");
                at = Next(at, to);
            }
        }
        /// <summary>Where a redirect leads. Only encrypted addresses are accepted, whatever the site says.</summary>
        public static Uri Next(Uri from, string to)
        {
            Uri u;
            if (string.IsNullOrEmpty(to) || !Uri.TryCreate(from, to, out u) || u.Scheme != "https" || u.UserInfo != "") throw new InvalidDataException("the site passed the download on to an address that isn't safe");
            return u;
        }

        /// <summary>Reads a whole answer. Gives up when it is larger than it should be, or when it only trickles in.</summary>
        public static byte[] Read(string url, int timeout, int most, string accept = null)
        {
            using (var rs = Open(url, timeout, accept))
            using (var s = rs.GetResponseStream())
            using (var o = new MemoryStream())
            {
                var b = new byte[65536]; int n; var w = System.Diagnostics.Stopwatch.StartNew();
                while ((n = s.Read(b, 0, b.Length)) > 0)
                {
                    if (o.Length + n > most) throw new InvalidDataException("the answer is unexpectedly large");
                    if (w.ElapsedMilliseconds > 4L * timeout) throw new InvalidDataException("the site is too slow");
                    o.Write(b, 0, n);
                }
                return o.ToArray();
            }
        }
    }
}
