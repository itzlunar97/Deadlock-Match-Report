using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadlockReport
{
    /// <summary>
    /// Everything a player hits and heals with, in eight parts: the four abilities, then gun, melee, items and the rest. The match file only
    /// knows its own names for things, such as "citadel_ability_shiv_dagger_dot"; this says which part of the kit each of them belongs to.
    /// </summary>
    static class Kit
    {
        public const int Gun = 4, Melee = 5, Items = 6, Other = 7, Parts = 8;
        /// <summary>What Player.Did keeps for every part.</summary>
        public const int Damage = 0, Fatal = 1, Blocked = 2, Healed = 3, Regen = 4, Kinds = 5;
        public static readonly string[] Names = { "Ability 1", "Ability 2", "Ability 3", "Ability 4", "Gun", "Melee", "Items", "Other" };

        /// <summary>The kinds of control the game times. Slows are the last one: everybody slows somebody nearly all the time, so they are counted on their own.</summary>
        public static readonly string[] Control = { "Stun", "Root", "Sleep", "Silence", "Disarm", "Tether", "Fear", "Slow" };
        public const int Slow = 7;
        const string control = "Citadel_Graph_CrowdControl_";
        /// <summary>Which kind of control a name in the file is, or -1.</summary>
        public static int ControlOf(string name) { return name.StartsWith(control, StringComparison.Ordinal) ? Array.IndexOf(Control, name.Substring(control.Length)) : -1; }

        // names that don't start with the ability they come from: Silver's claws, Venator's crossbow and the kicks of Baba's bench
        static readonly KeyValuePair<string, string>[] odd = { Pair("citadel_weapon_werewolf_claws", "ability_werewolf_transformation"), Pair("citadel_weapon_priest_crossbow", "ability_priest_weaponswap"), Pair("ability_baba_bench_melee", "ability_baba_bench_run") };
        static KeyValuePair<string, string> Pair(string a, string b) { return new KeyValuePair<string, string>(a, b); }
        // damage that somebody's ability held back and let go later. The file credits it to the attacker, under the name of that ability
        static readonly string[] late = { "citadel_ability_shiv_defer_damage", "ability_nurse_adrenaline_rush" };
        const string copies = "ability_magician_copyult";          // Sinclair's fourth is somebody else's ultimate

        static readonly Dictionary<string, AbilityInfo> known = new Dictionary<string, AbilityInfo>();
        /// <summary>Whether a name in the file is an ability's own, or that of a part of it, such as _dot for the damage over time.</summary>
        public static bool Is(string source, string cls) { return cls != "" && source.StartsWith(cls, StringComparison.Ordinal) && (source.Length == cls.Length || source[cls.Length] == '_'); }
        /// <summary>Forgets what names belong to, because there is a new ability to look for.</summary>
        public static void Forget() { lock (known) known.Clear(); }
        /// <summary>The ability a name in the file belongs to, whoever's it is, or null.</summary>
        public static AbilityInfo Owner(string source)
        {
            AbilityInfo a = Assets.AbilityByClass(source); if (a != null) return a;
            if (source.StartsWith("upgrade_", StringComparison.Ordinal)) return null;
            lock (known) if (known.TryGetValue(source, out a)) return a;
            foreach (var o in odd) if (source.StartsWith(o.Key, StringComparison.Ordinal)) a = Assets.AbilityByClass(o.Value);
            if (a == null) foreach (var x in Assets.Abilities.Concat(Fresh.Abilities)) if (Is(source, x.Class) && (a == null || x.Class.Length > a.Class.Length)) a = x;
            lock (known) if (known.Count < 5000) known[source] = a; return a;         // a damaged file can make up any number of names
        }
        /// <summary>Which part of this hero's kit a name belongs to, or -1 for the file's own sums ("Bullet", "Ability").</summary>
        public static int Part(int hero, string source)
        {
            if (Array.IndexOf(Mx.Groups, source) >= 0) return -1;
            if (source.StartsWith("upgrade_", StringComparison.Ordinal)) return Items;
            var a = Owner(source);
            if (a != null && a.Hero == hero && !a.New) return a.Slot > 0 ? a.Slot - 1 : 3;          // moves from the ultimate count as the ultimate
            if (Array.IndexOf(late, source) >= 0) return Other;
            if (a != null) { var f = Assets.Four(hero); return f != null && f[3] != null && f[3].Class == copies ? 3 : Other; }
            if (source.StartsWith("ability_melee_", StringComparison.Ordinal) || source.StartsWith("citadel_ability_melee_", StringComparison.Ordinal)) return Melee;
            return source.StartsWith("citadel_weapon_", StringComparison.Ordinal) || source.IndexOf("_primary_weapon_", StringComparison.Ordinal) >= 0 ? Gun : Other;
        }
        /// <summary>The same for a player, whose hero can have abilities that aren't in the list.</summary>
        public static int Part(Player p, string source)
        {
            var a = p.Own == null || Array.IndexOf(Mx.Groups, source) >= 0 ? null : Owner(source); int i = a == null ? -1 : Array.IndexOf(p.Own, a); return i >= 0 ? i : Part(p.Hero, source);
        }

        /// <summary>A name from the file in words, for what isn't an item. mine: the hero whose kit it is in.</summary>
        public static string Say(string source, int mine)
        {
            var a = Owner(source);
            if (Array.IndexOf(late, source) >= 0 && a != null && a.Hero != mine) return "Delayed by " + Assets.Hero(a.Hero) + "'s " + a.Name;
            if (a != null && source.StartsWith("citadel_weapon_werewolf", StringComparison.Ordinal)) return "Claws";
            if (a != null && source.StartsWith("citadel_weapon_priest", StringComparison.Ordinal)) return "Crossbow";
            if (a != null && a.Class == source) return a.Name;
            if (a != null && source.Length > a.Class.Length)
                switch (source.Substring(a.Class.Length + 1).ToLowerInvariant())
                {
                    case "dot": return "Damage over time";
                    case "bloodspill": return "The pool it leaves";
                    case "amp": case "amplification": return "Damage it amplified";
                    case "flatdamage": case "gun_damage": return "Added to bullets";
                }
            if (a != null) return "Another part of " + a.Name;
            switch (source)
            {
                case "citadel_ability_zip_line": return "Knocked off a zipline";
                case "citadel_ability_gigawatt_lightning_strike": return "Lightning strike";
                case "base_stat_regen": return "The hero's own regeneration";
                case "modifier_citadel_in_fountain": return "Fountain";
                case "modifier_invis_bush": return "Hiding in the grass";
            }
            if (source.StartsWith("medic_trooper", StringComparison.Ordinal)) return "Medic troopers";
            if (source.StartsWith("citadel_pickup_health", StringComparison.Ordinal)) return "Health pickups";
            if (source.StartsWith("survival_powerup", StringComparison.Ordinal)) return "Power-ups";
            if (source.IndexOf("melee", StringComparison.Ordinal) >= 0) return "Melee";
            if (source.IndexOf("weapon", StringComparison.Ordinal) < 0) return "Something without a name";
            return source.EndsWith("_crit", StringComparison.Ordinal) ? "Headshots" : source.EndsWith("_alt", StringComparison.Ordinal) ? "Alternate fire" : "Bullets";
        }
    }
}
