using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>One tip. Times: moments of the match it is about, which the Macro tab can show.</summary>
    class Insight { public string Key, Title, Detail; public bool Good; public double Weight; public List<int> Times; }

    /// <summary>
    /// Turns raw stats into scores and advice. Everything is measured against the other players in the same match,
    /// and farm or lane rules only apply to Standard matches (Street Brawl hands everyone the same souls).
    /// </summary>
    static class Analysis
    {
        static double Avg(IEnumerable<double> v) { var l = v.ToList(); return l.Count == 0 ? 0 : l.Average(); }
        static double Med(IEnumerable<double> v)
        {
            var l = v.OrderBy(x => x).ToList();
            return l.Count == 0 ? 0 : l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) / 2;
        }
        public static string N(double v) { return v >= 10000 ? (v / 1000).ToString("0.0") + "k" : v.ToString("#,0"); }
        public static string Pct(double v) { return (v * 100).ToString("0") + "%"; }
        public static string Clock(int s) { return s / 60 + ":" + (s % 60).ToString("00"); }
        public static string Ratio(Player p) { return ((p.K + p.A) / (double)Math.Max(1, p.D)).ToString("0.0"); }

        /// <summary>Letter grade for a score where 50 is the lobby average. Rounded first, so the letter always fits the number beside it.</summary>
        public static string Grade(double s) { s = Math.Floor(s + .5); return s >= 72 ? "S" : s >= 60 ? "A" : s >= 48 ? "B" : s >= 38 ? "C" : "D"; }
        public static string GradeWord(double s) { s = Math.Floor(s + .5); return s >= 72 ? "Outstanding" : s >= 60 ? "Great game" : s >= 48 ? "Solid" : s >= 38 ? "Below average" : "Rough game"; }
        public static string Ago(DateTime t)
        {
            var d = DateTime.Now - t;
            if (d.TotalMinutes < 60) return Math.Max(1, (int)d.TotalMinutes) + "m ago";
            if (d.TotalHours < 24) return (int)d.TotalHours + "h ago";
            if (d.TotalDays < 7) return (int)d.TotalDays + "d ago";
            return t.ToString(t.Year == DateTime.Now.Year ? "d MMM" : "d MMM yy");
        }
        const string rounds = " In Street Brawl only the rounds count, not the breaks between them.";
        /// <summary>Plain-language explanation of a stat, shown on hover.</summary>
        public static string Help(string key)
        {
            switch (key)
            {
                case "kda": return "Kills / deaths / assists. The ratio is (kills + assists) ÷ deaths; higher is better.";
                case "damage": case "dpm": return "Damage dealt to enemy heroes" + (key == "dpm" ? " per minute." + rounds : ".");
                case "kp": return "Share of your team's kills you got or assisted on.";
                case "objective": return "Damage to objectives: guardians, walkers, shrines, the mid boss and the Patron.";
                case "dead": return "Total time spent waiting to respawn. Lower is better. In Street Brawl a wait counts up to the end of its round.";
                case "accuracy": return "Share of your shots that hit something.";
                case "healing": return "All healing you did, on yourself and on allies. It mostly follows from your items, so it isn't judged.";
                case "allyheal": return "Healing and barriers given to teammates.";
                case "selfheal": return "Healing done to yourself.";
                case "taken": return "Damage taken from enemies.";
                case "tpm": return "Damage taken from enemies per minute. Neither good nor bad on its own: front-liners take more." + rounds;
                case "souls": return "Souls earned over the match.";
                case "spm": return "Souls earned per minute.";
                case "lh": return "LH: troopers you finished off. DN: your own troopers you denied.";
            }
            return null;
        }

        public static double KillPart(Match m, Player p)
        {
            int k = m.Team(p.Team).Sum(x => x.K);
            return k == 0 ? 0 : Math.Min(1, (p.K + p.A) / (double)k);
        }
        public static double Support(Player p) { return p.Cur(St.MateHeal) + p.Cur(St.MateBarrier); }
        /// <summary>Seconds of play spent waiting to respawn. In Street Brawl a wait ends with the round at the latest: everyone is back for the next one.</summary>
        public static int DeadTime(Match m, Player p) { return p.Deaths.Sum(d => m.Played(d.T, Math.Min(m.Dur, d.T + d.Dur))); }
        /// <summary>Shots that hit, or -1 for heroes whose weapon the game does not track.</summary>
        public static double Accuracy(Player p)
        {
            double n = p.Cur(St.Hit) + p.Cur(St.Miss);
            return n < 20 ? -1 : p.Cur(St.Hit) / n;
        }

        // ---- impact score: 50 = average for this lobby, 100 = twice the average in everything ----
        public static string ScoreHelp(Match m)
        {
            return "Impact compares each player with this lobby's average (50 = average): " + (m.Brawl
                ? "damage 30%, kill participation 25%, staying alive 20%, objectives 15%, ally healing 10%."
                : "damage 25%, kill participation 20%, staying alive 15%, objectives 15%, souls 15%, ally healing 10%.");
        }
        static double[] Parts(Match m, Player p)
        {
            Func<Func<Player, double>, double> rel = f =>
            {
                double a = Avg(m.Players.Select(f));
                return a <= 0 ? 50 : Math.Min(2, f(p) / a) * 50;
            };
            double ad = Avg(m.Players.Select(x => (double)x.D));
            return new[]
            {
                rel(x => x.Cur(St.Damage)), rel(x => KillPart(m, x)), Math.Max(0, Math.Min(2, 2 - (p.D + 1) / (ad + 1))) * 50,
                rel(x => x.Cur(St.Boss)), Avg(m.Players.Select(Support)) < 1500 ? 50 : rel(Support),   // a lobby without healers is neutral
                rel(x => x.Net)
            };
        }
        public static void ScoreAll(Match m)
        {
            var w = m.Brawl ? new[] { .30, .25, .20, .15, .10, 0 } : new[] { .25, .20, .15, .15, .10, .15 };
            foreach (var p in m.Players) { var s = Parts(m, p); p.Score = w.Select((x, i) => x * s[i]).Sum(); }
        }

        // ---- advice ----
        /// <summary>What stood out for a player, most important first. Worked out once: match files never change. Don't edit the list.</summary>
        public static List<Insight> For(Match m, Player p) { return p.Tips ?? (p.Tips = Find(m, p)); }
        static List<Insight> Find(Match m, Player p)
        {
            var r = new List<Insight>(); if (m.Empty) return r;
            Action<bool, string, double, string, string> add = (good, key, w, title, detail) =>
                r.Add(new Insight { Good = good, Key = key, Weight = w, Title = title, Detail = detail });
            var mates = m.Team(p.Team); var foes = m.Team(1 - p.Team);
            var others = m.Players.Where(x => x != p).ToList();
            double even = 1.0 / mates.Count; bool moves = m.Players.All(x => x.Macro != null);

            // damage
            double td = mates.Sum(x => (double)x.Cur(St.Damage)), share = td == 0 ? 0 : p.Cur(St.Damage) / td;
            int rank = 1 + others.Count(x => x.Cur(St.Damage) > p.Cur(St.Damage));
            if (rank <= m.Players.Count / 4)
                add(true, "damage", 3 + share, "Carried the damage", N(p.Cur(St.Damage)) + " to heroes, #" + rank + " of " + m.Players.Count + " in the lobby and " + Pct(share) + " of your team's total.");
            else if (share < even * .7)
                add(false, "damage", 3 * (1 - share / even) + 1, "Low hero damage", Pct(share) + " of your team's damage, where an even split is " + Pct(even) + ". Join fights earlier and poke before committing.");

            // kill participation
            double kp = KillPart(m, p), mkp = Avg(mates.Where(x => x != p).Select(x => KillPart(m, x)));
            if (kp < .7 && kp < mkp - .12)
            {
                string how = "Move with the group when a fight is about to start.";
                if (moves)
                {
                    double near = p.Macro.NearShare, usual = Avg(others.Select(x => x.Macro.NearShare));
                    how = near < usual - .05 ? "You were near only " + Pct(near) + " of the match's kills and deaths (lobby " + Pct(usual) + "), so it's mostly about getting there in time."
                        : "You were near " + Pct(near) + " of the match's kills and deaths, " + (near > usual + .05 ? "more than" : "about as many as") + " the lobby, so it's about joining in sooner.";
                }
                add(false, "kp", 1.5 + (mkp - kp) * 4, "Missing from kills", "In on " + Pct(kp) + " of team kills; teammates averaged " + Pct(mkp) + ". " + how);
            }
            else if (kp >= .7 && kp >= mkp)
                add(true, "kp", 2 + kp, "Always in the fight", "Part of " + Pct(kp) + " of your team's kills.");

            // deaths
            double md = Med(others.Select(x => (double)x.D));
            int dead = DeadTime(m, p);
            if (p.D >= md * 1.4 && p.D - md >= 2)
            {
                int bad = moves ? p.Macro.Falls.Count(f => f.Macro) : 0;
                string how = !moves || bad * 2 < p.D && (p.Macro.Falls.Count - bad) * 2 < p.D ? "Back off once your escape is on cooldown." : bad * 2 >= p.D ? (bad == p.D ? "All" : bad.ToString()) + " of them came down to where or when you fought, so start there." : "Most were fair fights, so back off once your escape is on cooldown.";
                add(false, "deaths", 2 + Math.Min(3, (p.D - md) / Math.Max(1, md) * 1.5), "Died more than most", p.D + " deaths against a lobby midpoint of " + md.ToString("0.#") + ", costing " + Clock(dead) + " (" + Pct(dead / (double)m.Play) + (m.Brawl ? " of your playing time). " : " of the match). ") + how);
            }
            else if (p.D == 0)
                add(true, "deaths", 4, "Deathless", "Not a single death in " + Clock(m.Dur) + ".");
            else if (md >= 3 && p.D <= md * .5)
                add(true, "deaths", 2.5, "Hard to kill", p.D + " death" + (p.D == 1 ? "" : "s") + " against a lobby midpoint of " + md.ToString("0.#") + ".");

            if (p.Deaths.Count >= 3)
            {
                var top = p.Deaths.GroupBy(d => d.Killer).OrderByDescending(g => g.Count()).First();
                var foe = foes.FirstOrDefault(x => x.Slot == top.Key);
                if (foe != null && top.Count() >= 3 && top.Count() * 2 >= p.Deaths.Count)
                    add(false, "nemesis", 2 + top.Count() / (double)p.Deaths.Count, Assets.Hero(foe.Hero) + " had your number", top.Count() + " of your " + p.Deaths.Count + " deaths were to " + Assets.Hero(foe.Hero) + ". Buy one item that answers them and avoid that duel alone.");
                int burst = p.Deaths.Count(d => d.Ttk > 0 && d.Ttk < 7);
                if (burst >= 2 && burst * 2 >= p.Deaths.Count)
                    add(false, "burst", 2.2, "Getting burst down", burst + " of " + p.Deaths.Count + " deaths took under 7 seconds from first hit to kill. More health or resists, or a defensive active, buys time to react.");
            }

            // objectives
            double tb = mates.Sum(x => (double)x.Cur(St.Boss)), bs = tb == 0 ? even : p.Cur(St.Boss) / tb;
            if (tb > 2000 && bs < even * .5)
                add(false, "objectives", 1.6 + (1 - bs / even), "Little objective damage", N(p.Cur(St.Boss)) + " to objectives, " + Pct(bs) + " of your team's. After a won fight, hit the nearest objective before you reset.");
            else if (tb > 2000 && bs > even * 1.4)
                add(true, "objectives", 1.5 + bs * 2, "Objective pressure", Pct(bs) + " of your team's objective damage (" + N(p.Cur(St.Boss)) + ").");

            // support
            double sup = Support(p);
            if (sup > 3000 && mates.All(x => x == p || Support(x) < sup))
                add(true, "support", 2, "Kept the team alive", N(sup) + " healing and barriers on allies, the most on your team.");

            // parries: the same skill on every hero, unlike anything that depends on the gun
            if (p.Aim != null)
            {
                int hit = (int)p.Aim.V[Aim.Parried], tries = Aim.Tries(p);
                if (hit >= 3 && hit * 2 >= tries) add(true, "parry", 1.6 + hit * .1, "Well-timed parries", hit + " of " + tries + " landed. Each one stops a melee attack and stuns whoever threw it.");
                else if (tries >= 6 && hit * 5 <= tries) add(false, "parry", 1.5, "Parries that missed", (hit == 0 ? "None" : "Only " + hit) + " of " + tries + " landed. After a miss you can't parry for a few seconds, so wait until you see the attack coming.");
            }

            Skills.Tips(m, p, add);

            // healing reduction
            var healer = foes.OrderByDescending(x => x.Cur(St.Healing)).First();
            double mh = Med(m.Players.Select(x => (double)x.Cur(St.Healing)));
            if (healer.Cur(St.Healing) > 10000 && healer.Cur(St.Healing) > mh * 1.5 && !mates.Any(x => Items.Unsure(m, x) || x.Items.Any(i => Assets.IsAntiHeal(i.Id))))
                add(false, "antiheal", 2.8, "No healing reduction", Assets.Hero(healer.Hero) + " healed " + N(healer.Cur(St.Healing)) + " and nobody on your team built an answer. Healbane is a cheap start; Toxic Bullets, Decay or Spirit Burn scale later.");

            if (m.Mode == 1) Standard(m, p, mates, foes, others, add);
            foreach (var x in Coach.Notes(m, p)) r.Add(new Insight { Key = x.Key, Good = x.Good, Weight = x.Weight, Title = x.Title, Detail = x.What + (x.Do == "" ? "" : " " + x.Do), Times = x.Times });

            // quietest stretch between two snapshots, for anyone who otherwise kept up
            double worst = .55; string when = null; double qm = 0, qo = 0;
            for (int i = 0, t0 = 0; i < p.Snaps.Count; t0 = p.Snaps[i].T, i++)
            {
                int t1 = p.Snaps[i].T, t = t0;
                if (t1 - t0 < 120) continue;
                double mine = p.At(St.Damage, t1) - p.At(St.Damage, t), avg = others.Average(x => x.At(St.Damage, t1) - x.At(St.Damage, t));
                if (avg >= 1000 && mine / avg < worst) { worst = mine / avg; when = Clock(t0) + "–" + Clock(t1); qm = mine; qo = avg; }
            }
            if (when != null)
                add(false, "quiet", 2.4 - worst, "Quiet stretch, " + when, N(qm) + " hero damage while the lobby averaged " + N(qo) + ". Rewatch this part of the replay first.");

            Gaps(m, p, r, add);
            return r.OrderByDescending(x => x.Weight).ToList();
        }

        /// <summary>Tops advice up to two entries with the player's weakest areas, so a good match still shows a next step.</summary>
        static void Gaps(Match m, Player p, List<Insight> r, Action<bool, string, double, string, string> add)
        {
            var s = Parts(m, p);
            var keys = new[] { "damage", "kp", "deaths", "objectives" };
            var names = new[] { "hero damage", "kill participation", "staying alive", "objective damage" };
            var how = new[]
            {
                "Use abilities on cooldown in every fight and keep shooting between them.",
                "Stay within reach of teammates so you can tag every kill.",
                "Leave fights a little earlier and keep one escape in hand.",
                "Turn to the objective as soon as a fight is won."
            };
            Func<Player, double>[] f = { x => x.Cur(St.Damage), x => KillPart(m, x), x => x.D, x => x.Cur(St.Boss) };
            foreach (int i in Enumerable.Range(0, 4).OrderBy(x => s[x]))
            {
                int have = r.Count(x => !x.Good);
                if (have >= 2 || (have == 1 && s[i] >= 60)) break;
                if (r.Any(x => x.Key == keys[i])) continue;
                Func<double, string> show = v => i == 1 ? Pct(v) : i == 2 ? v.ToString("0.#") + " deaths" : N(v);
                var top = i == 2 ? m.Players.OrderBy(f[2]).First() : m.Players.OrderByDescending(f[i]).First();
                add(false, "gap-" + keys[i], .5 + (100 - s[i]) / 200, (s[i] < 45 ? "Below average: " : "Next step: ") + names[i],
                    show(f[i](p)) + "; lobby average " + show(m.Players.Average(f[i])) + (top == p ? "" : ", best " + show(f[i](top)) + " by " + Assets.Hero(top.Hero)) + ". " + how[i]);
            }
        }

        /// <summary>Rules that need lanes, farming and the full map.</summary>
        static void Standard(Match m, Player p, List<Player> mates, List<Player> foes, List<Player> others, Action<bool, string, double, string, string> add)
        {
            var lane = foes.Where(x => x.Lane == p.Lane).ToList();
            if (m.Dur > 600 && p.Lane > 0 && lane.Count > 0)
            {
                double mine = p.At(St.Net, 540), theirs = Avg(lane.Select(x => x.At(St.Net, 540))), diff = theirs == 0 ? 0 : mine / theirs - 1;
                string vs = N(mine) + " souls at 9:00 against " + N(theirs) + " for your lane opponents (" + string.Join(", ", lane.Select(x => Assets.Hero(x.Hero)).ToArray()) + ").";
                if (diff <= -.1) add(false, "lane", 2.5 - diff * 4, "Behind out of lane", vs + " Trade less and secure more troopers.");
                else if (diff >= .1) add(true, "lane", 2 + diff * 3, "Won the lane", vs);
            }
            Func<Player, double> farm = x => x.Cur(St.Possible) == 0 ? 0 : Math.Min(1, x.Cur(St.Creeps) / (double)x.Cur(St.Possible));
            double mf = Med(others.Select(farm));
            if (p.Cur(St.Possible) >= 50 && farm(p) < mf - .1)
                add(false, "creeps", 2 + (mf - farm(p)) * 4, "Troopers left behind", "Killed " + p.Cur(St.Creeps) + " of " + p.Cur(St.Possible) + " available troopers (" + Pct(farm(p)) + "; lobby midpoint " + Pct(mf) + "). Clear the wave before you rotate.");
            double mc = Med(others.Select(x => (double)x.Cur(St.Camps)));
            if (m.Dur > 1200 && mc >= 15 && p.Cur(St.Camps) < mc * .5)
                add(false, "camps", 1.8, "Few jungle camps", p.Cur(St.Camps) + " neutral kills against a lobby midpoint of " + mc.ToString("0") + ". Take a camp on the way between lanes.");
            double ms = Med(others.Select(x => (double)x.Net));
            if (p.Net < ms * .88) add(false, "souls", 2 + (1 - p.Net / ms) * 4, "Low soul income", N(p.Net * 60.0 / m.Play) + " souls a minute; the lobby midpoint was " + N(ms * 60 / m.Play) + ".");
            else if (p.Net > ms * 1.12) add(true, "souls", 2 + (p.Net / ms - 1) * 3, "Strong income", N(p.Net * 60.0 / m.Play) + " souls a minute; the lobby midpoint was " + N(ms * 60 / m.Play) + ".");
            if (p.Cur(St.DeathLoss) > 2000 && p.Cur(St.DeathLoss) > p.Net * .04)
                add(false, "deathloss", 1.7, "Souls dropped on death", N(p.Cur(St.DeathLoss)) + " souls lost by dying. Spend before you take a risky fight.");

            if (p.Macro != null) return;                                            // the macro coach has a better version of the next one
            int lost = m.Objectives.Count(o => o.Team == p.Team && o.T > 0 && p.Deaths.Any(d => o.T >= d.T && o.T <= d.T + d.Dur));
            if (lost >= 2) add(false, "deadobj", 2.3, "Dead when objectives fell", "Your team lost " + lost + " objectives while you were waiting to respawn.");
        }
    }
}
