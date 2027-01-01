using System;

namespace LightRaiders.Core
{
    /// <summary>
    /// How hot a gun that overheats was right after its latest shot. The default is cold. How hot it is by now follows
    /// from the tick, in <see cref="WeaponDefinition.HeatAt"/>, so a gun cools wherever it is without being updated.
    /// </summary>
    public readonly struct WeaponHeat : IEquatable<WeaponHeat>
    {
        /// <summary>A gun this hot has overheated, and stays locked until it is cold.</summary>
        public const float Full = 1f;

        public WeaponHeat(float level, uint shotTick)
        {
            Level = level;
            ShotTick = shotTick;
        }

        /// <summary>0 to <see cref="Full"/>.</summary>
        public float Level { get; }

        public uint ShotTick { get; }

        public bool Equals(WeaponHeat other) => Level.Equals(other.Level) && ShotTick == other.ShotTick;

        public override bool Equals(object obj) => obj is WeaponHeat other && Equals(other);

        public override int GetHashCode() => (Level, ShotTick).GetHashCode();

        public static bool operator ==(WeaponHeat left, WeaponHeat right) => left.Equals(right);

        public static bool operator !=(WeaponHeat left, WeaponHeat right) => !left.Equals(right);
    }
}
