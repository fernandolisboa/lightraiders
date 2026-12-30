using System.Collections;
using System.Collections.Generic;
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
    /// PlayMode tests for the raid (#57): when it begins and resets, and what reaches the clients. The rules
    /// themselves are tested without Unity in RaidTests. Clients read Escalation from the debug overlay's reports.
    /// </summary>
    [TestFixture]
    public class RaidServiceTests
    {
        private const string RemnantPrefabPath = "Assets/LightRaiders/Prefabs/ChoirRemnant.prefab";
        private const string DummyTargetPrefabPath = "Assets/LightRaiders/Prefabs/DummyTarget.prefab";
        private const int InteriorLayer = 5;
        private const int LethalDamage = 10000;

        private NetworkSessionHarness _harness;
        private List<GameObject> _sceneObjects;
        private Transform[] _spawns;
        private NetworkManager _server;
        private RaidService _raid;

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

            _spawns = new[] { AddSpawn(new Vector3(10f, 1f, 10f)), AddSpawn(new Vector3(-10f, 1f, -10f)) };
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
        public IEnumerator Escalation_StaysAtZero_UntilARaiderIsInPlay_ThenRises()
        {
            yield return StartServer();
            yield return _harness.WaitForServerTicks(_server, 30);
            Assert.That(_raid.InProgress, Is.False, "A raid began with no Raider in play.");
            Assert.That(_raid.Escalation, Is.EqualTo(0f));

            yield return Join(CreateClient());

            yield return _harness.WaitUntil(() => _raid.InProgress && _raid.Escalation > 0f,
                "Escalation never rose with a Raider in play.");
        }

        [UnityTest]
        public IEnumerator Raid_DoesNotReset_WhileItsOnlyRaiderWaitsToRespawn()
        {
            yield return StartServer();
            NetworkManager client = CreateClient();
            yield return Join(client);
            yield return JumpOnServer(client);

            NetworkObject raider = ServerRaiderOf(client);
            raider.GetComponent<Health>().ApplyDamageOnServer(LethalDamage);
            Assert.That(NetworkSessionHarness.CountRaiders(_server.ServerManager.Objects.Spawned), Is.EqualTo(0),
                "Precondition: the only Raider should be dead.");

            float deadline = Time.realtimeSinceStartup + RaiderRespawner.RespawnSeconds + 10f;
            while (NetworkSessionHarness.CountRaiders(_server.ServerManager.Objects.Spawned) == 0)
            {
                Assert.That(_raid.Escalation, Is.GreaterThanOrEqualTo(ChoirTuning.DebugJumpStep),
                    "The raid reset during the respawn delay.");
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "The Raider never respawned.");
                yield return null;
            }

            yield return _harness.WaitForServerTicks(_server, 5);
            Assert.That(_raid.Escalation, Is.GreaterThanOrEqualTo(ChoirTuning.DebugJumpStep), "The raid reset at the respawn.");
        }

        [UnityTest]
        public IEnumerator Raid_ResetsAndClearsTheChoir_OnceTheLastRaiderExtracts_AndARejoinStartsAtZero()
        {
            yield return StartServer();
            NetworkManager client = CreateClient();
            ExtractionClient extraction = AddExtractionClient(client);
            yield return Join(client);
            yield return JumpOnServer(client);
            int unitId = SpawnOnServer(asChoir: true).ObjectId;
            int bystanderId = SpawnOnServer(asChoir: false).ObjectId;
            int remnantId = SpawnRemnantOnServer().ObjectId;
            yield return _harness.WaitForServerTicks(_server, 5);
            Assert.That(IsOnServer(unitId), "The Choir was cleared while a Raider was in play.");

            _server.GetComponent<ExtractionService>().ServerExtract(ServerRaiderOf(client), ExtractionRoute.Exfil);

            yield return _harness.WaitUntil(() => !_raid.InProgress, "The raid never reset after the last Raider extracted.");
            Assert.That(_raid.Escalation, Is.EqualTo(0f));
            Assert.That(IsOnServer(unitId), Is.False, "The reset left a Choir unit alive.");
            Assert.That(IsOnServer(remnantId), Is.False, "The reset left a Choir Remnant on the ground.");
            Assert.That(IsOnServer(bystanderId), "The reset removed something that is not of the Choir.");

            yield return _harness.WaitUntil(() => extraction.IsExtracted, "The client never got the Extracted notice.");
            extraction.RequestRejoin();
            yield return _harness.WaitUntil(() => _raid.InProgress, "The rejoin never started a raid.");
            Assert.That(_raid.Escalation, Is.LessThan(1f), "The new raid did not start at zero.");
        }

        [UnityTest]
        public IEnumerator Death_IsFinalOnceAThroneManifested_ButAPendingRespawnStillHappens_AndF8WaitsForTheNextRaid()
        {
            yield return StartServer();
            NetworkManager clientA = CreateClient();
            NetworkManager clientB = CreateClient();
            ExtractionClient screenA = AddExtractionClient(clientA);
            ExtractionClient screenB = AddExtractionClient(clientB);
            yield return Join(clientA);
            yield return Join(clientB);

            // A dies before the Throne, and respawns after it.
            Kill(clientA);
            _raid.ServerThroneManifested();
            Assert.That(RaidersOnServer, Is.EqualTo(1), "Precondition: A should be dead.");
            yield return _harness.WaitUntil(() => RaidersOnServer == 2, "The pending respawn was cancelled.");
            yield return _harness.WaitUntil(() => NetworkSessionHarness.FindOwnedRaider(clientA) != null, "A never got its Raider back.");
            Assert.That(screenA.IsFallen, Is.False);

            // A dies again, for good.
            Kill(clientA);
            yield return _harness.WaitUntil(() => screenA.IsFallen, "A never saw the Fallen screen.");
            clientA.ClientManager.Broadcast(new RejoinRequestBroadcast());
            yield return _harness.WaitForServerTicks(_server, RaiderRespawner.RespawnTicks(_server.TimeManager) + 10);
            Assert.That(RaidersOnServer, Is.EqualTo(1), "A came back into the raid it fell in.");
            Assert.That(_raid.InProgress, "The raid ended with B still in play.");
            Assert.That(screenA.IsFallen && !screenA.MayRejoin, "A was offered a rejoin during the raid.");

            // B is the last one.
            Kill(clientB);
            yield return _harness.WaitUntil(() => !_raid.InProgress, "The raid never reset after the last Raider fell.");
            yield return _harness.WaitUntil(() => screenA.MayRejoin && screenB.IsFallen && screenB.MayRejoin, "A client was never offered a rejoin.");

            screenA.RequestRejoin();
            yield return _harness.WaitUntil(() => _raid.InProgress, "The rejoin never started a raid.");
            Assert.That(_raid.Escalation, Is.LessThan(1f), "The new raid did not start at zero.");
            Assert.That(_raid.DeathIsFinal, Is.False, "Death was final from the start of the new raid.");
            yield return _harness.WaitUntil(() => !screenA.IsFallen, "The Fallen screen stayed after the rejoin.");

            screenB.RequestRejoin();
            yield return _harness.WaitUntil(() => RaidersOnServer == 2, "B could not join the new raid.");
        }

        [UnityTest]
        public IEnumerator Raid_ContinuesWhenOneRaiderDisconnects_AndResetsWhenTheLastOneDoes()
        {
            yield return StartServer();
            NetworkManager clientA = CreateClient();
            yield return Join(clientA);
            yield return JumpOnServer(clientA);
            NetworkManager clientB = CreateClient();
            yield return Join(clientB);

            // The late joiner entered the raid in progress.
            Assert.That(_raid.Escalation, Is.GreaterThanOrEqualTo(ChoirTuning.DebugJumpStep), "A late joiner reset the raid.");

            clientA.ClientManager.StopConnection();
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.CountRaiders(_server.ServerManager.Objects.Spawned) == 1,
                "A's Raider never left the server.");
            yield return _harness.WaitForServerTicks(_server, 5);
            Assert.That(_raid.Escalation, Is.GreaterThanOrEqualTo(ChoirTuning.DebugJumpStep), "The raid reset with B still in play.");

            clientB.ClientManager.StopConnection();
            yield return _harness.WaitUntil(() => !_raid.InProgress, "The raid never reset after everyone disconnected.");
        }

        [UnityTest]
        public IEnumerator Announcement_ReachesAClientInsideAnInterior()
        {
            yield return StartServer();
            NetworkManager client = CreateClient();
            RaidAnnouncements announcements = AddAnnouncements(client);
            yield return Join(client);

            NetworkObject raider = ServerRaiderOf(client);
            _server.GetComponent<LayerService>().ServerMove(raider, InteriorLayer);
            yield return JumpOnServer(client);
            Assert.That(announcements.LastRank, Is.Null, "A rank was announced before it unlocked.");
            yield return JumpOnServer(client);

            yield return _harness.WaitUntil(() => announcements.LastRank == ChoirRank.Herald,
                "The Herald was never announced to a client inside an interior.");
            Assert.That(LayerMember.ServerLayerOf(raider), Is.EqualTo(InteriorLayer));
        }

        [UnityTest]
        public IEnumerator ARaiderWhoEntersAfterTheThrone_IsToldThatDeathIsFinal()
        {
            yield return StartServer();
            yield return Join(CreateClient());
            _raid.ServerThroneManifested();
            yield return _harness.WaitForServerTicks(_server, 5);

            NetworkManager late = CreateClient();
            RaidAnnouncements announcements = AddAnnouncements(late);
            yield return Join(late);

            yield return _harness.WaitUntil(() => announcements.LastRank == ChoirRank.Throne, "The late Raider was never told.");
        }

        [UnityTest]
        public IEnumerator DebugJump_FromAClient_ChangesEscalationForEveryone()
        {
            yield return StartServer();
            NetworkManager clientA = CreateClient();
            NetworkManager clientB = CreateClient();
            RaidDebugOverlay overlayA = AddOverlay(clientA);
            RaidDebugOverlay overlayB = AddOverlay(clientB);
            yield return Join(clientA);
            yield return Join(clientB);
            SpawnOnServer(asChoir: true);
            Assert.That(_raid.Escalation, Is.LessThan(ChoirTuning.DebugJumpStep), "Precondition: Escalation should still be low.");

            overlayA.RequestJump();

            yield return _harness.WaitUntil(
                () => _raid.Escalation >= ChoirTuning.DebugJumpStep
                    && overlayA.Latest.Escalation >= ChoirTuning.DebugJumpStep
                    && overlayB.Latest.Escalation >= ChoirTuning.DebugJumpStep,
                "The jump did not reach the server and both clients.");
            yield return _harness.WaitUntil(() => overlayB.Latest.LiveUnits == 1, "The overlay never counted the live Choir unit.");
            Assert.That(overlayB.Latest.Budget, Is.GreaterThanOrEqualTo(LiveBudget.Points(ChoirTuning.DebugJumpStep, raiders: 2)));
        }

        private Transform AddSpawn(Vector3 position)
        {
            GameObject spawn = new GameObject("TestSpawn");
            spawn.transform.position = position;
            _sceneObjects.Add(spawn);
            return spawn.transform;
        }

        private IEnumerator StartServer()
        {
            _server = _harness.CreateNetworkManager(withSpawner: true, spawns: _spawns);
            _raid = _server.GetComponent<RaidService>();
            _server.ServerManager.StartConnection();
            yield return _harness.WaitUntil(() => _server.ServerManager.Started, "Server did not start.");
        }

        private NetworkManager CreateClient() => _harness.CreateNetworkManager(withSpawner: false);

        private IEnumerator Join(NetworkManager client)
        {
            client.ClientManager.StartConnection();
            yield return _harness.WaitUntil(() => NetworkSessionHarness.FindOwnedRaider(client) != null,
                "A client never saw its owned Raider.");
            // Neutral: in an interactive editor run, the default provider reads the real devices.
            NetworkSessionHarness.FindOwnedRaider(client).GetComponent<RaiderMovement>()
                .SetIntentProvider(new ScriptedRaiderIntentProvider());
            yield return _harness.WaitUntil(() => _raid.InProgress, "The raid never began.");
        }

        private int RaidersOnServer => NetworkSessionHarness.CountRaiders(_server.ServerManager.Objects.Spawned);

        private void Kill(NetworkManager client) => ServerRaiderOf(client).GetComponent<Health>().ApplyDamageOnServer(LethalDamage);

        private ExtractionClient AddExtractionClient(NetworkManager client)
        {
            GameObject go = new GameObject("ExtractionClient");
            _sceneObjects.Add(go);
            ExtractionClient extraction = go.AddComponent<ExtractionClient>();
            extraction.SetNetworkManager(client);
            return extraction;
        }

        private RaidAnnouncements AddAnnouncements(NetworkManager client)
        {
            GameObject go = new GameObject("RaidAnnouncements");
            _sceneObjects.Add(go);
            RaidAnnouncements announcements = go.AddComponent<RaidAnnouncements>();
            announcements.SetNetworkManager(client);
            return announcements;
        }

        private RaidDebugOverlay AddOverlay(NetworkManager client)
        {
            GameObject go = new GameObject("RaidDebugOverlay");
            _sceneObjects.Add(go);
            RaidDebugOverlay overlay = go.AddComponent<RaidDebugOverlay>();
            overlay.SetNetworkManager(client);
            return overlay;
        }

        /// <summary>Jumps Escalation through the debug request and waits for the server to apply it.</summary>
        private IEnumerator JumpOnServer(NetworkManager client)
        {
            float target = _raid.Escalation + ChoirTuning.DebugJumpStep;
            client.ClientManager.Broadcast(new EscalationJumpBroadcast());
            yield return _harness.WaitUntil(() => _raid.Escalation >= target, "The server never applied the debug jump.");
        }

        private NetworkObject ServerRaiderOf(NetworkManager client)
            => NetworkSessionHarness.FindOnView(_server.ServerManager.Objects.Spawned,
                NetworkSessionHarness.FindOwnedRaider(client).ObjectId);

        private bool IsOnServer(int objectId)
            => NetworkSessionHarness.FindOnView(_server.ServerManager.Objects.Spawned, objectId) != null;

        /// <summary>A Choir Remnant where no Raider stands.</summary>
        private NetworkObject SpawnRemnantOnServer()
        {
            NetworkObject prefab = null;
#if UNITY_EDITOR
            prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(RemnantPrefabPath);
#endif
            Assert.IsNotNull(prefab, "ChoirRemnant prefab missing - run GenerateAll first.");

            NetworkObject nob = Object.Instantiate(prefab, new Vector3(0f, 0f, 20f), Quaternion.identity);
            _server.ServerManager.Spawn(nob);
            return nob;
        }

        /// <summary>A stand-in, marked as a Choir unit or not.</summary>
        private NetworkObject SpawnOnServer(bool asChoir)
        {
            NetworkObject prefab = null;
#if UNITY_EDITOR
            prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(DummyTargetPrefabPath);
#endif
            Assert.IsNotNull(prefab, "DummyTarget prefab missing - run GenerateAll first.");

            NetworkObject nob = Object.Instantiate(prefab, new Vector3(0f, 0f, 20f), Quaternion.identity);
            if (asChoir)
                nob.gameObject.AddComponent<ChoirUnit>();
            _server.ServerManager.Spawn(nob);
            return nob;
        }
    }
}
