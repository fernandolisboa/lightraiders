using System;
using System.Collections.Generic;

namespace LightRaiders.Core
{
    /// <summary>Keeps the members of a pack apart, so that it reads as many bodies and not one.</summary>
    public static class PackSpacing
    {
        /* Turns consecutive unit ids into directions that stay far from each other. */
        private const double GoldenAngle = 2.399963229728653;
        private const float SamePointMeters = 0.001f;

        /// <summary>
        /// The step that takes a member away from whoever stands too close, at most
        /// <paramref name="maxStepMeters"/> long. Neighbors are offsets from the member.
        /// </summary>
        public static (float X, float Z) Push(int unitId, IReadOnlyList<(float X, float Z)> neighbors, float maxStepMeters)
        {
            double x = 0;
            double z = 0;
            for (int i = 0; i < neighbors.Count; i++)
            {
                (float nx, float nz) = neighbors[i];
                double distance = Math.Sqrt((double)nx * nx + (double)nz * nz);
                if (distance >= ChoristerTuning.SpacingMeters)
                    continue;

                // Each of the two covers half of what is missing between them.
                double share = (ChoristerTuning.SpacingMeters - distance) * 0.5;
                if (distance > SamePointMeters)
                {
                    x -= nx / distance * share;
                    z -= nz / distance * share;
                }
                else
                {
                    // On the same point there is no direction away, so each id picks its own.
                    x += Math.Cos(unitId * GoldenAngle) * share;
                    z += Math.Sin(unitId * GoldenAngle) * share;
                }
            }

            double length = Math.Sqrt(x * x + z * z);
            double scale = length > maxStepMeters ? maxStepMeters / length : 1;
            return ((float)(x * scale), (float)(z * scale));
        }
    }
}
