using System;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class WeaponCatalogTests
    {
        private const int TicksPerSecond = 30;

        [TestCase(ItemId.Pistol, ItemId.LightAmmo, 25, 1, 4, 18)]
        [TestCase(ItemId.Smg, ItemId.LightAmmo, 14, 1, 10, 12)]
        [TestCase(ItemId.Shotgun, ItemId.HeavyAmmo, 12, 8, 1.2, 9)]
        [TestCase(ItemId.AssaultRifle, ItemId.HeavyAmmo, 22, 1, 7, 18)]
        [TestCase(ItemId.MarksmanRifle, ItemId.HeavyAmmo, 80, 1, 1.25, 24)]
        public void AWeapon_HasThePrdsNumbers(ItemId id, ItemId ammo, int damage, int pellets, double shotsPerSecond, float range)
        {
            WeaponDefinition weapon = WeaponCatalog.Get(id);

            Assert.That(weapon.Ammo, Is.EqualTo(ammo));
            Assert.That(weapon.Damage, Is.EqualTo(damage));
            Assert.That(weapon.Pellets, Is.EqualTo(pellets));
            Assert.That(weapon.ShotsPerSecond, Is.EqualTo(shotsPerSecond));
            Assert.That(weapon.RangeMeters, Is.EqualTo(range));
        }

        [Test]
        public void EveryItemWithAMagazine_IsAWeaponThatReloads_AndNothingElseIs()
        {
            Assert.That(
                WeaponCatalog.All.Select(weapon => weapon.Id),
                Is.EquivalentTo(ItemCatalog.All.Where(item => item.Magazine > 0).Select(item => item.Id)));
            Assert.That(WeaponCatalog.All.Select(weapon => weapon.ReloadTicks(TicksPerSecond)), Is.All.GreaterThan(0u));
        }

        [Test]
        public void Pellets_StayWithinTheSpread_AndReachBothSidesOfIt()
        {
            var random = new Random(1);
            foreach (WeaponDefinition weapon in WeaponCatalog.All)
            {
                float[] degrees = Enumerable.Range(0, 400 * weapon.Pellets)
                    .Select(i => weapon.PelletDegrees(i % weapon.Pellets, random)).ToArray();

                Assert.That(degrees.Min(), Is.EqualTo(-weapon.SpreadDegrees).Within(0.1f * weapon.SpreadDegrees), weapon.Id.ToString());
                Assert.That(degrees.Max(), Is.EqualTo(weapon.SpreadDegrees).Within(0.1f * weapon.SpreadDegrees), weapon.Id.ToString());
                Assert.That(degrees.Max(Math.Abs), Is.LessThanOrEqualTo(weapon.SpreadDegrees), weapon.Id.ToString());
            }
        }

        [Test]
        public void EveryShotgunBlast_CoversItsWholeSpread()
        {
            WeaponDefinition shotgun = WeaponCatalog.Get(ItemId.Shotgun);
            var random = new Random(1);

            for (int shot = 0; shot < 100; shot++)
            {
                float[] degrees = Enumerable.Range(0, shotgun.Pellets).Select(pellet => shotgun.PelletDegrees(pellet, random)).ToArray();

                Assert.That(degrees, Is.Ordered);
                Assert.That(degrees.Zip(degrees.Skip(1), (a, b) => b - a).Max(), Is.LessThanOrEqualTo(6f), "A gap two shares wide.");
            }
        }
    }
}
