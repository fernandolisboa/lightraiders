using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Managing;
using FishNet.Object;
using LightRaiders.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace LightRaiders.Tests
{
    /// <summary>
    /// PlayMode tests for Choir Remnants (#64). Who drops one and who collects it is decided and tested in the
    /// core (RemnantRulesTests); these cover the drop, the Layer, the inventory and the extraction notice.
    /// </summary>
    [TestFixture]
    public class ChoirRemnantTests
    {
        private const string PowerPrefabPath = "Assets/LightRaiders/Prefabs/Power.prefab";
        private const string ThronePrefabPath = "Assets/LightRaiders/Prefabs/Throne.prefab";
        private const string RemnantPrefabPath = "Assets/LightRaiders/Prefabs/ChoirRemnant.prefab";
        private const int OtherLayer = 5;

        private NetworkSessionHarness _harness;
        private List<GameObject> _sceneObjects;

        [SetUp]
        public void SetUp()
        {
            _harness = new NetworkSessionHarness();
            _sceneObjects = new List<GameObject>();
            // Top of the floor sits at y=0.
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(80f, 1f, 80f);
            _sceneObjects.Add(floor);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return _harness.Teardown();
            foreach (GameObject sceneObject in _sceneObjects)
                Object.Destroy(sceneObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AKilledPower_LeavesARemnant_InItsLayer_WhereItDied()
        {
            NetworkManager server = StartServer(new Vector3(20f, 1f, 20f));
            Player player = new Player();
            yield return AddPlayer(server, 1, player);

            Vector3 position = new Vector3(3f, 0f, -2f);
            NetworkObject power = Spawn(server, PowerPrefabPath, position, OtherLayer);
            power.GetComponent<Health>().ApplyDamageOnServer(power.GetComponent<Health>().MaxHealth);

            ChoirRemnant remnant = Remnants(server.ServerManager.Objects.Spawned).Single();
            Assert.That(remnant.Item, Is.EqualTo(ItemId.PowerRemnant));
            Assert.That(LayerMember.ServerLayerOf(remnant), Is.EqualTo(OtherLayer));
            Assert.That(NetworkSessionHarness.PlanarDistance(remnant.transform.position, position), Is.LessThan(0.01f));
            yield return _harness.WaitForServerTicks(server, 10);
            Assert.That(Remnants(player.Client.ClientManager.Objects.Spawned), Is.Empty, "Seen from another Layer.");

            server.GetComponent<LayerService>().ServerMove(player.Server, OtherLayer);
            yield return _harness.WaitUntil(
                () => Remnants(player.Client.ClientManager.Objects.Spawned).Count == 1, "Never seen from its own Layer.");
        }

        [UnityTest]
        public IEnumerator WalkingOverARemnant_AddsOne_AndRemovesItForEveryone()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f), new Vector3(-20f, 1f, -20f));
            Player walker = new Player();
            yield return AddPlayer(server, 1, walker);
            Player observer = new Player();
            yield return AddPlayer(server, 2, observer);

            SpawnRemnant(server, new Vector3(3f, 0f, 0f), LayerMember.Surface, ItemId.HeraldRemnant);
            yield return _harness.WaitUntil(
                () => Remnants(observer.Client.ClientManager.Objects.Spawned).Count == 1, "The Remnant never replicated.");
            Assert.That(walker.Remnants, Is.EqualTo(0));

            walker.Scripted.Intent = new RaiderIntent { Move = new Vector2(1f, 0f), AimPoint = new Vector3(30f, 0f, 0f) };

            yield return _harness.WaitUntil(
                () => walker.Owned.GetComponent<RaiderInventory>().CountOf(ItemId.HeraldRemnant) == 1, "The item never reached its owner.");
            yield return _harness.WaitUntil(
                () => Remnants(observer.Client.ClientManager.Objects.Spawned).Count == 0
                    && Remnants(walker.Client.ClientManager.Objects.Spawned).Count == 0,
                "The Remnant stayed on a client.");
            Assert.That(walker.Remnants, Is.EqualTo(1));
            Assert.That(observer.Remnants, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator TwoRaidersOnTheSameTick_GetOneBetweenThem()
        {
            NetworkManager server = StartServer(new Vector3(-0.6f, 1f, 0f), new Vector3(0.6f, 1f, 0f));
            Player first = new Player();
            yield return AddPlayer(server, 1, first);
            Player second = new Player();
            yield return AddPlayer(server, 2, second);

            SpawnRemnant(server, Vector3.zero, LayerMember.Surface);
            yield return _harness.WaitUntil(
                () => Remnants(server.ServerManager.Objects.Spawned).Count == 0, "Nobody collected it.");
            yield return _harness.WaitForServerTicks(server, 5);

            Assert.That(first.Remnants + second.Remnants, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ARaiderInAnotherLayer_DoesNotCollectIt()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            Player player = new Player();
            yield return AddPlayer(server, 1, player);

            SpawnRemnant(server, Vector3.zero, OtherLayer);
            yield return _harness.WaitForServerTicks(server, 10);
            Assert.That(player.Remnants, Is.EqualTo(0));

            // Positive control: the Layer was the only thing in the way.
            server.GetComponent<LayerService>().ServerMove(player.Server, OtherLayer);
            yield return _harness.WaitUntil(() => player.Remnants == 1, "Never collected in its own Layer.");
        }

        [UnityTest]
        public IEnumerator WithNoRoom_ItStaysOnTheGround_UntilSomeoneHasRoom()
        {
            NetworkManager server = StartServer(new Vector3(-0.5f, 1f, 0f), new Vector3(0.7f, 1f, 0f));
            Player nearest = new Player();
            yield return AddPlayer(server, 1, nearest);
            Player other = new Player();
            yield return AddPlayer(server, 2, other);
            ItemStack[] full = NetworkSessionHarness.Carrying(
                Enumerable.Repeat(new ItemStack(ItemId.GoldRing), InventorySlots.BaseCarried).ToArray());
            nearest.Inventory.ServerLoad(full);
            other.Inventory.ServerLoad(full);

            SpawnRemnant(server, Vector3.zero, LayerMember.Surface);
            yield return _harness.WaitForServerTicks(server, 10);
            Assert.That(Remnants(server.ServerManager.Objects.Spawned).Count, Is.EqualTo(1), "It vanished.");
            Assert.That(nearest.Inventory.Slots, Is.EqualTo(full));

            other.Inventory.ServerLoad(NetworkSessionHarness.Carrying());
            yield return _harness.WaitUntil(() => other.Remnants == 1, "A Raider without room kept it from another.");
            Assert.That(Remnants(server.ServerManager.Objects.Spawned), Is.Empty);
            Assert.That(nearest.Inventory.Slots, Is.EqualTo(full));
        }

        [UnityTest]
        public IEnumerator TheCount_IsShownOnExtraction()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            Player player = new Player();
            yield return AddPlayer(server, 1, player);
            GameObject screen = new GameObject("TestExtractionClient");
            _sceneObjects.Add(screen);
            ExtractionClient extraction = screen.AddComponent<ExtractionClient>();
            extraction.SetNetworkManager(player.Client);
            player.Inventory.ServerAdd(new ItemStack(ItemId.PowerRemnant));
            player.Inventory.ServerAdd(new ItemStack(ItemId.ThroneRemnant));

            ExtractionService.Of(server).ServerExtract(player.Server, ExtractionRoute.Exfil);

            yield return _harness.WaitUntil(() => extraction.IsExtracted, "No Extracted notice.");
            Assert.That(extraction.LastRemnants, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator TheCount_IsLostOnDeath()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            Player player = new Player();
            yield return AddPlayer(server, 1, player);
            player.Inventory.ServerAdd(new ItemStack(ItemId.PowerRemnant));
            int deadId = player.Server.ObjectId;

            Health health = player.Server.GetComponent<Health>();
            health.ApplyDamageOnServer(health.MaxShield + health.MaxHealth);

            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.FindRaider(server.ServerManager.Objects.Spawned) is NetworkObject fresh
                    && fresh.ObjectId != deadId,
                "The Raider never respawned.", 15f);
            Assert.That(NetworkSessionHarness.FindRaider(server.ServerManager.Objects.Spawned).GetComponent<RaiderInventory>().CountOf(LootFamily.ChoirRemnants), Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator AKilledThrone_LeavesItsRelic_WhichIsCollected_AndLostOnDeath()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            Player player = new Player();
            yield return AddPlayer(server, 1, player);
            int deadId = player.Server.ObjectId;

            NetworkObject throne = Spawn(server, ThronePrefabPath, Vector3.zero, LayerMember.Surface);
            Health corpse = throne.GetComponent<Health>();
            corpse.ApplyDamageOnServer(corpse.MaxShield + corpse.MaxHealth);
            yield return _harness.WaitUntil(
                () => player.Inventory.CountOf(ItemId.SilenceRelic) == 1, "The Relic was never collected.");

            Health health = player.Server.GetComponent<Health>();
            health.ApplyDamageOnServer(health.MaxShield + health.MaxHealth);
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.FindRaider(server.ServerManager.Objects.Spawned) is NetworkObject fresh
                    && fresh.ObjectId != deadId,
                "The Raider never respawned.", 15f);
            Assert.That(NetworkSessionHarness.FindRaider(server.ServerManager.Objects.Spawned).GetComponent<RaiderInventory>().CountOf(LootFamily.Relics), Is.EqualTo(0));
            Assert.That(RaiderInventory.WornRelicOf(NetworkSessionHarness.FindRaider(server.ServerManager.Objects.Spawned)), Is.EqualTo(ItemId.None));
        }

        // ----- helpers -----

        private sealed class Player
        {
            public NetworkManager Client;
            public NetworkObject Owned;
            public NetworkObject Server;
            public RaiderInventory Inventory;     // the server's truth
            public int Remnants => Inventory.CountOf(LootFamily.ChoirRemnants);
            public ScriptedRaiderIntentProvider Scripted;
        }

        private NetworkManager StartServer(params Vector3[] spawnPositions)
        {
            Transform[] spawns = spawnPositions.Select(position =>
            {
                GameObject go = new GameObject("TestSpawn");
                go.transform.position = position;
                _sceneObjects.Add(go);
                return go.transform;
            }).ToArray();

            NetworkManager server = _harness.CreateNetworkManager(withSpawner: true, spawns: spawns);
            server.ServerManager.StartConnection();
            return server;
        }

        /// <summary>Connects one client; call in order, so that spawn points are assigned in order.</summary>
        private IEnumerator AddPlayer(NetworkManager server, int expectedRaiders, Player player)
        {
            yield return _harness.WaitUntil(() => server.ServerManager.Started, "Server did not start.");
            player.Client = _harness.CreateNetworkManager(withSpawner: false);
            player.Client.ClientManager.StartConnection();

            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.CountRaiders(server.ServerManager.Objects.Spawned) == expectedRaiders
                    && NetworkSessionHarness.FindOwnedRaider(player.Client) != null,
                "The Raider never spawned.");
            player.Owned = NetworkSessionHarness.FindOwnedRaider(player.Client);
            player.Server = NetworkSessionHarness.FindOnView(server.ServerManager.Objects.Spawned, player.Owned.ObjectId);
            player.Inventory = player.Server.GetComponent<RaiderInventory>();
            player.Scripted = new ScriptedRaiderIntentProvider();
            player.Owned.GetComponent<RaiderMovement>().SetIntentProvider(player.Scripted);
            yield return _harness.SettleServerRaider(player.Server);
        }

        private static List<ChoirRemnant> Remnants(IReadOnlyDictionary<int, NetworkObject> spawned)
            => spawned.Values.Where(nob => nob != null).Select(nob => nob.GetComponent<ChoirRemnant>())
                .Where(remnant => remnant != null).ToList();

        private static void SpawnRemnant(NetworkManager server, Vector3 position, int layer, ItemId item = ItemId.PowerRemnant)
            => Spawn(server, RemnantPrefabPath, position, layer, item);

        private static NetworkObject Spawn(NetworkManager server, string prefabPath, Vector3 position, int layer, ItemId remnant = ItemId.None)
        {
            NetworkObject prefab = null;
#if UNITY_EDITOR
            prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(prefabPath);
#endif
            if (prefab == null)
                Assert.Fail(prefabPath + " missing - run 'Light Raiders > Generate Session Assets' or the documented -executeMethod first.");

            NetworkObject nob = server.GetPooledInstantiated(prefab, position, Quaternion.identity, true);
            if (remnant != ItemId.None)
                nob.GetComponent<ChoirRemnant>().ServerInit(remnant);
            LayerMember.StampBeforeSpawn(nob, layer);
            server.ServerManager.Spawn(nob);
            return nob;
        }
    }
}
