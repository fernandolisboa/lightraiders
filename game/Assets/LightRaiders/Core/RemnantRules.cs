using System;
using System.Collections.Generic;

namespace LightRaiders.Core
{
    /// <summary>Choir Remnants (#64): which corpses leave one, and who picks it up.</summary>
    public static class RemnantRules
    {
        public const float PickupRadiusMeters = 1f;

        public static bool Drops(ChoirRank rank, Random random) => random.NextDouble() < ChoirTuning.RemnantDropChance(rank);

        /// <summary>
        /// The index of the nearest Raider within reach, or -1. One Remnant has one collector; at equal
        /// distance the first listed wins.
        /// </summary>
        public static int Collector(IReadOnlyList<float> sqrDistances)
        {
            int collector = -1;
            float nearest = PickupRadiusMeters * PickupRadiusMeters;
            for (int i = 0; i < sqrDistances.Count; i++)
            {
                if (sqrDistances[i] > nearest || (collector >= 0 && sqrDistances[i] == nearest))
                    continue;
                nearest = sqrDistances[i];
                collector = i;
            }

            return collector;
        }
    }
}
