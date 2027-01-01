using System;

namespace LightRaiders.Core
{
    /// <summary>How a gun fires. Its magazine is in <see cref="ItemDefinition"/>.</summary>
    public sealed class WeaponDefinition
    {
        internal WeaponDefinition(
            ItemId id, ItemId ammo, int damage, double shotsPerSecond, float rangeMeters, double reloadSeconds,
            float spreadDegrees = 0f, int pellets = 1)
        {
            Id = id;
            Ammo = ammo;
            Damage = damage;
            ShotsPerSecond = shotsPerSecond;
            RangeMeters = rangeMeters;
            ReloadSeconds = reloadSeconds;
            SpreadDegrees = spreadDegrees;
            Pellets = pellets;
        }

        public ItemId Id { get; }

        /// <summary>What a reload consumes.</summary>
        public ItemId Ammo { get; }

        /// <summary>Of each pellet.</summary>
        public int Damage { get; }

        public double ShotsPerSecond { get; }

        public float RangeMeters { get; }

        public double ReloadSeconds { get; }

        /// <summary>The furthest a pellet strays to either side of the aim.</summary>
        public float SpreadDegrees { get; }

        /// <summary>How many projectiles leave with one shot, for one round.</summary>
        public int Pellets { get; }

        public uint ReloadTicks(int ticksPerSecond) => Ticks.FromSeconds(ReloadSeconds, ticksPerSecond);

        /// <summary>
        /// How far from the aim one pellet of a shot goes. Each pellet strays at random within its own share of the
        /// spread, so that a shot covers all of it.
        /// </summary>
        public float PelletDegrees(int pellet, Random random) =>
            SpreadDegrees * (float)(2 * (pellet + random.NextDouble()) / Pellets - 1);
    }
}
