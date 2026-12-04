using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace RaidTriage
{
    /// <summary>
    /// Resolves how to draw a passion. Vanilla only has None/Minor/Major, but mods (Vanilla Skills Expanded,
    /// and Alpha Skills on top of it) store extra passions in the same enum field as higher values and map
    /// them to their own defs. We look that mapping up by reflection so no mod is a hard dependency.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class PassionDisplay
    {
        public class Info
        {
            public Texture2D icon;
            public string label;
        }

        private static readonly Texture2D VanillaMinorIcon = ContentFinder<Texture2D>.Get("UI/Icons/PassionMinor");
        private static readonly Texture2D VanillaMajorIcon = ContentFinder<Texture2D>.Get("UI/Icons/PassionMajor");

        private static readonly Func<Passion, Def> modPassionToDef = FindModPassionLookup();
        private static readonly Dictionary<Passion, Info> cache = new Dictionary<Passion, Info>();

        /// <summary>Returns null for "no passion".</summary>
        public static Info For(Passion passion)
        {
            if (!cache.TryGetValue(passion, out Info info))
            {
                info = Resolve(passion);
                cache[passion] = info;
            }
            return info;
        }

        private static Info Resolve(Passion passion)
        {
            if (passion == Passion.None)
            {
                return null;
            }

            Def def = null;
            if (modPassionToDef != null)
            {
                try
                {
                    def = modPassionToDef(passion);
                }
                catch (Exception e)
                {
                    Log.WarningOnce($"[Raid Triage] Failed to resolve modded passion {(int)passion}: {e}", 0x52540001);
                }
            }

            if (def != null)
            {
                return new Info
                {
                    icon = def.GetType().GetProperty("Icon")?.GetValue(def) as Texture2D,
                    label = def.LabelCap,
                };
            }

            switch (passion)
            {
                case Passion.Minor:
                    return new Info { icon = VanillaMinorIcon, label = "PassionMinor".Translate().CapitalizeFirst() };
                case Passion.Major:
                    return new Info { icon = VanillaMajorIcon, label = "PassionMajor".Translate().CapitalizeFirst() };
                default:
                    return new Info { icon = null, label = $"Passion {(int)passion}" };
            }
        }

        private static Func<Passion, Def> FindModPassionLookup()
        {
            Type manager = GenTypes.GetTypeInAnyAssembly("VSE.Passions.PassionManager");
            MethodInfo method = manager?.GetMethod("PassionToDef", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                null, new[] { typeof(Passion) }, null);
            if (method == null || !typeof(Def).IsAssignableFrom(method.ReturnType))
            {
                return null;
            }
            return passion => (Def)method.Invoke(null, new object[] { passion });
        }
    }
}
