using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Managing;
using FishNet.Object;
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
    /// core (RemnantRulesTests); these cover the drop, the Layer, the replicated count and the extraction notice.
    /// </summary>
    [TestFixture]
    public class ChoirRemnantTests
    {
        private const string PowerPrefabPath = "Assets/LightRaiders/Prefabs/Power.prefab";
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
            Assert.That(LayerMember.ServerLayerOf(remnant), Is.EqualTo(OtherLayer));
            Assert.That(NetworkSessionHarness.PlanarDistance(remnant.transform.position, position), Is.LessThan(0.01f));
            yield return _harness.WaitForServerTicks(server, 10);
            Assert.That(Remnants(player.Client.ClientManager.Objects.Spawned), Is.Empty, "Seen from another Layer.");

            server.GetComponent<LayerService>().ServerMoveRaider(player.Server, OtherLayer);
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

            Spawn(server, RemnantPrefabPath, new Vector3(3f, 0f, 0f), LayerMember.Surface);
            yield return _harness.WaitUntil(
                () => Remnants(observer.Client.ClientManager.Objects.Spawned).Count == 1, "The Remnant never replicated.");
            Assert.That(walker.Remnants.Count, Is.EqualTo(0));

            walker.Scripted.Intent = new RaiderIntent { Move = new Vector2(1f, 0f), AimPoint = new Vector3(30f, 0f, 0f) };

            yield return _harness.WaitUntil(
                () => walker.Owned.GetComponent<RaiderRemnants>().Count == 1, "The count never reached its owner.");
            yield return _harness.WaitUntil(
                () => Remnants(observer.Client.ClientManager.Objects.Spawned).Count == 0
                    && Remnants(walker.Client.ClientManager.Objects.Spawned).Count == 0,
                "The Remnant stayed on a client.");
            Assert.That(observer.Remnants.Count, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator TwoRaidersOnTheSameTick_GetOneBetweenThem()
        {
            NetworkManager server = StartServer(new Vector3(-0.6f, 1f, 0f), new Vector3(0.6f, 1f, 0f));
            Player first = new Player();
            yield return AddPlayer(server, 1, first);
            Player second = new Player();
            yield return AddPlayer(server, 2, second);

            Spawn(server, RemnantPrefabPath, Vector3.zero, LayerMember.Surface);
            yield return _harness.WaitUntil(
                () => Remnants(server.ServerManager.Objects.Spawned).Count == 0, "Nobody collected it.");
            yield return _harness.WaitForServerTicks(server, 5);

            Assert.That(first.Remnants.Count + second.Remnants.Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ARaiderInAnotherLayer_DoesNotCollectIt()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            Player player = new Player();
            yield return AddPlayer(server, 1, player);

            Spawn(server, RemnantPrefabPath, Vector3.zero, OtherLayer);
            yield return _harness.WaitForServerTicks(server, 10);
            Assert.That(player.Remnants.Count, Is.EqualTo(0));

            // Positive control: the Layer was the only thing in the way.
            server.GetComponent<LayerService>().ServerMoveRaider(player.Server, OtherLayer);
            yield return _harness.WaitUntil(() => player.Remnants.Count == 1, "Never collected in its own Layer.");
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
            player.Remnants.ServerAdd();
            player.Remnants.ServerAdd();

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
            player.Remnants.ServerAdd();
            int deadId = player.Server.ObjectId;

            Health health = player.Server.GetComponent<Health>();
            health.ApplyDamageOnServer(health.MaxShield + health.MaxHealth);

            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.FindRaider(server.ServerManager.Objects.Spawned) is NetworkObject fresh
                    && fresh.ObjectId != deadId,
                "The Raider never respawned.", 15f);
            Assert.That(NetworkSessionHarness.FindRaider(server.ServerManager.Objects.Spawned).GetComponent<RaiderRemnants>().Count, Is.EqualTo(0));
        }

        // ----- helpers -----

        private sealed class Player
        {
            public NetworkManager Client;
            public NetworkObject Owned;
            public NetworkObject Server;
            public RaiderRemnants Remnants;     // the server's truth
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
            player.Remnants = player.Server.GetComponent<RaiderRemnants>();
            player.Scripted = new ScriptedRaiderIntentProvider();
            player.Owned.GetComponent<RaiderMovement>().SetIntentProvider(player.Scripted);
            yield return _harness.SettleServerRaider(player.Server);
        }

        private static List<ChoirRemnant> Remnants(IReadOnlyDictionary<int, NetworkObject> spawned)
            => spawned.Values.Where(nob => nob != null).Select(nob => nob.GetComponent<ChoirRemnant>())
                .Where(remnant => remnant != null).ToList();

        private static NetworkObject Spawn(NetworkManager server, string prefabPath, Vector3 position, int layer)
        {
            NetworkObject prefab = null;
#if UNITY_EDITOR
            prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(prefabPath);
#endif
            if (prefab == null)
                Assert.Fail(prefabPath + " missing - run 'Light Raiders > Generate Session Assets' or the documented -executeMethod first.");

            NetworkObject nob = server.GetPooledInstantiated(prefab, position, Quaternion.identity, true);
            LayerMember.StampBeforeSpawn(nob, layer);
            server.ServerManager.Spawn(nob);
            return nob;
        }
    }
}
