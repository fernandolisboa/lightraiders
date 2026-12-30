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
    /// What the PlayMode tests of every Choir unit share: a floor, a server with neutral Raiders, spawning, cover,
    /// walkable ground and a door to another Layer.
    /// </summary>
    public abstract class ChoirPlayModeTests
    {
        protected const int RoomLayer = 3;
        protected static readonly Vector3 RoomOrigin = new Vector3(300f, 0f, 300f);

        protected NetworkSessionHarness _harness;
        protected List<GameObject> _sceneObjects;

        [SetUp]
        public void SetUp()
        {
            _harness = new NetworkSessionHarness();
            _sceneObjects = new List<GameObject>();
            // Top of the floor sits at y=0.
            CreateBox("TestFloor", new Vector3(0f, -0.5f, 0f), new Vector3(80f, 1f, 80f));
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

        /// <summary>Handles for a settled, neutral Raider owned by one client, resolved on every view.</summary>
        protected sealed class RaiderHandle
        {
            public NetworkManager Client;
            public NetworkObject Owned;         // the client's owned Raider instance
            public NetworkObject Server;        // the server-view instance
            public Health ServerHealth;         // the server-view Health (server truth)
            public ScriptedRaiderIntentProvider Scripted;
        }

        /// <summary>Starts a server whose PlayerSpawner assigns the given spawn points in connection order.</summary>
        protected NetworkManager StartServer(params Vector3[] spawnPositions)
        {
            Transform[] spawns = new Transform[spawnPositions.Length];
            for (int i = 0; i < spawnPositions.Length; i++)
            {
                GameObject go = new GameObject("TestSpawn" + i);
                go.transform.position = spawnPositions[i];
                _sceneObjects.Add(go);
                spawns[i] = go.transform;
            }

            NetworkManager server = _harness.CreateNetworkManager(withSpawner: true, spawns: spawns);
            server.ServerManager.StartConnection();
            // The Started flag is polled by the first AddNeutralRaider; a bare start here would race the first client's connect.
            return server;
        }

        /// <summary>
        /// Connects one client, waits until the server holds <paramref
        /// name="expectedServerRaiderCount"/> Raiders (so PlayerSpawner's
        /// connection-order spawn assignment is deterministic), injects a neutral
        /// scripted provider, settles the server capsule onto the floor, and resolves
        /// the handle across views. Callers invoke this sequentially with increasing
        /// counts, exactly like the RaiderFireTests two-client pattern.
        /// </summary>
        protected IEnumerator AddNeutralRaider(NetworkManager server, int expectedServerRaiderCount, RaiderHandle handle)
        {
            yield return _harness.WaitUntil(() => server.ServerManager.Started, "Server did not start.");

            handle.Client = _harness.CreateNetworkManager(withSpawner: false);
            handle.Client.ClientManager.StartConnection();

            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.CountRaiders(server.ServerManager.Objects.Spawned) == expectedServerRaiderCount,
                "Server never saw " + expectedServerRaiderCount + " Raider(s).");
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.FindOwnedRaider(handle.Client) != null,
                "Client never saw its owned Raider.");

            handle.Owned = NetworkSessionHarness.FindOwnedRaider(handle.Client);
            handle.Server = NetworkSessionHarness.FindOnView(server.ServerManager.Objects.Spawned, handle.Owned.ObjectId);
            Assert.IsNotNull(handle.Server, "Server view has no instance for the client-owned Raider.");
            handle.ServerHealth = handle.Server.GetComponent<Health>();
            Assert.IsNotNull(handle.ServerHealth, "The Raider carries no Health.");

            // Neutral provider before anything else, so the owned Raider never polls real hardware input.
            handle.Scripted = new ScriptedRaiderIntentProvider();
            handle.Owned.GetComponent<RaiderMovement>().SetIntentProvider(handle.Scripted);

            yield return _harness.SettleServerRaider(handle.Server);
        }

        protected static NetworkObject Spawn(NetworkManager server, string prefabPath, Vector3 position, System.Action<NetworkObject> beforeSpawn = null)
        {
            NetworkObject nob = server.GetPooledInstantiated(LoadPrefab(prefabPath), position, Quaternion.identity, true);
            beforeSpawn?.Invoke(nob);
            server.ServerManager.Spawn(nob);
            return nob;
        }

        protected static NetworkObject LoadPrefab(string prefabPath)
        {
            NetworkObject prefab = null;
#if UNITY_EDITOR
            prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(prefabPath);
#endif
            if (prefab == null)
                Assert.Fail(prefabPath + " missing - run 'Light Raiders > Generate Session Assets' or the documented -executeMethod first.");
            return prefab;
        }

        protected GameObject CreateBox(string name, Vector3 position, Vector3 scale)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.position = position;
            box.transform.localScale = scale;
            _sceneObjects.Add(box);
            // Raycasts see a moved collider only after a sync.
            Physics.SyncTransforms();
            return box;
        }

        /// <summary>Has the director populate from these points, its groups patrolling the route that starts at <paramref name="patrolStart"/>.</summary>
        protected EscalationDirector AddDirector(NetworkManager server, Vector3 patrolStart, string[] prefabPaths, params Vector3[] positions)
        {
            PatrolRoute route = CreateRoute(patrolStart, patrolStart + new Vector3(0f, 0f, 20f));
            ManifestPoint[] points = positions.Select(position =>
            {
                GameObject point = new GameObject("TestManifestPoint");
                _sceneObjects.Add(point);
                point.transform.position = position;
                point.AddComponent<LayerInfo>();
                ManifestPoint manifestPoint = point.AddComponent<ManifestPoint>();
                manifestPoint.Configure(route);
                return manifestPoint;
            }).ToArray();

            EscalationDirector director = server.gameObject.AddComponent<EscalationDirector>();
            director.Configure(prefabPaths.Select(LoadPrefab).ToArray(), points);
            director.SetNetworkManager(server);
            return director;
        }

        protected static List<ChoirUnit> Units(NetworkManager server) =>
            server.GetComponent<RaidService>().Spawned<ChoirUnit>().Select(nob => nob.GetComponent<ChoirUnit>()).ToList();

        /// <summary>Puts every box made so far under one map root, and builds its NavMesh as a started server does.</summary>
        protected void MakeWalkable(NetworkManager server)
        {
            GameObject map = new GameObject("TestMap");
            foreach (GameObject sceneObject in _sceneObjects)
                sceneObject.transform.SetParent(map.transform);
            _sceneObjects.Add(map);
            map.AddComponent<ChoirNavMesh>().SetNetworkManager(server);
        }

        protected PatrolRoute CreateRoute(params Vector3[] waypoints)
        {
            GameObject route = new GameObject("TestRoute");
            _sceneObjects.Add(route);
            foreach (Vector3 waypoint in waypoints)
            {
                Transform child = new GameObject("Waypoint").transform;
                child.SetParent(route.transform);
                child.position = waypoint;
            }

            return route.AddComponent<PatrolRoute>();
        }

        /// <summary>
        /// A door on the Surface at the origin, linked to one in a room of its own far away (ADR-0008).
        /// </summary>
        protected Door CreateDoorToRoom(LayerSize size)
        {
            CreateBox("RoomFloor", RoomOrigin + new Vector3(0f, -0.5f, 0f), new Vector3(24f, 1f, 24f));

            GameObject room = new GameObject("TestRoom");
            _sceneObjects.Add(room);
            room.AddComponent<LayerInfo>().Configure(RoomLayer, "Test room", size);

            Door outside = CreateDoor(Vector3.zero, Vector3.back, LayerMember.Surface);
            Door inside = CreateDoor(RoomOrigin + new Vector3(0f, 0f, -10f), Vector3.forward, RoomLayer);
            Door.Link(outside, inside);
            return outside;
        }

        private Door CreateDoor(Vector3 position, Vector3 facing, int layer)
        {
            GameObject go = new GameObject("TestDoor");
            _sceneObjects.Add(go);
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing));
            Door door = go.AddComponent<Door>();
            door.Configure(layer, null, null);
            return door;
        }

        protected IEnumerator TakeDoor(RaiderHandle raider)
        {
            raider.Scripted.Intent = new RaiderIntent { Interact = true };
            yield return _harness.WaitUntil(
                () => LayerMember.ServerLayerOf(raider.Server) == RoomLayer, "The Raider never took the door.");
            raider.Scripted.Intent = new RaiderIntent();
        }
    }
}
