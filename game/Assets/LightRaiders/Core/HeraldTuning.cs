namespace LightRaiders.Core
{
    /// <summary>The starting tuning of the Herald (#51).</summary>
    public static class HeraldTuning
    {
        public const int MaxHealth = 75;
        public const float SpeedMetersPerSecond = 5.5f;
        public const double SongSeconds = 6;
        /// <summary>From the end of one song, finished or broken, to the start of the next.</summary>
        public const double SongGapSeconds = 10;
        /// <summary>How far it likes to stay from Raiders.</summary>
        public const float KeepMeters = 12f;
        /// <summary>How far either way of that it lets them be, so that it does not tremble around the mark.</summary>
        public const float KeepSlackMeters = 1f;
        /// <summary>What a finished song brings.</summary>
        public const int SongChoristers = 5;
        public const int SongPowers = 1;
    }
}
