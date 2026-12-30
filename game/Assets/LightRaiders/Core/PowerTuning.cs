namespace LightRaiders.Core
{
    /// <summary>The starting tuning of the Power (#51).</summary>
    public static class PowerTuning
    {
        public const int MaxHealth = 100;
        public const float SpeedMetersPerSecond = 3f;
        public const int BoltDamage = 20;
        public const double WindUpSeconds = 0.5;
        /// <summary>From the start of one wind-up to the start of the next.</summary>
        public const double AttackPeriodSeconds = 2;
        /// <summary>A bolt lives for 18 m. This keeps the far corners of the screen from drawing bolts that never land.</summary>
        public const float RangeMeters = 16f;
    }
}
