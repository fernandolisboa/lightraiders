using System.Collections;
using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Object;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LightRaiders.Tests
{
    /// <summary>
    /// PlayMode tests for the Shield Cell placeholder (#53). Client A uses cells;
    /// client B observes. Damage is applied on the server directly, as in
    /// HatchTests; the use itself only ever starts from a scripted intent.
    /// </summary>
    [TestFixture]
    public class ShieldCellTests
    {
        /* Past the Shield and 20 into Health, so a refill that also healed shows. */
        private const int Wound = Health.DefaultMaxShield + 20;
        private const int WoundedHealth = Health.DefaultMaxHealth - 20;

        private NetworkSessionHarness _harness;
        private List<GameObject> _sceneObjects;
        private Transform[] _spawns;

        private NetworkManager _server;
        private NetworkObject _ownedA;
        private NetworkObject _serverA;
        private NetworkObject _viewOnB;
        private ScriptedRaiderIntentProvider _scripted;
        private Health _health;
        private ShieldCells _cells;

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
            Assert.That(_cells.Count, Is.EqualTo(ShieldCells.StartingCells), "A Raider must insert with four cells.");

            _health.ApplyDamageOnServer(Wound);
            uint pressedAt = _server.TimeManager.Tick;
            yield return Press();
            yield return _harness.WaitUntil(() => !_cells.IsUsing, "The use never completed.");

            Assert.That(_server.TimeManager.Tick - pressedAt, Is.GreaterThanOrEqualTo(ShieldCells.UseTicks(_server.TimeManager)), "The use completed early.");
            Assert.That(_health.Shield, Is.EqualTo(Health.DefaultMaxShield), "The Shield was not refilled.");
            Assert.That(_health.CurrentHealth, Is.EqualTo(WoundedHealth), "A Shield Cell changed Health.");
            Assert.That(_cells.Count, Is.EqualTo(ShieldCells.StartingCells - 1), "A completed use must consume exactly one cell.");

            Health onB = _viewOnB.GetComponent<Health>();
            yield return _harness.WaitUntil(() => onB.Shield == Health.DefaultMaxShield, "The other client never saw the refilled Shield.");
            yield return _harness.WaitUntil(
                () => _ownedA.GetComponent<ShieldCells>().Count == ShieldCells.StartingCells - 1,
                "The count never replicated to the owner.");
        }

        [UnityTest]
        public IEnumerator Use_DoesNotStart_WithAFullShieldOrNoCells()
        {
            yield return Arrange();

            yield return HoldAndExpectNoUse("A use started with a full Shield.");
            Assert.That(_cells.Count, Is.EqualTo(ShieldCells.StartingCells));

            _cells.ServerSetCount(0);
            _health.ApplyDamageOnServer(10);
            yield return HoldAndExpectNoUse("A use started with no cells.");
            Assert.That(_health.Shield, Is.EqualTo(Health.DefaultMaxShield - 10));

            // Positive control: the same press works once there is a cell.
            _cells.ServerSetCount(1);
            yield return Press();
        }

        [UnityTest]
        public IEnumerator HeldControl_StartsOnlyOneUse()
        {
            yield return Arrange();
            _health.ApplyDamageOnServer(10);

            _scripted.Intent = new RaiderIntent { UseShieldCell = true };
            yield return _harness.WaitUntil(() => _cells.IsUsing, "The press never started a use.");
            yield return _harness.WaitUntil(() => !_cells.IsUsing, "The use never completed.");

            _health.ApplyDamageOnServer(10);
            yield return _harness.WaitForServerTicks(_server, 20);
            Assert.That(_cells.IsUsing, Is.False, "A still-held control started a second use.");
            Assert.That(_cells.Count, Is.EqualTo(ShieldCells.StartingCells - 1));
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
            Assert.That(_cells.IsUsing, "The use ended before the checks ran.");
            Assert.That(NetworkSessionHarness.CountProjectiles(_server.ServerManager.Objects.Spawned), Is.Zero, "A Raider fired while using a Shield Cell.");
            Assert.That(_serverA.transform.position.x, Is.GreaterThan(start.x + 0.5f), "The Raider could not walk during a use.");

            _health.ApplyDamageOnServer(5);
            Assert.That(_cells.IsUsing, "Damage cancelled the use.");

            // Positive control: the same held fire shoots once the use is over.
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.CountProjectiles(_server.ServerManager.Objects.Spawned) > 0,
                "Firing never resumed after the use.");
            Assert.That(_cells.IsUsing, Is.False);
            Assert.That(_health.Shield, Is.EqualTo(Health.DefaultMaxShield));
        }

        [UnityTest]
        public IEnumerator DyingMidUse_LeavesTheRespawnedRaiderWithFourCells()
        {
            yield return Arrange();
            _cells.ServerSetCount(2);
            _health.ApplyDamageOnServer(10);
            yield return Press();

            int deadId = _serverA.ObjectId;
            _health.ApplyDamageOnServer(Health.DefaultMaxShield + Health.DefaultMaxHealth);
            _scripted.Intent = new RaiderIntent();

            NetworkManager clientA = _ownedA.NetworkManager;
            yield return _harness.WaitUntil(
                () =>
                {
                    NetworkObject owned = NetworkSessionHarness.FindOwnedRaider(clientA);
                    return owned != null && owned.ObjectId != deadId
                        && owned.GetComponent<ShieldCells>().Count == ShieldCells.StartingCells
                        && !owned.GetComponent<ShieldCells>().IsUsing;
                },
                "The respawned Raider never showed four idle cells.",
                15f);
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
            _cells = _serverA.GetComponent<ShieldCells>();
            Assert.IsNotNull(_cells, "Raider prefab has no ShieldCells - run GenerateAll first.");

            _scripted = new ScriptedRaiderIntentProvider();
            _ownedA.GetComponent<RaiderMovement>().SetIntentProvider(_scripted);
            NetworkSessionHarness.FindOwnedRaider(clientB).GetComponent<RaiderMovement>().SetIntentProvider(new ScriptedRaiderIntentProvider());
            yield return _harness.SettleServerRaider(_serverA);
        }

        /// <summary>Holds the control until the server starts a use, then releases it.</summary>
        private IEnumerator Press()
        {
            _scripted.Intent = new RaiderIntent { UseShieldCell = true };
            yield return _harness.WaitUntil(() => _cells.IsUsing, "The press never started a use.");
            _scripted.Intent = new RaiderIntent();
        }

        private IEnumerator HoldAndExpectNoUse(string message)
        {
            _scripted.Intent = new RaiderIntent { UseShieldCell = true };
            yield return _harness.WaitForServerTicks(_server, 20);
            Assert.That(_cells.IsUsing, Is.False, message);
            _scripted.Intent = new RaiderIntent();
            yield return _harness.WaitForServerTicks(_server, 5);
        }
    }
}
