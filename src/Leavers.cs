using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>
    /// Matches someone left early. The rest of such a match was played a player short, so it says little about how anyone plays. Its own report
    /// shows everything, but averages, personal bests and comparisons leave it out, unless the player wants it in.
    /// </summary>
    static class Uneven
    {
        /// <summary>True to count these matches like any other.</summary>
        public static bool Count;
        /// <summary>Set by the window to save the choice.</summary>
        public static Action Changed;
        public static void Set(bool count) { Count = count; if (Changed != null) Changed(); }

        public static bool Skip(Match m) { return m.Empty || !Count && m.Leavers.Count > 0; }
        /// <summary>The matches to average over. If someone left every one of them, that is all of them: something is better than nothing.</summary>
        public static List<Match> Fair(List<Match> ms) { var l = ms.Where(m => !Skip(m)).ToList(); return l.Count == 0 ? ms : l; }

        /// <summary>The teammate who left the player a man down, or null.</summary>
        public static Player Gone(Match m, Player p) { return m.Leavers.FirstOrDefault(q => q.Team == p.Team && q != p); }
        /// <summary>"Your team", "the enemy team", or the team's number in a match without you.</summary>
        static string Side(Match m, Player me, int team) { return me == null ? "team " + (team + 1) : team == me.Team ? "your team" : "the enemy team"; }

        /// <summary>What happened, as a heading and a sentence.</summary>
        public static string[] Say(SteamData s, Match m)
        {
            if (m.Empty) return new[] { "Called off before it began", "Nobody got to fight, so there's nothing to judge." };
            var l = m.Leavers; var me = s.Me(m); Func<Player, string> who = q => q == me ? "You" : s.NameOf(q) ?? Assets.Hero(q.Hero); if (l.Count == 0) return null;
            if (l.Count > 1) return new[] { l.Count + " players left early", string.Join(", ", l.Select(q => who(q) + (q == me ? "" : " (" + Side(m, me, q.Team) + ")") + " at " + Analysis.Clock(q.Left)).ToArray()) + "." };
            var p = l[0]; string side = Side(m, me, p.Team);
            return new[] { who(p) + " left at " + Analysis.Clock(p.Left), char.ToUpperInvariant(side[0]) + side.Substring(1) + " played the last " + Analysis.Clock(m.Dur - p.Left) + " a player short." };
        }
    }

    partial class Canvas
    {
        const string LeftTip = "This goes for every match someone left early.\nYou can change it here or on the home page at any time.";

        /// <summary>Under the result: who left the match, and whether it counts in your averages.</summary>
        float LeftStrip(SteamData s, Match m, float y, Action again)
        {
            var t = Uneven.Say(s, m); if (t == null) return y; const float H = 46; float mid = y + H / 2, right = W - Pad - 16; Card(y, H); Box(Pad + 14, mid - 11, 22, 22, 11, Theme.Mix(Theme.Card, Theme.Award, .25)); Text("!", Pad + 25, mid, 14, true, Theme.Award, 0);
            if (s.Me(m) != null)
            {
                if (again != null && !m.Empty) right -= Link(Uneven.Count ? "Leave it out" : "Count it", right, mid, () => { Uneven.Set(!Uneven.Count); again(); }, LeftTip, 1) + 12;
                string c = Uneven.Count && !m.Empty ? "Counted in your averages" : "Not in your averages"; Text(c, right, mid, 12.5f, false, Theme.Dim, 1); right -= Width(c, 12.5f, false) + 20;
            }
            float x = Pad + 48, w = Math.Min(Width(t[0], 14, true), (right - x) * .6f); Text(t[0], x, mid, 14, true, Theme.Ink, -1, w + 1); x += w + 12; Text(t[1], x, mid, Fit(t[1], 13, false, right - x), false, Theme.Soft, -1, right - x);
            return y + H + Theme.Gap;
        }

        /// <summary>On the home pages: how many matches are left out because someone left them, with a switch. all: these matches with nothing left out.</summary>
        float LeftNote(List<Match> all, List<Match> shown, float y, Action changed)
        {
            int n = all.Count(m => m.Leavers.Count > 0), gone = all.Count(m => m.Leavers.Count > 0 && !shown.Contains(m)); if (n == 0) return y;
            if (!Uneven.Count && gone == 0) { Text("Someone left every match here early, so they are counted anyway.", Pad + 3, y + 8, 13, false, Theme.Dim); return y + 18 + Theme.Gap; } int k = Uneven.Count ? n : gone; string one = k == 1 ? "1 match" : k + " matches";
            string t = Uneven.Count ? "Includes " + one + " that someone left early." : one + " that someone left early " + (k == 1 ? "isn't" : "aren't") + " counted here."; Text(t, Pad + 3, y + 8, 13, false, Theme.Dim);
            Link(Uneven.Count ? (k == 1 ? "Leave it out" : "Leave them out") : k == 1 ? "Count it" : "Count them", Pad + 3 + Width(t, 13, false) + 10, y + 8, () => { Uneven.Set(!Uneven.Count); changed(); }, "The rest of such a match is played a player short, so its numbers say little about how you play.\nWhat you choose here also goes for personal bests and comparisons.");
            return y + 18 + Theme.Gap;
        }
    }
}
