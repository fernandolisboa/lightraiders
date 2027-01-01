using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRaiders.Core
{
    /// <summary>
    /// The guns that fire rounds. Damage, rate and range are from the Phase 4 PRD (#82); spread and reload times are
    /// first guesses. Choir-tech Weapons overheat instead and are not here yet (#94).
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
                ItemId.MarksmanRifle, ItemId.HeavyAmmo, damage: 80, shotsPerSecond: 1.25, rangeMeters: 24, reloadSeconds: 2.5)
        };

        private static readonly Dictionary<ItemId, WeaponDefinition> ById = Definitions.ToDictionary(weapon => weapon.Id);

        public static IReadOnlyList<WeaponDefinition> All { get; } = Array.AsReadOnly(Definitions);

        public static bool TryGet(ItemId id, out WeaponDefinition definition) => ById.TryGetValue(id, out definition);

        public static WeaponDefinition Get(ItemId id) =>
            TryGet(id, out WeaponDefinition definition) ? definition : throw new ArgumentOutOfRangeException(nameof(id), id, null);
    }
}
