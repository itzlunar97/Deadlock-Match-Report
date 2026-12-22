using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DeadlockReport
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        /// <summary>
        /// --demo: for screenshots. You appear as "Lunar", everyone else by hero, match numbers are hidden,
        /// the default look is used and nothing is saved.
        /// </summary>
        public static bool Demo;
        /// <summary>--updated: started by the updater after it replaced the exe.</summary>
        public static bool Updated;
        [STAThread]
        static void Main(string[] args)
        {
            Demo = args.Contains("--demo"); Updated = args.Contains("--updated");
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    /// <summary>Small key=value file. The webhook is encrypted for this Windows user, because anyone holding it can post to the channel.</summary>
    class Settings
    {
        public string Webhook = ""; public bool OnlineOk; public Look Look = new Look();
        public int Updates;                                     // 0 not asked yet, 1 check automatically, 2 don't
        public string SkipTag = ""; public DateTime Checked;
        readonly string file;
        public Settings(string dir)
        {
            file = Path.Combine(dir, "settings.txt");
            if (!File.Exists(file)) return;
            bool noTips = false, themed = false;
            foreach (var l in File.ReadAllLines(file))
            {
                int i = l.IndexOf('=');
                if (i < 0) continue;
                string k = l.Substring(0, i), v = l.Substring(i + 1);
                if (k == "tips") noTips = v == "0";               // written by version 1
                else if (k == "look") { var q = Look.Decode(v); if (q != null) { Look = q; themed = true; } }
                else if (k == "online") OnlineOk = v == "1";
                else if (k == "updates") int.TryParse(v, out Updates);
                else if (k == "skip") SkipTag = v;
                else if (k == "checked") { long t; if (long.TryParse(v, out t) && t > 0 && t < DateTime.MaxValue.Ticks) Checked = new DateTime(t, DateTimeKind.Utc); }
                else if (k == "webhook" && v != "")
                    try { Webhook = Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(v), null, DataProtectionScope.CurrentUser)); }
                    catch (CryptographicException) { }
                    catch (FormatException) { }
            }
            if (noTips && !themed) Look.Hidden.Add("tips");
        }
        public void Save()
        {
            if (Program.Demo) return;
            string w = Webhook == "" ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(Webhook), null, DataProtectionScope.CurrentUser));
            File.WriteAllLines(file, new[] { "look=" + Look.Encode(), "online=" + (OnlineOk ? 1 : 0), "webhook=" + w,
                "updates=" + Updates, "skip=" + SkipTag, "checked=" + Checked.Ticks });
        }
    }

    class View : Panel
    {
        public View() { DoubleBuffered = true; ResizeRedraw = true; AutoScroll = true; SetStyle(ControlStyles.Selectable, true); }
        protected override Point ScrollToControl(Control c) { return AutoScrollPosition; }
    }

    class MainForm : Form
    {
        readonly SteamData steam; readonly Settings set;
        readonly Panel side = new Panel(), bar = new Panel(), sideTop = new Panel(), sideFoot = new Panel(); readonly Label caption = new Label(), toast = new Label();
        readonly ListBox list = new ListBox(); readonly View view = new View(); readonly CustomizePanel custom;
        readonly Btn trends, copy, post, dots, gear, more, add, burger;
        readonly ToolTip tip = new ToolTip { InitialDelay = 150, ReshowDelay = 50, AutoPopDelay = 15000 }, btnTip = new ToolTip();
        readonly System.Windows.Forms.Timer toastTimer = new System.Windows.Forms.Timer { Interval = 5000 }, drawTimer = new System.Windows.Forms.Timer { Interval = 25 }, saveTimer = new System.Windows.Forms.Timer { Interval = 600 };
        string iconFile;
        readonly Stack<string> undo = new Stack<string>(); DateTime lastEdit;
        readonly List<Hit> hits = new List<Hit>();
        List<Match> order = new List<Match>(); Match cur; Player sel; bool showTrends, loading, busy; Bitmap pic; float picScale; Hit over; int hotRow = -1, grown, tab; bool started, queuedOpen; List<long> queued; readonly OverviewState ov = new OverviewState();

        public MainForm()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeadlockMatchReport");
            Directory.CreateDirectory(dir);
            set = new Settings(dir); if (Program.Demo) set.Look = new Look(); Theme.Apply(set.Look);
            steam = new SteamData(SteamData.FindRoot(), Path.Combine(dir, "matches"));
            using (var g = CreateGraphics()) Ui.Dpi = g.DpiX / 96f;

            Text = "Deadlock Match Report"; AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true;
            var wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(S(1320), wa.Width - 40), Math.Min(S(920), wa.Height - 60)); MinimumSize = new Size(S(860), S(520));
            StartPosition = FormStartPosition.CenterScreen; KeyPreview = true;
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (ArgumentException) { }
            iconFile = Path.Combine(dir, "icon.ico"); if (!Program.Demo) UseAvatar(); else iconFile = null;

            foreach (var t in new[] { tip, btnTip })
            {
                t.OwnerDraw = true;
                t.Popup += (o, e) => { var z = TextRenderer.MeasureText(o == tip && over != null ? over.Tip ?? "" : ((ToolTip)o).GetToolTip(e.AssociatedControl), Ui.Font(9), new Size(S(380), 0), TipFlags); e.ToolTipSize = new Size(z.Width + S(22), z.Height + S(14)); };
                t.Draw += (o, e) =>
                {
                    e.Graphics.Clear(Theme.Raised); Ui.Stroke(e.Graphics, e.Bounds, 0, Theme.Axis, 1);
                    TextRenderer.DrawText(e.Graphics, e.ToolTipText, Ui.Font(9), Rectangle.Inflate(e.Bounds, -S(11), -S(7)), Theme.Ink, TipFlags);
                };
            }

            // sidebar
            side.Width = S(296); sideTop.Dock = DockStyle.Top; sideTop.Height = S(92); sideFoot.Dock = DockStyle.Bottom; sideFoot.Height = S(52);
            trends = new Btn("Overview", "", Kind.Ghost, () => { showTrends = true; list.ClearSelected(); Redraw(true); }) { Leading = true, Bounds = new Rectangle(S(8), S(10), S(280), S(40)) };
            btnTip.SetToolTip(trends, "Your record, grades, heroes and habits across all matches");
            caption.Text = "Match history"; caption.Bounds = new Rectangle(S(20), S(62), S(200), S(24)); caption.TextAlign = ContentAlignment.MiddleLeft;
            sideTop.Controls.Add(trends); sideTop.Controls.Add(caption);
            add = new Btn("Add match by ID", "", Kind.Ghost, AddById) { Leading = true, Bounds = new Rectangle(S(8), S(8), S(280), S(36)) }; sideFoot.Controls.Add(add);
            more = new Btn("", "", Kind.Normal, FetchMissing) { Leading = true, Bounds = new Rectangle(S(8), S(8), S(280), S(38)), Visible = false }; sideFoot.Controls.Add(more);
            list.Dock = DockStyle.Fill; list.BorderStyle = BorderStyle.None; list.DrawMode = DrawMode.OwnerDrawFixed; list.IntegralHeight = false; list.DrawItem += DrawRow; list.AccessibleName = "Matches";
            list.SelectedIndexChanged += (o, e) => { if (!loading && list.SelectedIndex >= 0) Show(order[list.SelectedIndex]); };
            list.MouseMove += (o, e) => HotRow(list.IndexFromPoint(e.Location)); list.MouseLeave += (o, e) => HotRow(-1);
            side.Controls.Add(list); side.Controls.Add(sideFoot); side.Controls.Add(sideTop);

            // toolbar
            bar.Dock = DockStyle.Top; bar.Height = S(54);
            burger = new Btn("", "", Kind.Ghost, () => { Remember(false); set.Look.SideHidden = !set.Look.SideHidden; LookChanged(); }) { AccessibleName = "Show or hide the match list" };
            copy = new Btn("Copy image", "", Kind.Primary, CopyImage); post = new Btn("Post to Discord", "", Kind.Normal, PostDiscord);
            dots = new Btn("More", "", Kind.Normal, null); dots.Click += (o, e) => MoreMenu();
            gear = new Btn("Customize", "", Kind.Normal, () => ShowCustom(!custom.Visible));
            bar.Controls.AddRange(new Control[] { burger, copy, post, dots, gear }); bar.Resize += (o, e) => LayoutBar();
            btnTip.SetToolTip(burger, "Show or hide the match list"); btnTip.SetToolTip(copy, "Copy the report as an image (Ctrl+C)");

            custom = new CustomizePanel(() => set.Look, Remember, LookChanged, Undo, () => Replace(new Look()), Replace, () => ShowCustom(false), Say) { Dock = DockStyle.Right, Visible = false };

            view.Dock = DockStyle.Fill;
            view.Paint += (o, e) =>
            {
                if (pic != null) e.Graphics.DrawImageUnscaled(pic, Left0() + view.AutoScrollPosition.X, view.AutoScrollPosition.Y);
                else TextRenderer.DrawText(e.Graphics, EmptyText(), Ui.Font(10.5f), Rectangle.Inflate(view.ClientRectangle, -S(60), -S(60)), Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            };
            view.Resize += (o, e) => { drawTimer.Start(); if (toast.Visible) PlaceToast(); };
            view.MouseMove += Hover; view.MouseLeave += (o, e) => { over = null; tip.Hide(view); };
            view.MouseClick += (o, e) => { view.Focus(); var h = At(e.Location); if (h != null && h.Click != null) h.Click(); };

            toast.Visible = false; toast.TextAlign = ContentAlignment.MiddleCenter; toast.UseMnemonic = false; toast.Cursor = Cursors.Hand; toast.Click += (o, e) => Say("");
            btnTip.SetToolTip(toast, "Click to dismiss");
            toastTimer.Tick += (o, e) => { toastTimer.Stop(); toast.Visible = false; };
            drawTimer.Tick += (o, e) => { drawTimer.Stop(); Redraw(false); };
            saveTimer.Tick += (o, e) => { saveTimer.Stop(); set.Save(); };
            FormClosing += (o, e) => { if (saveTimer.Enabled) set.Save(); };

            Controls.Add(toast); Controls.Add(view); Controls.Add(bar); Controls.Add(side); Controls.Add(custom);
            ApplyLook();
            KeyDown += (o, e) =>
            {
                bool typing = ActiveControl is TextBox || custom.ContainsFocus && ActiveControl is TextBox;
                if (e.KeyCode == Keys.F5) Rescan();
                else if (e.Control && e.KeyCode == Keys.C && !typing && !Typing()) CopyImage();
                else if (e.Control && e.KeyCode == Keys.Z && custom.Visible && !Typing()) Undo();
                else if (e.KeyCode == Keys.Escape && custom.Visible) ShowCustom(false);
            };
            Shown += (o, e) => { ApplyLook(); Rescan(); StartUpdates(); };
            Activated += (o, e) => { if (!loading && IsHandleCreated && order.Count > 0) Rescan(); };
        }

        static int S(float v) { return Ui.S(v); }
        bool Typing() { Control c = ActiveControl; while (c is ContainerControl) c = ((ContainerControl)c).ActiveControl; return c is TextBox; }
        void HotRow(int i)
        {
            if (i == hotRow) return;
            int was = hotRow; hotRow = i;
            foreach (int k in new[] { was, i }) if (k >= 0 && k < list.Items.Count) list.Invalidate(list.GetItemRectangle(k));
        }

        // ---- look ----
        /// <summary>Saves the current look for Undo. Quick repeated edits, such as typing a hex code, count as one step.</summary>
        void Remember(bool repeat)
        {
            if (!repeat || (DateTime.Now - lastEdit).TotalSeconds > 2) undo.Push(set.Look.Encode());
            lastEdit = DateTime.Now; custom.CanUndo = true;
        }
        void Undo() { if (undo.Count == 0) return; set.Look = Look.Decode(undo.Pop()); custom.CanUndo = undo.Count > 0; LookChanged(); }
        void Replace(Look l) { Remember(false); set.Look = l; LookChanged(); }
        void LookChanged() { ApplyLook(); saveTimer.Stop(); saveTimer.Start(); }
        void ShowCustom(bool on)
        {
            if (on == custom.Visible) return;
            // make room for the panel instead of shrinking the report, as far as the screen allows
            if (WindowState == FormWindowState.Normal)
            {
                var wa = Screen.FromControl(this).WorkingArea;
                if (on) { grown = Math.Max(0, Math.Min(custom.Width, wa.Width - Width)); int w = Width + grown; SetBounds(Math.Max(wa.Left, Math.Min(Left, wa.Right - w)), Top, w, Height); }
                else { Width -= grown; grown = 0; }
            }
            custom.Visible = gear.On = on; if (on) custom.Sync(); else gear.Focus();
        }

        void ApplyLook()
        {
            var l = set.Look; Theme.Apply(l);
            SuspendLayout();
            side.Dock = l.SideRight ? DockStyle.Right : DockStyle.Left; side.Visible = !l.SideHidden;
            BackColor = bar.BackColor = view.BackColor = Theme.Page; ForeColor = Theme.Ink;
            side.BackColor = sideTop.BackColor = sideFoot.BackColor = list.BackColor = Theme.Card; list.ForeColor = Theme.Ink;
            caption.Font = Ui.Font(9, true); caption.ForeColor = Theme.Dim; tip.BackColor = btnTip.BackColor = Theme.Raised; tip.ForeColor = btnTip.ForeColor = Theme.Ink;
            int rh = S(new[] { 58, 66, 74 }[l.Density]); if (list.ItemHeight != rh) list.ItemHeight = rh;
            LayoutBar(); ResumeLayout();
            Ui.TitleBar(this); Ui.Scrollbars(list); Ui.Scrollbars(view);
            if (custom.Visible) custom.Sync();
            foreach (Control c in new Control[] { side, bar }) c.Invalidate(true);
            drawTimer.Start();                                  // coalesces redraws while a colour is being dragged
        }
        void LayoutBar()
        {
            int x = S(14), y = S(10);
            foreach (var b in new[] { burger, copy, post, dots }) { b.Fit(); b.Location = new Point(x, y); x += b.Width + S(8); }
            gear.Fit(); gear.Location = new Point(Math.Max(x, bar.Width - gear.Width - S(16)), y);
        }
        void MoreMenu()
        {
            var menu = new ContextMenuStrip { Renderer = new ToolStripProfessionalRenderer(new MenuColors()), ShowImageMargin = false, Font = Ui.Font(10) };
            Action<string, bool, Action> item = (t, on, a) => menu.Items.Add(new ToolStripMenuItem(t, null, (o, e) => a()) { ForeColor = Theme.Ink, Enabled = on });
            item("Copy as text", cur != null && !showTrends, CopyText);
            item("Save as PNG…", Ready, SavePng);
            menu.Items.Add(new ToolStripSeparator());
            item("Discord webhook…", true, () => EditWebhook());
            item("Check for new matches", true, Rescan);
            item("Create desktop shortcut", true, MakeShortcut);
            menu.Items.Add(new ToolStripSeparator());
            item("Check for updates", !Program.Demo && !updating, () => CheckUpdates(true));
            item("Automatic updates: " + (set.Updates == 1 ? "On" : "Off"), !Program.Demo, () =>
            {
                set.Updates = set.Updates == 1 ? 2 : 1; set.Save();
                Say(set.Updates == 1 ? "The app will check GitHub for updates when it starts." : "Automatic updates are off. More > Check for updates still works.");
                if (set.Updates == 1) CheckUpdates(false);
            });
            item("What's new", true, () => OpenUrl(Updater.ReleasesPage));
            item("Send feedback…", true, () => OpenUrl(Updater.IssuesPage));
            item("Version " + Updater.Show(Updater.Current), false, () => { });
            menu.Show(dots, 0, dots.Height + S(4));
        }
        string EmptyText()
        {
            if (loading) return "Reading Steam files…";
            return (steam.Root == null ? "Steam was not found on this PC." : "No Deadlock match files yet.")
                + "\n\nIn Deadlock, open your profile and click a match in your match history. Steam saves its stats, and the report shows up here when you switch back.";
        }

        // ---- icon ----
        /// <summary>
        /// Window and taskbar icon from the Steam profile picture of whoever runs the app, so a shared copy shows
        /// each friend their own. The program file keeps its plain icon. Also saved as icon.ico for the desktop shortcut.
        /// </summary>
        void UseAvatar()
        {
            string f = SteamData.AvatarFile(steam.Root);
            if (f == null) { iconFile = null; return; }
            try
            {
                byte[] ico;
                using (var img = Image.FromStream(new MemoryStream(File.ReadAllBytes(f)))) ico = Ui.IconFile(img);
                if (!File.Exists(iconFile) || !File.ReadAllBytes(iconFile).SequenceEqual(ico)) File.WriteAllBytes(iconFile, ico);
                Icon = new Icon(new MemoryStream(ico));
            }
            catch (Exception e) { if (e is IOException || e is ArgumentException || e is UnauthorizedAccessException || e is ExternalException) iconFile = null; else throw; }
        }
        void MakeShortcut()
        {
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Deadlock Match Report.lnk");
            try
            {
                var t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t);
                object s = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { lnk }); var st = s.GetType();
                Action<string, object> put = (k, v) => st.InvokeMember(k, System.Reflection.BindingFlags.SetProperty, null, s, new[] { v });
                put("TargetPath", Application.ExecutablePath); put("WorkingDirectory", Path.GetDirectoryName(Application.ExecutablePath));
                put("Description", "Deadlock match reports");
                put("IconLocation", (iconFile != null && File.Exists(iconFile) ? iconFile : Application.ExecutablePath) + ",0");
                st.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, s, null);
                Say("Shortcut added to your desktop" + (iconFile != null ? " with your Steam picture" : "") + ". Right-click it and choose Pin to taskbar to keep it there.");
            }
            catch (Exception e) { Say("Could not create the shortcut: " + (e.InnerException ?? e).Message); }
        }

        // ---- loading ----
        void Rescan()
        {
            if (loading || busy) return;
            loading = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null; int n = 0;
                try { if (steam.MyAccounts.Count == 0) steam.LoadNames(); n = steam.Scan(true); }
                catch (Exception e) { err = e.Message; }
                OnUi(() =>
                {
                    loading = false; steam.Commit();         // the scan only staged its finds, so drawing never races it
                    if (err != null) Say("Could not read Steam files: " + err);
                    else if (n > 0 || order.Count == 0) { Fill(null); Say(steam.Unreadable > 0 ? steam.Unreadable + " match files could not be read" : ""); }
                    UpdateMissing(); if (pic == null) view.Invalidate();
                    if (queued != null) { var q = queued; queued = null; Fetch(q, queuedOpen); }
                });
            });
        }
        void OnUi(Action a) { if (!IsDisposed && IsHandleCreated) try { BeginInvoke(a); } catch (InvalidOperationException) { } }
        void Say(string s) { Say(s, false); }
        /// <summary>Shows a message at the bottom; a sticky one stays until the next message.</summary>
        void Say(string s, bool sticky)
        {
            toast.Text = s; toastTimer.Stop();
            if (s == "") { toast.Visible = false; return; }
            PlaceToast(); toast.Visible = true; toast.BringToFront(); if (!sticky) { toastTimer.Interval = Math.Max(5000, Math.Min(20000, s.Length * 90)); toastTimer.Start(); }   // long messages stay longer
        }
        void PlaceToast()
        {
            toast.Font = Ui.Font(9.5f); toast.BackColor = Theme.Ink; toast.ForeColor = Theme.Page;
            int max = Math.Max(S(200), Math.Min(view.Width - S(40), S(640)));
            var z = TextRenderer.MeasureText(toast.Text, toast.Font, new Size(max - S(36), 0), TextFormatFlags.WordBreak);
            toast.Size = new Size(Math.Min(max, z.Width + S(36)), Math.Max(S(40), z.Height + S(22)));
            toast.Location = new Point(view.Left + (view.Width - toast.Width) / 2, view.Bottom - toast.Height - S(24));
            using (var p = Ui.Round(new RectangleF(0, 0, toast.Width, toast.Height), Ui.Rad)) { var old = toast.Region; toast.Region = new Region(p); if (old != null) old.Dispose(); }
        }

        /// <summary>Refills the list. Opens the given match, or the newest if nothing is open yet.</summary>
        void Fill(Match open)
        {
            Match was = open ?? cur;
            loading = true;
            order = steam.Matches.Values.OrderByDescending(m => m.Start).ToList();
            if (!started && order.Count > 0) { started = true; showTrends = open == null && order.Any(m => steam.Me(m) != null); }   // open on the overview
            list.BeginUpdate(); list.Items.Clear(); foreach (var m in order) list.Items.Add(m.Id); list.EndUpdate();
            if (was == null && order.Count > 0) was = order.FirstOrDefault(m => steam.Me(m) != null) ?? order[0];
            if (open != null) showTrends = false;
            if (was != null && !showTrends) list.SelectedIndex = order.IndexOf(was);
            loading = false;
            if (was != null && !showTrends && was != cur) Show(was); else Redraw(false);
        }
        void Show(Match m)
        {
            cur = m; showTrends = false;
            sel = steam.Me(m) ?? m.Players.FirstOrDefault(p => steam.NameOf(p) != null) ?? m.Players.OrderByDescending(p => p.Score).First();
            Redraw(true);
        }

        void UpdateMissing()
        {
            int n = steam.Missing().Count;
            more.Visible = n > 0; more.Text = "Get " + n + " missing match" + (n == 1 ? "" : "es"); more.Invalidate();
            add.Top = S(n > 0 ? 50 : 8); sideFoot.Height = S(n > 0 ? 94 : 52);
        }
        bool OnlineAllowed()
        {
            if (set.OnlineOk) return true;
            var r = MessageBox.Show(this, "Steam only saves a match's stats after you open it in Deadlock's match history.\n\nThis can instead fetch them from deadlock-api.com, a community site not run by Valve. It sends the match number and nothing about you, though like any website it sees your IP address.\n\nAllow this?", "Get matches online", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r == DialogResult.Yes) { set.OnlineOk = true; set.Save(); }
            return set.OnlineOk;
        }
        void FetchMissing() { var m = steam.Missing(); if (m.Count > 0 && OnlineAllowed()) Fetch(m, false); }
        void AddById()
        {
            string s = Ask("Add a match", "Match ID (shown in Deadlock's match history):", "", false); long id;
            if (s == null) return;
            if (!long.TryParse(s.Trim(), out id) || id <= 0) { Say("That is not a match ID"); return; }
            Match have; if (steam.Matches.TryGetValue(id, out have)) { Fill(have); return; }
            if (OnlineAllowed()) Fetch(new List<long> { id }, true);
        }
        void Fetch(List<long> ids, bool open)
        {
            if (busy) return;
            // a rescan starts whenever the window is activated, e.g. right after the consent box closes; wait for it
            if (loading) { queued = ids; queuedOpen = open; Say("Downloading…", true); return; }
            busy = true; more.Enabled = add.Enabled = false; more.Text = "Downloading…"; more.Invalidate(); Say("Downloading…", true);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var got = new List<byte[]>(); string err = null; int tried = 0, limited = 0, wait = 0, absent = 0;
                foreach (long id in ids)
                {
                    int n = ++tried; OnUi(() => Say("Downloading " + n + " of " + ids.Count + "…", true));
                    try { got.Add(SteamData.Download(id)); }
                    catch (WebException e)
                    {
                        // the site serves matches it already has at once, and fetches others from Steam at 2 an hour,
                        // so a "too many requests" for one match says nothing about the next
                        var r = e.Response as HttpWebResponse; int code = r == null ? 0 : (int)r.StatusCode, sec;
                        if (code == 429) { limited++; if (int.TryParse(r.Headers["Retry-After"], out sec)) wait = Math.Max(wait, sec); }
                        else if (code == 0) { err = "no connection"; break; }
                        else absent++;
                    }
                    catch (Exception e) { err = e.Message; }
                }
                OnUi(() =>
                {
                    // matches are added here, on the window's thread, because drawing reads the same list
                    int ok = 0;
                    foreach (var raw in got)
                        try { steam.Add(raw, true); ok++; }
                        catch (Exception e) { err = e is IOException && !(e is InvalidDataException) ? "could not save a file" : "a file could not be read"; }
                    busy = false; more.Enabled = add.Enabled = true;
                    Match m = null; if (open && ok > 0) steam.Matches.TryGetValue(ids[0], out m);
                    Fill(m); UpdateMissing();
                    var msg = new List<string>();
                    if (ok > 0) msg.Add("Added " + ok + " match" + (ok == 1 ? "" : "es") + ".");
                    if (limited > 0) msg.Add(limited + " not on the site yet. It fetches 2 an hour from Steam, so try again" + (wait > 0 ? " in " + Math.Max(1, (wait + 59) / 60) + " min" : " later") + ", or open them in Deadlock's match history.");
                    if (absent > 0) msg.Add(absent + " not available online.");
                    if (err != null) msg.Add((ids.Count - ok - limited - absent) + " failed: " + err);
                    if (msg.Count == 0) msg.Add("Nothing new to add.");
                    Say(string.Join(" ", msg.ToArray()));
                });
            });
        }

        // ---- drawing ----
        int Left0() { return pic == null ? 0 : Math.Max(0, (view.ClientSize.Width - pic.Width) / 2); }
        void Redraw(bool top)
        {
            if (WindowState == FormWindowState.Minimized || (cur == null && !showTrends)) return;
            if (top) view.AutoScrollPosition = Point.Empty;
            int width = Math.Max(400, view.Width - SystemInformation.VerticalScrollBarWidth);
            picScale = Math.Min(width / (float)Canvas.W, 1.35f * Ui.Dpi);
            var old = pic;
            pic = Canvas.ToBitmap(picScale, c => Draw(c, true), hits);
            if (old != null) old.Dispose();
            view.AutoScrollMinSize = new Size(0, pic.Height);
            post.Enabled = !showTrends && !busy; trends.On = showTrends;
            view.Invalidate();
        }
        float Draw(Canvas c, bool live)
        {
            if (showTrends) return c.Overview(steam, ov, live ? (Action)(() => Redraw(false)) : null, live ? (Action<Match>)Open : null);
            if (!live) return c.Report(steam, cur, sel, null);
            return c.Report(steam, cur, sel, p => { sel = p; Redraw(false); }, tab, t => { tab = t; Redraw(false); });
        }
        void Open(Match m)
        {
            int i = order.IndexOf(m); if (i < 0) return;
            if (list.SelectedIndex == i) Show(m); else list.SelectedIndex = i;
        }
        const TextFormatFlags TipFlags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left;
        void DrawRow(object o, DrawItemEventArgs e)
        {
            var g = e.Graphics; var r = e.Bounds;
            using (var b = new SolidBrush(Theme.Card)) g.FillRectangle(b, r);
            if (e.Index < 0 || e.Index >= order.Count) return;
            var m = order[e.Index]; var p = steam.Me(m);
            bool on = (e.State & DrawItemState.Selected) != 0;
            var box = new RectangleF(r.X + S(8), r.Y + S(3), r.Width - S(16), r.Height - S(6));
            Color back = on ? Theme.Selected : e.Index == hotRow ? Theme.Raised : Theme.Card;
            if (back != Theme.Card) Ui.Fill(g, box, Ui.Rad, back);
            bool? w = p == null ? null : m.Won(p.Team);
            Color c = w == null ? Theme.Axis : w.Value ? Theme.Win : Theme.Loss;
            Ui.Fill(g, new RectangleF(box.X + S(1), box.Y + S(9), S(3), box.Height - S(18)), S(1.5f), c);
            var shown = p ?? m.Players.OrderByDescending(x => x.Score).First();
            var img = Assets.HeroIcon(shown.Hero); int ic = S(40), iy = r.Y + (r.Height - ic) / 2;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            using (var clip = Ui.Round(new RectangleF(box.X + S(12), iy, ic, ic), Math.Min(Ui.Rad, S(8))))
            {
                g.SetClip(clip); Ui.Fill(g, new RectangleF(box.X + S(12), iy, ic, ic), 0, Theme.Raised);
                if (img != null) g.DrawImage(img, box.X + S(12), iy, ic, ic);
                g.ResetClip();
            }
            int x0 = (int)box.X + S(62), right = (int)box.Right - S(10), mid = r.Y + r.Height / 2; const TextFormatFlags tf = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            string grade = p == null ? "" : Analysis.Grade(p.Score) + " " + p.Score.ToString("0");
            int gw = 0;
            if (p != null)
            {
                gw = TextRenderer.MeasureText(grade, Ui.Font(8, true)).Width + S(6);
                var gr = new Rectangle(right - gw, mid - S(21), gw, S(19)); Color gc = Analysis.Grade(p.Score) == "S" || Analysis.Grade(p.Score) == "A" ? Theme.Win : Analysis.Grade(p.Score) == "B" ? Theme.Accent : Analysis.Grade(p.Score) == "C" ? Theme.Award : Theme.Loss;
                Ui.Fill(g, gr, S(9), Theme.Mix(back, gc, .2));
                TextRenderer.DrawText(g, grade, Ui.Font(8, true), gr, gc, tf | TextFormatFlags.HorizontalCenter);
            }
            TextRenderer.DrawText(g, p == null ? "Match without you" : Assets.Hero(p.Hero), Ui.Font(10, true), new Rectangle(x0, mid - S(21), right - gw - x0 - S(6), S(20)), Theme.Ink, tf);
            string res = w == null ? "" : w.Value ? "Won" : "Lost";
            int rw = res == "" ? 0 : TextRenderer.MeasureText(g, res, Ui.Font(8.5f, true), Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            if (rw > 0) TextRenderer.DrawText(g, res, Ui.Font(8.5f, true), new Rectangle(x0, mid + S(1), rw + S(2), S(19)), c, tf);
            string ago = Analysis.Ago(m.Start); int aw = TextRenderer.MeasureText(g, ago, Ui.Font(8.5f), Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            TextRenderer.DrawText(g, ago, Ui.Font(8.5f), new Rectangle(right - aw, mid + S(1), aw + S(2), S(19)), Theme.Dim, tf);
            string kda = (rw > 0 ? " · " : "") + (p == null ? "" : p.K + "/" + p.D + "/" + p.A + " · ") + (m.Brawl ? "Brawl" : m.Mode == 1 ? "Standard" : "Other");
            TextRenderer.DrawText(g, kda, Ui.Font(8.5f), new Rectangle(x0 + rw, mid + S(1), right - aw - S(8) - x0 - rw, S(19)), Theme.Soft, tf);
            if (on && list.Focused && ShowFocusCues) Ui.Stroke(g, box, Ui.Rad, Theme.Accent, S(2));
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if ((k & Keys.KeyCode) == Keys.Tab && (k & Keys.Control) != 0 && cur != null && !showTrends)
            {
                int n = Canvas.TabNames.Length; tab = (tab + ((k & Keys.Shift) != 0 ? n - 1 : 1)) % n; Redraw(false); return true;
            }
            return base.ProcessCmdKey(ref msg, k);
        }
        Hit At(Point p)
        {
            float x = (p.X - Left0() - view.AutoScrollPosition.X) / picScale, y = (p.Y - view.AutoScrollPosition.Y) / picScale;
            return pic == null ? null : hits.LastOrDefault(h => h.R.Contains(x, y));
        }
        void Hover(object o, MouseEventArgs e)
        {
            var h = At(e.Location);
            view.Cursor = h != null && h.Click != null ? Cursors.Hand : Cursors.Default;
            if (h == over) return;
            over = h;
            if (h != null && h.Tip != null) tip.Show(h.Tip, view, e.X + S(14), e.Y + S(18)); else tip.Hide(view);
        }

        // ---- sharing ----
        Bitmap Share() { return Canvas.ToBitmap(1.6f, c => Draw(c, false), null); }
        bool Ready { get { return cur != null || showTrends; } }
        void CopyImage()
        {
            if (!Ready) return;
            try { using (var b = Share()) Clipboard.SetImage(b); Say("Image copied. Paste it into Discord with Ctrl+V."); }
            catch (ExternalException) { Say("The clipboard is busy, try again"); }
        }
        void CopyText()
        {
            if (cur == null || showTrends) return;
            try { Clipboard.SetText(set.Look.Shows("tips") ? Discord.SummaryWithTips(steam, cur, sel) : Discord.Summary(steam, cur, sel)); Say("Text copied"); }
            catch (ExternalException) { Say("The clipboard is busy, try again"); }
        }
        void SavePng()
        {
            if (!Ready) return;
            using (var d = new SaveFileDialog { Filter = "PNG image|*.png", FileName = showTrends ? "deadlock-overview.png" : "deadlock-" + cur.Id + ".png" })
                if (d.ShowDialog(this) == DialogResult.OK)
                    try { using (var b = Share()) b.Save(d.FileName, ImageFormat.Png); Say("Saved"); }
                    catch (ExternalException) { Say("Could not save there"); }
        }
        bool EditWebhook()
        {
            string s = Ask("Discord webhook", "In Discord: channel settings > Integrations > Webhooks > New Webhook > Copy Webhook URL. Paste it here (leave empty to remove it):", set.Webhook, true);
            if (s == null) return false;
            s = s.Trim();
            if (s != "" && !Discord.IsWebhook(s)) { MessageBox.Show(this, "That is not a Discord webhook URL. It should start with https://discord.com/api/webhooks/", Text); return false; }
            set.Webhook = s; set.Save(); Say(s == "" ? "Webhook removed" : "Webhook saved");
            return s != "";
        }
        void PostDiscord()
        {
            if (cur == null || showTrends || busy || (set.Webhook == "" && !EditWebhook())) return;
            byte[] png; using (var b = Share()) png = Discord.Png(b);
            string msg = Discord.Summary(steam, cur, sel), url = set.Webhook;
            busy = true; post.Enabled = false; Say("Posting…");
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null;
                try { Discord.Post(url, msg, png); }
                catch (WebException e)
                {
                    var r = e.Response as HttpWebResponse; int c = r == null ? 0 : (int)r.StatusCode;
                    err = c == 401 || c == 404 ? "that webhook no longer exists" : c == 429 ? "Discord asked to slow down, try again shortly" : e.Message;
                }
                catch (Exception e) { err = e.Message; }
                OnUi(() => { busy = false; post.Enabled = !showTrends; Say(err == null ? "Posted to Discord" : "Not posted: " + err); });
            });
        }

        // ---- updates ----
        bool checking, updating;
        static void OpenUrl(string url) { try { System.Diagnostics.Process.Start(url); } catch (Exception) { } }

        void StartUpdates()
        {
            if (Program.Demo) return;
            Updater.CleanUp(Application.ExecutablePath);
            if (Program.Updated) Say("Updated to version " + Updater.Show(Updater.Current) + ". More > What's new lists the changes, and More > Send feedback tells us what you think.");
            var t = new System.Windows.Forms.Timer { Interval = 2500 };
            t.Tick += (o, e) =>
            {
                t.Stop(); t.Dispose();
                if (IsDisposed) return;
                if (set.Updates == 0) AskUpdates();
                else if (set.Updates == 1 && (DateTime.UtcNow - set.Checked).TotalHours >= 6) CheckUpdates(false);
            };
            t.Start();
        }

        void AskUpdates()
        {
            var r = MessageBox.Show(this, "Check for updates automatically?\n\nWhen it starts, the app can look at this project's GitHub page for a newer version and offer to install it. It sends nothing about you, though like any website GitHub sees your IP address.\n\nEvery update is checked against the checksum GitHub publishes before it's used. You can change this any time under More.",
                "Updates", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            set.Updates = r == DialogResult.Yes ? 1 : 2; set.Save();
            if (set.Updates == 1) CheckUpdates(false);
        }

        /// <summary>Asks GitHub for the latest release. A manual check reports every outcome; an automatic one only offers updates.</summary>
        void CheckUpdates(bool manual)
        {
            if (checking || updating || Program.Demo) return;
            checking = true;
            if (manual) Say("Checking for updates…", true);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Release r = null; string err = null;
                try { r = Updater.Latest(); }
                catch (WebException e) { err = e.Response == null ? "no connection to GitHub" : e.Message; }
                catch (Exception e) { err = e.Message; }
                OnUi(() =>
                {
                    checking = false;
                    if (err == null) { set.Checked = DateTime.UtcNow; set.Save(); }
                    if (err != null) { if (manual) Say("Couldn't check for updates: " + err + "."); return; }
                    if (!Updater.Newer(r)) { if (manual) Say("You have the latest version (" + Updater.Show(Updater.Current) + ")."); return; }
                    if (!manual && r.Tag == set.SkipTag) return;
                    if (manual) Say("");
                    OfferUpdate(r);
                });
            });
        }

        void OfferUpdate(Release r)
        {
            DialogResult res;
            using (var f = new Form { Text = "Update available", FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(S(560), S(470)), BackColor = Theme.Card, ForeColor = Theme.Ink, Font = Ui.Font(9.5f) })
            {
                var head = new Label { Text = "Version " + Updater.Show(r.Ver) + " is available", Font = Ui.Font(13, true), Bounds = new Rectangle(S(20), S(16), S(520), S(30)), UseMnemonic = false };
                var sub = new Label { Text = "You have " + Updater.Show(Updater.Current) + ". Updating downloads the new version from GitHub, checks it, and restarts the app. Your matches and settings stay as they are.", ForeColor = Theme.Dim, Bounds = new Rectangle(S(20), S(50), S(520), S(40)), UseMnemonic = false };
                var notes = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Text = Updater.Plain(r.Notes, 6000), Bounds = new Rectangle(S(20), S(96), S(520), S(296)), BackColor = Theme.Raised, ForeColor = Theme.Ink, BorderStyle = BorderStyle.FixedSingle, AccessibleName = "What's new" };
                var page = new LinkLabel { Text = "Open on GitHub", Bounds = new Rectangle(S(20), S(420), S(140), S(24)), LinkColor = Theme.Accent, ActiveLinkColor = Theme.Accent };
                page.LinkClicked += (o, e) => OpenUrl(r.Page != "" ? r.Page : Updater.ReleasesPage);
                var now = new Btn("Update now", null, Kind.Primary, null) { Bounds = new Rectangle(S(170), S(412), S(130), S(38)), DialogResult = DialogResult.Yes };
                var skip = new Btn("Skip this version", null, Kind.Normal, null) { Bounds = new Rectangle(S(306), S(412), S(150), S(38)), DialogResult = DialogResult.No };
                var later = new Btn("Later", null, Kind.Normal, null) { Bounds = new Rectangle(S(462), S(412), S(78), S(38)), DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] { head, sub, notes, page, now, skip, later }); f.AcceptButton = now; f.CancelButton = later;
                f.HandleCreated += (o, e) => Ui.TitleBar(f);
                f.Shown += (o, e) => now.Focus();
                res = f.ShowDialog(this);
            }
            if (res == DialogResult.Yes) InstallUpdate(r);
            else if (res == DialogResult.No) { set.SkipTag = r.Tag; set.Save(); Say("Skipped version " + Updater.Show(r.Ver) + ". More > Check for updates still offers it."); }
        }

        void InstallUpdate(Release r)
        {
            string exe = Application.ExecutablePath;
            if (!Updater.CanWrite(exe))
            {
                OpenUrl(r.Page != "" ? r.Page : Updater.ReleasesPage);
                Say("The app can't replace itself in this folder, so the download page is open. Download the new exe and put it in place of this one.", true);
                return;
            }
            updating = true; Say("Downloading update…", true);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string file = null, err = null;
                try { file = Updater.Download(r, exe, pct => OnUi(() => { if (updating) Say("Downloading update… " + pct + "%", true); })); }
                catch (WebException e) { err = e.Response == null ? "no connection to GitHub" : e.Message; }
                catch (Exception e) { err = e.Message; }
                OnUi(() =>
                {
                    if (err == null)
                        try
                        {
                            if (saveTimer.Enabled) { saveTimer.Stop(); set.Save(); }
                            Updater.Swap(exe, file);
                            try { System.Diagnostics.Process.Start(exe, "--updated"); }
                            catch (Exception) { updating = false; Say("Updated to version " + Updater.Show(r.Ver) + ". Close and reopen the app to use it.", true); return; }
                            Close();
                            return;
                        }
                        catch (Exception e) { err = e.Message; }
                    updating = false;
                    Say("Update failed: " + err + ". Nothing was changed.");
                });
            });
        }

        string Ask(string title, string label, string value, bool secret)
        {
            using (var f = new Form { Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(S(460), S(166)), BackColor = Theme.Card, ForeColor = Theme.Ink, Font = Ui.Font(9.5f) })
            {
                var l = new Label { Text = label, Bounds = new Rectangle(S(18), S(16), S(424), S(54)), UseMnemonic = false };
                var t = new TextBox { Text = value, Bounds = new Rectangle(S(18), S(76), S(424), S(26)), BackColor = Theme.Raised, ForeColor = Theme.Ink, BorderStyle = BorderStyle.FixedSingle, UseSystemPasswordChar = secret, AccessibleName = label };
                var ok = new Btn("OK", null, Kind.Primary, null) { Bounds = new Rectangle(S(256), S(116), S(90), S(34)), DialogResult = DialogResult.OK };
                var no = new Btn("Cancel", null, Kind.Normal, null) { Bounds = new Rectangle(S(352), S(116), S(90), S(34)), DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] { t, l, ok, no }); f.AcceptButton = ok; f.CancelButton = no;
                f.HandleCreated += (o, e) => Ui.TitleBar(f);
                return f.ShowDialog(this) == DialogResult.OK ? t.Text : null;
            }
        }
    }
}
