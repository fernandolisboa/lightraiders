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
    /// PlayMode tests for the guns (#88, #94), driven by a scripted intent. The rules themselves are in
    /// WeaponHandlingTests; these show that a server with a connected owner follows them.
    /// </summary>
    [TestFixture]
    public sealed class RaiderWeaponTests : ChoirPlayModeTests
    {
        private const string DummyTargetPrefabPath = "Assets/LightRaiders/Prefabs/DummyTarget.prefab";
        private const string DominionPrefabPath = "Assets/LightRaiders/Prefabs/Dominion.prefab";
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

            foreach (WeaponDefinition weapon in WeaponCatalog.All.Where(weapon => !weapon.Overheats))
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
                Health target = SpawnTarget(new Vector3(1.6f, 0f, 0f));
                Load(new ItemStack(weapon.Id, rounds: 1));
                yield return FireUntilEmpty(new Dictionary<int, Shot>());
                Assert.That(Lost(target), Is.EqualTo(weapon.Damage * weapon.Pellets), name + " did other damage.");
                target.Despawn();
            }
        }

        [UnityTest]
        public IEnumerator Reloading_TakesItsTimeAndTheAmmoItNeeds_AndItsOwnerSeesIt()
        {
            yield return Arrange();
            RaidHud hud = CreateHud();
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

        private static readonly ItemId[] HotWeapons = { ItemId.BoltCaster, ItemId.BeamProjector };

        [UnityTest]
        public IEnumerator AChoirTechWeapon_KeepsItsRateAndRange_AndLocksUntilCold_AsItsOwnerSees([ValueSource(nameof(HotWeapons))] ItemId id)
        {
            WeaponDefinition weapon = WeaponCatalog.Get(id);
            yield return Arrange();
            RaidHud hud = CreateHud();
            string name = id == ItemId.BoltCaster ? "Bolt Caster" : "Beam Projector";
            Load(new ItemStack(id));
            yield return ExpectHud(hud, name + ": 0% heat | Swap (X)");

            yield return TurnTo(Aim);
            _raider.Scripted.Intent = new RaiderIntent { AimPoint = Aim, FirePressed = true };
            var shots = new Dictionary<int, Shot>();
            yield return _harness.WaitUntil(() => Watch(shots) >= 0 && _weapon.IsOverheated, "It never overheated.", 15f);
            uint lockedAt = _weapon.LastShotTick;
            yield return _harness.WaitUntil(
                () => Watch(shots) >= 0 && hud.WeaponText.EndsWith("% heat | Overheated, cooling down | Swap (X)"),
                () => "The HUD shows: " + hud.WeaponText);

            // Ticks without the owner's input let it cool for a moment, which can make room for a few more shots.
            Assert.That(shots.Count, Is.InRange(weapon.ShotsToOverheat, weapon.ShotsToOverheat + 3));
            double span = (shots.Count - 1) * _server.TimeManager.TickRate / weapon.ShotsPerSecond;
            Assert.That((double)(lockedAt - shots.Values.Min(shot => shot.SpawnTick)), Is.InRange(span - 1, span + 10), "It missed its rate.");

            // The trigger is still held.
            yield return _harness.WaitUntil(() => Watch(shots) >= 0 && _weapon.LastShotTick != lockedAt, "It never fired again.", 15f);
            double locked = (weapon.CoolSeconds + 1 / weapon.ShotsPerSecond) * _server.TimeManager.TickRate;
            Assert.That((double)(_weapon.LastShotTick - lockedAt), Is.InRange(locked - 1, locked + 10), "It was locked for another time.");
            _raider.Scripted.Intent = new RaiderIntent { AimPoint = Aim };
            yield return _harness.WaitUntil(() => Watch(shots) == 0, "The shots never ended.");

            Assert.That(shots.Values.Max(shot => shot.Degrees), Is.LessThan(0.5f), "It strayed from the aim.");
            Assert.That(
                shots.Values.Max(shot => shot.Distance), Is.InRange(weapon.RangeMeters - 2.5f, weapon.RangeMeters + 0.5f), "It missed its range.");
        }

        [UnityTest]
        public IEnumerator AHotGun_KeepsItsHeat_WhenItIsSwappedOut()
        {
            yield return Arrange();
            Load(new ItemStack(ItemId.BoltCaster), new ItemStack(ItemId.Pistol, rounds: 12));
            yield return TurnTo(Aim);
            _raider.Scripted.Intent = new RaiderIntent { AimPoint = Aim, FirePressed = true };
            yield return _harness.WaitUntil(() => _weapon.IsOverheated, "It never overheated.", 15f);
            ItemStack hot = _weapon.InHand;

            yield return Press(new RaiderIntent { SwapWeapon = true }, () => _weapon.InHand.Id == ItemId.Pistol, "The guns were never swapped.");
            Assert.That(_weapon.Heat, Is.Zero);
            Assert.That(_inventory.Slots[InventorySlots.FirstWeapon], Is.EqualTo(hot));
            yield return _harness.WaitForServerTicks(_server, 5);
            yield return Press(new RaiderIntent { SwapWeapon = true }, () => _weapon.InHand.Id == ItemId.BoltCaster, "The guns were never swapped back.");
            Assert.That(_weapon.IsOverheated, Is.True, "Swapping unlocked it.");
        }

        [UnityTest]
        public IEnumerator TheBoltsBurst_HitsEveryUnitWithinTwoMetersOnce_ButNoRaider_AndNothingBehindCover()
        {
            yield return Arrange(new Vector3(5f, 1f, 1.2f));
            RaiderHandle friend = new RaiderHandle();
            yield return AddNeutralRaider(_server, 2, friend);
            // The bolt strikes the near side of the first one, at x = 4.5. The others' bodies are 0.5 m in radius.
            Health struck = SpawnTarget(new Vector3(5f, 0f, 0f));
            Health near = SpawnTarget(new Vector3(4.5f, 0f, -2f));
            // A second collider on one body must not count twice.
            near.gameObject.AddComponent<SphereCollider>().center = Vector3.up;
            Health far = SpawnTarget(new Vector3(4.5f, 0f, -3.5f));
            Health covered = SpawnTarget(new Vector3(3f, 0f, 1.6f));
            CreateBox("Cover", new Vector3(3.4f, 1f, 0.9f), new Vector3(1.6f, 2f, 0.1f));
            yield return TurnTo(Aim);

            yield return FireOneShot(ItemId.BoltCaster, Aim);

            yield return _harness.WaitUntil(() => Lost(struck) > 0, "The bolt never hit.");
            yield return _harness.WaitForServerTicks(_server, 5);
            Assert.That(Lost(struck), Is.EqualTo(120), "The one it struck.");
            Assert.That(Lost(near), Is.EqualTo(120), "The one beside it.");
            Assert.That(Lost(far), Is.Zero, "The one out of reach.");
            Assert.That(Lost(covered), Is.Zero, "The one behind cover.");
            Assert.That(Lost(friend.ServerHealth), Is.Zero, "The other Raider.");
            Assert.That(Lost(_raider.ServerHealth), Is.Zero, "The shooter.");
        }

        [UnityTest]
        public IEnumerator TheBoltsBurst_ReachesAUnitBesideTheWallItHits()
        {
            yield return Arrange();
            CreateBox("Wall", new Vector3(5f, 1f, 0f), new Vector3(0.5f, 2f, 6f));
            Health near = SpawnTarget(new Vector3(4f, 0f, 1.5f));
            Health behind = SpawnTarget(new Vector3(6f, 0f, 0f));
            yield return TurnTo(Aim);

            yield return FireOneShot(ItemId.BoltCaster, Aim);

            yield return _harness.WaitUntil(() => Lost(near) > 0, "The burst never reached it.");
            Assert.That(Lost(near), Is.EqualTo(120));
            Assert.That(Lost(behind), Is.Zero, "It went through the wall.");
        }

        [UnityTest]
        public IEnumerator TheBeam_StopsAtCover()
        {
            yield return Arrange();
            GameObject wall = CreateBox("Wall", new Vector3(4f, 1f, 0f), new Vector3(0.1f, 2f, 4f));
            Health target = SpawnTarget(new Vector3(6f, 0f, 0f));
            Load(new ItemStack(ItemId.BeamProjector));
            yield return TurnTo(Aim);

            _raider.Scripted.Intent = new RaiderIntent { AimPoint = Aim, FirePressed = true };
            yield return _harness.WaitForServerTicks(_server, 45);
            Assert.That(_weapon.Heat, Is.GreaterThan(0.2f), "The beam never fired.");
            Assert.That(Lost(target), Is.Zero);

            wall.SetActive(false);
            Physics.SyncTransforms();
            yield return _harness.WaitUntil(() => Lost(target) > 0, "The beam reaches nothing even without the wall.");
            Assert.That(Lost(target) % 20, Is.Zero);
        }

        [UnityTest]
        public IEnumerator TheBeam_MeetsPlateFromTheSide_AndTheSpineFromBehind()
        {
            yield return Arrange();
            // A new Dominion faces up-screen, and turns too slowly to matter here.
            yield return TurnTo(Aim);
            Health fromItsSide = Spawn(_server, DominionPrefabPath, new Vector3(4f, 0f, 0f)).GetComponent<Health>();
            yield return FireOneShot(ItemId.BeamProjector, Aim);
            yield return _harness.WaitUntil(() => Lost(fromItsSide) > 0, "The beam never hit.");
            Assert.That(Lost(fromItsSide), Is.EqualTo(4));
            fromItsSide.Despawn();

            Vector3 upScreen = new Vector3(0f, 0f, 30f);
            yield return TurnTo(upScreen);
            Health fromBehind = Spawn(_server, DominionPrefabPath, new Vector3(0f, 0f, 4f)).GetComponent<Health>();
            yield return FireOneShot(ItemId.BeamProjector, upScreen);
            yield return _harness.WaitUntil(() => Lost(fromBehind) > 0, "The beam never hit.");
            Assert.That(Lost(fromBehind), Is.EqualTo(40));
        }

        /// <summary>The traffic is in the log, for whoever tunes the beam.</summary>
        [UnityTest]
        public IEnumerator ThreeBeams_MakeAtMost36ProjectilesASecond_AndReachEveryClient()
        {
            const int raiders = 3;
            yield return Arrange(new Vector3(0f, 1f, 5f), new Vector3(0f, 1f, 10f));
            var all = new List<RaiderHandle> { _raider };
            while (all.Count < raiders)
            {
                RaiderHandle next = new RaiderHandle();
                yield return AddNeutralRaider(_server, all.Count + 1, next);
                all.Add(next);
            }

            long bytes = 0;
            _raider.Client.TransportManager.Transport.OnClientReceivedData += received => bytes += received.Data.Count;
            uint ticks = _server.TimeManager.TickRate * 2u;
            uint idleFrom = _server.TimeManager.Tick;
            yield return _harness.WaitForServerTicks(_server, ticks);
            double idleBytes = bytes / Seconds(idleFrom);

            foreach (RaiderHandle raider in all)
            {
                raider.Server.GetComponent<RaiderInventory>().ServerLoad(Armed(new ItemStack(ItemId.BeamProjector)));
                raider.Scripted.Intent = new RaiderIntent { AimPoint = raider.Server.transform.position + Vector3.right * 30f, FirePressed = true };
            }

            yield return _harness.WaitUntil(
                () => all.All(raider => raider.Server.GetComponent<RaiderWeapon>().LastShotTick != 0), "A Raider never fired.");
            var shots = new Dictionary<int, Shot>();
            Watch(shots);
            int before = shots.Count;
            bytes = 0;
            uint from = _server.TimeManager.Tick;
            int mostInFlight = 0;
            int mostSeen = 0;
            yield return _harness.WaitUntil(
                () =>
                {
                    mostInFlight = Mathf.Max(mostInFlight, Watch(shots));
                    mostSeen = Mathf.Max(mostSeen, NetworkSessionHarness.CountProjectiles(_raider.Client.ClientManager.Objects.Spawned));
                    return _server.TimeManager.Tick - from >= ticks;
                },
                "Server ticks never advanced.");

            double perSecond = (shots.Count - before) / Seconds(from);
            Debug.Log(
                $"{raiders} beams: {perSecond:0.0} projectiles a second, {mostInFlight} in flight at most, "
                + $"{bytes / Seconds(from) / 1024:0.0} KB/s to each client against {idleBytes / 1024:0.0} KB/s idle.");
            // One more for each Raider, whose first shot can fall just inside the window.
            Assert.That(perSecond, Is.InRange(30, 36 + raiders / Seconds(from)));
            Assert.That(mostInFlight, Is.LessThanOrEqualTo(36 + raiders));
            Assert.That(mostSeen, Is.GreaterThan(24), "A client sees only part of the beams.");
        }

        private double Seconds(uint sinceTick) => (_server.TimeManager.Tick - sinceTick) * _server.TimeManager.TickDelta;

        private sealed class Shot
        {
            public uint SpawnTick;
            /// <summary>From the aim.</summary>
            public float Degrees;
            /// <summary>From the muzzle, as far as it was seen.</summary>
            public float Distance;
        }

        private IEnumerator Arrange(params Vector3[] otherRaiders)
        {
            _server = StartServer(otherRaiders.Prepend(new Vector3(0f, 1f, 0f)).ToArray());
            _raider = new RaiderHandle();
            yield return AddNeutralRaider(_server, 1, _raider);
            _inventory = _raider.Server.GetComponent<RaiderInventory>();
            _weapon = _raider.Server.GetComponent<RaiderWeapon>();
            _use = _raider.Server.GetComponent<RaiderItemUse>();
        }

        private void Load(ItemStack gun, ItemStack second = default, params ItemStack[] carried)
        {
            _inventory.ServerLoad(Armed(gun, second, carried));
        }

        private static ItemStack[] Armed(ItemStack gun, ItemStack second = default, params ItemStack[] carried)
        {
            ItemStack[] slots = NetworkSessionHarness.Carrying(carried);
            slots[InventorySlots.FirstWeapon] = gun;
            slots[InventorySlots.FirstWeapon + 1] = second;
            return slots;
        }

        private RaidHud CreateHud()
        {
            RaidHud hud = new GameObject("RaidHud").AddComponent<RaidHud>();
            _sceneObjects.Add(hud.gameObject);
            hud.SetNetworkManager(_raider.Client);
            return hud;
        }

        private Health SpawnTarget(Vector3 position) => Spawn(_server, DummyTargetPrefabPath, position).GetComponent<Health>();

        private static int Lost(Health health) => health.MaxShield - health.Shield + health.MaxHealth - health.CurrentHealth;

        /// <summary>A shot follows the facing of its tick, so turn before firing.</summary>
        private IEnumerator TurnTo(Vector3 aim)
        {
            _raider.Scripted.Intent = new RaiderIntent { AimPoint = aim };
            yield return _harness.WaitForServerTicks(_server, 10);
        }

        /// <summary>Turn first. Fires a gun that one more shot overheats, so that a trigger held too long fires no second one.</summary>
        private IEnumerator FireOneShot(ItemId id, Vector3 aim)
        {
            float level = WeaponHeat.Full - WeaponHeat.Full / WeaponCatalog.Get(id).ShotsToOverheat;
            // Hot as of a second from now, so that it does not cool before the shot.
            Load(new ItemStack(id, heat: new WeaponHeat(level, _server.TimeManager.Tick + _server.TimeManager.TickRate)));
            uint before = _weapon.LastShotTick;
            _raider.Scripted.Intent = new RaiderIntent { AimPoint = aim, FirePressed = true };
            yield return _harness.WaitUntil(() => _weapon.LastShotTick != before, "The Raider never fired.");
            _raider.Scripted.Intent = new RaiderIntent { AimPoint = aim };
        }

        /// <summary>Holds the trigger until well after the last round, and watches every projectile to its end.</summary>
        private IEnumerator FireUntilEmpty(Dictionary<int, Shot> shots)
        {
            yield return TurnTo(Aim);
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
