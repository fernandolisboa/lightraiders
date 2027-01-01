using System;
using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    /// <summary>A Raider's guns over an inventory, with the calls a server makes each tick.</summary>
    public sealed class WeaponHandlingTests
    {
        private const int TicksPerSecond = 30;
        private const int Second = InventorySlots.FirstWeapon + 1;
        private const int Carried = InventorySlots.FirstCarried;

        private Inventory _inventory;
        private WeaponHandling _handling;
        private uint _tick;

        private ItemStack InHand => _inventory.Slots[_handling.Slot];

        private static IEnumerable<ItemId> Weapons => WeaponCatalog.All.Where(weapon => !weapon.Overheats).Select(weapon => weapon.Id);

        private static IEnumerable<ItemId> HotWeapons => WeaponCatalog.All.Where(weapon => weapon.Overheats).Select(weapon => weapon.Id);

        private void Arrange(params (int Slot, ItemStack Stack)[] items)
        {
            var slots = new ItemStack[InventorySlots.Count];
            foreach ((int slot, ItemStack stack) in items)
                slots[slot] = stack;
            Assert.That(Inventory.TryRestore(slots, out _inventory), Is.True, "the arranged inventory breaks a rule");
            _handling = new WeaponHandling(TicksPerSecond);
            _tick = 1000;
        }

        private static ItemStack Gun(ItemId id, int rounds) => new ItemStack(id, rounds: rounds);

        /// <summary>One tick of the server. Returns whether a shot left.</summary>
        private bool Tick(bool fire = false)
        {
            _tick++;
            bool fired = fire && _handling.TryFire(_inventory.Slots, _tick, out _);
            if (fired)
                Assert.That(_inventory.TrySpendShot(_handling.Slot, _tick, TicksPerSecond), Is.True, "A shot left that the gun could not pay for.");
            if (_handling.Advance(_inventory.Slots, _tick))
                _inventory.Reload(_handling.Slot);
            return fired;
        }

        private void Reload() => _handling.BeginReload(_inventory.Slots, _tick);

        private void Swap() => _handling.Swap(_inventory.Slots);

        private float HeatOf(int slot) =>
            WeaponCatalog.Get(_inventory.Slots[slot].Id).HeatAt(_inventory.Slots[slot].Heat, _tick, TicksPerSecond);

        private bool IsOverheated(int slot) =>
            WeaponCatalog.Get(_inventory.Slots[slot].Id).IsOverheated(_inventory.Slots[slot].Heat, _tick, TicksPerSecond);

        /// <summary>Holds the trigger until this many shots have left.</summary>
        private void FireShots(int count)
        {
            while (count > 0)
            {
                if (Tick(fire: true))
                    count--;
            }
        }

        private void Wait(uint ticks)
        {
            for (uint i = 0; i < ticks; i++)
                Tick();
        }

        [TestCaseSource(nameof(Weapons))]
        public void AHeldTrigger_FiresAtTheWeaponsRate_AndStopsWhenTheMagazineIsEmpty(ItemId id)
        {
            int magazine = ItemCatalog.Get(id).Magazine;
            Arrange((0, Gun(id, magazine)), (Carried, new ItemStack(WeaponCatalog.Get(id).Ammo, 10)));
            var shots = new List<uint>();

            for (int i = 0; i < 10 * TicksPerSecond; i++)
            {
                if (Tick(fire: true))
                    shots.Add(_tick);
            }

            Assert.That(shots.Count, Is.EqualTo(magazine));
            double expected = (magazine - 1) * TicksPerSecond / WeaponCatalog.Get(id).ShotsPerSecond;
            Assert.That((double)(shots[shots.Count - 1] - shots[0]), Is.EqualTo(expected).Within(1));
            Assert.That(InHand.Rounds, Is.EqualTo(0));
            Assert.That(_handling.IsReloading, Is.False, "Only the control reloads.");
        }

        [Test]
        public void TappingOrPausing_SavesUpNoShots()
        {
            Arrange((0, Gun(ItemId.AssaultRifle, 30)));
            var random = new Random(1);
            var shots = new List<uint>();

            for (int i = 0; i < 4 * TicksPerSecond; i++)
            {
                bool pause = i >= TicksPerSecond && i < 2 * TicksPerSecond;
                if (Tick(fire: !pause && random.Next(4) > 0))
                    shots.Add(_tick);
            }

            Assert.That(shots.Count, Is.GreaterThan(10));
            // 30 ticks for 7 shots: 4 or 5 apart.
            Assert.That(shots.Zip(shots.Skip(1), (a, b) => b - a).Min(), Is.GreaterThanOrEqualTo(4u));
        }

        [Test]
        public void SwappingGuns_DoesNotSkipTheWaitBetweenShots()
        {
            Arrange((0, Gun(ItemId.MarksmanRifle, 8)), (Second, Gun(ItemId.MarksmanRifle, 8)));
            int shots = 0;

            for (int i = 0; i < 24; i++)
            {
                if (Tick(fire: true))
                    shots++;
                Swap();
            }

            Assert.That(shots, Is.EqualTo(1));
        }

        [TestCaseSource(nameof(Weapons))]
        public void AReload_TakesItsTime_AndOnlyTheAmmoItNeeds(ItemId id)
        {
            WeaponDefinition weapon = WeaponCatalog.Get(id);
            int magazine = ItemCatalog.Get(id).Magazine;
            Arrange((0, Gun(id, 2)), (Carried, new ItemStack(weapon.Ammo, 40)));

            Reload();
            Wait(weapon.ReloadTicks(TicksPerSecond) - 1);
            Assert.That(InHand.Rounds, Is.EqualTo(2), "The reload was early.");
            Assert.That(_inventory.CountOf(weapon.Ammo), Is.EqualTo(40), "The ammo went at the start.");
            Assert.That(_handling.IsReloading, Is.True);

            Tick();
            Assert.That(InHand.Rounds, Is.EqualTo(magazine));
            Assert.That(_inventory.CountOf(weapon.Ammo), Is.EqualTo(40 - (magazine - 2)));
            Assert.That(_handling.IsReloading, Is.False);
        }

        [Test]
        public void AReload_WithTooLittleAmmo_LoadsWhatThereIs()
        {
            Arrange((0, Gun(ItemId.Smg, 1)), (Carried, new ItemStack(ItemId.LightAmmo, 5)));

            Reload();
            Wait(TicksPerSecond * 3);

            Assert.That(InHand.Rounds, Is.EqualTo(6));
            Assert.That(_inventory.CountOf(ItemId.LightAmmo), Is.EqualTo(0));
        }

        [TestCase(ItemId.Pistol, 12, ItemId.LightAmmo, TestName = "a full magazine")]
        [TestCase(ItemId.Pistol, 3, ItemId.HeavyAmmo, TestName = "the wrong ammo")]
        [TestCase(ItemId.BoltCaster, 0, ItemId.HeavyAmmo, TestName = "a gun without a magazine")]
        public void AReload_DoesNotStart_With(ItemId gun, int rounds, ItemId ammo)
        {
            Arrange((0, Gun(gun, rounds)), (Carried, new ItemStack(ammo, 10)));

            Reload();

            Assert.That(_handling.IsReloading, Is.False);
        }

        [Test]
        public void NothingFires_DuringAReload_OrFromEmptyHands()
        {
            Arrange((0, Gun(ItemId.Pistol, 5)), (Carried, new ItemStack(ItemId.LightAmmo, 10)));
            Reload();
            Assert.That(Tick(fire: true), Is.False);
            Assert.That(_handling.IsReloading, Is.True, "The trigger ended the reload.");

            Arrange();
            Assert.That(Tick(fire: true), Is.False);
            Reload();
            Assert.That(_handling.IsReloading, Is.False);
        }

        [TestCaseSource(nameof(HotWeapons))]
        public void AHeldTrigger_HeatsTheGunUntilItLocks_AndItFiresAgainOnlyOnceCold(ItemId id)
        {
            WeaponDefinition weapon = WeaponCatalog.Get(id);
            Arrange((0, Gun(id, 0)));
            var shots = new List<uint>();
            float heat = 0f;

            while (!IsOverheated(0))
            {
                if (Tick(fire: true))
                    shots.Add(_tick);
                Assert.That(HeatOf(0), Is.GreaterThanOrEqualTo(heat), "It cooled under a held trigger.");
                heat = HeatOf(0);
                Assert.That(shots.Count, Is.LessThanOrEqualTo(weapon.ShotsToOverheat));
            }

            Assert.That(shots.Count, Is.EqualTo(weapon.ShotsToOverheat));
            Assert.That(heat, Is.EqualTo(WeaponHeat.Full));
            double expected = (shots.Count - 1) * TicksPerSecond / weapon.ShotsPerSecond;
            Assert.That((double)(shots[shots.Count - 1] - shots[0]), Is.EqualTo(expected).Within(1));

            uint locked = 0;
            while (!Tick(fire: true))
            {
                Assert.That(IsOverheated(0), Is.True);
                Assert.That(HeatOf(0), Is.LessThanOrEqualTo(heat), "It got hotter without a shot.");
                heat = HeatOf(0);
                locked++;
            }

            Assert.That(heat, Is.LessThan(0.02f), "It fired before it was cold.");
            Assert.That((double)locked, Is.EqualTo((weapon.CoolSeconds + 1 / weapon.ShotsPerSecond) * TicksPerSecond).Within(1));
            Assert.That(HeatOf(0), Is.EqualTo(1f / weapon.ShotsToOverheat).Within(0.001f), "It did not start over from cold.");
        }

        [TestCaseSource(nameof(HotWeapons))]
        public void AGunThatIsNotFullyHot_CoolsWhenTheTriggerIsReleased_AndNeverLocks(ItemId id)
        {
            WeaponDefinition weapon = WeaponCatalog.Get(id);
            Arrange((0, Gun(id, 0)));
            FireShots(weapon.ShotsToOverheat - 1);
            float hot = HeatOf(0);
            uint pause = (uint)Math.Ceiling(TicksPerSecond / weapon.ShotsPerSecond);

            Wait(pause);
            Assert.That(HeatOf(0), Is.EqualTo(hot), "It cooled before it could have fired again.");
            Wait((uint)(weapon.CoolSeconds * TicksPerSecond / 2));
            Assert.That(HeatOf(0), Is.EqualTo(hot - 0.5f).Within(0.02f));
            Assert.That(Tick(fire: true), Is.True, "A gun that is only warm is locked.");
        }

        [Test]
        public void AGunThatIsSwappedOut_KeepsItsHeat_AndCoolsAsFastAsInHand()
        {
            Arrange((0, Gun(ItemId.BeamProjector, 0)), (Second, Gun(ItemId.BeamProjector, 0)));
            FireShots(36);
            Assert.That(IsOverheated(0), Is.True);

            Swap();
            Assert.That(HeatOf(0), Is.EqualTo(WeaponHeat.Full));
            Assert.That(HeatOf(Second), Is.Zero, "The heat followed the hand.");
            Wait(33);
            // 3 ticks until the next shot could have left, then 30 of the 120 that it takes to cool.
            Assert.That(HeatOf(0), Is.EqualTo(0.75f).Within(0.001f));
            Assert.That(Tick(fire: true), Is.True, "The cold gun is locked with the hot one.");

            Swap();
            Assert.That(IsOverheated(0), Is.True);
            Wait(5);
            Assert.That(Tick(fire: true), Is.False, "Swapping back unlocked it.");
        }

        [Test]
        public void HeatFollowsTheGun_ThroughTheInventory()
        {
            Arrange((0, Gun(ItemId.BoltCaster, 0)), (Second, Gun(ItemId.BeamProjector, 0)));
            FireShots(5);
            ItemStack hot = InHand;

            Assert.That(_inventory.Swap(0, Second), Is.EqualTo(Refusal.None));
            Assert.That(_inventory.Slots[Second], Is.EqualTo(hot));
            Assert.That(_inventory.Move(Second, Carried), Is.EqualTo(Refusal.None));
            Assert.That(_inventory.Slots[Carried], Is.EqualTo(hot));
            Assert.That(_inventory.Take(Carried, 1, out ItemStack dropped), Is.EqualTo(Refusal.None));
            Assert.That(dropped, Is.EqualTo(hot));
            Assert.That(_inventory.Add(dropped).IsEmpty, Is.True);
            Assert.That(_inventory.Equip(Carried), Is.EqualTo(Refusal.None));
            Assert.That(_inventory.Slots[Second], Is.EqualTo(hot));
        }

        [Test]
        public void AnOverheatedGun_PaysForNoShot()
        {
            Arrange((0, Gun(ItemId.BoltCaster, 0)));
            FireShots(5);
            ItemStack hot = InHand;

            Assert.That(_inventory.TrySpendShot(0, _tick + 1, TicksPerSecond), Is.False);
            Assert.That(InHand, Is.EqualTo(hot));
        }

        [Test]
        public void AClockBehindTheShot_SeesTheHeatOfTheShot()
        {
            WeaponDefinition beam = WeaponCatalog.Get(ItemId.BeamProjector);

            Assert.That(beam.HeatAt(new WeaponHeat(0.5f, 1000), 990, TicksPerSecond), Is.EqualTo(0.5f));
        }

        /// <summary>The issue asks how many projectiles a second three Raiders with beams make (#94).</summary>
        [Test]
        public void ThreeBeams_MakeAtMost36ProjectilesASecond()
        {
            const int raiders = 3;
            const int seconds = 60;
            Arrange((0, Gun(ItemId.BeamProjector, 0)));
            bool[] shots = Enumerable.Range(0, seconds * TicksPerSecond).Select(_ => Tick(fire: true)).ToArray();

            int busiest = Enumerable.Range(0, shots.Length - TicksPerSecond)
                .Max(start => shots.Skip(start).Take(TicksPerSecond).Count(fired => fired));
            double average = (double)shots.Count(fired => fired) / seconds;

            TestContext.WriteLine($"{raiders} beams: {raiders * busiest} a second at most, {raiders * average:0.0} on average.");
            Assert.That(raiders * busiest, Is.EqualTo(36));
            Assert.That(raiders * average, Is.LessThan(18));
        }

        [Test]
        public void Swapping_CancelsAReload_LosesNoAmmo_AndKeepsTheRoundsOfBothGuns()
        {
            Arrange(
                (0, Gun(ItemId.Pistol, 5)), (Second, Gun(ItemId.Shotgun, 4)), (Carried, new ItemStack(ItemId.LightAmmo, 20)),
                (Carried + 1, new ItemStack(ItemId.HeavyAmmo, 20)));
            ItemStack[] before = _inventory.Slots.ToArray();

            Reload();
            Wait(10);
            Swap();
            Assert.That(InHand, Is.EqualTo(Gun(ItemId.Shotgun, 4)));
            Assert.That(_handling.IsReloading, Is.False);
            Wait(TicksPerSecond * 3);
            Assert.That(_inventory.Slots, Is.EqualTo(before));

            Swap();
            Assert.That(InHand, Is.EqualTo(Gun(ItemId.Pistol, 5)));
            Wait(TicksPerSecond * 3);
            Assert.That(_inventory.Slots, Is.EqualTo(before), "Coming back resumed the reload.");
        }

        [Test]
        public void SwappingToAnEmptySlot_ChangesNothing_NotEvenAReload()
        {
            Arrange((0, Gun(ItemId.Pistol, 5)), (Carried, new ItemStack(ItemId.LightAmmo, 20)));
            Reload();

            Swap();

            Assert.That(_handling.Slot, Is.EqualTo(0));
            Assert.That(_handling.IsReloading, Is.True);
        }

        [Test]
        public void Cancelling_LosesNoAmmo()
        {
            Arrange((0, Gun(ItemId.Pistol, 5)), (Carried, new ItemStack(ItemId.LightAmmo, 20)));
            ItemStack[] before = _inventory.Slots.ToArray();
            Reload();
            Wait(10);

            _handling.CancelReload();
            Wait(TicksPerSecond * 3);

            Assert.That(_inventory.Slots, Is.EqualTo(before));
        }

        [Test]
        public void TakingTheGunAwayMidReload_CancelsIt_AndPutsTheOtherGunInHand()
        {
            Arrange(
                (0, Gun(ItemId.Pistol, 5)), (Second, Gun(ItemId.Smg, 1)), (Carried, new ItemStack(ItemId.LightAmmo, 20)));
            Reload();
            Wait(10);

            Assert.That(_inventory.Take(0, 1, out _), Is.EqualTo(Refusal.None));
            Wait(TicksPerSecond * 3);

            Assert.That(InHand, Is.EqualTo(Gun(ItemId.Smg, 1)), "The ammo went into the other gun.");
            Assert.That(_inventory.CountOf(ItemId.LightAmmo), Is.EqualTo(20));
        }

        [Test]
        public void AGunThatReplacesTheOneBeingReloaded_CanBeReloadedInTheSameTick()
        {
            Arrange((0, Gun(ItemId.Pistol, 5)), (Carried, new ItemStack(ItemId.LightAmmo, 40)), (Carried + 1, Gun(ItemId.Smg, 1)));
            Reload();
            Wait(10);

            Assert.That(_inventory.Swap(0, Carried + 1), Is.EqualTo(Refusal.None));
            Reload();
            Wait(TicksPerSecond * 3);

            Assert.That(InHand, Is.EqualTo(Gun(ItemId.Smg, 30)));
        }

        [Test]
        public void DroppingTheAmmoMidReload_LoadsNothing()
        {
            Arrange((0, Gun(ItemId.Pistol, 5)), (Carried, new ItemStack(ItemId.LightAmmo, 20)));
            Reload();
            Wait(10);

            Assert.That(_inventory.Take(Carried, 20, out _), Is.EqualTo(Refusal.None));
            Wait(TicksPerSecond * 3);

            Assert.That(InHand.Rounds, Is.EqualTo(5));
            Assert.That(_handling.IsReloading, Is.False);
        }

        [Test]
        public void AGunOnlyInTheSecondSlot_IsInHand()
        {
            Arrange((Second, Gun(ItemId.Smg, 3)));

            Tick();

            Assert.That(InHand.Id, Is.EqualTo(ItemId.Smg));
        }

        [Test]
        public void AReload_TakesFreeAmmoFirst_AndKeepsTheGunAsItWas()
        {
            Arrange(
                (0, new ItemStack(ItemId.Pistol, rounds: 2, isFree: true)), (Carried, new ItemStack(ItemId.LightAmmo, 20)),
                (Carried + 1, new ItemStack(ItemId.LightAmmo, 4, isFree: true)));

            Assert.That(_inventory.Reload(0), Is.EqualTo(10));

            Assert.That(InHand, Is.EqualTo(new ItemStack(ItemId.Pistol, rounds: 12, isFree: true)));
            Assert.That(_inventory.Slots[Carried], Is.EqualTo(new ItemStack(ItemId.LightAmmo, 14)));
            Assert.That(_inventory.Slots[Carried + 1].IsEmpty, Is.True);
        }

        [TestCase(-1)]
        [TestCase(1)]
        [TestCase(Carried)]
        [TestCase(InventorySlots.Count)]
        public void ASlotWithoutAGun_NeitherSpendsNorReloads(int slot)
        {
            Arrange((0, Gun(ItemId.Pistol, 5)), (Carried, new ItemStack(ItemId.LightAmmo, 20)));
            ItemStack[] before = _inventory.Slots.ToArray();

            Assert.That(_inventory.TrySpendShot(slot, _tick, TicksPerSecond), Is.False);
            Assert.That(_inventory.Reload(slot), Is.EqualTo(0));
            Assert.That(_inventory.Slots, Is.EqualTo(before));
        }
    }
}
