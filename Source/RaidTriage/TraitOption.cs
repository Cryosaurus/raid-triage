using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RaidTriage
{
    /// <summary>A single trait at a single degree, e.g. "Very neurotic" rather than the whole Nerves spectrum.</summary>
    public readonly struct TraitOption : IEquatable<TraitOption>
    {
        public readonly TraitDef def;
        public readonly int degree;
        public readonly string label;

        private static List<TraitOption> allCached;

        public TraitOption(TraitDef def, int degree)
        {
            this.def = def;
            this.degree = degree;
            string degreeLabel = def.DataAtDegree(degree)?.LabelCap;
            label = degreeLabel.NullOrEmpty() ? def.LabelCap.Resolve() : degreeLabel;
        }

        /// <summary>Every trait degree in the game, mods included, sorted by label.</summary>
        public static List<TraitOption> All => allCached ??= DefDatabase<TraitDef>.AllDefsListForReading
            .SelectMany(d => d.degreeDatas.NullOrEmpty()
                ? new[] { new TraitOption(d, 0) }
                : d.degreeDatas.Select(dd => new TraitOption(d, dd.degree)))
            .Distinct()
            .OrderBy(o => o.label)
            .ToList();

        /// <summary>Gene-suppressed traits have no effect in game, so they don't count.</summary>
        public bool IsActiveOn(Pawn pawn)
        {
            List<Trait> traits = pawn.story?.traits?.allTraits;
            if (traits == null)
            {
                return false;
            }
            foreach (Trait trait in traits)
            {
                if (trait.def == def && trait.Degree == degree && !trait.Suppressed)
                {
                    return true;
                }
            }
            return false;
        }

        public bool Equals(TraitOption other) => def == other.def && degree == other.degree;

        public override bool Equals(object obj) => obj is TraitOption other && Equals(other);

        public override int GetHashCode() => ((def?.GetHashCode() ?? 0) * 397) ^ degree;
    }
}
