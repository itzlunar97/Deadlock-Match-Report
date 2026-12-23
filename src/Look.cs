using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>Everything a user can customise. Saved, shared and undone as one line of text (see Encode).</summary>
    class Look
    {
        public const string Tag = "DMR1";
        public static readonly string[] ColorKeys = { "bg", "panel", "text", "muted", "accent", "compare", "win", "loss", "award" };
        public static readonly string[] ColorNames = { "Background", "Panels", "Text", "Secondary text", "Accent", "Comparison line", "Win", "Loss", "Tips and awards" };
        public static readonly string[] SectionKeys = { "highlights", "mates", "foes", "summary", "everyone", "tips", "macro", "chart", "abilities", "build", "impact" };
        public static readonly string[] SectionNames = { "Highlights", "Your team", "Enemy team", "Player summary", "Against everyone", "Tips", "Macro", "Chart", "Abilities", "Item build", "Build verdict" };
        public static readonly string[] ColumnKeys = { "impact", "kda", "kp", "souls", "spm", "lh", "damage", "objective", "allyheal", "selfheal", "taken" };
        public static readonly string[] ColumnNames = { "Impact", "K / D / A", "Kill part.", "Souls", "Souls / min", "Last hits", "Damage", "Objective", "Ally heal", "Self heal", "Taken" };
        static readonly string[] fontChoices = { Faces.Own, "Segoe UI", "Bahnschrift", "Trebuchet MS", "Verdana", "Georgia", "Cascadia Mono", "Consolas" };

        public struct Preset { public string Name; public Color[] C; }
        static Preset P(string n, params int[] c) { return new Preset { Name = n, C = c.Select(v => Color.FromArgb(255, Color.FromArgb(v))).ToArray() }; }
        public static readonly Preset[] Presets =
        {
            //                 background panels    text      secondary accent    compare   win       loss      tips
            P("Noir",          0x0C0D10, 0x16181D, 0xF2EFE8, 0x9A9DA6, 0xEFE8D8, 0x82ADEB, 0x5FD08F, 0xF4736E, 0xEFC05C),
            P("Carbon",        0x0A0B0E, 0x14161B, 0xEDEFF3, 0x9097A6, 0x4CC2FF, 0xFF9F5A, 0x3FD486, 0xFF5F6B, 0xF6C453),
            P("Midnight",      0x0E1117, 0x171B24, 0xE8ECF4, 0x939DB0, 0x5B9DFF, 0xFF9A57, 0x3FCB7F, 0xFF6B70, 0xF5C04E),
            P("Sepia",         0x14110D, 0x1F1A14, 0xF2E8D5, 0xA89A82, 0xE0A83E, 0x5CC8B5, 0x7CC36A, 0xE9725A, 0xFFDC8A),
            P("Neon",          0x0D0B16, 0x181428, 0xEFEAFF, 0x9F96BF, 0xB388FF, 0x3FE0D0, 0x4ADE9C, 0xFF6392, 0xFFD166),
            P("Blackout",      0x000000, 0x101010, 0xF2F2F2, 0x9A9A9A, 0xE6E6E6, 0xC08552, 0x5FD38A, 0xFF7070, 0xE8C468),
            P("Blurple",       0x1E1F22, 0x2B2D31, 0xF2F3F5, 0xA6ABB4, 0x8C96FF, 0xF5A142, 0x45C57D, 0xFF7B7F, 0xF0B232),
            P("Forest",        0x0C1411, 0x14201B, 0xE6F2EA, 0x8FA89B, 0x4FD1A5, 0xF2A65A, 0x8BD450, 0xF2706B, 0xEBCB5A),
            P("Rose",          0x171014, 0x241820, 0xF8EAF0, 0xB39AA6, 0xFF7FA8, 0x6EC6FF, 0x62D394, 0xFF7A50, 0xFFCF70),
            P("Color-safe",    0x0A0A0C, 0x16161A, 0xFFFFFF, 0xB8B8C0, 0xC9A6FF, 0xFFE066, 0x4DB8FF, 0xFF8C2E, 0xFFE066),
            P("Daylight",      0xF1F4F9, 0xFFFFFF, 0x1A1F2B, 0x5E6879, 0x2563EB, 0xC2560C, 0x15803D, 0xC8282D, 0x9A6700),
            P("Paper",         0xF2ECE1, 0xFFFCF5, 0x2A241B, 0x6E6453, 0xA34B12, 0x0F766E, 0x3F7D20, 0xB3261E, 0x8A6100)
        };

        public Color[] C = (Color[])Presets[0].C.Clone();
        public int Density = 1, Corners = 1;                    // 0 compact / square, 1 default, 2 roomy / round
        public string Font = DefaultFont;
        public int Size = 1;                                    // text: 0 small (as before 1.3), 1 medium, 2 large
        public bool SideRight, SideHidden, Bars = true, Tint = true;
        public List<string> Order = SectionKeys.ToList();
        public HashSet<string> Hidden = new HashSet<string>();  // section keys
        public HashSet<string> NoCols = new HashSet<string>();  // column keys

        public bool Shows(string section) { return !Hidden.Contains(section); }
        public static string NameOf(string section) { return SectionNames[Array.IndexOf(SectionKeys, section)]; }
        /// <summary>The font that comes with the app.</summary>
        public static readonly string DefaultFont = Faces.Own;
        public static List<string> Fonts()
        {
            var have = new HashSet<string>(FontFamily.Families.Select(f => f.Name));
            return fontChoices.Where(f => f == Faces.Own || have.Contains(f)).ToList();
        }

        public string Encode()
        {
            return Tag + ";" + string.Join(";", ColorKeys.Select((k, i) => k + "=" + Hex(C[i])).ToArray())
                + ";density=" + Density + ";corners=" + Corners + ";font=" + Font + ";size=" + Size + ";side=" + (SideRight ? "right" : "left") + ";sidebar=" + (SideHidden ? 0 : 1)
                + ";bars=" + (Bars ? 1 : 0) + ";tint=" + (Tint ? 1 : 0)
                + ";v=2;order=" + string.Join(",", Order.ToArray()) + ";hide=" + string.Join(",", Hidden.ToArray()) + ";nocols=" + string.Join(",", NoCols.ToArray());
        }

        /// <summary>Reads a theme code. Unknown or damaged parts keep their defaults; returns null if it is not a theme code at all.</summary>
        public static Look Decode(string s)
        {
            if (s == null || !s.Trim().StartsWith(Tag + ";", StringComparison.Ordinal) || s.Length > 4000) return null;
            var l = new Look();
            foreach (var part in s.Trim().Split(';').Skip(1))
            {
                int e = part.IndexOf('='), n, ci;
                if (e < 0) continue;
                string k = part.Substring(0, e), v = part.Substring(e + 1).Trim(); Color c;
                if ((k == "size" || k == "text" && v.Length == 1) && int.TryParse(v, out n)) { if (n >= 0 && n <= 2) l.Size = n; }     // up to 1.5 the size was called text, like the text color
                else if ((ci = Array.IndexOf(ColorKeys, k)) >= 0) { if (TryHex(v, out c)) l.C[ci] = c; }
                else if (k == "density" && int.TryParse(v, out n) && n >= 0 && n <= 2) l.Density = n;
                else if (k == "corners" && int.TryParse(v, out n) && n >= 0 && n <= 2) l.Corners = n;
                else if (k == "font" && Fonts().Contains(v)) l.Font = v;
                else if (k == "side") l.SideRight = v == "right";
                else if (k == "sidebar") l.SideHidden = v == "0";
                else if (k == "bars") l.Bars = v == "1";
                else if (k == "tint") l.Tint = v == "1";
                else if (k == "order") l.Order = Full(v.Split(',').Where(SectionKeys.Contains).Distinct().ToList());
                else if (k == "hide") l.Hidden = new HashSet<string>(v.Split(',').Where(SectionKeys.Contains));
                else if (k == "nocols") l.NoCols = new HashSet<string>(v.Split(',').Where(ColumnKeys.Contains));
            }
            return l;
        }

        /// <summary>Adds the sections a saved order doesn't know yet, each behind the one it follows by default.</summary>
        static List<string> Full(List<string> o)
        {
            for (int i = 0; i < SectionKeys.Length; i++) if (!o.Contains(SectionKeys[i])) o.Insert(i == 0 ? 0 : o.IndexOf(SectionKeys[i - 1]) + 1, SectionKeys[i]);
            return o;
        }
        /// <summary>True when a theme code says how large text is, which it does since 1.3.</summary>
        public static bool Sized(string code) { return code.Split(';').Any(q => q.StartsWith("size=") || q.StartsWith("text=") && q.Trim().Length == 6); }

        /// <summary>The look every version up to 1.4 started with. Saved untouched, it means the user never chose one, so they get the new default.</summary>
        public static bool OldDefault(string code)
        {
            var l = Decode(code); if (l == null || code.Contains(";v=2")) return false;
            var old = new Look { C = (Color[])Presets.First(p => p.Name == "Carbon").C.Clone(), Font = "Bahnschrift" };
            return l.C.SequenceEqual(old.C) && (l.Font == "Bahnschrift" || l.Font == "Segoe UI" && !Sized(code));
        }

        public static string Hex(Color c) { return (c.ToArgb() & 0xFFFFFF).ToString("X6"); }
        public static bool TryHex(string s, out Color c)
        {
            int v; c = Color.Empty;
            s = s.Trim().TrimStart('#');
            if (s.Length == 3) s = "" + s[0] + s[0] + s[1] + s[1] + s[2] + s[2];
            if (s.Length != 6 || !int.TryParse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out v)) return false;
            c = Color.FromArgb(255, Color.FromArgb(v));
            return true;
        }

        static double Lum(Color c)
        {
            Func<int, double> f = x => { double v = x / 255.0; return v <= .03928 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); };
            return .2126 * f(c.R) + .7152 * f(c.G) + .0722 * f(c.B);
        }
        /// <summary>WCAG contrast ratio, 1 to 21.</summary>
        public static double Contrast(Color a, Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }

        /// <summary>Names the first colour that is too close to its backdrop to read, or null.</summary>
        public string Problem()
        {
            for (int i = 2; i < C.Length; i++)
            {
                double need = i == 2 ? 4.5 : 3;
                if (Contrast(C[i], C[1]) < need) return ColorNames[i] + " is hard to read on Panels";
                if (Contrast(C[i], C[0]) < need) return ColorNames[i] + " is hard to read on Background";
            }
            return null;
        }
    }

    /// <summary>The active look, as the colours and sizes that drawing code asks for.</summary>
    static class Theme
    {
        public static Look Look;
        public static Color Page, Card, Ink, Dim, Accent, Compare, Win, Loss, Award, Raised, Hover, Line, Axis, Soft, Selected, OnAccent, Edge, Side, Sheen;
        /// <summary>Weapon, vitality and spirit in the game's own colors, moved toward the text color until they stand out on a card.</summary>
        public static Color[] Slots;
        public static float Radius, Row, Gap;
        public static bool Dark;

        static Theme() { Apply(new Look()); }
        public static Color Mix(Color a, Color b, double t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
        public static void Apply(Look l)
        {
            Look = l;
            Page = l.C[0]; Card = l.C[1]; Ink = l.C[2]; Dim = l.C[3]; Accent = l.C[4]; Compare = l.C[5]; Win = l.C[6]; Loss = l.C[7]; Award = l.C[8];
            // secondary text is mostly small, so it's nudged toward the main text colour until it's comfortable to read
            for (int i = 1; i <= 10 && Look.Contrast(Dim, Card) < 8.5; i++) Dim = Mix(l.C[3], Ink, i * .05);
            Raised = Mix(Card, Ink, .075); Hover = Mix(Card, Ink, .13); Line = Mix(Card, Ink, .075); Axis = Mix(Card, Ink, .22); Soft = Mix(Dim, Ink, .65);
            Selected = Mix(Card, Accent, .13); Edge = Mix(Card, Ink, Dark0(l) ? .055 : .1); Side = Mix(Page, Card, .6); Sheen = Mix(Card, Dark0(l) ? Ink : Color.White, Dark0(l) ? .035 : .5);
            Slots = new[] { 0xE8944A, 0x7DB84C, 0xB48AF0 }.Select(v => { Color c = Color.FromArgb(255, Color.FromArgb(v)), q = c; for (int i = 1; i < 10 && Look.Contrast(q, Card) < 3; i++) q = Mix(c, Ink, i * .08); return q; }).ToArray();
            OnAccent = On(Accent);
            Dark = Look.Contrast(Page, Color.White) > Look.Contrast(Page, Color.Black);
            Radius = new[] { 0f, 14f, 24f }[l.Corners]; Row = new[] { 34f, 42f, 50f }[l.Density]; Gap = new[] { 10f, 16f, 22f }[l.Density];
        }
        static bool Dark0(Look l) { return Look.Contrast(l.C[0], Color.White) > Look.Contrast(l.C[0], Color.Black); }
        /// <summary>Extra size for text: the smallest grows the most and big numbers stay as they are, so layouts keep their shape.</summary>
        public static float Grow(float px, float small, float big)
        {
            float wide = Look.Font == "Verdana" || Look.Font == "Cascadia Mono" ? .15f : Look.Font == "Consolas" ? .3f : Look.Font == "Bahnschrift" ? 1 : .75f;     // wide letters have less room to grow
            float add = new[] { 0f, 2.2f, 3.4f }[Look.Size] * wide * small / 11;
            return px >= big ? px : px + (px <= small ? add : add * (big - px) / (big - small));
        }
        /// <summary>Black or white, whichever reads better on a fill.</summary>
        public static Color On(Color fill) { return Look.Contrast(fill, Color.Black) >= Look.Contrast(fill, Color.White) ? Color.FromArgb(12, 12, 14) : Color.White; }
    }
}
