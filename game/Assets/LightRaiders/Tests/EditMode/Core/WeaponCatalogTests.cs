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
        [TestCase(ItemId.BoltCaster, ItemId.None, 120, 1, 0.8, 18)]
        [TestCase(ItemId.BeamProjector, ItemId.None, 20, 1, 12, 12)]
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
        public void EveryGun_HasADefinition_AndNothingElseDoes()
        {
            Assert.That(
                WeaponCatalog.All.Select(weapon => weapon.Id),
                Is.EquivalentTo(ItemCatalog.All.Where(item => item.Worn == WornKind.Weapon).Select(item => item.Id)));
        }

        [Test]
        public void AGun_EitherReloadsAMagazine_OrOverheatsAndCools()
        {
            foreach (WeaponDefinition weapon in WeaponCatalog.All)
            {
                string name = weapon.Id.ToString();
                Assert.That(ItemCatalog.Get(weapon.Id).Magazine > 0, Is.EqualTo(!weapon.Overheats), name);
                Assert.That(weapon.Ammo != ItemId.None, Is.EqualTo(!weapon.Overheats), name);
                Assert.That(weapon.ReloadTicks(TicksPerSecond) > 0, Is.EqualTo(!weapon.Overheats), name);
                Assert.That(weapon.CoolSeconds > 0, Is.EqualTo(weapon.Overheats), name);
            }
        }

        [Test]
        public void OnlyTheBoltCaster_Bursts_WithinTwoMeters()
        {
            Assert.That(
                WeaponCatalog.All.Where(weapon => weapon.BurstMeters > 0).Select(weapon => (weapon.Id, weapon.BurstMeters)),
                Is.EqualTo(new[] { (ItemId.BoltCaster, 2f) }));
        }

        [Test]
        public void TheBeam_LastsThreeSeconds()
        {
            WeaponDefinition beam = WeaponCatalog.Get(ItemId.BeamProjector);
            Assert.That(beam.ShotsToOverheat / beam.ShotsPerSecond, Is.EqualTo(3));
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
