using System;

namespace LightRaiders.Core
{
    /// <summary>The ground the Dominion's beam covers, walls aside (#61).</summary>
    public static class DominionBeam
    {
        private const float RaiderRadiusMeters = 0.5f;

        /// <summary>
        /// Whether a Raider's body is in the beam, given their offset in metres from the Dominion and the unit
        /// vector it faces.
        /// </summary>
        public static bool Covers(float facingX, float facingZ, float x, float z)
        {
            float along = facingX * x + facingZ * z;
            if (along > DominionTuning.BeamLengthMeters)
                return false;

            float across = facingX * z - facingZ * x;
            float behind = Math.Min(along, 0f);
            float reach = DominionTuning.BeamHalfWidthMeters + RaiderRadiusMeters;
            return across * across + behind * behind <= reach * reach;
        }
    }
}
