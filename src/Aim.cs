using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>
    /// The game's own counts of a player's shots at heroes, parries and damage by distance, from the end of a match. A shotgun's pellets count
    /// one by one, so these hits can be more than the scoreboard's. Some weapons aren't counted at all, but the distances always are.
    /// </summary>
    class Aim
    {
        /// <summary>Where each number is in V. Full is followed by reduced and least damage; the four distances have eight steps each.</summary>
        public const int Shots = 0, Hits = 1, HeadHits = 2, InShots = 3, InHits = 4, Parried = 5, Missed = 6, Full = 7, Gun = 10, Skill = 18, InGun = 26, InSkill = 34, Unspent = 42, UnspentPoints = 43;
        static readonly string[] steps = { "10", "20", "30", "40", "50", "75", "100", "Infinite" };
        static readonly double[] middle = { 5, 15, 25, 35, 45, 62, 87, 120 };
        /// <summary>What the match file calls the numbers, in the order of V.</summary>
        public static readonly string[] Names = new[]
        {
            "Enemy Hero Accuracy##Shots", "Enemy Hero Accuracy##Hits", "Enemy Hero Accuracy##Headshots", "Enemy Hero Accuracy - Incoming##Shots", "Enemy Hero Accuracy - Incoming##Hits",
            "Parry Success", "Parry Miss", "Enemy Hero Falloff##No Falloff", "Enemy Hero Falloff##Partial Falloff", "Enemy Hero Falloff##Max Falloff"
        }.Concat(new[] { "Outgoing Bullet Dist##", "Outgoing Ability Dist##", "Incoming Bullet Dist##", "Incoming Ability Dist##" }.SelectMany(n => steps.Select(k => n + k))).Concat(new[] { "Unspent Gold Minutes", "Unspent AP Minutes" }).ToArray();
        public readonly long[] V = new long[Names.Length];

        /// <summary>The distances as the pages show them: the last three steps are one, because hardly anything happens there.</summary>
        public static readonly string[] Rows = { "0–10 m", "10–20 m", "20–30 m", "30–40 m", "40–50 m", "50 m +" };
        /// <summary>Damage in one of those rows; from is Gun, Skill, InGun or InSkill.</summary>
        public double At(int from, int row) { return row < 5 ? V[from + row] : V[from + 5] + V[from + 6] + V[from + 7]; }
        public bool Fought { get { for (int i = Gun; i < Unspent; i++) if (V[i] > 0) return true; return false; } }

        // ---- rates, from 0 to 1, or -1 where the game counted nothing or too little to say ----
        /// <summary>Shots fired at heroes that hit one.</summary>
        public static double OnHeroes(Player p) { return p.Aim == null || p.Aim.V[Shots] < 40 ? -1 : Math.Min(1, p.Aim.V[Hits] / (double)p.Aim.V[Shots]); }
        /// <summary>Headshots among the hits on heroes, as the scoreboard counts them. It leaves out some weapons that do hit heads; those give -1 too.</summary>
        public static double Heads(Player p)
        {
            double h = p.Cur(St.HeroHit), c = p.Cur(St.Crit); if (h < 20) return -1;
            return c < h * .02 && p.Aim != null && p.Aim.V[HeadHits] >= 10 && p.Aim.V[HeadHits] > p.Aim.V[Hits] * .05 ? -1 : Math.Min(1, c / h);
        }
        /// <summary>Enemy shots at the player that hit.</summary>
        public static double Struck(Player p) { return p.Aim == null || p.Aim.V[InShots] < 100 ? -1 : Math.Min(1, p.Aim.V[InHits] / (double)p.Aim.V[InShots]); }
        /// <summary>Average distance of the damage a player did to heroes, in metres.</summary>
        public static double Distance(Player p)
        {
            if (p.Aim == null) return -1; double t = 0, d = 0;
            for (int i = 0; i < 8; i++) { double v = p.Aim.V[Gun + i] + p.Aim.V[Skill + i]; t += v; d += v * middle[i]; }
            return t < 500 ? -1 : d / t;
        }
        public static int Tries(Player p) { return p.Aim == null ? 0 : (int)(p.Aim.V[Parried] + p.Aim.V[Missed]); }

        /// <summary>The average of the players who have the number, or -1 when nobody does.</summary>
        public static double Mean(IEnumerable<Player> l, Func<Player, double> f) { var v = l.Select(f).Where(x => x >= 0).ToList(); return v.Count == 0 ? -1 : v.Average(); }
        /// <summary>You on the same hero and mode in your other saved matches.</summary>
        public static List<Player> Others(SteamData s, Match m, Player p)
        {
            return p != s.Me(m) ? new List<Player>() : s.Matches.Values.Where(x => x != m && !Uneven.Skip(x) && Canvas.ModeKey(x) == Canvas.ModeKey(m)).Select(s.Me).Where(q => q != null && q.Hero == p.Hero).ToList();
        }

        /// <summary>
        /// What the distances say, in words: where most of the damage lands on each side, and where the player comes out ahead and behind.
        /// dealt and taken have one number per row; many is true for the average of several matches.
        /// </summary>
        public static string Read(double[] dealt, double[] taken, bool many)
        {
            double all = dealt.Sum() + taken.Sum(); if (dealt.Sum() < 500 || taken.Sum() < 500) return "";
            Func<int, string> at = i => i == 0 ? "within 10 m" : i == 5 ? "beyond 50 m" : "at " + Rows[i].Replace("–", " to "); int a = Array.IndexOf(dealt, dealt.Max()), b = Array.IndexOf(taken, taken.Max());
            string t = a == b ? "Most of your damage lands " + at(a) + ", and so does most of theirs." : "Most of your damage lands " + at(a) + ", most of theirs " + at(b) + ".";
            // rows with a real share of the fighting, and a clear difference in them
            var big = Enumerable.Range(0, 6).Where(i => dealt[i] + taken[i] >= all * .12).ToList(); Func<int, double> rel = i => (dealt[i] + 1) / (taken[i] + 1);
            var up = big.Where(i => rel(i) >= 1.2).OrderByDescending(i => dealt[i] - taken[i]).ToList(); var down = big.Where(i => rel(i) <= 1 / 1.2).OrderBy(i => dealt[i] - taken[i]).ToList();
            Func<int, string> sum = i => at(i) + " (" + Analysis.N(dealt[i]) + " dealt, " + Analysis.N(taken[i]) + " taken)";
            if (up.Count > 0 && down.Count > 0) t += " You come out ahead " + sum(up[0]) + " and behind " + sum(down[0]) + "." + (up[0] > down[0] ? " More distance suits you" : " Getting closer suits you") + (many ? "." : ", at least in this match.");
            else if (up.Count > 0) t += " You come out ahead " + sum(up[0]) + (big.All(up.Contains) ? ", as you do at every distance." : ".");
            else if (down.Count > 0) t += " You take more than you deal " + (big.All(down.Contains) ? "at every distance, which is normal for someone who stands in front." : sum(down[0]) + ".");
            else t += " You give about as much as you take at every distance.";
            return t;
        }
    }
}
