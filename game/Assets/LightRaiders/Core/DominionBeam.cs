using System;

namespace LightRaiders.Core
{
    /// <summary>The ground the Dominion's beam covers, walls aside (#61).</summary>
    public static class DominionBeam
    {
        private const float RaiderRadiusMeters = 0.5f;

        /// <summary>
        /// Whether a Raider's body is in the beam, given their offset in metres from the Dominion, the unit vector
        /// it faces, and how far the beam gets before cover ends it. It does not reach back past a body's radius,
        /// so that flanking it is safe.
        /// </summary>
        public static bool Covers(float facingX, float facingZ, float x, float z, float lengthMeters)
        {
            float along = facingX * x + facingZ * z;
            float across = facingX * z - facingZ * x;
            return along >= -RaiderRadiusMeters
                && along <= lengthMeters
                && Math.Abs(across) <= DominionTuning.BeamHalfWidthMeters + RaiderRadiusMeters;
        }
    }
}
