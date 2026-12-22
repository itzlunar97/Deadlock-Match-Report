using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DeadlockReport
{
    /// <summary>Fonts by name. Figtree (SIL Open Font License) is built into the exe, so it looks the same on every PC.</summary>
    static class Faces
    {
        public const string Own = "Figtree";
        static readonly PrivateFontCollection mine = new PrivateFontCollection();
        static readonly FontFamily regular, semi;
        static readonly bool segoeSemi = Has("Segoe UI Semibold");
        [DllImport("gdi32.dll")] static extern IntPtr AddFontMemResourceEx(IntPtr p, int len, IntPtr reserved, ref int count);
        static bool Has(string n) { return FontFamily.Families.Any(f => f.Name == n); }

        static Faces()
        {
            regular = Load("font1"); semi = Load("font2") ?? regular;
        }
        static FontFamily Load(string resource)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            {
                if (s == null) return null;
                var b = new byte[s.Length]; s.Read(b, 0, b.Length);
                IntPtr p = Marshal.AllocCoTaskMem(b.Length); Marshal.Copy(b, 0, p, b.Length);      // both font systems read it for as long as the app runs
                var had = mine.Families.Select(f => f.Name).ToList(); int n = 0;
                mine.AddMemoryFont(p, b.Length); AddFontMemResourceEx(p, b.Length, IntPtr.Zero, ref n);     // the second is for text boxes, which draw with GDI
                return mine.Families.FirstOrDefault(f => !had.Contains(f.Name));
            }
        }
        /// <summary>Bold means semibold where the font has it, which is calmer on dark backgrounds.</summary>
        public static Font Make(string name, float size, bool bold, GraphicsUnit unit)
        {
            if (name == Own && regular != null) return new Font(bold ? semi : regular, size, FontStyle.Regular, unit);
            if (name == Own) name = "Segoe UI";
            if (name == "Segoe UI" && bold && segoeSemi) return new Font("Segoe UI Semibold", size, FontStyle.Regular, unit);
            return new Font(name, size, bold ? FontStyle.Bold : FontStyle.Regular, unit);
        }
    }

    /// <summary>Short animations on one shared timer. They finish at once when Windows is set to show no animations.</summary>
    static class Motion
    {
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int action, int p, ref int v, int ini);
        static readonly Dictionary<object, Func<bool>> jobs = new Dictionary<object, Func<bool>>();
        static readonly Timer clock = new Timer { Interval = 15 };
        public static readonly bool On = Read();
        static bool Read() { int v = 1; return !SystemParametersInfo(0x1042, 0, ref v, 0) || v != 0; }
        static Motion()
        {
            clock.Tick += (o, e) =>
            {
                foreach (var k in jobs.Keys.ToList()) { Func<bool> f; if (jobs.TryGetValue(k, out f) && !f()) jobs.Remove(k); }
                if (jobs.Count == 0) clock.Stop();
            };
        }
        /// <summary>Calls step about 60 times a second until it returns false. A new job with the same key replaces the old one.</summary>
        public static void Run(object key, Func<bool> step)
        {
            if (!On) { for (int i = 0; i < 2000 && step(); i++) { } return; }
            jobs[key] = step; clock.Start();
        }
        public static void Stop(object key) { jobs.Remove(key); }
        /// <summary>Moves a value a share of the way to its goal; true while it still has some way to go.</summary>
        public static bool Ease(ref float v, float goal, float share, float close)
        {
            if (Math.Abs(goal - v) <= close) { v = goal; return false; }
            v += (goal - v) * share; return true;
        }
    }

    /// <summary>Text for controls, drawn the same way as text on the pages.</summary>
    static class Ink
    {
        static readonly StringFormat plain = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormat.GenericTypographic.FormatFlags | StringFormatFlags.MeasureTrailingSpaces };
        static Graphics ruler;
        static Graphics Ruler { get { return ruler ?? (ruler = Graphics.FromHwnd(IntPtr.Zero)); } }
        public static float Width(string s, Font f) { return s == "" ? 0 : Ruler.MeasureString(s, f, 9999, plain).Width; }
        public static float Tall(string s, Font f, float w) { return s == "" ? 0 : Ruler.MeasureString(s, f, new SizeF(w, 9999), StringFormat.GenericTypographic).Height; }
        /// <summary>One line, centred in the height of r. Text that doesn't fit ends in an ellipsis.</summary>
        public static void Line(Graphics g, string s, Font f, RectangleF r, Color c, int align = -1)
        {
            if (string.IsNullOrEmpty(s) || r.Width <= 0) return;
            float w = Width(s, f);
            if (w > r.Width + 1) { while (s.Length > 1 && Width(s + "…", f) > r.Width) s = s.Substring(0, s.Length - 1); s = s.TrimEnd() + "…"; w = Width(s, f); }
            float px = f.SizeInPoints * Ui.Dpi * 96 / 72, mid = px * ((float)f.FontFamily.GetCellAscent(f.Style) / f.FontFamily.GetEmHeight(f.Style) - .36f);
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            using (var b = new SolidBrush(c)) g.DrawString(s, f, b, align < 0 ? r.X : align == 0 ? r.X + (r.Width - w) / 2 : r.Right - w, r.Y + r.Height / 2 - mid, plain);
        }
        public static void Block(Graphics g, string s, Font f, RectangleF r, Color c)
        {
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            using (var b = new SolidBrush(c)) g.DrawString(s, f, b, r, StringFormat.GenericTypographic);
        }
        /// <summary>An icon from the font that comes with Windows, centred on a point.</summary>
        public static void Glyph(Graphics g, string s, float pt, float cx, float cy, Color c)
        {
            var f = Ui.Glyphs(pt); float px = pt * Ui.Dpi * 96 / 72;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using (var b = new SolidBrush(c)) g.DrawString(s, f, b, (float)Math.Round(cx - px / 2), (float)Math.Round(cy - px / 2), StringFormat.GenericTypographic);
        }
    }
}
