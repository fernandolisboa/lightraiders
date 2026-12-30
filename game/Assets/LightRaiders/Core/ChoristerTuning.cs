namespace LightRaiders.Core
{
    /// <summary>The starting tuning of the Chorister (#51).</summary>
    public static class ChoristerTuning
    {
        public const int MaxHealth = 50;
        /// <summary>Faster than a Raider, so that nobody outruns a pack.</summary>
        public const float SpeedMetersPerSecond = 6f;
        public const int MeleeDamage = 10;
        public const double WindUpSeconds = 0.4;
        /// <summary>From the start of one wind-up to the start of the next.</summary>
        public const double AttackPeriodSeconds = 1;
        public const int MinPackSize = 4;
        public const int MaxPackSize = 6;

        /* The PRD gives no reach. A strike starts closer than it lands, so that standing still is always a hit and
         * stepping out during the wind-up is a miss. Both are center to center. */
        public const float StrikeStartMeters = 1.2f;
        public const float ReachMeters = 1.6f;
        /// <summary>
        /// How fast it follows through during a wind-up: enough that running straight away does not escape the
        /// blow, while stepping aside does.
        /// </summary>
        public const float LungeMetersPerSecond = 4.5f;
        /// <summary>A pack member this close to another moves away from it.</summary>
        public const float SpacingMeters = 0.9f;
        /// <summary>Slower than the run, so that spacing never holds a member back from its target.</summary>
        public const float SpreadMetersPerSecond = 3f;
    }
}
