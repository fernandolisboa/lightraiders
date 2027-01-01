using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Managing;
using FishNet.Object;
using LightRaiders.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LightRaiders.Tests
{
    /// <summary>
    /// PlayMode tests for the five guns (#88), driven by a scripted intent. The rules themselves are in
    /// WeaponHandlingTests; these show that a server with a connected owner follows them.
    /// </summary>
    [TestFixture]
    public sealed class RaiderWeaponTests : ChoirPlayModeTests
    {
        private const string DummyTargetPrefabPath = "Assets/LightRaiders/Prefabs/DummyTarget.prefab";
        private static readonly Vector3 Aim = new Vector3(30f, 0f, 0f);

        private NetworkManager _server;
        private RaiderHandle _raider;
        private RaiderInventory _inventory;
        private RaiderWeapon _weapon;
        private RaiderItemUse _use;

        [UnityTest]
        public IEnumerator EachWeapon_KeepsItsRateSpreadRangeAndDamage_AndStopsWhenEmpty()
        {
            const int rounds = 4;
            yield return Arrange();

            foreach (WeaponDefinition weapon in WeaponCatalog.All)
            {
                string name = weapon.Id.ToString();
                Load(new ItemStack(weapon.Id, rounds: rounds));
                var shots = new Dictionary<int, Shot>();
                yield return FireUntilEmpty(shots);

                uint[] ticks = shots.Values.Select(shot => shot.SpawnTick).Distinct().OrderBy(tick => tick).ToArray();
                Assert.That(ticks.Length, Is.EqualTo(rounds), name + " fired another number of shots than it had rounds.");
                Assert.That(shots.Count, Is.EqualTo(rounds * weapon.Pellets), name);
                Assert.That(_weapon.LastShotTick, Is.EqualTo(ticks[rounds - 1]), name + ": what the Choir hears is not the last shot.");

                // The upper bound leaves room for the owner's ticks reaching the server unevenly.
                double span = (rounds - 1) * _server.TimeManager.TickRate / weapon.ShotsPerSecond;
                Assert.That((double)(ticks[rounds - 1] - ticks[0]), Is.InRange(span - 1, span + 5), name + " missed its rate.");

                // The outermost of several pellets is never further in than its own share of the spread.
                float leastSpread = weapon.Pellets > 1 ? weapon.SpreadDegrees * (1f - 2f / weapon.Pellets) : 0f;
                Assert.That(
                    shots.Values.Max(shot => shot.Degrees), Is.InRange(leastSpread - 0.5f, weapon.SpreadDegrees + 0.5f), name + " missed its spread.");
                // Polling can miss the last ticks of a flight, and the last tick is not flown.
                Assert.That(
                    shots.Values.Max(shot => shot.Distance), Is.InRange(weapon.RangeMeters - 2.5f, weapon.RangeMeters + 0.5f), name + " missed its range.");

                // Close enough for the whole spread to land on it.
                Health target = Spawn(_server, DummyTargetPrefabPath, new Vector3(1.6f, 0f, 0f)).GetComponent<Health>();
                Load(new ItemStack(weapon.Id, rounds: 1));
                yield return FireUntilEmpty(new Dictionary<int, Shot>());
                Assert.That(
                    target.MaxShield - target.Shield + target.MaxHealth - target.CurrentHealth,
                    Is.EqualTo(weapon.Damage * weapon.Pellets), name + " did other damage.");
                target.Despawn();
            }
        }

        [UnityTest]
        public IEnumerator Reloading_TakesItsTimeAndTheAmmoItNeeds_AndItsOwnerSeesIt()
        {
            yield return Arrange();
            RaidHud hud = new GameObject("RaidHud").AddComponent<RaidHud>();
            _sceneObjects.Add(hud.gameObject);
            hud.SetNetworkManager(_raider.Client);
            Load(new ItemStack(ItemId.Pistol, rounds: 5), default, new ItemStack(ItemId.LightAmmo, 20));
            yield return ExpectHud(hud, "Pistol: 5/12 | Light Ammo: 20 | Reload (R), swap (X)");

            uint pressedAt = _server.TimeManager.Tick;
            yield return Press(new RaiderIntent { Reload = true }, () => _weapon.IsReloading, "The reload never started.");
            yield return _harness.WaitUntil(() => hud.WeaponText.Contains("| Reloading "), () => "The HUD shows: " + hud.WeaponText);
            Assert.That(_inventory.CountOf(ItemId.LightAmmo), Is.EqualTo(20), "The ammo went at the start.");

            yield return _harness.WaitUntil(() => !_weapon.IsReloading, "The reload never ended.");
            Assert.That(
                _server.TimeManager.Tick - pressedAt,
                Is.GreaterThanOrEqualTo(WeaponCatalog.Get(ItemId.Pistol).ReloadTicks(_server.TimeManager.TickRate)), "The reload was early.");
            Assert.That(_weapon.InHand.Rounds, Is.EqualTo(12));
            Assert.That(_inventory.CountOf(ItemId.LightAmmo), Is.EqualTo(13));
            yield return ExpectHud(hud, "Pistol: 12/12 | Light Ammo: 13 | Reload (R), swap (X)");
        }

        [UnityTest]
        public IEnumerator SwappingOrUsingAnItem_CancelsAReload_AndLosesNoAmmo()
        {
            yield return Arrange();
            Load(
                new ItemStack(ItemId.Pistol, rounds: 5), new ItemStack(ItemId.Shotgun, rounds: 4),
                new ItemStack(ItemId.LightAmmo, 20), new ItemStack(ItemId.ShieldCell));
            uint wholeReload = WeaponCatalog.Get(ItemId.Pistol).ReloadTicks(_server.TimeManager.TickRate) + 10;

            yield return StartReload();
            _raider.Scripted.Intent = new RaiderIntent { SwapWeapon = true };
            yield return _harness.WaitUntil(() => _weapon.InHand.Id == ItemId.Shotgun, "The guns were never swapped.");
            Assert.That(_weapon.IsReloading, Is.False);
            yield return _harness.WaitForServerTicks(_server, wholeReload);
            Assert.That(_weapon.InHand, Is.EqualTo(new ItemStack(ItemId.Shotgun, rounds: 4)), "A held control swapped again.");
            _raider.Scripted.Intent = new RaiderIntent();
            yield return _harness.WaitForServerTicks(_server, 5);
            yield return Press(new RaiderIntent { SwapWeapon = true }, () => _weapon.InHand.Id == ItemId.Pistol, "The guns were never swapped back.");
            Assert.That(_weapon.InHand.Rounds, Is.EqualTo(5));
            Assert.That(_inventory.CountOf(ItemId.LightAmmo), Is.EqualTo(20));

            yield return StartReload();
            _raider.ServerHealth.ApplyDamageOnServer(10);
            yield return Press(new RaiderIntent { UseShieldCell = true }, () => _use.IsUsing, "The Shield Cell was never used.");
            Assert.That(_weapon.IsReloading, Is.False);
            _raider.Scripted.Intent = new RaiderIntent { Reload = true, SwapWeapon = true };
            yield return _harness.WaitUntil(() => !_use.IsUsing, "The use never ended.");
            yield return _harness.WaitForServerTicks(_server, wholeReload);
            Assert.That(_weapon.InHand, Is.EqualTo(new ItemStack(ItemId.Pistol, rounds: 5)), "Busy hands reloaded or swapped.");
            Assert.That(_inventory.CountOf(ItemId.LightAmmo), Is.EqualTo(20));
        }

        private sealed class Shot
        {
            public uint SpawnTick;
            /// <summary>From the aim.</summary>
            public float Degrees;
            /// <summary>From the muzzle, as far as it was seen.</summary>
            public float Distance;
        }

        private IEnumerator Arrange()
        {
            _server = StartServer(new Vector3(0f, 1f, 0f));
            _raider = new RaiderHandle();
            yield return AddNeutralRaider(_server, 1, _raider);
            _inventory = _raider.Server.GetComponent<RaiderInventory>();
            _weapon = _raider.Server.GetComponent<RaiderWeapon>();
            _use = _raider.Server.GetComponent<RaiderItemUse>();
        }

        private void Load(ItemStack gun, ItemStack second = default, params ItemStack[] carried)
        {
            ItemStack[] slots = NetworkSessionHarness.Carrying(carried);
            slots[InventorySlots.FirstWeapon] = gun;
            slots[InventorySlots.FirstWeapon + 1] = second;
            _inventory.ServerLoad(slots);
        }

        /// <summary>Holds the trigger until well after the last round, and watches every projectile to its end.</summary>
        private IEnumerator FireUntilEmpty(Dictionary<int, Shot> shots)
        {
            // Turn first: a shot follows the facing of its tick.
            _raider.Scripted.Intent = new RaiderIntent { AimPoint = Aim };
            yield return _harness.WaitForServerTicks(_server, 10);

            _raider.Scripted.Intent = new RaiderIntent { AimPoint = Aim, FirePressed = true };
            yield return _harness.WaitUntil(() => Watch(shots) >= 0 && _weapon.InHand.Rounds == 0, "The magazine never ran empty.", 15f);
            uint heldUntil = _server.TimeManager.Tick + _server.TimeManager.TickRate;
            yield return _harness.WaitUntil(() => Watch(shots) == 0 && _server.TimeManager.Tick >= heldUntil, "The shots never ended.", 15f);
            _raider.Scripted.Intent = new RaiderIntent { AimPoint = Aim };
        }

        /// <summary>Returns how many projectiles are in flight.</summary>
        private int Watch(Dictionary<int, Shot> shots)
        {
            int inFlight = 0;
            Vector3 from = _raider.Server.transform.position;
            foreach (NetworkObject nob in _server.ServerManager.Objects.Spawned.Values)
            {
                Projectile projectile = nob != null ? nob.GetComponent<Projectile>() : null;
                if (projectile == null)
                    continue;

                inFlight++;
                if (!shots.TryGetValue(nob.ObjectId, out Shot shot) || shot.SpawnTick != projectile.SpawnTick)
                {
                    shot = new Shot { SpawnTick = projectile.SpawnTick };
                    shots[nob.ObjectId] = shot;
                }

                shot.Degrees = NetworkSessionHarness.PlanarAngle(nob.transform.forward, _raider.Server.transform.forward);
                shot.Distance = NetworkSessionHarness.PlanarDistance(nob.transform.position, from) - RaiderWeapon.MuzzleForwardOffset;
            }

            return inFlight;
        }

        private IEnumerator StartReload() => Press(new RaiderIntent { Reload = true }, () => _weapon.IsReloading, "The reload never started.");

        /// <summary>Holds the controls until the server has acted on them, then releases them.</summary>
        private IEnumerator Press(RaiderIntent intent, System.Func<bool> done, string failure)
        {
            _raider.Scripted.Intent = intent;
            yield return _harness.WaitUntil(done, failure);
            _raider.Scripted.Intent = new RaiderIntent();
        }

        private IEnumerator ExpectHud(RaidHud hud, string text) =>
            _harness.WaitUntil(() => hud.WeaponText == text, () => "The HUD shows: " + hud.WeaponText);
    }
}
