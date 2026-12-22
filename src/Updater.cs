using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace DeadlockReport
{
    /// <summary>A published version on GitHub and its exe.</summary>
    class Release
    {
        public Version Ver; public string Tag = "", Notes = "", Page = "", Url = "", Sha256 = "", ShaUrl = "";
        public long Size;
    }

    /// <summary>
    /// Checks the GitHub repository's latest release and replaces this exe with it. Windows won't let a running exe
    /// be overwritten, but it can be renamed: the old one becomes .old, the new one takes its name, and the app restarts.
    /// Every download is checked against the SHA-256 that GitHub publishes for the file before it is used.
    /// </summary>
    static class Updater
    {
        public const string Repo = "itzlunar97/Deadlock-Match-Report";
        public const string Asset = "DeadlockMatchReport.exe";
        public static string ReleasesPage { get { return "https://github.com/" + Repo + "/releases/latest"; } }
        /// <summary>The feedback form with this app's version already filled in.</summary>
        public static string IssuesPage { get { return "https://github.com/" + Repo + "/issues/new?template=feedback.yml&version=" + Show(Current); } }

        /// <summary>This build's version as major.minor.patch.</summary>
        public static Version Current
        {
            get { var v = Assembly.GetExecutingAssembly().GetName().Version; return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }
        }
        public static string Show(Version v) { return v.Major + "." + v.Minor + "." + Math.Max(0, v.Build); }

        /// <summary>"v1.2.0" or "1.2" to a version, or null.</summary>
        public static Version ParseTag(string tag)
        {
            var m = Regex.Match(tag ?? "", @"^v?(\d+)\.(\d+)(?:\.(\d+))?$");
            if (!m.Success) return null;
            return new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0);
        }

        static HttpWebRequest Request(string url, int timeout)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;    // TLS 1.2
            var rq = (HttpWebRequest)WebRequest.Create(url);
            rq.UserAgent = "DeadlockMatchReport/" + Show(Current); rq.Timeout = timeout; rq.ReadWriteTimeout = timeout;
            return rq;
        }

        /// <summary>The newest published release, or null when the repository has none with an exe.</summary>
        public static Release Latest()
        {
            var rq = Request("https://api.github.com/repos/" + Repo + "/releases/latest", 15000);
            rq.Accept = "application/vnd.github+json";
            try
            {
                using (var rs = rq.GetResponse()) using (var r = new StreamReader(rs.GetResponseStream(), Encoding.UTF8)) return Parse(r.ReadToEnd());
            }
            catch (WebException e)
            {
                var h = e.Response as HttpWebResponse;
                if (h != null && h.StatusCode == HttpStatusCode.NotFound) return null;
                throw;
            }
        }

        /// <summary>Reads GitHub's release JSON. Drafts, pre-releases and releases without our exe are ignored.</summary>
        public static Release Parse(string json)
        {
            var d = new JavaScriptSerializer { MaxJsonLength = 8 << 20 }.DeserializeObject(json) as Dictionary<string, object>;
            if (d == null || Bool(d, "draft") || Bool(d, "prerelease")) return null;
            var r = new Release { Tag = Str(d, "tag_name"), Notes = Str(d, "body"), Page = Str(d, "html_url") };
            r.Ver = ParseTag(r.Tag);
            if (r.Ver == null) return null;
            var assets = d.ContainsKey("assets") ? d["assets"] as object[] : null;
            if (assets == null) return null;
            string prefix = "https://github.com/" + Repo + "/releases/download/";
            foreach (var o in assets.OfType<Dictionary<string, object>>())
            {
                string name = Str(o, "name"), url = Str(o, "browser_download_url");
                if (!url.StartsWith(prefix, StringComparison.Ordinal)) continue;     // only files from this repository
                if (name == Asset)
                {
                    r.Url = url; r.Size = o.ContainsKey("size") ? Convert.ToInt64(o["size"], CultureInfo.InvariantCulture) : 0;
                    string dg = Str(o, "digest");
                    if (dg.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) r.Sha256 = dg.Substring(7).ToLowerInvariant();
                }
                else if (name == Asset + ".sha256") r.ShaUrl = url;
            }
            return r.Url == "" ? null : r;
        }
        static string Str(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? v.ToString() : ""; }
        static bool Bool(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is bool && (bool)v; }

        public static bool Newer(Release r) { return r != null && r.Ver > Current; }

        /// <summary>The release notes as plain text, without Markdown links, images or emphasis, cut to a readable length.</summary>
        public static string Plain(string md, int max)
        {
            string s = md ?? "";
            s = Regex.Replace(s, @"!\[[^\]]*\]\([^)]*\)", "");                 // images
            s = Regex.Replace(s, @"\[([^\]]+)\]\([^)]*\)", "$1");              // links keep their text
            s = Regex.Replace(s, @"(\*\*|__|`)", "");
            s = Regex.Replace(s, @"^#+\s*", "", RegexOptions.Multiline);
            s = Regex.Replace(s, @"^(\s*)[-*]\s+", "$1• ", RegexOptions.Multiline);
            s = Regex.Replace(s.Replace("\r\n", "\n"), @"\n{3,}", "\n\n").Trim();
            if (s.Length > max) { int cut = s.LastIndexOf('\n', max); s = s.Substring(0, cut > max / 2 ? cut : max).TrimEnd() + "\n…"; }
            return s.Replace("\n", Environment.NewLine);
        }

        /// <summary>
        /// Downloads the release's exe next to this one as .new and checks its size and SHA-256.
        /// Throws if the file can't be verified; a file that fails the check is deleted.
        /// </summary>
        public static string Download(Release r, string exe, Action<int> progress)
        {
            string sha = r.Sha256;
            if (sha == "" && r.ShaUrl != "")
                using (var rs = Request(r.ShaUrl, 15000).GetResponse()) using (var rd = new StreamReader(rs.GetResponseStream()))
                    sha = (rd.ReadToEnd().Trim().Split(' ', '\t', '*').FirstOrDefault() ?? "").ToLowerInvariant();
            if (!Regex.IsMatch(sha, "^[0-9a-f]{64}$")) throw new InvalidDataException("the release has no checksum to verify the download against");

            string tmp = exe + ".new";
            if (File.Exists(tmp)) File.Delete(tmp);
            try
            {
                using (var rs = Request(r.Url, 60000).GetResponse())
                using (var src = rs.GetResponseStream())
                using (var dst = File.Create(tmp))
                using (var h = SHA256.Create())
                {
                    long total = rs.ContentLength > 0 ? rs.ContentLength : r.Size, got = 0; var buf = new byte[81920]; int n, last = -1;
                    if (total > 64L << 20) throw new InvalidDataException("the download is unexpectedly large");
                    while ((n = src.Read(buf, 0, buf.Length)) > 0)
                    {
                        dst.Write(buf, 0, n); h.TransformBlock(buf, 0, n, null, 0); got += n;
                        if (got > 64L << 20) throw new InvalidDataException("the download is unexpectedly large");
                        int pct = total > 0 ? (int)(got * 100 / total) : 0;
                        if (pct != last && progress != null) { last = pct; progress(pct); }
                    }
                    h.TransformFinalBlock(buf, 0, 0);
                    string hex = BitConverter.ToString(h.Hash).Replace("-", "").ToLowerInvariant();
                    if (r.Size > 0 && got != r.Size) throw new InvalidDataException("the download is incomplete");
                    if (hex != sha) throw new InvalidDataException("the download doesn't match the published checksum");
                }
                return tmp;
            }
            catch { try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { } throw; }
        }

        /// <summary>True if files can be created in the exe's folder, which a self-update needs.</summary>
        public static bool CanWrite(string exe)
        {
            try
            {
                string probe = Path.Combine(Path.GetDirectoryName(exe), ".dmr-write-test-" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(probe, ""); File.Delete(probe); return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        /// <summary>Puts the verified new exe in place of the running one; on failure the old one is put back.</summary>
        public static void Swap(string exe, string fresh)
        {
            string old = exe + ".old";
            if (File.Exists(old)) File.Delete(old);
            File.Move(exe, old);
            try { File.Move(fresh, exe); }
            catch { File.Move(old, exe); throw; }
        }

        /// <summary>Removes what an update left behind. The old process may still be closing, so this retries for a while.</summary>
        public static void CleanUp(string exe)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                foreach (string f in new[] { exe + ".old", exe + ".new" })
                    for (int i = 0; i < 20 && File.Exists(f); i++)
                    {
                        try { File.Delete(f); }
                        catch (IOException) { Thread.Sleep(500); }
                        catch (UnauthorizedAccessException) { Thread.Sleep(500); }
                    }
            });
        }
    }
}
