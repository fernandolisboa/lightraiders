using System;

namespace LightRaiders.Core
{
    /// <summary>
    /// How a gun fires. It either spends rounds, from the magazine in <see cref="ItemDefinition"/>, or overheats.
    /// </summary>
    public sealed class WeaponDefinition
    {
        internal WeaponDefinition(
            ItemId id, ItemId ammo, int damage, double shotsPerSecond, float rangeMeters, double reloadSeconds = 0,
            float spreadDegrees = 0f, int pellets = 1, int shotsToOverheat = 0, double coolSeconds = 0, float burstMeters = 0f)
        {
            Id = id;
            Ammo = ammo;
            Damage = damage;
            ShotsPerSecond = shotsPerSecond;
            RangeMeters = rangeMeters;
            ReloadSeconds = reloadSeconds;
            SpreadDegrees = spreadDegrees;
            Pellets = pellets;
            ShotsToOverheat = shotsToOverheat;
            CoolSeconds = coolSeconds;
            BurstMeters = burstMeters;
        }

        public ItemId Id { get; }

        /// <summary>What a reload consumes; None for a gun that overheats.</summary>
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

        /// <summary>How many shots at the full rate take a cold gun to full heat; 0 for a gun that spends rounds.</summary>
        public int ShotsToOverheat { get; }

        /// <summary>From full heat to cold, once it starts to cool (<see cref="HeatAt"/>).</summary>
        public double CoolSeconds { get; }

        /// <summary>A hit also damages everything hostile this close to it; 0 for a gun that hits only what it strikes.</summary>
        public float BurstMeters { get; }

        /// <summary>Whether it gets hot and needs no ammo.</summary>
        public bool Overheats => ShotsToOverheat > 0;

        public uint ReloadTicks(int ticksPerSecond) => Ticks.FromSeconds(ReloadSeconds, ticksPerSecond);

        /// <summary>
        /// How hot this gun is at a tick, 0 to <see cref="WeaponHeat.Full"/>. It starts to cool once it could have
        /// fired again and did not, so a held trigger only ever heats it.
        /// </summary>
        public float HeatAt(WeaponHeat heat, uint tick, int ticksPerSecond)
        {
            // A client's clock may be behind the shot.
            uint sinceShot = tick > heat.ShotTick ? tick - heat.ShotTick : 0;
            double cooling = sinceShot - Math.Ceiling(ticksPerSecond / ShotsPerSecond);
            return cooling <= 0 ? heat.Level : (float)Math.Max(0, heat.Level - cooling / (CoolSeconds * ticksPerSecond));
        }

        /// <summary>Whether it reached full heat and is not cold again yet.</summary>
        public bool IsOverheated(WeaponHeat heat, uint tick, int ticksPerSecond) =>
            heat.Level >= WeaponHeat.Full && HeatAt(heat, tick, ticksPerSecond) > 0;

        /// <summary>Whether this gun, as it is, can pay for a shot: it has a round, or is not overheated.</summary>
        public bool CanFire(ItemStack gun, uint tick, int ticksPerSecond) =>
            Overheats ? !IsOverheated(gun.Heat, tick, ticksPerSecond) : gun.Rounds > 0;

        public WeaponHeat HeatAfterShot(WeaponHeat heat, uint tick, int ticksPerSecond)
        {
            float level = HeatAt(heat, tick, ticksPerSecond) + WeaponHeat.Full / ShotsToOverheat;
            // The shares of a full bar add up to just under it.
            return new WeaponHeat(level > 0.999f ? WeaponHeat.Full : level, tick);
        }

        /// <summary>
        /// How far from the aim one pellet of a shot goes. Each pellet strays at random within its own share of the
        /// spread, so that a shot covers all of it.
        /// </summary>
        public float PelletDegrees(int pellet, Random random) =>
            SpreadDegrees * (float)(2 * (pellet + random.NextDouble()) / Pellets - 1);
    }
}
