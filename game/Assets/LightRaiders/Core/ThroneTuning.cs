namespace LightRaiders.Core
{
    /// <summary>The starting tuning of the Throne (#51, #63).</summary>
    public static class ThroneTuning
    {
        public const int MaxHealth = 3000;
        /// <summary>A Raider moves at 5 m/s, so running is the way out.</summary>
        public const float SpeedMetersPerSecond = 4f;
        public const int CircleDamage = 60;
        public const float CircleRadiusMeters = 3f;
        public const double WindUpSeconds = 1.2;
        /// <summary>From the start of one wind-up to the start of the next.</summary>
        public const double AttackPeriodSeconds = 4;
        /// <summary>From the death of one Throne to the arrival of the next.</summary>
        public const double ReturnSeconds = 3 * 60;

        /* The PRD fixes neither of these two. */
        /// <summary>How near a Raider must be for a circle, besides having the Throne on their screen.</summary>
        public const float RangeMeters = 12f;
        /// <summary>How near it comes, so that its body does not hide the Raider it hunts.</summary>
        public const float StandOffMeters = 4f;
    }
}
