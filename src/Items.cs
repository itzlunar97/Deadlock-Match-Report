using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>One item in a player's final build, what it measurably did, and its pros and cons in this match.</summary>
    class ItemLine
    {
        public ItemBuy Buy; public ItemInfo Info; public bool Brawl; public Player By;
        public string How { get { return Items.Got(By, Buy); } }                            // how and when it came into the build
        public int Held;                                        // seconds of play since it was bought
        public List<ItemInfo> Grew = new List<ItemInfo>();      // parts it was upgraded from, oldest first
        public long Dmg, Heal, Prevent, Regen, Lethal, Own;     // what they all did, and the item's own share of the output
        public double[] Curve = new double[0];                  // output in each sample window
        public double Usual, UsualT; public int UsualN;         // per minute and buy time of the same item in other saved games
        public double Before = -1, After = -1;                  // your damage against the lobby, window before and after buying
        public List<string> With = new List<string>();          // other items bought in the same window
        public int Rank, Ranked;                                // by output per soul among measured items
        public int RecW, RecL;                                  // your record in saved games with this item
        public List<KeyValuePair<string, double>> Others = new List<KeyValuePair<string, double>>();  // same item elsewhere in the lobby
        public int Verdict; public string Tag = "";
        public readonly List<string> Pros = new List<string>(), Cons = new List<string>();
        public long Output { get { return Dmg + Heal + Prevent + Regen; } }
        /// <summary>For comparing it with the same item elsewhere. Without the parts, because a cheap one that was bought early would make any item look weak.</summary>
        public double PerMin { get { return Own / Math.Max(1.0, Held / 60.0); } }
        public bool Free { get { return Buy.Free; } }
        public double PerK { get { int paid = Items.Paid(Buy); return paid <= 0 ? 0 : Output * 1000.0 / paid; } }
        public bool Measured { get { return Output > 0 || UsualN > 0; } }
        public bool HasSpike { get { return Before > 0 && After >= 0; } }
        public double Spike { get { return HasSpike ? After - Before : 0; } }
    }

    /// <summary>A stretch between two stat snapshots: your hero damage against the lobby average.</summary>
    class Window
    {
        public int A, B; public double Mine, Lobby;
        public List<ItemLine> Bought = new List<ItemLine>();
        public double Ratio { get { return Lobby > 0 ? Mine / Lobby : 0; } }
    }

    /// <summary>One enemy: damage both ways, kills both ways, and how they answered your build.</summary>
    class Foe
    {
        public Player P; public string Name;
        public double[] To = new double[3], From = new double[3];
        public long Blocked, Cut; public int KilledMe, IKilled;
        public Dictionary<string, long> Blocks = new Dictionary<string, long>(), Cuts = new Dictionary<string, long>();
    }

    class BuildReport
    {
        public List<ItemLine> Items = new List<ItemLine>();
        public double[] Souls = new double[3], Lobby = new double[3];   // weapon, vitality, spirit
        public int Unpriced; public bool LobbyUnpriced;                 // items in the build that are too new for the app to know what they cost, and whether others have any
        public double[] Dealt = new double[3], Taken = new double[3];   // bullets, spirit, melee and other
        public long BlockBullet, BlockSpirit, ItemDmg, ItemHeal, LostToSales, CutTotal, BlockedTotal;
        public int Sold;
        public bool Matrix;
        public List<Window> Windows = new List<Window>();
        public List<Foe> Foes = new List<Foe>();
        public Dictionary<string, long> BlockedKinds = new Dictionary<string, long>();
        public ItemLine BestSpike;
        public readonly List<string> Pros = new List<string>(), Cons = new List<string>();
        public readonly List<string> CounterPros = new List<string>(), CounterCons = new List<string>();
        public double Share(double[] a, int i) { double t = a.Sum(); return t <= 0 ? 0 : a[i] / t; }
    }

    /// <summary>One row of the home page's item table: an item across all your saved matches.</summary>
    class ItemRecord
    {
        public ItemInfo Info; public int Games, W, L; public double PerMin, Usual, BuyT; public int Measured; public bool Broker;
        public double Rate { get { return W + L == 0 ? 0 : W / (double)(W + L); } }
    }

    static class Items
    {
        public static readonly string[] SlotNames = { "Weapon", "Vitality", "Spirit" };
        public static readonly string[] DamageNames = { "Bullets", "Spirit", "Melee & other" };

        static string N(double v) { return Analysis.N(v); }
        static string Pct(double v) { return Analysis.Pct(v); }
        static string Clock(double s) { return Analysis.Clock((int)Math.Max(0, s)); }
        static string X(double r) { return r.ToString("0.0") + "×"; }

        /// <summary>The souls that went into an item: none for the Broker's, for one that came out of another item, and for those the shop doesn't sell.</summary>
        public static int Paid(ItemBuy b) { var x = Assets.Info(b.Id); return x == null || b.Free || x.Special ? 0 : x.Cost; }
        /// <summary>How an item came into the build: "Bought at 4:10", "Free from the Broker at 7:05", "Came from Letter to Santa at 14:12".</summary>
        public static string Got(Player p, ItemBuy b)
        {
            string at = (b.Back ? " before " : " at ") + Clock(b.T); if (b.Broker) return "Free from the Broker" + at; if (!b.Free) return "Bought" + at;
            var from = p.Items.FirstOrDefault(o => o.Broker && o.Sold > 0 && Math.Abs(o.Sold - b.T) <= 1); return from == null ? "Free" + at : "Came from " + Assets.Item(from.Id) + at;
        }

        /// <summary>True when the app can't say what the final build lacks: it knows too little about something in it, or the file says of nobody what they bought.</summary>
        public static bool Unsure(Match m, Player p) { return HasNew(p) || m.Players.All(q => q.Items.Count == 0); }
        /// <summary>True when the final build has something in it that isn't in the app's list yet.</summary>
        public static bool HasNew(Player p) { return p.Items.Any(b => { var x = b.Sold == 0 ? Assets.Info(b.Id) : null; return x != null && x.New; }); }

        /// <summary>Whether an item goes into another one, directly or by way of others in between.</summary>
        static bool Within(ItemInfo whole, string part, int depth = 0) { return whole.Parts.Contains(part) || depth < 4 && whole.Parts.Any(c => { var x = Assets.ByClass(c); return x != null && Within(x, part, depth + 1); }); }
        /// <summary>
        /// The item that went into a purchase: it was "sold" in the same second. Whoever has the souls for two steps can take them at once, and then it's a part of a part.
        /// Nobody knows what a new item is made from. But the file marks what went into another item, so it's the one that nothing else bought in that second could have used.
        /// </summary>
        static ItemBuy Part(List<ItemBuy> buys, HashSet<ItemBuy> used, ItemBuy whole)
        {
            var gone = buys.Where(x => x != whole && x.Sold > 0 && Math.Abs(x.Sold - whole.T) <= 1 && !used.Contains(x)).ToList(); if (gone.Count == 0) return null;
            Func<ItemBuy, ItemInfo> info = x => Assets.Info(x.Id); var into = info(whole); var direct = gone.FirstOrDefault(x => into.Parts.Contains(info(x).Class)) ?? gone.FirstOrDefault(x => x.Used && Within(into, info(x).Class)); if (direct != null) return direct;
            return gone.FirstOrDefault(x => x.Used && x.Sold == whole.T && (into.New || info(x).New) && !buys.Any(o => o != x && o != whole && o.T == x.Sold && (!into.New || info(o).New || Within(info(o), info(x).Class))));
        }

        /// <summary>Final items (not sold), each with the parts it was upgraded from and what all of them did.</summary>
        static List<ItemLine> Lines(Match m, Player p)
        {
            var buys = p.Items.Where(i => Assets.Info(i.Id) != null).OrderBy(i => i.T).ToList();
            var used = new HashSet<ItemBuy>();
            var r = new List<ItemLine>();
            foreach (var b in buys.Where(i => i.Sold == 0))
            {
                var l = new ItemLine { Buy = b, Info = Assets.Info(b.Id), Brawl = m.Brawl, By = p };
                // walk back through what it was made from
                var cur = b;
                for (int depth = 0; depth < 4; depth++)
                {
                    cur = Part(buys, used, cur); if (cur == null) break;
                    used.Add(cur); l.Grew.Insert(0, Assets.Info(cur.Id));
                }
                l.Held = m.Played(b.T, p.Left > 0 ? Math.Min(p.Left, m.Dur) : m.Dur);
                int ns = m.Samples.Count;
                l.Curve = new double[ns];
                foreach (var x in l.Grew.Concat(new[] { l.Info }))
                {
                    long parts = l.Output;
                    l.Dmg += p.Got(Mx.Damage, x.Class); l.Heal += p.Got(Mx.Healing, x.Class);
                    l.Prevent += p.Got(Mx.HealPrevented, x.Class); l.Regen += p.Got(Mx.Regen, x.Class);
                    l.Lethal += p.Got(Mx.Lethal, x.Class);
                    foreach (int t in new[] { Mx.Damage, Mx.Healing, Mx.HealPrevented, Mx.Regen })
                    {
                        long[] a;
                        if (!p.Ser[t].TryGetValue(x.Class, out a)) continue;
                        for (int k = 0; k < ns && k < a.Length; k++) l.Curve[k] += a[k] - (k > 0 ? a[k - 1] : 0);
                    }
                    l.Own = l.Output - parts;           // the item itself comes last
                }
                r.Add(l);
            }
            return r;
        }

        /// <summary>How long an item has to be held before the app says how it did. A match of Street Brawl often has less than ten minutes of play.</summary>
        static int Enough(Match m) { return m.Brawl ? 120 : 180; }

        // ---- the same item in other saved games ----
        struct Use { public double PerMin, T; public bool? Won; public long Match; public int Slot; public bool Broker; }
        static readonly Dictionary<string, List<Use>> usual = new Dictionary<string, List<Use>>();
        static readonly Dictionary<int, List<Use>> mine = new Dictionary<int, List<Use>>();
        static string usualKey;

        /// <summary>
        /// The usual output of an item, or 0 when its effect isn't really recorded. Items that boost other damage
        /// (Escalating Exposure) or wait to be triggered (Counterspell) read zero in most builds, and calling that
        /// "low output" would be wrong. The middle value is used because one long fight can multiply an average.
        /// </summary>
        public static double Typical(List<double> perMin)
        {
            return perMin.Count < 3 || perMin.Count(v => v > 0) * 3 < perMin.Count * 2 ? 0 : Median(perMin);
        }

        static void Baseline(SteamData s)
        {
            string key = s.Matches.Count + ":" + s.Matches.Keys.Sum(k => k % 100000);
            if (key == usualKey) return;
            usual.Clear(); mine.Clear(); usualKey = key;
            foreach (var om in s.Matches.Values)
            {
                var me = s.Me(om);
                foreach (var op in om.Players)
                    foreach (var ol in Lines(om, op))
                    {
                        var u = new Use { PerMin = ol.PerMin, T = ol.Buy.T, Won = om.Won(op.Team), Match = om.Id, Slot = op.Slot, Broker = ol.Buy.Broker };
                        if (op == me) { List<Use> mv; if (!mine.TryGetValue(ol.Info.Id, out mv)) mine[ol.Info.Id] = mv = new List<Use>(); mv.Add(u); }
                        if (!om.HasMatrix || ol.Held < Enough(om)) continue;
                        string k = (om.Brawl ? "b:" : "s:") + ol.Info.Id;
                        List<Use> v;
                        if (!usual.TryGetValue(k, out v)) usual[k] = v = new List<Use>();
                        v.Add(u);
                    }
            }
        }

        /// <summary>Your items across every saved match, most built first.</summary>
        public static List<ItemRecord> Record(SteamData s, Func<Match, bool> keep)
        {
            Baseline(s);
            var r = new List<ItemRecord>();
            foreach (var kv in mine)
            {
                var uses = kv.Value.Where(u => { Match mm; return s.Matches.TryGetValue(u.Match, out mm) && keep(mm); }).ToList();
                if (uses.Count == 0) continue;
                var x = new ItemRecord { Info = Assets.Info(kv.Key), Games = uses.Count, W = uses.Count(u => u.Won == true), L = uses.Count(u => u.Won == false), BuyT = uses.Average(u => u.T), Broker = uses.Any(u => u.Broker) };
                var all = new List<Use>(); foreach (string mode in new[] { "b:", "s:" }) { List<Use> l; if (usual.TryGetValue(mode + kv.Key, out l)) all.AddRange(l); }
                var own = uses.ToLookup(u => u.Match, u => u.Slot);
                var me = all.Where(a => own[a.Match].Contains(a.Slot)).ToList();
                var rest = all.Where(a => !own[a.Match].Contains(a.Slot)).ToList();
                x.Measured = me.Count;
                if (me.Count > 0) x.PerMin = Median(me.Select(a => a.PerMin));
                x.Usual = Typical(rest.Select(a => a.PerMin).ToList());
                if (rest.Count >= 3 && x.Usual == 0) x.PerMin = 0;
                r.Add(x);
            }
            return r.OrderByDescending(x => x.Games).ThenByDescending(x => x.Rate).ToList();
        }

        static string Kind(string source)
        {
            const string pre = "Citadel_Graph_Mitigation_";
            if (source.StartsWith(pre))
            {
                switch (source.Substring(pre.Length))
                {
                    case "BulletResist": return "Bullet resist";
                    case "SpiritResist": return "Spirit resist";
                    case "MeleeResist": return "Melee resist";
                    case "Barrier": return "Barriers";
                    case "DamageReduction": return "Damage reduction";
                    case "Immunity": return "Immunity";
                    case "Evasion": return "Evasion";
                    default: return "Items and abilities";
                }
            }
            return ItemName(source) ?? "Hero abilities";
        }
        static string SourceName(string source) { return ItemName(source) ?? "an ability"; }
        /// <summary>The name of an item by its code name, also when nobody has it in this match, or null for something else.</summary>
        static string ItemName(string source) { var it = Assets.ByClass(source); return it != null ? it.Name : source.StartsWith("upgrade_", StringComparison.Ordinal) ? Fresh.Words(source) : null; }
        static string Names(IEnumerable<string> l) { var a = l.ToList(); return a.Count <= 1 ? string.Join("", a.ToArray()) : string.Join(", ", a.Take(a.Count - 1).ToArray()) + " or " + a[a.Count - 1]; }
        static string And(IEnumerable<string> l) { var a = l.ToList(); return a.Count <= 1 ? string.Join("", a.ToArray()) : string.Join(", ", a.Take(a.Count - 1).ToArray()) + " and " + a[a.Count - 1]; }
        /// <summary>Shop items whose names are in the list and that exist in the current data.</summary>
        static List<string> Shop(params string[] names) { return names.Where(n => Assets.ByName(n) != null).ToList(); }
        /// <summary>"lead A, B or C would help.", with only the items that are in the shop now. Nothing when there are none.</summary>
        public static string Suggest(string lead, params string[] names) { var l = Shop(names); return l.Count == 0 ? "" : lead + Names(l) + " would help."; }

        public static BuildReport For(SteamData s, Match m, Player p)
        {
            var r = new BuildReport { Matrix = m.HasMatrix };
            r.Items = Lines(m, p);
            if (r.Items.Count == 0) return r;
            Baseline(s);
            var foes = m.Team(1 - p.Team);
            var others = m.Players.Where(q => q != p).ToList();
            Func<Player, string> who = q => s.NameOf(q) ?? Assets.Hero(q.Hero);

            // where the souls went, against everyone else in the lobby
            foreach (var l in r.Items) if (l.Info.SlotIndex >= 0) r.Souls[l.Info.SlotIndex] += Paid(l.Buy); r.Unpriced = r.Items.Count(l => l.Info.New && !l.Free); r.LobbyUnpriced = others.Any(HasNew);
            foreach (var q in others)
            {
                var sl = new double[3];
                foreach (var b in q.Items.Where(i => i.Sold == 0)) { var x = Assets.Info(b.Id); if (x != null && x.SlotIndex >= 0) sl[x.SlotIndex] += Paid(b); }
                double t = sl.Sum();
                if (t > 0) for (int i = 0; i < 3; i++) r.Lobby[i] += sl[i] / t / others.Count;
            }

            // what the player's damage came from, and what hit them
            r.Dealt[0] = p.Got(Mx.Damage, "Bullet"); r.Dealt[1] = p.Got(Mx.Damage, "Ability") + p.Got(Mx.Damage, "UnknownAbility");
            r.Dealt[2] = p.Got(Mx.Damage, "Melee") + p.Got(Mx.Damage, "Misc");
            Func<string, long> took = k => { long v; return p.In.TryGetValue(k, out v) ? v : 0; };
            r.Taken[0] = took("Bullet"); r.Taken[1] = took("Ability") + took("UnknownAbility"); r.Taken[2] = took("Melee") + took("Misc");
            r.BlockBullet = p.Got(Mx.MitigatedBy, "Citadel_Graph_Mitigation_BulletResist");
            r.BlockSpirit = p.Got(Mx.MitigatedBy, "Citadel_Graph_Mitigation_SpiritResist");
            double dealt = r.Dealt.Sum(), taken = r.Taken.Sum();
            double bulletShare = r.Share(r.Dealt, 0), spiritShare = r.Share(r.Dealt, 1);
            double tookBullet = r.Share(r.Taken, 0), tookSpirit = r.Share(r.Taken, 1);

            // power over time: your hero damage in each stretch against the lobby average
            var ts = new List<int> { 0 }; ts.AddRange(p.Snaps.Select(z => z.T).Where(z => z > 0 && z <= m.Dur));
            for (int i = 1; i < ts.Count; i++)
            {
                if (ts[i] - ts[i - 1] < 60) continue;
                int a = ts[i - 1], b = ts[i];
                r.Windows.Add(new Window { A = a, B = b, Mine = p.At(St.Damage, b) - p.At(St.Damage, a), Lobby = others.Average(q => q.At(St.Damage, b) - q.At(St.Damage, a)) });
            }
            foreach (var l in r.Items)
            {
                int i = r.Windows.FindIndex(w => l.Buy.T >= w.A && l.Buy.T < w.B);
                if (i < 0) continue;
                // bought near the start of a stretch: that stretch is "after"; otherwise the next one is
                bool early = l.Buy.T - r.Windows[i].A <= 20;
                int bi = i - 1, ai = early ? i : i + 1;
                if (ai < r.Windows.Count) r.Windows[ai].Bought.Add(l);
                if (bi >= 0 && ai < r.Windows.Count && r.Windows[bi].Lobby > 0 && r.Windows[ai].Lobby > 0)
                { l.Before = r.Windows[bi].Ratio; l.After = r.Windows[ai].Ratio; }
            }
            foreach (var w in r.Windows) foreach (var l in w.Bought) l.With = w.Bought.Where(o => o != l).Select(o => o.Info.Name).ToList();

            // sold items that were not upgrades lose half their cost; free ones that made way for others lost nothing
            foreach (var b in p.Items.Where(i => i.Sold > 0 && Paid(i) > 0))
            {
                var x = Assets.Info(b.Id); if (b.Used) continue;
                bool upgraded = r.Items.Any(l => l.Grew.Contains(x)) || p.Items.Any(o => o != b && Math.Abs(o.T - b.Sold) <= 1 && Assets.Info(o.Id) != null && Assets.Info(o.Id).Parts.Contains(x.Class));
                if (upgraded) continue;
                r.Sold++; r.LostToSales += x.Cost / 2;
            }

            // enemies, and how they answered the build
            foreach (var q in foes)
            {
                var f = new Foe { P = q, Name = who(q) };
                double[] v;
                if (p.DmgTo.TryGetValue(q.Slot, out v)) f.To = v;
                if (p.DmgFrom.TryGetValue(q.Slot, out v)) f.From = v;
                Dictionary<string, long> d;
                if (p.BlockedBy.TryGetValue(q.Slot, out d)) foreach (var kv in d) { string k = Kind(kv.Key); long was; f.Blocks.TryGetValue(k, out was); f.Blocks[k] = was + kv.Value; }
                if (p.CutBy.TryGetValue(q.Slot, out d)) foreach (var kv in d) { string k = SourceName(kv.Key); long was; f.Cuts.TryGetValue(k, out was); f.Cuts[k] = was + kv.Value; }
                f.Blocked = f.Blocks.Values.Sum(); f.Cut = f.Cuts.Values.Sum();
                f.KilledMe = p.Deaths.Count(z => z.Killer == q.Slot); f.IKilled = q.Deaths.Count(z => z.Killer == p.Slot);
                foreach (var kv in f.Blocks) { long was; r.BlockedKinds.TryGetValue(kv.Key, out was); r.BlockedKinds[kv.Key] = was + kv.Value; }
                r.Foes.Add(f);
            }
            r.Foes = r.Foes.OrderByDescending(f => f.From.Sum() + f.To.Sum()).ToList();
            r.BlockedTotal = r.Foes.Sum(f => f.Blocked); r.CutTotal = r.Foes.Sum(f => f.Cut);
            Counters(r, m, p, dealt, taken);

            var topHealer = foes.OrderByDescending(q => q.Cur(St.Healing)).FirstOrDefault();
            long foeHeal = topHealer == null ? 0 : topHealer.Cur(St.Healing);
            double medHeal = Median(m.Players.Select(q => (double)q.Cur(St.Healing)));
            double medDeaths = Median(others.Select(q => (double)q.D));
            int late = m.Brawl ? 90 : 240, enough = Enough(m);

            // rank measured items by output per soul
            var ranked = r.Items.Where(l => l.PerK > 0).OrderByDescending(l => l.PerK).ToList();
            for (int i = 0; i < ranked.Count; i++) { ranked[i].Rank = i + 1; ranked[i].Ranked = ranked.Count; }

            var lobbyLines = others.ToDictionary(q => q, q => Lines(m, q));
            foreach (var l in r.Items)
            {
                var x = l.Info;
                if (l.Grew.Count > 0) l.Pros.Add("Upgraded from " + string.Join(" → ", l.Grew.Select(g => g.Name).ToArray()));
                // measured
                if (l.Dmg > 0) l.Pros.Add(N(l.Dmg) + " damage to heroes" + (dealt > 0 ? " (" + Pct(l.Dmg / dealt) + " of yours)" : ""));
                if (l.Lethal > 0) l.Pros.Add("Landed " + N(l.Lethal) + " damage in killing blows");
                if (l.Heal > 0) l.Pros.Add(N(l.Heal) + " healing");
                if (l.Prevent > 0) l.Pros.Add("Stopped " + N(l.Prevent) + " enemy healing");
                if (l.Regen > 0) l.Pros.Add(N(l.Regen) + " health regenerated");
                r.ItemDmg += l.Dmg; r.ItemHeal += l.Heal + l.Regen;

                // against the same item in other saved games of this mode, leaving this game out
                List<Use> all;
                var u = usual.TryGetValue((m.Brawl ? "b:" : "s:") + x.Id, out all) ? all.Where(z => !(z.Match == m.Id && z.Slot == p.Slot)).ToList() : new List<Use>();
                if (u.Count >= 3) l.UsualT = u.Average(z => z.T);
                double typical = Typical(u.Select(z => z.PerMin).ToList());
                if (r.Matrix && l.Held >= enough && typical > 0)
                {
                    l.Usual = typical; l.UsualN = u.Count;
                    double ratio = l.PerMin / l.Usual;
                    if (ratio >= 1.3) { l.Verdict = 1; l.Tag = "Strong"; l.Pros.Add((ratio >= 2 ? ratio.ToString("0.0") + "× " : Pct(ratio - 1) + " more than ") + "the usual output for this item"); }
                    else if (ratio < .6) { l.Verdict = -1; l.Tag = "Low output"; l.Cons.Add("Did " + Pct(1 - ratio) + " less than usual for this item (" + N(l.PerMin) + " a minute against " + N(l.Usual) + ")"); }
                    else l.Tag = "Typical";
                }
                else if (l.Output > 0) l.Tag = l.Held >= enough ? "Active" : l.Free ? "Came late" : "Late buy";

                // the same item elsewhere in this lobby
                foreach (var kv in lobbyLines)
                    foreach (var ol in kv.Value.Where(o => o.Info.Id == x.Id))
                        l.Others.Add(new KeyValuePair<string, double>(who(kv.Key), ol.PerMin));
                if (l.Others.Count > 0 && l.Output > 0)
                {
                    string them = (l.Others.Count == 1 ? l.Others[0].Key : "all " + l.Others.Count + " others") + (l.Free ? " who got it here" : " who built it here");
                    if (l.Others.All(o => l.PerMin > o.Value * 1.15)) l.Pros.Add("Got more from it than " + them);
                    else if (l.Others.All(o => l.PerMin < o.Value * .85)) l.Cons.Add("Got less from it than " + them);
                }

                // timing against the usual, for what the player could time
                if (l.UsualT > 0 && !x.Special && !l.Free && !l.Buy.Back)
                {
                    double d = l.Buy.T - l.UsualT;
                    if (d <= -120) l.Pros.Add("Bought " + Clock(-d) + " earlier than usual (" + Clock(l.UsualT) + ")");
                    else if (d >= 180) l.Cons.Add("Bought " + Clock(d) + " later than usual (" + Clock(l.UsualT) + ")");
                }

                // the stretch after buying it
                if (l.HasSpike && x.Cost >= 1600)
                {
                    string with = (l.Free ? " getting it" : " buying it") + (l.With.Count > 0 ? " (along with " + And(l.With) + ")" : "");
                    if (l.Spike >= .2) l.Pros.Add("Your damage rose from " + X(l.Before) + " to " + X(l.After) + " the lobby average after" + with);
                    else if (l.Spike <= -.25) l.Cons.Add("Your damage fell from " + X(l.Before) + " to " + X(l.After) + " the lobby average after" + with);
                }

                // from the shop: two bonuses and what it does to enemies as pros, built-in drawbacks as cons. How long something lasts says little on its own
                var own = x.Stats.Where(z => !z.Neg && !z.Enemy && z.Label != "Duration").Take(2).ToList();
                foreach (var st in own.Concat(x.Stats.Where(z => z.Enemy).Take(3 - own.Count))) l.Pros.Add(st.Say(m.Brawl));
                foreach (var st in x.Stats.Where(z => z.Neg)) l.Cons.Add(st.Say(m.Brawl) + " (built-in drawback)");

                // does the item fit how this match went?
                bool ownSource = l.Output > 0;
                if (dealt > 0 && !ownSource)
                {
                    if (x.SlotIndex == 0 && (x.Gives("Weapon Damage", 2) || x.Gives("Fire Rate", 2) || x.Gives("Ammo", 2)))
                    {
                        if (bulletShare < .35) l.Cons.Add("Only " + Pct(bulletShare) + " of your hero damage was bullets");
                        else if (bulletShare >= .55) l.Pros.Add("Bullets were " + Pct(bulletShare) + " of your hero damage");
                    }
                    if (x.Gives("Spirit Power", 2))
                    {
                        if (spiritShare < .35) l.Cons.Add("Only " + Pct(spiritShare) + " of your hero damage was spirit");
                        else if (spiritShare >= .55) l.Pros.Add("Spirit was " + Pct(spiritShare) + " of your hero damage");
                    }
                }
                if (taken > 0)
                {
                    if (x.Gives("Bullet Resist", 2))
                    {
                        if (tookBullet >= .5) l.Pros.Add("Bullets were " + Pct(tookBullet) + " of the damage you took");
                        else if (tookBullet < .3 && x.SlotIndex == 1) l.Cons.Add("Only " + Pct(tookBullet) + " of the damage you took was bullets");
                    }
                    if (x.Gives("Spirit Resist", 2))
                    {
                        if (tookSpirit >= .5) l.Pros.Add("Spirit was " + Pct(tookSpirit) + " of the damage you took");
                        else if (tookSpirit < .3 && x.SlotIndex == 1) l.Cons.Add("Only " + Pct(tookSpirit) + " of the damage you took was spirit");
                    }
                }
                long sb, bb;
                if (x.Shreds("Spirit Resist") && r.BlockedKinds.TryGetValue("Spirit resist", out sb)) l.Pros.Add("Cut into enemy spirit resist, which still blocked " + N(sb) + " of your damage");
                if (x.Shreds("Bullet Resist") && r.BlockedKinds.TryGetValue("Bullet resist", out bb)) l.Pros.Add("Cut into enemy bullet resist, which still blocked " + N(bb) + " of your damage");
                if (x.AntiHeal && l.Prevent == 0 && foeHeal < Math.Max(3000, medHeal)) l.Cons.Add("Enemies healed little, so its healing cut had less to stop");
                if (l.Held < late && m.Dur > late * 2 && !l.Free) l.Cons.Add("Bought with " + Clock(l.Held) + (m.Brawl ? " of play" : "") + " left, little time to pay off");

                List<Use> my;
                if (mine.TryGetValue(x.Id, out my)) { l.RecW = my.Count(z => z.Won == true); l.RecL = my.Count(z => z.Won == false); }
            }

            // the build as a whole. What it lacks can only be said when every item in it is known
            double souls = r.Unpriced > 0 ? 0 : r.Souls.Sum(); bool sure = !Unsure(m, p);
            if (souls > 0 && dealt > 0)
            {
                double w = r.Souls[0] / souls, sp = r.Souls[2] / souls;
                if (w >= .45 && bulletShare < .35) r.Cons.Add(Pct(w) + " of your souls went into weapon items, but bullets were only " + Pct(bulletShare) + " of your hero damage.");
                else if (sp >= .45 && spiritShare < .35) r.Cons.Add(Pct(sp) + " of your souls went into spirit items, but spirit was only " + Pct(spiritShare) + " of your hero damage.");
                else if (w >= .5 && bulletShare >= .55) r.Pros.Add("Weapon-heavy build (" + Pct(w) + " of souls) for a bullet-heavy game: bullets were " + Pct(bulletShare) + " of your damage.");
                else if (sp >= .5 && spiritShare >= .55) r.Pros.Add("Spirit-heavy build (" + Pct(sp) + " of souls) for a spirit-heavy game: spirit was " + Pct(spiritShare) + " of your damage.");
            }
            if (taken > 0)
            {
                bool br = r.Items.Any(l => l.Info.Gives("Bullet Resist")), sr = r.Items.Any(l => l.Info.Gives("Spirit Resist"));
                if (tookSpirit >= .5 && !sr && sure) r.Cons.Add(Pct(tookSpirit) + " of the damage you took from heroes was spirit, and you had no spirit resist item." + Suggest(" ", "Spirit Resilience", "Witchmail", "Spellbreaker"));
                else if (tookSpirit >= .5 && r.BlockSpirit > 0) r.Pros.Add("Spirit resist blocked " + N(r.BlockSpirit) + " damage; spirit was " + Pct(tookSpirit) + " of what hit you.");
                if (tookBullet >= .5 && !br && sure) r.Cons.Add(Pct(tookBullet) + " of the damage you took from heroes was bullets, and you had no bullet resist item." + Suggest(" ", "Bullet Resilience", "Plated Armor", "Battle Vest"));
                else if (tookBullet >= .5 && r.BlockBullet > 0) r.Pros.Add("Bullet resist blocked " + N(r.BlockBullet) + " damage; bullets were " + Pct(tookBullet) + " of what hit you.");
            }
            bool anti = r.Items.Any(l => l.Info.AntiHeal || l.Info.New && l.Prevent > 0);
            long stopped = r.Items.Sum(l => l.Prevent);
            if (topHealer != null && foeHeal > 4000 && foeHeal > medHeal * 2 && !anti && sure)
                r.Cons.Add(who(topHealer) + " healed " + N(foeHeal) + " and you had no healing reduction item." + Suggest(" ", "Healbane", "Toxic Bullets", "Spirit Burn"));
            else if (anti && stopped >= 500) r.Pros.Add("Your healing cuts stopped " + N(stopped) + " enemy healing.");
            if (dealt > 0 && r.ItemDmg / dealt >= .15) r.Pros.Add("Item effects dealt " + Pct(r.ItemDmg / dealt) + " of your hero damage (" + N(r.ItemDmg) + ").");
            if (r.ItemHeal >= 2000) r.Pros.Add("Items restored " + N(r.ItemHeal) + " health.");
            if (souls > 0 && p.D >= Math.Max(3, medDeaths * 1.4) && r.Souls[1] / souls < .2)
                r.Cons.Add(p.D + " deaths with only " + Pct(r.Souls[1] / souls) + " of your souls in vitality. More health or resist would buy time.");
            if (r.LostToSales >= 1000) r.Cons.Add("Sold " + r.Sold + " item" + (r.Sold == 1 ? "" : "s") + ", losing about " + N(r.LostToSales) + " souls in resale.");
            r.BestSpike = r.Items.Where(l => l.HasSpike && l.Info.Cost >= 1600 && l.Spike >= .2).OrderByDescending(l => l.Spike).FirstOrDefault();
            if (r.BestSpike != null)
                r.Pros.Add("Biggest power spike: after " + r.BestSpike.Info.Name + " at " + Clock(r.BestSpike.Buy.T) + " your damage went from " + X(r.BestSpike.Before) + " to " + X(r.BestSpike.After) + " the lobby average.");
            var strong = r.Items.Where(l => l.Verdict == 1 && l.PerMin >= 40).OrderByDescending(l => l.PerMin / Math.Max(1, l.Usual)).FirstOrDefault();
            if (strong != null) r.Pros.Add(strong.Info.Name + " did more than usual: " + N(strong.PerMin) + " a minute instead of " + N(strong.Usual) + ".");
            var weak = r.Items.Where(l => l.Verdict == -1 && l.Usual >= 40).OrderBy(l => l.PerMin / Math.Max(1, l.Usual)).FirstOrDefault();
            if (weak != null) r.Cons.Add(weak.Info.Name + " did less than usual: " + N(weak.PerMin) + " a minute instead of " + N(weak.Usual) + ".");
            return r;
        }

        /// <summary>What the enemies' resist and healing cuts did to the build, and the items that answer them.</summary>
        static void Counters(BuildReport r, Match m, Player p, double dealt, double taken)
        {
            Func<string, long> kind = k => { long v; return r.BlockedKinds.TryGetValue(k, out v) ? v : 0; };
            Func<string, Foe> most = k => r.Foes.OrderByDescending(f => { long v; return f.Blocks.TryGetValue(k, out v) ? v : 0; }).FirstOrDefault();
            bool shredS = r.Items.Any(l => l.Info.Shreds("Spirit Resist")), shredB = r.Items.Any(l => l.Info.Shreds("Bullet Resist")), sure = !Unsure(m, p);
            for (int k = 0; k < 2; k++)
            {
                string name = k == 0 ? "Bullet resist" : "Spirit resist", dmg = k == 0 ? "bullet" : "spirit";
                long b = kind(name); double share = b / Math.Max(1.0, r.Dealt[k] + b);
                if (b < 800 || share < .15) continue;
                var f = most(name);
                string line = "Enemy " + name.ToLowerInvariant() + " blocked " + N(b) + " of your " + dmg + " damage (" + Pct(share) + ")" + (f != null ? ", most of it " + f.Name + "'s" : "") + ".";
                bool has = k == 0 ? shredB : shredS;
                if (has) r.CounterPros.Add(line + " Your resist shred cut into it.");
                else r.CounterCons.Add(line + (!sure ? "" : k == 0 ? Suggest(" ", "Bullet Resist Shredder") : Suggest(" ", "Mystic Vulnerability", "Spirit Shredder", "Escalating Exposure")));
            }
            long other = kind("Barriers") + kind("Damage reduction") + kind("Immunity");
            if (other >= 1500) r.CounterCons.Add("Enemy barriers, damage reduction and immunity soaked " + N(other) + " of your damage.");

            long heal = p.Cur(St.Healing);
            if (r.CutTotal >= 600 && r.CutTotal / Math.Max(1.0, heal + r.CutTotal) >= .1)
            {
                var f = r.Foes.OrderByDescending(z => z.Cut).First();
                var src = f.Cuts.OrderByDescending(z => z.Value).First().Key;
                bool lifesteal = r.Items.Any(l => l.Info.Gives("Lifesteal") || l.Heal > 0);
                r.CounterCons.Add("Enemy healing reduction stopped " + N(r.CutTotal) + " of your healing (" + Pct(r.CutTotal / Math.Max(1.0, heal + r.CutTotal)) + "), mostly " + src + " from " + f.Name + "." + (lifesteal ? Suggest(" ", "Leech", "Debuff Reducer") : ""));
            }
            else if (r.CutTotal == 0 && heal >= 3000) r.CounterPros.Add("Nobody cut your healing: all " + N(heal) + " of it landed.");

            if (taken > 0)
            {
                var top = r.Foes.OrderByDescending(f => f.From.Sum()).FirstOrDefault();
                if (top != null && top.From.Sum() / taken >= .35)
                {
                    int g = Array.IndexOf(top.From, top.From.Max());
                    string kindName = g == 0 ? "bullets" : g == 1 ? "spirit" : "melee";
                    string line = top.Name + " did " + Pct(top.From.Sum() / taken) + " of the damage you took (" + N(top.From.Sum()) + ", mostly " + kindName + ")" + (top.KilledMe > 0 ? " and killed you " + (top.KilledMe == 1 ? "once" : top.KilledMe + " times") : "") + ".";
                    bool covered = g == 0 ? r.Items.Any(l => l.Info.Gives("Bullet Resist")) : g == 1 ? r.Items.Any(l => l.Info.Gives("Spirit Resist")) : r.Items.Any(l => l.Info.Gives("Melee Resist"));
                    if (top.KilledMe >= 2 && !covered && sure) r.CounterCons.Add(line + (g == 0 ? Suggest(" ", "Bullet Resilience", "Plated Armor") : g == 1 ? Suggest(" ", "Spirit Resilience", "Witchmail") : Suggest(" ", "Rebuttal", "Point Blank")));
                    else if (top.KilledMe >= 2) r.CounterCons.Add(line);
                }
                var mark = r.Foes.OrderByDescending(f => f.To.Sum()).FirstOrDefault();
                if (mark != null && dealt > 0 && mark.To.Sum() / dealt >= .3)
                    r.CounterPros.Add("You focused " + mark.Name + ": " + Pct(mark.To.Sum() / dealt) + " of your hero damage" + (mark.IKilled > 0 ? " and " + (mark.IKilled == 1 ? "one kill" : mark.IKilled + " kills") : "") + ".");
            }
        }

        /// <summary>What the page says about an item that isn't in the list.</summary>
        public const string TooNew = "This item is newer than this version of the app, so its price, stats and picture are missing here. An update of the app adds them.";

        static double Median(IEnumerable<double> v)
        {
            var l = v.OrderBy(x => x).ToList();
            if (l.Count == 0) return 0;
            return l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) / 2;
        }

        /// <summary>Hover text for an item card: the shop description and every stat.</summary>
        public static string Tip(ItemLine l)
        {
            var x = l.Info; var t = new List<string> { x.New ? x.Name + "\n" + TooNew : x.Name + "  ·  " + (x.SlotIndex >= 0 ? SlotNames[x.SlotIndex] : "Item") + ", tier " + x.Tier + (Paid(l.Buy) == 0 ? "" : ", " + N(x.Cost) + " souls") };
            if (x.Desc.Length > 0) t.Add(x.Desc);
            if (x.Stats.Count > 0) t.Add(string.Join("\n", x.Stats.Select(z => z.Say(l.Brawl)).ToArray()));
            if (l.UsualN > 0) t.Add("Measured: " + N(l.PerMin) + " a minute while held, against " + N(l.Usual) + " for the same item in " + l.UsualN + " other builds in your saved matches.");
            else if (l.Own > 0) t.Add("Measured: " + N(l.PerMin) + " a minute while held. Not enough other builds with this item to compare yet.");
            else t.Add("This item's effect isn't recorded on its own, so it's judged by how the match went.");
            if (l.Others.Count > 0) t.Add("Also built here by " + And(l.Others.Select(o => o.Key + " (" + N(o.Value) + " a minute)")) + ".");
            if (l.Buy.Broker) t.Add("The Broker's items cost nothing, and each has a random downside. The match file doesn't say which.");
            return string.Join("\n\n", t.ToArray());
        }
    }
}
