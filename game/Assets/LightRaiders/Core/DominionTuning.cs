namespace LightRaiders.Core
{
    /// <summary>The starting tuning of the Dominion (#51, #61).</summary>
    public static class DominionTuning
    {
        public const int MaxHealth = 600;
        public const float SpeedMetersPerSecond = 1.5f;
        public const float TurnDegreesPerSecond = 40f;

        public const double ChargeSeconds = 1.5;
        public const double BeamSeconds = 2;
        /// <summary>The beam strikes when it opens and then this often.</summary>
        public const double BeamPulseSeconds = 0.25;
        public const int BeamDamage = 30;
        public const float BeamLengthMeters = 14f;
        public const float BeamHalfWidthMeters = 0.5f;

        /* The PRD fixes neither of these two. A charge starts short of the beam's full length, so that one step back
         * does not leave it, and the pause after a beam is the window for flanking. */
        public const float AttackRangeMeters = 12f;
        /// <summary>From the start of one charge to the start of the next.</summary>
        public const double AttackPeriodSeconds = 6;

        public const float PlateDamageFactor = 0.2f;
        public const float WeakPointDamageFactor = 2f;
        /// <summary>A shot from this close to straight behind strikes the spine.</summary>
        public const float SpineHalfAngleDegrees = 60f;
        /// <summary>A shot from this close to straight ahead strikes the chest core, while it is exposed.</summary>
        public const float CoreHalfAngleDegrees = 45f;
    }
}
