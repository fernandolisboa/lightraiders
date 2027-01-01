using System.Collections;
using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Object;
using LightRaiders.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LightRaiders.Tests
{
    /// <summary>
    /// PlayMode tests for Shield Cells (#53) and healing (#87). Client A uses items;
    /// client B observes. Damage is applied on the server directly, as in
    /// HatchTests; the use itself only ever starts from a scripted intent.
    /// </summary>
    [TestFixture]
    public class RaiderItemUseTests
    {
        /* Past the Shield and 20 into Health, so a refill that also healed shows. */
        private const int Wound = Health.DefaultMaxShield + 20;
        private const int WoundedHealth = Health.DefaultMaxHealth - 20;
        private const int StartingCells = 4;

        private NetworkSessionHarness _harness;
        private List<GameObject> _sceneObjects;
        private Transform[] _spawns;

        private NetworkManager _server;
        private NetworkObject _ownedA;
        private NetworkObject _serverA;
        private NetworkObject _viewOnB;
        private ScriptedRaiderIntentProvider _scripted;
        private Health _health;
        private RaiderInventory _inventory;
        private RaiderItemUse _use;

        private int Cells => _inventory.CountOf(ItemId.ShieldCell);

        [SetUp]
        public void SetUp()
        {
            _harness = new NetworkSessionHarness();
            _sceneObjects = new List<GameObject>();

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "TestFloor";
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(60f, 1f, 60f);
            _sceneObjects.Add(floor);

            GameObject spawnA = new GameObject("TestSpawnA");
            spawnA.transform.position = new Vector3(10f, 1f, 10f);
            GameObject spawnB = new GameObject("TestSpawnB");
            spawnB.transform.position = new Vector3(-10f, 1f, -10f);
            _sceneObjects.Add(spawnA);
            _sceneObjects.Add(spawnB);
            _spawns = new[] { spawnA.transform, spawnB.transform };
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return _harness.Teardown();
            foreach (GameObject sceneObject in _sceneObjects)
            {
                if (sceneObject != null)
                    Object.Destroy(sceneObject);
            }

            _sceneObjects.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator CompletedUse_RefillsShieldOnly_ConsumesOneCell_AndIsObserved()
        {
            yield return Arrange();
            Assert.That(Cells, Is.EqualTo(StartingCells), "A Raider must insert with four cells.");

            _health.ApplyDamageOnServer(Wound);
            uint pressedAt = _server.TimeManager.Tick;
            yield return Press();
            yield return _harness.WaitUntil(() => !_use.IsUsing, "The use never completed.");

            Assert.That(_server.TimeManager.Tick - pressedAt, Is.GreaterThanOrEqualTo(UseTicks(ItemId.ShieldCell)), "The use completed early.");
            Assert.That(_health.Shield, Is.EqualTo(Health.DefaultMaxShield), "The Shield was not refilled.");
            Assert.That(_health.CurrentHealth, Is.EqualTo(WoundedHealth), "A Shield Cell changed Health.");
            Assert.That(Cells, Is.EqualTo(StartingCells - 1), "A completed use must consume exactly one cell.");

            Health onB = _viewOnB.GetComponent<Health>();
            yield return _harness.WaitUntil(() => onB.Shield == Health.DefaultMaxShield, "The other client never saw the refilled Shield.");
            yield return _harness.WaitUntil(
                () => _ownedA.GetComponent<RaiderInventory>().CountOf(ItemId.ShieldCell) == StartingCells - 1,
                "The count never replicated to the owner.");
        }

        [UnityTest]
        public IEnumerator Use_DoesNotStart_WithAFullShieldOrNoCells()
        {
            yield return Arrange();

            yield return HoldAndExpectNoUse("A use started with a full Shield.");
            Assert.That(Cells, Is.EqualTo(StartingCells));

            Carry();
            _health.ApplyDamageOnServer(10);
            yield return HoldAndExpectNoUse("A use started with no cells.");
            Assert.That(_health.Shield, Is.EqualTo(Health.DefaultMaxShield - 10));

            // Positive control: the same press works once there is a cell.
            _inventory.ServerAdd(new ItemStack(ItemId.ShieldCell));
            yield return Press();
        }

        [UnityTest]
        public IEnumerator HeldControl_StartsOnlyOneUse()
        {
            yield return Arrange();
            _health.ApplyDamageOnServer(10);

            _scripted.Intent = new RaiderIntent { UseShieldCell = true };
            yield return _harness.WaitUntil(() => _use.IsUsing, "The press never started a use.");
            yield return _harness.WaitUntil(() => !_use.IsUsing, "The use never completed.");

            _health.ApplyDamageOnServer(10);
            yield return _harness.WaitForServerTicks(_server, 20);
            Assert.That(_use.IsUsing, Is.False, "A still-held control started a second use.");
            Assert.That(Cells, Is.EqualTo(StartingCells - 1));
        }

        [UnityTest]
        public IEnumerator DuringAUse_FiringDoesNothing_MovementWorks_AndDamageDoesNotCancel()
        {
            yield return Arrange();
            _health.ApplyDamageOnServer(10);
            yield return Press();

            Vector3 start = _serverA.transform.position;
            _scripted.Intent = new RaiderIntent
            {
                Move = Vector2.right,
                AimPoint = start + Vector3.right * 100f,
                FirePressed = true,
            };
            yield return _harness.WaitForServerTicks(_server, 15);
            Assert.That(_use.IsUsing, "The use ended before the checks ran.");
            Assert.That(NetworkSessionHarness.CountProjectiles(_server.ServerManager.Objects.Spawned), Is.Zero, "A Raider fired while using a Shield Cell.");
            Assert.That(_serverA.transform.position.x, Is.GreaterThan(start.x + 0.5f), "The Raider could not walk during a use.");

            _health.ApplyDamageOnServer(5);
            Assert.That(_use.IsUsing, "Damage cancelled the use.");

            // Positive control: the same held fire shoots once the use is over.
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.CountProjectiles(_server.ServerManager.Objects.Spawned) > 0,
                "Firing never resumed after the use.");
            Assert.That(_use.IsUsing, Is.False);
            Assert.That(_health.Shield, Is.EqualTo(Health.DefaultMaxShield));
        }

        [UnityTest]
        public IEnumerator DyingMidUse_ConsumesNothing_AndTheNextRaiderIsIdle()
        {
            yield return Arrange();
            Carry(new ItemStack(ItemId.ShieldCell, 2));
            _health.ApplyDamageOnServer(10);
            yield return Press();

            int deadId = _serverA.ObjectId;
            _health.ApplyDamageOnServer(Health.DefaultMaxShield + Health.DefaultMaxHealth);
            _scripted.Intent = new RaiderIntent();
            NetworkObject bag = NetworkSessionHarness.FindLootBag(_server.ServerManager.Objects.Spawned);
            Assert.That(bag.GetComponent<LootHolder>().Slots, Is.EqualTo(new[] { new ItemStack(ItemId.ShieldTier1), new ItemStack(ItemId.ShieldCell, 2) }));

            NetworkManager clientA = _ownedA.NetworkManager;
            yield return _harness.WaitUntil(
                () =>
                {
                    NetworkObject owned = NetworkSessionHarness.FindOwnedRaider(clientA);
                    return owned != null && owned.ObjectId != deadId
                        && owned.GetComponent<RaiderInventory>().CountOf(ItemId.ShieldCell) == 1
                        && !owned.GetComponent<RaiderItemUse>().IsUsing;
                },
                "The respawned Raider never showed the one idle cell of the free kit.",
                15f);
        }

        [UnityTest]
        public IEnumerator Healing_TakesItsTime_RestoresHealthOnly_AndConsumesTheItemAtTheEnd()
        {
            yield return Arrange();
            Carry(new ItemStack(ItemId.Bandage, 2));
            _health.ApplyDamageOnServer(Health.DefaultMaxShield + 50);

            uint pressedAt = _server.TimeManager.Tick;
            yield return PressHeal();
            Assert.That(_use.Item, Is.EqualTo(ItemId.Bandage));
            Assert.That(_inventory.CountOf(ItemId.Bandage), Is.EqualTo(2), "The Bandage was consumed at the start.");
            yield return _harness.WaitUntil(() => _ownedA.GetComponent<RaiderItemUse>().Item == ItemId.Bandage, "The owner never saw the use.");
            Assert.That(_viewOnB.GetComponent<RaiderItemUse>().IsUsing, Is.False, "Another client learned what the Raider uses.");

            yield return _harness.WaitUntil(() => !_use.IsUsing, "The use never completed.");
            Assert.That(_server.TimeManager.Tick - pressedAt, Is.GreaterThanOrEqualTo(UseTicks(ItemId.Bandage)), "The use completed early.");
            Assert.That(_health.CurrentHealth, Is.EqualTo(Health.DefaultMaxHealth - 50 + 30));
            Assert.That(_health.Shield, Is.EqualTo(0), "Healing changed the Shield.");
            Assert.That(_inventory.CountOf(ItemId.Bandage), Is.EqualTo(1));

            yield return _harness.WaitUntil(
                () => _viewOnB.GetComponent<Health>().CurrentHealth == _health.CurrentHealth, "The other client never saw the healed Health.");
        }

        [UnityTest]
        public IEnumerator Healing_NeverPassesTheMaximum()
        {
            yield return Arrange();
            Carry(new ItemStack(ItemId.Bandage));
            _health.ApplyDamageOnServer(Health.DefaultMaxShield + 10);

            yield return PressHeal();
            yield return _harness.WaitUntil(() => !_use.IsUsing, "The use never completed.");

            Assert.That(_health.CurrentHealth, Is.EqualTo(Health.DefaultMaxHealth));
            Assert.That(_inventory.CountOf(ItemId.Bandage), Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator Healing_DoesNotStart_AtFullHealth_WithNothingToUse_OrDuringAnotherUse()
        {
            yield return Arrange();
            _health.ApplyDamageOnServer(10);
            yield return HoldAndExpectNoUse("Healing started at full Health.", new RaiderIntent { Heal = true });

            Carry(new ItemStack(ItemId.ShieldCell));
            _health.ApplyDamageOnServer(Wound);
            yield return HoldAndExpectNoUse("Healing started with nothing to heal with.", new RaiderIntent { Heal = true });

            _inventory.ServerAdd(new ItemStack(ItemId.Medkit));
            yield return Press();
            _scripted.Intent = new RaiderIntent { Heal = true };
            yield return _harness.WaitForServerTicks(_server, 10);
            Assert.That(_use.Item, Is.EqualTo(ItemId.ShieldCell), "Healing replaced a running use.");

            // Positive control: a new press works once the hands are free, and it takes what is held.
            yield return _harness.WaitUntil(() => !_use.IsUsing, "The Shield Cell never completed.");
            _scripted.Intent = new RaiderIntent();
            yield return _harness.WaitForServerTicks(_server, 5);
            yield return PressHeal();
            Assert.That(_use.Item, Is.EqualTo(ItemId.Medkit));
        }

        private IEnumerator Arrange()
        {
            _server = _harness.CreateNetworkManager(withSpawner: true, spawns: _spawns);
            _server.ServerManager.StartConnection();
            yield return _harness.WaitUntil(() => _server.ServerManager.Started, "Server did not start.");

            NetworkManager clientA = _harness.CreateNetworkManager(withSpawner: false);
            clientA.ClientManager.StartConnection();
            yield return _harness.WaitUntil(() => NetworkSessionHarness.FindOwnedRaider(clientA) != null, "Client A never saw its Raider.");
            _ownedA = NetworkSessionHarness.FindOwnedRaider(clientA);
            int id = _ownedA.ObjectId;

            NetworkManager clientB = _harness.CreateNetworkManager(withSpawner: false);
            clientB.ClientManager.StartConnection();
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.FindOwnedRaider(clientB) != null
                    && NetworkSessionHarness.FindOnView(clientB.ClientManager.Objects.Spawned, id) != null,
                "Client B never saw both Raiders.");
            _viewOnB = NetworkSessionHarness.FindOnView(clientB.ClientManager.Objects.Spawned, id);

            _serverA = NetworkSessionHarness.FindOnView(_server.ServerManager.Objects.Spawned, id);
            _health = _serverA.GetComponent<Health>();
            _inventory = _serverA.GetComponent<RaiderInventory>();
            _use = _serverA.GetComponent<RaiderItemUse>();
            Assert.IsNotNull(_use, "Raider prefab has no RaiderItemUse - run GenerateAll first.");

            _scripted = new ScriptedRaiderIntentProvider();
            _ownedA.GetComponent<RaiderMovement>().SetIntentProvider(_scripted);
            NetworkSessionHarness.FindOwnedRaider(clientB).GetComponent<RaiderMovement>().SetIntentProvider(new ScriptedRaiderIntentProvider());
            yield return _harness.SettleServerRaider(_serverA);
        }

        private void Carry(params ItemStack[] carried) => _inventory.ServerLoad(NetworkSessionHarness.Carrying(carried));

        private uint UseTicks(ItemId item) => ItemCatalog.Get(item).UseTicks(_server.TimeManager.TickRate);

        private IEnumerator Press() => Press(new RaiderIntent { UseShieldCell = true });

        private IEnumerator PressHeal() => Press(new RaiderIntent { Heal = true });

        /// <summary>Holds the control until the server starts a use, then releases it.</summary>
        private IEnumerator Press(RaiderIntent intent)
        {
            _scripted.Intent = intent;
            yield return _harness.WaitUntil(() => _use.IsUsing, "The press never started a use.");
            _scripted.Intent = new RaiderIntent();
        }

        private IEnumerator HoldAndExpectNoUse(string message) => HoldAndExpectNoUse(message, new RaiderIntent { UseShieldCell = true });

        private IEnumerator HoldAndExpectNoUse(string message, RaiderIntent intent)
        {
            _scripted.Intent = intent;
            yield return _harness.WaitForServerTicks(_server, 20);
            Assert.That(_use.IsUsing, Is.False, message);
            _scripted.Intent = new RaiderIntent();
            yield return _harness.WaitForServerTicks(_server, 5);
        }
    }
}
