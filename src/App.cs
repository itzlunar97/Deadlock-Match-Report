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
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace DeadlockReport
{
    static class Program
    {
        [DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(int flags);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
        /// <summary>Broadcast by a second copy to bring the first one's window forward.</summary>
        public static readonly int ShowMe = RegisterWindowMessage("DeadlockMatchReport.Show");
        static Mutex only;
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
            // Windows' own parts are loaded from Windows' folder only. By default it looks beside the exe first, and that is often Downloads, where any site can leave a file
            try { SetDefaultDllDirectories(0x800); } catch (EntryPointNotFoundException) { }
            Demo = args.Contains("--demo"); Updated = args.Contains("--updated");
            if (!Demo)
            {
                // two copies would overwrite each other's settings; after an update, wait for the old one to finish closing
                only = new Mutex(false, @"Local\DeadlockMatchReport"); bool mine;
                try { mine = only.WaitOne(Updated ? 15000 : 0); } catch (AbandonedMutexException) { mine = true; }
                if (!mine && !Updated) { AllowSetForegroundWindow(-1); PostMessage((IntPtr)0xFFFF, ShowMe, IntPtr.Zero, IntPtr.Zero); return; }
            }
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            MainForm f = null;
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (o, e) => { ErrorLog.Add(e.Exception); if (f != null) f.Problem(); };
            AppDomain.CurrentDomain.UnhandledException += (o, e) =>
            {
                ErrorLog.Add(e.ExceptionObject as Exception);
                MessageBox.Show("Deadlock Match Report ran into a problem and has to close. Your matches are safe.\n\nThe details are in:\n" + ErrorLog.File + "\n\nPlease report it on GitHub so it can be fixed:\n" + Updater.IssuesPage, "Deadlock Match Report", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            f = new MainForm();
            Application.Run(f);
            GC.KeepAlive(only);
        }
    }

    /// <summary>
    /// Errors go to a text file on this PC, never anywhere else. People attach it to public reports, so everything that says who they
    /// are is left out: the Windows user name, Steam accounts, match numbers and the webhook.
    /// </summary>
    static class ErrorLog
    {
        public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeadlockMatchReport");
        public static string File { get { return Path.Combine(Dir, "errors.txt"); } }
        public static string Clean(string s)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); Func<string, string, string> hide = (what, with) => Regex.Replace(s, what, with, RegexOptions.IgnoreCase);
            if (home.Length > 3) s = hide(Regex.Escape(home), "%USERPROFILE%");
            s = hide(@"([\\/]Users[\\/])([^\\/:*?""<>|\r\n]+(?=[\\/])|[^\\/:*?""<>|'\s]+)", "$1(user)");      // also the short form Windows sometimes uses, such as LUNAR~1
            s = hide(@"/api/(v\d+/)?webhooks/[^\s""'<>]+", "/api/webhooks/(hidden)");
            s = hide(@"(?<!\d)7656119\d{10}(?!\d)", "(account)"); s = hide(@"([\\/]userdata[\\/])\d+", "$1(account)");
            return hide(@"(?<!\d)\d+(_\d+)?(\.meta)", "(match)$2");
        }
        public static void Add(Exception e)
        {
            if (e == null) return;
            try
            {
                var i = new FileInfo(File); if (i.Exists && i.Length > 200000) i.Delete();
                System.IO.File.AppendAllText(File, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  version " + Updater.Show(Updater.Current) + "\r\n" + Clean(e.ToString()) + "\r\n\r\n");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Small key=value file. The webhook is encrypted for this Windows user, because anyone holding it can post to the channel.</summary>
    class Settings
    {
        public string Webhook = ""; public bool OnlineOk; public Look Look = new Look();
        public int Updates;                                     // 0 not asked yet, 1 check automatically, 2 don't
        public string SkipTag = "", Goal = "", Window = ""; public DateTime Checked;
        public bool Leavers;                                    // count matches someone left early
        public string Auto = "";                                // what is posted to Discord by itself, see Autopost
        public int Compare;                                     // with everyone, from the match site: 0 not asked yet, 1 yes, 2 no
        readonly string file;
        public Action Failed;                                   // told when a save didn't work
        public Settings(string dir)
        {
            file = Path.Combine(dir, "settings.txt");
            if (!File.Exists(file)) return;
            bool noTips = false, themed = false, sized = false;
            foreach (var l in Read(file))
            {
                int i = l.IndexOf('=');
                if (i < 0) continue;
                string k = l.Substring(0, i), v = l.Substring(i + 1);
                if (k == "tips") noTips = v == "0";               // written by version 1
                else if (k == "look") { var q = Look.OldDefault(v) ? new Look() : Look.Decode(v); if (q != null) { Look = q; themed = true; sized = Look.Sized(v) || Look.Font != "Segoe UI"; } }
                else if (k == "online") OnlineOk = v == "1";
                else if (k == "leavers") Leavers = v == "1";
                else if (k == "auto") Auto = v;
                else if (k == "compare") Compare = v == "1" ? 1 : v == "2" ? 2 : 0;
                else if (k == "updates") int.TryParse(v, out Updates);
                else if (k == "skip") SkipTag = v;
                else if (k == "focus") Goal = v;
                else if (k == "window") Window = v;
                else if (k == "checked") { long t; if (long.TryParse(v, out t) && t > 0 && t < DateTime.MaxValue.Ticks) Checked = new DateTime(t, DateTimeKind.Utc); }
                else if (k == "webhook" && v != "")
                    try { Webhook = Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(v), null, DataProtectionScope.CurrentUser)); }
                    catch (CryptographicException) { }
                    catch (FormatException) { }
            }
            if (themed && !sized && Look.Font == "Segoe UI") Look.Font = Look.DefaultFont;     // saved before 1.3, when this was simply the default
            if (noTips && !themed) Look.Hidden.Add("tips");
        }
        /// <summary>A virus scanner or backup can hold the file for a moment. Starting on defaults would then overwrite the real settings.</summary>
        static string[] Read(string f)
        {
            for (int i = 0; ; i++)
                try { return File.ReadAllLines(f); }
                catch (IOException) { if (i == 10) throw; Thread.Sleep(100); }
        }
        public void Save()
        {
            if (Program.Demo) return;
            string w = Webhook == "" ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(Webhook), null, DataProtectionScope.CurrentUser));
            var lines = new[] { "look=" + Look.Encode(), "online=" + (OnlineOk ? 1 : 0), "webhook=" + w,
                "updates=" + Updates, "skip=" + SkipTag, "checked=" + Checked.Ticks, "focus=" + Goal, "window=" + Window, "leavers=" + (Leavers ? 1 : 0), "compare=" + Compare, "auto=" + Auto };
            try { SteamData.WriteSafely(file, Encoding.UTF8.GetBytes(string.Join("\r\n", lines) + "\r\n")); return; }
            catch (IOException e) { ErrorLog.Add(e); }
            catch (UnauthorizedAccessException e) { ErrorLog.Add(e); }
            if (Failed != null) Failed();
        }
    }

    /// <summary>Part of the window's top edge: empty space drags the window. Buttons on it work as usual.</summary>
    class Strip : Panel
    {
        public Strip() { DoubleBuffered = true; ResizeRedraw = true; }
        protected override void WndProc(ref Message m)
        {
            var f = FindForm() as MainForm;
            if (m.Msg == 0x84 && f != null && f.OnCaption(m.LParam)) { m.Result = (IntPtr)(-1); return; }      // WM_NCHITTEST: let the window itself answer
            base.WndProc(ref m);
        }
    }

    /// <summary>Minimize, maximize and close.</summary>
    class WinBtn : Control
    {
        readonly int kind; bool hot; public WinBtn(int kind, Action click)
        {
            this.kind = kind; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); SetStyle(ControlStyles.Selectable, false); TabStop = false;
            AccessibleRole = AccessibleRole.PushButton; AccessibleName = new[] { "Minimize", "Maximize", "Close" }[kind]; if (click != null) Click += (o, e) => click();
        }
        public bool Hot { get { return hot; } set { if (hot != value) { hot = value; Invalidate(); } } }
        protected override void OnMouseEnter(EventArgs e) { Hot = true; base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hot = false; base.OnMouseLeave(e); }
        // the window handles the maximize button itself, which is what makes Windows 11 offer its snap layouts
        protected override void WndProc(ref Message m) { if (m.Msg == 0x84 && kind == 1) { m.Result = (IntPtr)(-1); return; } base.WndProc(ref m); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Color back = Parent.BackColor, fill = !hot ? back : kind == 2 ? Color.FromArgb(200, 48, 48) : Theme.Mix(back, Theme.Ink, .1); e.Graphics.Clear(fill); var f = FindForm();
            Ink.Glyph(e.Graphics, kind == 0 ? "\uE921" : kind == 2 ? "\uE8BB" : f != null && f.WindowState == FormWindowState.Maximized ? "\uE923" : "\uE922", 7.5f, Width / 2f, Height / 2f, hot && kind == 2 ? Color.White : Theme.Soft);
        }
    }

    class MainForm : Form
    {
        readonly SteamData steam; readonly Settings set;
        readonly Strip side = new Strip(), bar = new Strip(), sideTop = new Strip(); readonly Panel sideFoot = new Panel();
        readonly MatchList list; readonly PageView view = new PageView(); readonly CustomizePanel custom; readonly Btn[] nav; readonly WinBtn[] win;
        readonly Btn copy, post, dots, gear, more, add, burger, back; readonly Field search = new Field("\uE721", "Search matches"); readonly TextBox find;
        readonly ToolTip btnTip = new ToolTip { InitialDelay = 350, ReshowDelay = 80, AutoPopDelay = 15000 };
        readonly System.Windows.Forms.Timer drawTimer = new System.Windows.Forms.Timer { Interval = 25 }, saveTimer = new System.Windows.Forms.Timer { Interval = 600 }, playTimer = new System.Windows.Forms.Timer { Interval = 33 };
        string iconFile; List<Match> rows = new List<Match>(); bool ready, filling;    // rows: the matches in order that fit the search
        readonly Stack<string> undo = new Stack<string>(); DateTime lastEdit; string count = "";
        List<Match> order = new List<Match>(); Match cur; Player sel; bool showTrends, loading, busy; int grown, tab; bool started, queuedOpen; List<long> queued; readonly OverviewState ov = new OverviewState(); int seenPage, seenHero;
        const int Cap = 54;                                     // height of the top edge

        public MainForm() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeadlockMatchReport"), null) { }
        /// <summary>With its files in this folder, and at "x,y,width,height,0" instead of where it was last time when that is given.</summary>
        public MainForm(string dir, string place)
        {
            Directory.CreateDirectory(dir);
            set = new Settings(dir); if (Program.Demo) set.Look = new Look(); Theme.Apply(set.Look);
            DeadlockReport.Focus.Decode(Program.Demo ? "" : set.Goal); DeadlockReport.Focus.Changed = () => { set.Goal = DeadlockReport.Focus.Encode(); set.Save(); };
            Uneven.Count = !Program.Demo && set.Leavers; Uneven.Changed = () => { set.Leavers = Uneven.Count; set.Save(); };
            Everyone.State = Program.Demo && set.Compare != 1 ? 2 : set.Compare; Everyone.Changed = () => { set.Compare = Everyone.State; set.Save(); }; Everyone.Load(Path.Combine(dir, "everyone.txt"));
            auto.Decode(Program.Demo ? "" : set.Auto); lookTimer.Tick += (o, e) => Rescan(); lookTimer.Enabled = auto.On; nextTimer.Tick += (o, e) => { nextTimer.Stop(); PostNext(); };
            set.Failed = () => Say("Your settings could not be saved. Check that the disk isn't full.");
            steam = new SteamData(SteamData.FindRoot(), Path.Combine(dir, "matches"));
            using (var g = CreateGraphics()) Ui.Dpi = g.DpiX / 96f;

            Text = "Deadlock Match Report"; AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true; KeyPreview = true;
            MinimumSize = new Size(S(860), S(560)); PlaceWindow(place ?? (Program.Demo ? "" : set.Window));
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (ArgumentException) { }
            iconFile = Path.Combine(dir, "icon.ico"); if (!Program.Demo) UseAvatar(); else iconFile = null;

            btnTip.OwnerDraw = true;
            btnTip.Popup += (o, e) => { string t = btnTip.GetToolTip(e.AssociatedControl); var f = Ui.Font(9.25f); float tw = Math.Min(S(320), Ink.Width(t, f) + 2); e.ToolTipSize = new Size((int)tw + S(24), (int)Ink.Tall(t, f, tw) + S(16)); };
            btnTip.Draw += (o, e) => { e.Graphics.Clear(Theme.Raised); Ui.Stroke(e.Graphics, e.Bounds, 0, Theme.Axis, 1); var f = Ui.Font(9.25f); Ink.Block(e.Graphics, e.ToolTipText, f, new RectangleF(S(12), S(8), e.Bounds.Width - S(22), e.Bounds.Height), Theme.Ink); };

            // sidebar: the name, the pages, then your matches
            find = search.Box; list = new MatchList(steam.Me, btnTip) { Dock = DockStyle.Fill };
            burger = new Btn("Slim sidebar", "\uE700", Kind.Ghost, () =>
            {
                if (Cramped) { roomy = !roomy; ApplyLook(); }       // only for now: the saved choice is for normal window sizes
                else { Remember(false); set.Look.SideHidden = !set.Look.SideHidden; LookChanged(); }
            }) { Bare = true };
            var icons = new[] { "\uE80F", "\uE77B", "\uE716", "\uE734", "\uE787", "\uE736" }; nav = Canvas.HomeNames.Select((t, i) => new Btn(t, icons[i], Kind.Nav, () => Go(i))).ToArray();
            sideTop.Dock = DockStyle.Top; sideFoot.Dock = DockStyle.Bottom; sideTop.Controls.Add(burger); sideTop.Controls.AddRange(nav); sideTop.Controls.Add(search);
            sideTop.Paint += (o, e) =>
            {
                if (SlimNow) return; var g = e.Graphics; Brand(g, S(18), S(15), S(24)); Ink.Line(g, "Match Report", Ui.Font(11.5f, true), new RectangleF(S(52), 0, S(180), S(Cap)), Theme.Ink); if (!caption) return;
                var r = new RectangleF(S(20), search.Top - S(34), side.Width - S(42), S(26)); Ink.Line(g, "Matches", Ui.Font(10.5f, true), r, Theme.Ink); Ink.Line(g, count, Ui.Font(9.5f), r, Theme.Dim, 1);
            };
            find.AccessibleName = "Search matches"; find.TextChanged += (o, e) => { if (!filling) FillList(cur); };
            find.KeyDown += (o, e) =>
            {
                if (e.KeyCode == Keys.Escape) { find.Text = ""; view.Focus(); }
                else if ((e.KeyCode == Keys.Down || e.KeyCode == Keys.Enter) && rows.Count > 0) { list.Focus(); if (list.On == null || !rows.Contains(list.On)) { list.On = rows[0]; Show(rows[0]); } }
                else return;
                e.Handled = e.SuppressKeyPress = true;
            };
            btnTip.SetToolTip(find, "Every word has to match. Try \"graves won\", \"standard lost\", \"december\" or a friend's name. (Ctrl+F)");
            add = new Btn("Add match by ID", "\uE710", Kind.Ghost, AddById) { Leading = true }; more = new Btn("", "\uE896", Kind.Normal, FetchMissing) { Leading = true, Visible = false }; sideFoot.Controls.Add(add); sideFoot.Controls.Add(more);
            list.Picked = Show; list.Menu = RowMenu; side.Controls.Add(list); side.Controls.Add(sideFoot); side.Controls.Add(sideTop); side.SizeChanged += (o, e) => { if (Refit()) LayoutSide(); };

            // the top edge: a way back on the left, actions and window buttons on the right
            bar.Dock = DockStyle.Top; bar.Height = S(Cap);
            back = new Btn("Overview", "\uE76B", Kind.Ghost, () => Go(ov.Page)) { Visible = false };
            copy = new Btn("Copy image", "\uE8C8", Kind.Primary, CopyImage); post = new Btn("Post to Discord", "\uE724", Kind.Normal, PostDiscord);
            dots = new Btn("More", "\uE712", Kind.Ghost, null) { Bare = true }; dots.Click += (o, e) => MoreMenu();
            gear = new Btn("Customize", "\uE790", Kind.Ghost, () => ShowCustom(!custom.Visible)) { Bare = true };
            win = new[] { new WinBtn(0, () => WindowState = FormWindowState.Minimized), new WinBtn(1, null), new WinBtn(2, Close) };
            bar.Controls.AddRange(new Control[] { back, copy, post, gear, dots }); bar.Controls.AddRange(win); bar.Resize += (o, e) => LayoutBar();
            btnTip.SetToolTip(copy, "Copy the report as an image (Ctrl+C)"); btnTip.SetToolTip(post, "Post the report to your Discord channel"); btnTip.SetToolTip(gear, "Customize colors, text and layout"); btnTip.SetToolTip(dots, "More"); btnTip.SetToolTip(back, "Back (Alt+Left)");

            custom = new CustomizePanel(() => set.Look, Remember, LookChanged, Undo, () => Replace(new Look()), Replace, () => ShowCustom(false), Say) { Dock = DockStyle.Right, Visible = false };

            view.Dock = DockStyle.Fill; view.Empty = "Reading Steam files…"; view.Resize += (o, e) => drawTimer.Start();
            view.MouseUp += (o, e) => { if (e.Button == MouseButtons.XButton1 && !showTrends && cur != null) Go(ov.Page); };
            drawTimer.Tick += (o, e) => { drawTimer.Stop(); Redraw(false); };
            saveTimer.Tick += (o, e) => { saveTimer.Stop(); set.Save(); }; playTimer.Tick += (o, e) => Tick();
            FormClosing += (o, e) => { if (Remembered() || saveTimer.Enabled) set.Save(); };

            Controls.Add(view); Controls.Add(custom); Controls.Add(bar); Controls.Add(side);
            ApplyLook();
            KeyDown += (o, e) =>
            {
                bool typing = ActiveControl is TextBox || custom.ContainsFocus && ActiveControl is TextBox;
                if (e.KeyCode == Keys.F5) Rescan();
                else if (e.Control && e.KeyCode == Keys.C && !typing && !Typing()) { if (e.Shift) CopyPage(); else CopyImage(); }
                else if (e.Control && e.KeyCode == Keys.S) SavePng();
                else if (e.Control && e.KeyCode >= Keys.D1 && e.KeyCode < Keys.D1 + nav.Length && Ready) Go(e.KeyCode - Keys.D1);
                else if (e.Alt && e.KeyCode == Keys.Left && !showTrends && cur != null) { Go(ov.Page); e.Handled = true; }
                else if (e.Control && e.KeyCode == Keys.F) { if (SlimNow) { if (Cramped) { roomy = true; ApplyLook(); } else { set.Look.SideHidden = false; LookChanged(); } } find.Focus(); find.SelectAll(); }
                else if (e.KeyCode == Keys.F1) ShowKeys();
                else if (e.Control && e.KeyCode == Keys.Z && custom.Visible && !Typing()) Undo();
                else if (e.KeyCode == Keys.Escape && custom.Visible) ShowCustom(false);
            };
            Shown += (o, e) => { ready = true; ApplyLook(); Rescan(); StartUpdates(); };
            Activated += (o, e) => { if (!loading && ready) Rescan(); };     // also with no matches yet, or a new player's first one would never show up
        }

        static int S(float v) { return Ui.S(v); }
        bool Typing() { Control c = ActiveControl; while (c is ContainerControl) c = ((ContainerControl)c).ActiveControl; return c is TextBox; }
        /// <summary>Opens one of the home pages.</summary>
        void Go(int page) { if (order.Count == 0 || !order.Any(m => steam.Me(m) != null)) return; ov.Page = seenPage = page; showTrends = true; list.On = null; Redraw(true); }
        /// <summary>The app's mark: a crescent over three bars.</summary>
        static void Brand(Graphics g, float x, float y, float s)
        {
            float u = s / 11; Color back = Theme.Side; Ui.Fill(g, new RectangleF(x, y, 5.8f * u, 5.8f * u), 2.9f * u, Theme.Ink); Ui.Fill(g, new RectangleF(x + 2 * u, y - .8f * u, 5.2f * u, 5.2f * u), 2.6f * u, back);
            float[] top = { 8.6f, 6.9f, 2.4f }; for (int i = 0; i < 3; i++) Ui.Fill(g, new RectangleF(x + 3.9f * i * u, y + top[i] * u, 2.7f * u, (11 - top[i]) * u), .5f * u, i == 2 ? Theme.Win : Theme.Ink);
        }

        // ---- the window itself ----
        [StructLayout(LayoutKind.Sequential)] struct Edge { public int L, T, R, B; }
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, int flags);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Edge r);
        [DllImport("user32.dll")] static extern bool TrackMouseEvent(ref Track t);
        [StructLayout(LayoutKind.Sequential)] struct Track { public int Size, Flags; public IntPtr H; public int Time; }
        static Point At(IntPtr lp) { int v = unchecked((int)lp.ToInt64()); return new Point((short)(v & 0xFFFF), (short)(v >> 16)); }
        /// <summary>True for a screen point in the strip along the top that moves the window.</summary>
        public bool OnCaption(IntPtr lp) { return PointToClient(At(lp)).Y < S(Cap); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x27); }     // makes Windows ask for the frame again, now without a title bar

        /// <summary>
        /// The app draws its own title bar. Windows still owns the frame, so resizing, snapping, shadows and the
        /// taskbar keep working; only the space of the old title bar is handed to the page.
        /// </summary>
        bool FrameMessage(ref Message m)
        {
            if (m.Msg == 0x83 && m.WParam != IntPtr.Zero)           // WM_NCCALCSIZE
            {
                int top = Marshal.ReadInt32(m.LParam, 4); base.WndProc(ref m);
                Marshal.WriteInt32(m.LParam, 4, top + (IsZoomed(Handle) ? GetSystemMetrics(33) + GetSystemMetrics(92) : 0)); m.Result = IntPtr.Zero; return true;
            }
            if (m.Msg == 0x84)                                      // WM_NCHITTEST
            {
                Edge r; GetWindowRect(Handle, out r); var p = At(m.LParam); bool max = IsZoomed(Handle); int b = S(6), side0 = GetSystemMetrics(32) + GetSystemMetrics(92);
                if (!max && p.Y < r.T + b) { m.Result = (IntPtr)(p.X < r.L + side0 + b ? 13 : p.X >= r.R - side0 - b ? 14 : 12); return true; }
                var q = PointToClient(p); if (q.X >= 0 && q.X < ClientSize.Width && q.Y >= 0 && q.Y < S(Cap)) { m.Result = (IntPtr)(win != null && win[1].RectangleToScreen(win[1].ClientRectangle).Contains(p) ? 9 : 2); return true; }
            }
            if (win == null) return false;
            if (m.Msg == 0xA0) { win[1].Hot = (int)m.WParam == 9; if (win[1].Hot) { var t = new Track { Size = Marshal.SizeOf(typeof(Track)), Flags = 0x12, H = Handle }; TrackMouseEvent(ref t); } }
            else if (m.Msg == 0x2A2) win[1].Hot = false;            // the mouse left the frame
            else if ((m.Msg == 0xA1 || m.Msg == 0xA3) && (int)m.WParam == 9) return true;
            else if (m.Msg == 0xA2 && (int)m.WParam == 9) { WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; return true; }
            return false;
        }
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); if (win == null || WindowState == FormWindowState.Minimized) return; win[1].Invalidate(); CheckSide(); }
        /// <summary>After a maximized or minimized window is restored, .NET sets its size again and adds the title bar this window doesn't have. Windows' own size is the right one.</summary>
        protected override void SetBoundsCore(int x, int y, int w, int h, BoundsSpecified what)
        {
            Edge r; if (settling && GetWindowRect(Handle, out r)) { x = r.L; y = r.T; w = r.R - r.L; h = r.B - r.T; }
            base.SetBoundsCore(x, y, w, h, what);
        }
        bool settling, wasOff;

        /// <summary>Where the window was last time, as long as that is still on a screen.</summary>
        void PlaceWindow(string saved)
        {
            var v = saved.Split(','); var n = new int[5]; var wa = Screen.PrimaryScreen.WorkingArea;
            if (v.Length == 5 && Enumerable.Range(0, 5).All(i => int.TryParse(v[i], out n[i])) && n[2] >= S(400) && n[3] >= S(300) && Screen.AllScreens.Any(q => { var r = Rectangle.Intersect(q.WorkingArea, new Rectangle(n[0], n[1], n[2], S(Cap))); return r.Width > S(200) && r.Height > S(30); }))
            { StartPosition = FormStartPosition.Manual; Bounds = new Rectangle(n[0], n[1], n[2], n[3]); if (n[4] == 1) WindowState = FormWindowState.Maximized; return; }
            Size = new Size(Math.Min(S(1380), wa.Width - 30), Math.Min(S(940), wa.Height - 40)); StartPosition = FormStartPosition.CenterScreen;
        }
        bool Remembered()
        {
            var b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; string w = b.X + "," + b.Y + "," + (b.Width - (custom.Visible && WindowState == FormWindowState.Normal ? grown : 0)) + "," + b.Height + "," + (WindowState == FormWindowState.Maximized ? 1 : 0);
            if (w == set.Window) return false; set.Window = w; return true;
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
        public void ShowCustom(bool on)
        {
            if (on == gear.On) return;
            moving = true;                                      // the window changes its size before the panel comes or goes, and only the end counts for the sidebar
            // make room for the panel instead of shrinking the report, as far as the screen allows
            if (WindowState == FormWindowState.Normal)
            {
                var wa = Screen.FromControl(this).WorkingArea;
                if (on) { grown = Math.Max(0, Math.Min(custom.Width, wa.Width - Width)); int w = Width + grown; SetBounds(Math.Max(wa.Left, Math.Min(Left, wa.Right - w)), Top, w, Height); }
                else { Width -= grown; grown = 0; }
            }
            custom.Visible = gear.On = on; moving = false; CheckSide(); if (on) custom.Sync(); else gear.Focus();
        }

        void ApplyLook()
        {
            var l = set.Look; Theme.Apply(l); wasCramped = Cramped;
            SuspendLayout();
            side.Dock = l.SideRight ? DockStyle.Right : DockStyle.Left;
            BackColor = bar.BackColor = view.BackColor = Theme.Page; ForeColor = Theme.Ink; side.BackColor = sideTop.BackColor = sideFoot.BackColor = list.BackColor = Theme.Side;
            // a sidebar on the left runs the full height; on the right it starts under the window buttons
            Controls.SetChildIndex(l.SideRight ? (Control)bar : side, Controls.Count - 1); search.Skin(Theme.Side); LayoutSide(); list.Arrange();
            LayoutBar(); ResumeLayout();
            Ui.TitleBar(this); if (custom.Visible) custom.Sync();
            foreach (Control c in new Control[] { side, bar }) c.Invalidate(true);
            drawTimer.Start();                                  // coalesces redraws while a color is being dragged
        }
        bool roomy, wasCramped, moving;
        /// <summary>Too narrow for a full sidebar beside a readable page.</summary>
        bool Cramped { get { return ClientSize.Width - (custom != null && gear.On ? custom.Width : 0) < S(1040); } }
        bool SlimNow { get { return Cramped ? !roomy : set.Look.SideHidden; } }
        /// <summary>The sidebar turns slim when the window, or the panel for the look, leaves too little room for it, and full again when there is enough.</summary>
        void CheckSide() { if (list != null && custom != null && !moving && Cramped != wasCramped) { roomy = false; ApplyLook(); } }
        /// <summary>Whether the sidebar is slim now. Null when the matches in it are drawn for the other kind, or it isn't what the window asks for.</summary>
        public bool? SideSlim { get { bool s = side.Width < S(100); return s == SlimNow && s == list.Slim ? s : (bool?)null; } }
        int step = 40; bool caption = true;                     // how far apart the pages are in the sidebar, and whether "Matches" stands above the matches
        /// <summary>
        /// Both for a sidebar with this much room for the pages and the matches. In a low window the pages move closer together, and when
        /// that isn't enough the caption goes too, so that there are always matches to pick.
        /// </summary>
        public static int Rows(int room, int pages, bool slim, out bool caption)
        {
            int left = room - Cap - 14 - (slim ? 0 : 80), step = Math.Max(32, Math.Min(40, (left - 170) / pages)); caption = !slim && left - pages * step >= 120; return step;
        }
        /// <summary>True when the height of the window asks for another layout. A minimized window has no height to go by.</summary>
        bool Refit()
        {
            if (side.Height < S(200)) return false; bool shown; int n = Rows((int)((side.Height - sideFoot.Height) / Ui.Dpi), nav.Length, SlimNow, out shown); if (n == step && shown == caption) return false; step = n; caption = shown; return true;
        }
        void LayoutSide()
        {
            bool slim = SlimNow, miss = steam.Missing().Count > 0; sideFoot.Height = S(miss ? 98 : 54); Refit(); int w = S(slim ? 68 : 292), y = S(Cap + 4); side.Width = w; list.Slim = slim; burger.SetBounds(slim ? (w - S(36)) / 2 : w - S(48), S(9), S(36), S(36)); burger.Text = slim ? "Full sidebar" : "Slim sidebar"; btnTip.SetToolTip(burger, burger.Text);
            foreach (var b in nav) { b.Bare = slim; b.SetBounds(slim ? (w - S(44)) / 2 : S(10), y, slim ? S(44) : w - S(20), S(step - 2)); btnTip.SetToolTip(b, slim ? b.Text : ""); y += S(step); }
            search.Visible = !slim; search.SetBounds(S(12), y + S(caption ? 44 : 8), w - S(24), S(36)); sideTop.Height = slim ? y + S(10) : search.Bottom + S(10);
            int fx = slim ? (w - S(44)) / 2 : S(10), fw = slim ? S(44) : w - S(20); more.Bare = add.Bare = slim; btnTip.SetToolTip(add, slim ? add.Text : "Fetch a match by its number"); btnTip.SetToolTip(more, slim ? more.Text : "Matches in your history whose stats aren't on this PC yet");
            more.SetBounds(fx, S(10), fw, S(38)); add.SetBounds(fx, S(miss ? 52 : 8), fw, S(38)); sideTop.Invalidate();
        }
        void LayoutBar()
        {
            int x = bar.Width; for (int i = 2; i >= 0; i--) { x -= S(46); win[i].SetBounds(x, 0, S(46), S(34)); }
            back.Text = Canvas.HomeNames[ov.Page]; back.Visible = !showTrends && cur != null && order.Any(m => steam.Me(m) != null); back.Fit(); back.Location = new Point(S(16), S(9));
            // names give way to icons when the window is narrow
            int left = back.Visible ? back.Right + S(12) : S(16), room = x - S(10) - left; copy.Bare = post.Bare = false; copy.Fit(); post.Fit(); int rest = 2 * S(36) + 3 * S(6);
            if (copy.Width + post.Width + rest > room) { post.Bare = true; post.Fit(); } if (copy.Width + post.Width + rest > room) { copy.Bare = true; copy.Fit(); }
            x -= S(10); foreach (var b in new[] { dots, gear, post, copy }) { b.Fit(); x -= b.Width; b.Location = new Point(x, S(9)); x -= S(6); }
        }
        void MoreMenu()
        {
            var menu = new Popup();
            menu.Add("\uE8C8", "Copy this page as an image", CopyPage, "Ctrl+Shift+C", Ready && !showTrends); menu.Add("\uE8D2", "Copy as text", CopyText, null, Ready); menu.Add("\uE74E", "Save as PNG…", SavePng, "Ctrl+S", Ready); menu.Rule();
            menu.Add("\uE72C", "Check for new matches", Rescan, "F5"); if (steam.Removed.Count > 0) menu.Add("\uE777", "Bring back removed matches (" + steam.Removed.Count + ")", () => Restore(null), null, !loading && !busy);
            menu.Add(Everyone.State == 1 ? "\uE73E" : "", "Compare with everyone", () =>
            {
                Everyone.Set(Everyone.State == 1 ? 2 : 1); Say(Everyone.State == 1 ? "Your matches are now compared with everyone's on the same hero." : "The comparison with everyone is off. Nothing is asked for it any more."); Redraw(false);
            }, null, !Program.Demo);
            menu.Add("\uE71B", "Discord…", () => { EditWebhook(); if (showTrends) Redraw(false); }, auto.On ? "posts by itself" : null); menu.Add("\uE8A7", "Create desktop shortcut", MakeShortcut); menu.Add("\uE8B7", "Open data folder", () => OpenUrl(ErrorLog.Dir)); menu.Add("\uE765", "Keyboard shortcuts", ShowKeys, "F1"); menu.Rule();
            menu.Add("\uE896", "Check for updates", () => CheckUpdates(true), null, !Program.Demo && !updating);
            menu.Add(set.Updates == 1 ? "\uE73E" : "", "Update automatically", () =>
            {
                set.Updates = set.Updates == 1 ? 2 : 1; set.Save();
                Say(set.Updates == 1 ? "The app will check GitHub for updates when it starts." : "Automatic updates are off. More > Check for updates still works.");
                if (set.Updates == 1) CheckUpdates(false);
            }, null, !Program.Demo);
            menu.Add("\uE789", "What's new", () => OpenUrl(Updater.ReleasesPage), Updater.Show(Updater.Current)); menu.Add("\uE939", "Send feedback…", () => OpenUrl(Updater.IssuesPage));
            menu.Open(dots, dots.Width - S(260), dots.Height + S(6));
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
            loading = true; int had = steam.Unreadable;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null; int n = 0; bool names = false;
                try { names = steam.LoadNames(); n = steam.Scan(true); }
                catch (Exception e) { err = e.Message; ErrorLog.Add(e); }
                OnUi(() =>
                {
                    loading = false; steam.Commit();         // the scan only staged its finds, so drawing never races it
                    n += TakeArrived();
                    if (err != null) Say("Could not read Steam files: " + err);
                    else
                    {
                        if (n > 0 || order.Count == 0 || names) Fill(null);              // names: another account signed in, or a friend changed their name
                        if (steam.Unreadable > had) Say(Unread(steam.Unreadable - had));
                    }
                    UpdateMissing(); if (view.Pic == null) Redraw(true);
                    if (queued != null) { var q = queued; queued = null; Fetch(q, queuedOpen); }
                    GetNew(); PostNext();
                });
                // last, because the game can be on a slower disk; a map that is already open gets drawn again
                try { if (Assets.ReadMap(steam.GameFiles())) OnUi(() => { if (cur != null && !showTrends && tab == Canvas.MacroTab) Redraw(false); }); }
                catch (Exception e) { ErrorLog.Add(e); }
            });
        }
        /// <summary>What to say about match files the app can't read. The likeliest reason is that Valve changed them, and then only a newer version of the app helps.</summary>
        static string Unread(int n) { return n + (n == 1 ? " match file" : " match files") + " could not be read. " + Newer; }
        const string Newer = "If Deadlock was just updated, the app may need an update too: More > Check for updates.";
        void OnUi(Action a) { if (!IsDisposed && IsHandleCreated) try { BeginInvoke(a); } catch (InvalidOperationException) { } }
        void Say(string s) { view.Say(s, false); }
        /// <summary>Shows a message at the bottom; a sticky one stays until the next message.</summary>
        void Say(string s, bool sticky) { view.Say(s, sticky); }

        /// <summary>Refills the list. Opens the given match, or the newest if nothing is open yet.</summary>
        void Fill(Match open)
        {
            Match was = open ?? cur;
            order = steam.Matches.Values.OrderByDescending(m => m.Start).ToList();
            if (was != null && !steam.Matches.ContainsKey(was.Id)) was = null;      // just removed
            if (!started && order.Count > 0) { started = true; showTrends = open == null && order.Any(m => steam.Me(m) != null); }   // open on the overview
            if (was == null && order.Count > 0) was = order.FirstOrDefault(m => steam.Me(m) != null) ?? order[0];
            if (open != null) showTrends = false;
            if (open != null && !steam.Fits(open, find.Text)) { filling = true; find.Text = ""; filling = false; }      // never hide a match that was just asked for
            FillList(was);
            if (was != null && !showTrends && was != cur) Show(was); else Redraw(false);
        }
        /// <summary>Shows the matches that fit the search and marks the open one, without touching the report.</summary>
        void FillList(Match mark)
        {
            filling = true;
            rows = order.Where(m => steam.Fits(m, find.Text)).ToList();
            count = order.Count == 0 ? "" : rows.Count == order.Count ? order.Count.ToString() : rows.Count + " of " + order.Count; sideTop.Invalidate();
            list.Text = order.Count == 0 ? "Your matches appear here." : "Nothing fits that search."; list.Rows = rows; list.On = showTrends ? null : mark; filling = false;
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
            more.Visible = n > 0; more.Text = "Get " + n + " missing match" + (n == 1 ? "" : "es"); more.Invalidate(); LayoutSide();
        }
        bool OnlineAllowed()
        {
            if (set.OnlineOk) return true;
            bool r = Sheet.Confirm(this, "Get matches online?", "Steam only saves a match's stats after you open it in Deadlock's match history.\n\nThis can instead fetch them from deadlock-api.com, a community site not run by Valve. It sends the match number and nothing about you, though like any website it sees your IP address.", "Allow", "Not now");
            if (r) { set.OnlineOk = true; set.Save(); }
            return set.OnlineOk;
        }
        void FetchMissing() { var m = steam.Missing(); if (m.Count > 0 && OnlineAllowed()) Fetch(m, false); }
        void AddById()
        {
            string s = Sheet.Ask(this, "Add a match", "Type the match ID shown in Deadlock's match history.", "", false, "Add match"); long id;
            if (s == null) return;
            if (!long.TryParse(s.Trim(), out id) || id <= 0) { Say("That is not a match ID"); return; }
            if (steam.Removed.Contains(id)) { Restore(id); return; }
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
                var got = new List<KeyValuePair<long, byte[]>>(); string err = null; int tried = 0, limited = 0, wait = 0, absent = 0;
                foreach (long id in ids)
                {
                    int n = ++tried; OnUi(() => Say("Downloading " + n + " of " + ids.Count + "…", true));
                    try { got.Add(new KeyValuePair<long, byte[]>(id, SteamData.Download(id))); }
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
                    foreach (var g in got)
                        try { if (steam.Add(g.Value, true, g.Key)) ok++; }
                        catch (Exception e) { err = e is IOException && !(e is InvalidDataException) ? "could not save a file" : "a file could not be read. " + Newer; }
                    busy = false; more.Enabled = add.Enabled = true;
                    Match m = null; if (open && ok > 0) steam.Matches.TryGetValue(ids[0], out m);
                    Fill(m); UpdateMissing();
                    var msg = new List<string>();
                    if (ok > 0) msg.Add("Added " + ok + " match" + (ok == 1 ? "" : "es") + ".");
                    if (limited > 0) msg.Add(limited + " not on the site yet. It fetches 2 an hour from Steam, so try again" + (wait > 0 ? " in " + Math.Max(1, (wait + 59) / 60) + " min" : " later") + ", or open them in Deadlock's match history.");
                    if (absent > 0) msg.Add(absent + " not available online.");
                    if (err != null) msg.Add((ids.Count - ok - limited - absent) + " failed: " + err);
                    int same = got.Count - ok; if (err == null && same > 0) msg.Add(same == 1 ? "That match is already in the list." : same + " were already in the list.");
                    if (msg.Count == 0) msg.Add("Nothing new to add.");
                    Say(string.Join(" ", msg.ToArray()));
                });
            });
        }

        // ---- drawing ----
        void Redraw(bool top)
        {
            if (WindowState == FormWindowState.Minimized) return;
            foreach (var b in nav) b.On = showTrends && b == nav[ov.Page]; post.Enabled = !busy && Ready; copy.Enabled = Ready; LayoutBar();
            int width = Math.Max(400, view.ClientSize.Width - S(14)); view.Scale1 = Math.Min(width / (float)Canvas.W, 1.35f * Ui.Dpi);
            if (cur == null && !showTrends && (loading || order.Count > 0)) return;
            StopMoment(); film = null; Everyone.Shown = null; view.Show(Canvas.ToBitmap(view.Scale1, c => { float h = cur == null && !showTrends ? c.Welcome(steam.Root != null, Rescan, AddById) : Draw(c, true); film = c.Film; return h; }, view.Hits), top); view.Invalidate(); AskSite();
        }
        /// <summary>Gets the numbers the page wanted and didn't have, in the background. The page is only drawn again if it still shows that hero.</summary>
        void AskSite()
        {
            string want = Everyone.Want; if (want == null || asking || Program.Demo) return; Everyone.Want = null; asking = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Crowd c = null; try { c = Everyone.Ask(want); } catch (WebException) { } catch (IOException) { } catch (Exception e) { ErrorLog.Add(e); }
                OnUi(() => { asking = false; Everyone.Answer(want, c); if (Everyone.Shown == want) Redraw(false); else AskSite(); PostNext(); });
            });
        }
        bool asking;
        // ---- playing a moment on the Macro tab ----
        Film film; int ticked;
        /// <summary>Shows the open moment at its current second. Only the map is drawn again, which is quick enough to animate.</summary>
        void Frame() { var f = film; if (f != null) view.Patch(f.Area, c => f.Draw(c, Canvas.Replay.At)); }
        void StopMoment() { playTimer.Stop(); Canvas.Replay.Playing = false; }
        void PlayMoment()
        {
            var v = Canvas.Replay; if (film == null) return; if (v.Playing) { StopMoment(); Frame(); return; }
            if (v.At >= film.To - .05) v.At = film.From; v.Playing = true; ticked = Environment.TickCount; playTimer.Start(); Frame();
        }
        void Tick()
        {
            var v = Canvas.Replay; if (film == null) { StopMoment(); return; }
            int now = Environment.TickCount; v.At = Math.Min(film.To, v.At + Math.Max(0, Math.Min(250, now - ticked)) / 1000.0 * Math.Max(2.5, (film.To - film.From) / 10)); ticked = now;
            if (v.At >= film.To) StopMoment(); Frame();
        }
        float Draw(Canvas c, bool live)
        {
            if (live) { c.ScrollTo = y => view.To((int)(y * view.Scale1), true); c.PlayMoment = PlayMoment; c.SeekMoment = t => { StopMoment(); Canvas.Replay.At = t; Frame(); }; }
            if (live) { c.OpenDiscord = () => { EditWebhook(); Redraw(false); }; c.RecapPosts = auto.Weeks; }
            if (live) c.OpenHero = h => { ov.Hero = seenHero = h; ov.Page = seenPage = Canvas.HeroPageIndex; ov.Mode = ov.Period = "all"; showTrends = true; list.On = null; Redraw(true); };
            if (live) c.OpenHighlight = h => { tab = Canvas.MacroTab; var me = steam.Me(h.M); if (me.Macro == null) tab = Canvas.TimelineTab; else { var v = Canvas.Replay.For(h.M, me); v.Ask = h.T; v.AskTop = true; } Open(h.M); if (tab == Canvas.MacroTab) c.ScrollTo(Canvas.Replay.MapY - 10); };
            if (showTrends) return c.Overview(steam, ov, live ? (Action)(() => { bool turned = ov.Page != seenPage || ov.Hero != seenHero; seenPage = ov.Page; seenHero = ov.Hero; Redraw(turned); }) : null, live ? (Action<Match>)Open : null);
            if (!live) return c.Report(steam, cur, sel, null);
            return c.Report(steam, cur, sel, p => { sel = p; Redraw(false); }, tab, t => { bool same = t == tab; tab = t; Redraw(!same); });
        }
        void Open(Match m) { list.On = rows.Contains(m) ? m : null; Show(m); }
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if ((k & Keys.KeyCode) == Keys.Tab && (k & Keys.Control) != 0 && Ready)
            {
                int n = showTrends ? Canvas.HomeNames.Length : Canvas.TabNames.Length, by = (k & Keys.Shift) != 0 ? n - 1 : 1;
                if (showTrends) ov.Page = seenPage = (ov.Page + by) % n; else tab = (tab + by) % n;
                Redraw(true); return true;
            }
            // the page has no focusable parts of its own, so the keyboard scrolls it whenever the list and text boxes aren't using these keys
            if (view.Pic != null && !Typing() && !list.Focused && !custom.ContainsFocus)
            {
                int at = view.Goal, page = Math.Max(S(60), view.ClientSize.Height - S(60)), to = k == Keys.PageDown || k == Keys.Space && view.Focused ? at + page : k == Keys.PageUp ? at - page : k == Keys.Home ? 0 : k == Keys.End ? int.MaxValue / 2 : k == Keys.Down ? at + S(60) : k == Keys.Up ? at - S(60) : -1;
                if (k == Keys.PageUp || k == Keys.Up) to = Math.Max(0, to);
                if (to >= 0) { view.To(to, true); return true; }
            }
            return base.ProcessCmdKey(ref msg, k);
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Program.ShowMe && !Program.Demo)
            {
                if (WindowState == FormWindowState.Minimized) ShowWindow(Handle, 9);        // SW_RESTORE keeps a maximized window maximized
                Activate();
            }
            if (m.Msg == 0x47)                                      // WM_WINDOWPOSCHANGED
            {
                bool off = IsZoomed(Handle) || IsIconic(Handle); settling = wasOff && !off; wasOff = off;
                try { base.WndProc(ref m); } finally { settling = false; }
                return;
            }
            if (!FrameMessage(ref m)) base.WndProc(ref m);
        }
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);

        /// <summary>After an unexpected error the app keeps running; this says where the details went.</summary>
        public void Problem() { if (IsHandleCreated && !IsDisposed) Say("Something went wrong. The details are in errors.txt (More > Open data folder). Please attach it with More > Send feedback so it can be fixed."); }
        void ShowKeys()
        {
            Sheet.Keys1(this, new[]
            {
                new[] { "Ctrl+C", "Copy the report as an image" }, new[] { "Ctrl+Shift+C", "Copy the page you're looking at" }, new[] { "Ctrl+S", "Save as PNG" }, new[] { "Ctrl+F", "Search your matches" },
                new[] { "Ctrl+1 – " + nav.Length, "Open a page from the sidebar" }, new[] { "Ctrl+Tab", "Next tab or page (add Shift for the previous one)" }, new[] { "Alt+Left", "Back from a match" }, new[] { "PgUp / PgDn", "Scroll the page (also Home, End and the arrow keys)" },
                new[] { "F5", "Check for new matches" }, new[] { "Ctrl+Z", "Undo a change while Customize is open" }, new[] { "Esc", "Clear the search or close Customize" }
            });
        }

        // ---- match list ----
        void RowMenu(Match m, Point at)
        {
            var menu = new Popup(); menu.Add("\uE8A7", "Open", () => Open(m));
            menu.Add("\uE8C8", "Copy match ID", () => { try { Clipboard.SetText(m.Id.ToString()); Say("Match ID copied"); } catch (ExternalException) { Say("The clipboard is busy, try again"); } }, null, !Program.Demo);
            menu.Rule(); menu.Add("\uE74D", "Remove from list", () => RemoveMatch(m), null, !Program.Demo && !loading && !busy); menu.Open(list, at.X, at.Y);
        }
        void RemoveMatch(Match m)
        {
            try { steam.Remove(m.Id); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; Say("Could not remove it: " + e.Message); return; }
            if (cur == m) { cur = null; showTrends = true; }
            Fill(null); UpdateMissing(); Say("Removed, and left out of your totals. More > Bring back removed matches undoes this.");
        }
        void Restore(long? id)
        {
            try { steam.Restore(id); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; Say("Could not bring it back: " + e.Message); return; }
            Rescan(); Say(id == null ? "Removed matches are back." : "That match is back in the list.");
        }

        // ---- sharing ----
        Bitmap Share() { return Canvas.ToBitmap(1.6f, c => Draw(c, false), null); }
        bool Ready { get { return cur != null || showTrends; } }
        /// <summary>The open tab exactly as it is, for details the shared report leaves out.</summary>
        void CopyPage()
        {
            if (!Ready) return;
            if (showTrends) { CopyImage(); return; }
            try { using (var b = Canvas.ToBitmap(1.6f, c => { c.Still = true; return c.Report(steam, cur, sel, null, tab, t => { }); }, null)) Clipboard.SetImage(b); Say(Canvas.TabNames[tab] + " page copied. Paste it into Discord with Ctrl+V."); }
            catch (ExternalException) { Say("The clipboard is busy, try again"); }
        }
        void CopyImage()
        {
            if (!Ready) return;
            try { using (var b = Share()) Clipboard.SetImage(b); Say("Image copied. Paste it into Discord with Ctrl+V."); }
            catch (ExternalException) { Say("The clipboard is busy, try again"); }
        }
        void CopyText()
        {
            if (!Ready) return;
            try { Clipboard.SetText(showTrends ? Discord.OverviewSummary(steam, ov) : set.Look.Shows("tips") ? Discord.SummaryWithTips(steam, cur, sel) : Discord.Summary(steam, cur, sel)); Say("Text copied"); }
            catch (ExternalException) { Say("The clipboard is busy, try again"); }
        }
        /// <summary>The name suggested for a saved picture. The demo hides match numbers, so there it has none.</summary>
        public static string PictureName(Match m) { return "deadlock-" + (m == null ? "overview" : Program.Demo ? "match" : m.Id.ToString()) + ".png"; }
        void SavePng()
        {
            if (!Ready) return;
            using (var d = new SaveFileDialog { Filter = "PNG image|*.png", FileName = PictureName(showTrends ? null : cur) })
                if (d.ShowDialog(this) == DialogResult.OK)
                    try { using (var b = Share()) b.Save(d.FileName, ImageFormat.Png); Say("Saved"); }
                    catch (ExternalException) { Say("Could not save there"); }
        }
        /// <summary>The Discord settings. True when there is a webhook afterwards.</summary>
        bool EditWebhook()
        {
            var on = new[] { auto.Matches, auto.Weeks, set.OnlineOk }; var was = (bool[])on.Clone(); string had = set.Webhook;
            string s = Sheet.Channel(this, had, on, (url, done) => ThreadPool.QueueUserWorkItem(_ => { int again; string err = Discord.Send(url, "Deadlock Match Report can post to this channel.", null, out again); OnUi(() => done(err == null ? null : "Not sent: " + err)); }));
            if (s == null) return false; set.Webhook = s; set.OnlineOk = on[2]; auto.SetMatches(on[0], steam); auto.SetWeeks(on[1], steam, DateTime.Now); quiet = default(DateTime); slow = 0; SaveAuto();
            Say(s == "" ? (had == "" ? "No webhook set" : "Webhook removed") : on[0] && !was[0] ? "From now on, new matches are posted to Discord while the app is open." : on[1] && !was[1] ? "The recap of this week is posted to Discord when the next one begins." : was[0] && !on[0] || was[1] && !on[1] ? "Saved. That is no longer posted by itself." : "Saved"); return s != "";
        }
        void PostDiscord()
        {
            if (!Ready || busy || (set.Webhook == "" && !EditWebhook())) return;
            byte[] png; using (var b = Share()) png = Discord.Png(b); long id = showTrends || sel != steam.Me(cur) ? 0 : cur.Id; var weeks = showTrends && ov.Page == Canvas.WeekPageIndex ? Week.All(steam) : new List<DateTime>(); var week = weeks.Count == 0 ? default(DateTime) : weeks[Math.Min(weeks.Count - 1, ov.Week)];
            Say("Posting…"); Send(showTrends ? Discord.OverviewSummary(steam, ov) : Discord.Summary(steam, cur, sel), png, (err, again) =>
            {
                if (err == null && auto.On) { if (id != 0) auto.Done(id); if (auto.Weeks && week > auto.Week && week < Week.Monday(DateTime.Now)) auto.Week = week; SaveAuto(); }     // no need to post it a second time
                Say(err == null ? "Posted to Discord" : "Not posted: " + err);
            });
        }
        void Send(string msg, byte[] png, Action<string, int> done)
        {
            string url = set.Webhook; busy = true; post.Enabled = false;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                int again; string err; try { err = Discord.Send(url, msg, png, out again); } catch (Exception e) { err = e.Message; again = Discord.Never; ErrorLog.Add(e); }
                OnUi(() => { busy = false; post.Enabled = Ready; done(err, again); });
            });
        }

        // ---- posting by itself ----
        readonly Autopost auto = new Autopost(); DateTime quiet; int slow; bool fetching; readonly Dictionary<long, byte[]> arrived = new Dictionary<long, byte[]>(); readonly Dictionary<long, KeyValuePair<int, DateTime>> tries = new Dictionary<long, KeyValuePair<int, DateTime>>();
        readonly System.Windows.Forms.Timer lookTimer = new System.Windows.Forms.Timer { Interval = 120000 }, nextTimer = new System.Windows.Forms.Timer { Interval = 4000 };
        void SaveAuto() { if (Program.Demo) return; set.Auto = auto.Encode(); set.Save(); lookTimer.Enabled = auto.On; }

        /// <summary>Gets one new match from the match site, if the player allowed that. The site may need a while to have it, so it is asked again later, less and less often, and never sooner than the site says.</summary>
        void GetNew()
        {
            if (!auto.On || !set.OnlineOk || fetching || busy || Program.Demo) return; KeyValuePair<int, DateTime> t; var now = DateTime.UtcNow;
            long id = steam.Missing().Where(x => x > auto.Above && (!tries.TryGetValue(x, out t) || t.Key < 12 && t.Value < now)).DefaultIfEmpty(0).Min(); if (id == 0) return; fetching = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                byte[] got = null; int wait = 0, sec;
                try { got = SteamData.Download(id); }
                catch (WebException e) { var r = e.Response as HttpWebResponse; if (r != null && (int)r.StatusCode == 429 && int.TryParse(r.Headers["Retry-After"], out sec)) wait = Math.Max(60, Math.Min(3600, sec)); }
                catch (IOException) { }
                catch (Exception e) { ErrorLog.Add(e); }
                OnUi(() =>
                {
                    fetching = false; KeyValuePair<int, DateTime> was; int n = tries.TryGetValue(id, out was) ? was.Key + 1 : 1; tries[id] = new KeyValuePair<int, DateTime>(n, DateTime.UtcNow.AddSeconds(Math.Max(wait, 120 * n)));
                    if (got == null) { PostNext(); return; } arrived[id] = got; if (loading) return; if (TakeArrived() > 0) { Fill(null); UpdateMissing(); } GetNew(); PostNext();
                });
            });
        }
        /// <summary>Adds what was fetched, on the window's thread and never during a scan, because both use the same list.</summary>
        int TakeArrived()
        {
            int n = 0; KeyValuePair<int, DateTime> t;
            foreach (var q in arrived)
                try { if (steam.Add(q.Value, true, q.Key)) n++; }
                catch (Exception e) { ErrorLog.Add(e); if (e is InvalidDataException && tries.TryGetValue(q.Key, out t) && t.Key == 1) Say(Unread(1)); }       // it's asked for again later, but said only once
            arrived.Clear(); return n;
        }

        /// <summary>Posts the next thing that is due: a new match, or last week's recap. One at a time, with a few seconds between them.</summary>
        void PostNext()
        {
            if (!auto.On || busy || loading || fetching || set.Webhook == "" || DateTime.UtcNow < quiet || Program.Demo) return;
            var m = auto.Waiting(steam, DateTime.UtcNow).FirstOrDefault(); var week = m == null ? auto.Recap(steam, DateTime.Now, steam.Missing()) : default(DateTime); if (m == null && week == default(DateTime)) return; string msg, what; byte[] png;
            if (m != null)
            {
                var me = steam.Me(m); if (Everyone.State == 1 && Everyone.Has(m) && Everyone.For(me.Hero, m.Brawl) == null && Everyone.Want != null) { AskSite(); return; }      // the picture has the comparison on it, so that comes first
                msg = Discord.Summary(steam, m, me); what = "your " + Assets.Hero(me.Hero) + " match"; using (var b = Canvas.ToBitmap(1.6f, c => c.Report(steam, m, me, null), null)) png = Discord.Png(b);
            }
            else
            {
                msg = Discord.WeekSummary(steam, Week.For(steam, week)); what = "last week's recap"; int at = Week.All(steam).IndexOf(week); using (var b = Canvas.ToBitmap(1.6f, c => c.Overview(steam, new OverviewState { Page = Canvas.WeekPageIndex, Week = at }, null, null), null)) png = Discord.Png(b);
            }
            Send(msg, png, (err, again) =>
            {
                if (err == null || again == Discord.Never) { if (m != null) auto.Done(m.Id); else if (auto.Weeks) auto.Week = week; }
                if (again == Discord.Gone) { auto.SetMatches(false, steam); auto.SetWeeks(false, steam, DateTime.Now); SaveAuto(); Say("Discord doesn't know your webhook any more, so nothing is posted by itself now. More > Discord sets a new one."); return; }
                if (err != null && slow == 0) Say("Could not post " + what + ": " + err); SaveAuto(); if (err == null) { slow = 0; quiet = DateTime.UtcNow.AddSeconds(3.5); Say("Posted " + what + " to Discord"); nextTimer.Start(); return; }      // a scan that ends in between doesn't shorten the pause
                quiet = DateTime.UtcNow.AddSeconds(Math.Min(3600, Math.Max(60, again) * Math.Pow(2, Math.Min(6, slow++))));      // a while, and longer each time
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
            bool r = Sheet.Confirm(this, "Check for updates automatically?", "When it starts, the app can look at this project's GitHub page for a newer version and offer to install it. It sends nothing about you, though like any website GitHub sees your IP address.\n\nEvery update is checked against the checksum GitHub publishes before it's used. You can change this any time under More.", "Check automatically", "No thanks");
            set.Updates = r ? 1 : 2; set.Save();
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
            var res = Sheet.Offer(this, "Version " + Updater.Show(r.Ver) + " is available", "You have " + Updater.Show(Updater.Current) + ". Updating downloads the new version from GitHub, checks it, and restarts the app. Your matches and settings stay as they are.", Updater.Plain(r.Notes, 6000), () => OpenUrl(r.Page));
            if (res == DialogResult.Yes) InstallUpdate(r);
            else if (res == DialogResult.No) { set.SkipTag = r.Tag; set.Save(); Say("Skipped version " + Updater.Show(r.Ver) + ". More > Check for updates still offers it."); }
        }

        void InstallUpdate(Release r)
        {
            string exe = Application.ExecutablePath;
            if (!Updater.CanWrite(exe))
            {
                OpenUrl(r.Page);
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
    }
}
