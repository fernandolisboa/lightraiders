using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRaiders.Core
{
    /// <summary>
    /// Every gun. Damage, rate, range, the burst and the 3 seconds of beam are from the Phase 4 PRD (#82); spread, reload
    /// and cooling times, and how many bolts overheat the bolt-caster, are first guesses.
    /// </summary>
    public static class WeaponCatalog
    {
        private static readonly WeaponDefinition[] Definitions =
        {
            new WeaponDefinition(ItemId.Pistol, ItemId.LightAmmo, damage: 25, shotsPerSecond: 4, rangeMeters: 18, reloadSeconds: 1.2),
            new WeaponDefinition(
                ItemId.Smg, ItemId.LightAmmo, damage: 14, shotsPerSecond: 10, rangeMeters: 12, reloadSeconds: 1.8, spreadDegrees: 6),
            new WeaponDefinition(
                ItemId.Shotgun, ItemId.HeavyAmmo, damage: 12, shotsPerSecond: 1.2, rangeMeters: 9, reloadSeconds: 2.5,
                spreadDegrees: 12, pellets: 8),
            new WeaponDefinition(
                ItemId.AssaultRifle, ItemId.HeavyAmmo, damage: 22, shotsPerSecond: 7, rangeMeters: 18, reloadSeconds: 2.2, spreadDegrees: 2.5f),
            new WeaponDefinition(
                ItemId.MarksmanRifle, ItemId.HeavyAmmo, damage: 80, shotsPerSecond: 1.25, rangeMeters: 24, reloadSeconds: 2.5),

            // The Choir-tech Weapons (#94).
            new WeaponDefinition(
                ItemId.BoltCaster, ItemId.None, damage: 120, shotsPerSecond: 0.8, rangeMeters: 18, shotsToOverheat: 5, coolSeconds: 3,
                burstMeters: 2f),
            new WeaponDefinition(
                ItemId.BeamProjector, ItemId.None, damage: 20, shotsPerSecond: 12, rangeMeters: 12, shotsToOverheat: 36, coolSeconds: 4)
        };

        private static readonly Dictionary<ItemId, WeaponDefinition> ById = Definitions.ToDictionary(weapon => weapon.Id);

        public static IReadOnlyList<WeaponDefinition> All { get; } = Array.AsReadOnly(Definitions);

        public static bool TryGet(ItemId id, out WeaponDefinition definition) => ById.TryGetValue(id, out definition);

        public static WeaponDefinition Get(ItemId id) =>
            TryGet(id, out WeaponDefinition definition) ? definition : throw new ArgumentOutOfRangeException(nameof(id), id, null);
    }
}
