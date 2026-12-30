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
    /// PlayMode tests for the Power's attack (#54); PowerHuntTests.cs holds the rest. Without a NavMesh, as here, a
    /// Power stands where it is. When it attacks and whom is decided and tested in the core
    /// (PowerBrainTests); these cover what the core cannot see: perception, the bolt, replication and bodies.
    /// Damage to Raiders always comes from a real bolt.
    /// </summary>
    [TestFixture]
    public partial class PowerTests
    {
        /* Duplicated from SessionAssetPaths (same rule as NetworkSessionHarness):
         * this assembly cannot reference the editor-only LightRaiders.Editor asmdef. */
        private const string PowerPrefabPath = "Assets/LightRaiders/Prefabs/Power.prefab";
        private const string DummyTargetPrefabPath = "Assets/LightRaiders/Prefabs/DummyTarget.prefab";
        private const int OtherLayer = 5;

        private NetworkSessionHarness _harness;
        private List<GameObject> _sceneObjects;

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

        [UnityTest]
        public IEnumerator Bolt_HitsARaiderWhoStandsStill()
        {
            NetworkManager server = StartServer(new Vector3(8f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);

            Power power = SpawnPower(server, Vector3.zero);
            yield return _harness.WaitUntil(() => raider.ServerHealth.Shield < raider.ServerHealth.MaxShield, "The bolt never hit.");

            Assert.That(raider.ServerHealth.Shield, Is.EqualTo(raider.ServerHealth.MaxShield - PowerTuning.BoltDamage), "One bolt must deal its damage once.");
            Assert.That(raider.ServerHealth.CurrentHealth, Is.EqualTo(raider.ServerHealth.MaxHealth), "The Shield must absorb first.");
            Assert.That(power.GetComponent<Health>().CurrentHealth, Is.EqualTo(PowerTuning.MaxHealth), "The Power hurt itself.");

            Health owned = raider.Owned.GetComponent<Health>();
            yield return _harness.WaitUntil(() => owned.Shield == raider.ServerHealth.Shield, "The hit never replicated to its victim.");
        }

        [UnityTest]
        public IEnumerator Bolt_MissesARaiderWhoSidestepsAfterTheWindUpBegins()
        {
            NetworkManager server = StartServer(new Vector3(8f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);

            Power power = SpawnPower(server, Vector3.zero);
            yield return _harness.WaitUntil(() => power.State == PowerState.WindingUp, "The Power never attacked.");

            /* One step, finished before the cast. A bolt aimed at the end of the wind-up would hit the Raider
             * where they now stand. */
            Vector3 aim = new Vector3(8f, 0f, 30f);
            raider.Scripted.Intent = new RaiderIntent { Move = new Vector2(0f, 1f), AimPoint = aim };
            yield return _harness.WaitUntil(() => raider.Server.transform.position.z > 0.9f, "The Raider never stepped aside.");
            raider.Scripted.Intent = new RaiderIntent { AimPoint = aim };

            yield return _harness.WaitUntil(() => FindBolt(server) != null, "The wind-up never ended in a bolt.");
            int bolt = FindBolt(server).ObjectId;
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.FindOnView(server.ServerManager.Objects.Spawned, bolt) == null,
                "The bolt never despawned.");

            Assert.That(raider.ServerHealth.Shield, Is.EqualTo(raider.ServerHealth.MaxShield), "A sidestep must dodge the bolt.");
        }

        [UnityTest]
        public IEnumerator Bolt_HitsARaiderWhoStandsInsideThePower()
        {
            NetworkManager server = StartServer(new Vector3(0.3f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);

            SpawnPower(server, Vector3.zero);

            yield return _harness.WaitUntil(
                () => raider.ServerHealth.Shield < raider.ServerHealth.MaxShield,
                "Standing inside a Power must not be a safe spot.");
        }

        [UnityTest]
        public IEnumerator WindUp_IsSeenByEveryObserver_ForHalfASecondBeforeTheBolt()
        {
            NetworkManager server = StartServer(new Vector3(8f, 1f, 0f), new Vector3(-30f, 1f, -30f));
            RaiderHandle target = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, target);
            RaiderHandle observer = new RaiderHandle();
            yield return AddNeutralRaider(server, 2, observer);

            Power power = SpawnPower(server, Vector3.zero);
            uint windUpStart = 0;
            uint boltSpawn = 0;
            HashSet<NetworkManager> sawGlow = new HashSet<NetworkManager>();
            HashSet<NetworkManager> sawFacing = new HashSet<NetworkManager>();
            yield return _harness.WaitUntil(() =>
            {
                if (windUpStart == 0 && power.State == PowerState.WindingUp)
                    windUpStart = power.StateStartTick;
                Projectile bolt = FindBolt(server);
                if (boltSpawn == 0 && windUpStart != 0 && bolt != null && bolt.SpawnTick > windUpStart)
                    boltSpawn = bolt.SpawnTick;

                foreach (NetworkManager client in new[] { target.Client, observer.Client })
                {
                    Power view = PowerOnView(client, power.ObjectId);
                    if (view == null)
                        continue;
                    if (view.State == PowerState.WindingUp && view.StateStartTick == windUpStart && view.IsGlowing)
                        sawGlow.Add(client);
                    if (NetworkSessionHarness.PlanarAngle(view.transform.forward, Vector3.right) < 2f)
                        sawFacing.Add(client);
                }

                return boltSpawn != 0 && sawGlow.Count == 2 && sawFacing.Count == 2;
            }, () => "Bolt at tick " + boltSpawn + "; clients that saw the glow: " + sawGlow.Count + ", the facing: " + sawFacing.Count + ".");

            Assert.That(boltSpawn - windUpStart, Is.EqualTo(PowerBrain.WindUpTicks(server.TimeManager.TickRate)), "The bolt must follow the full wind-up.");

            yield return _harness.WaitUntil(
                () => power.State == PowerState.Ready && !PowerOnView(observer.Client, power.ObjectId).IsGlowing,
                "The glow never ended.");
        }

        [UnityTest]
        public IEnumerator Cover_WithoutLineOfSight_ThePowerDoesNotAttack()
        {
            NetworkManager server = StartServer(new Vector3(8f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);

            GameObject wall = CreateBox("Wall", new Vector3(4f, 1f, 0f), new Vector3(1f, 2f, 4f));
            Power power = SpawnPower(server, Vector3.zero);
            yield return ExpectNoAttack(server, "A Power attacked through cover.", power);

            // Positive control: the wall was the only thing in the way.
            wall.SetActive(false);
            Physics.SyncTransforms();
            yield return ExpectAttack(power, "The Power never attacked once the cover was gone.");
        }

        [UnityTest]
        public IEnumerator Cover_StopsABolt()
        {
            NetworkManager server = StartServer(new Vector3(8f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);

            Power power = SpawnPower(server, Vector3.zero);
            yield return _harness.WaitUntil(() => power.State == PowerState.WindingUp, "The Power never attacked.");
            CreateBox("Wall", new Vector3(4f, 1f, 0f), new Vector3(1f, 2f, 4f));

            yield return _harness.WaitUntil(() => FindBolt(server) != null, "The wind-up never ended in a bolt.");
            Projectile bolt = FindBolt(server);
            float farthest = 0f;
            yield return _harness.WaitUntil(() =>
            {
                if (bolt == null || !bolt.IsSpawned)
                    return true;
                farthest = Mathf.Max(farthest, bolt.transform.position.x);
                return false;
            }, "The bolt never despawned.");

            Assert.That(farthest, Is.LessThan(4f), "The bolt went through the wall.");
            Assert.That(raider.ServerHealth.Shield, Is.EqualTo(raider.ServerHealth.MaxShield), "Cover must stop a bolt.");
        }

        [UnityTest]
        public IEnumerator OffScreen_NoAttackStarts_InAnyDirection()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);

            const float margin = 0.5f;
            (Vector3 Direction, float Edge)[] sides =
            {
                (Vector3.forward, ViewRectangle.Up),
                (Vector3.back, ViewRectangle.Down),
                (Vector3.right, ViewRectangle.HalfWidth),
                (Vector3.left, ViewRectangle.HalfWidth)
            };

            Power[] outside = sides.Select(side => SpawnPower(server, side.Direction * (side.Edge + margin))).ToArray();
            yield return ExpectNoAttack(server, "A Power attacked from off-screen.", outside);
            foreach (Power power in outside)
                server.ServerManager.Despawn(power.NetworkObject);

            // Positive control: the same four, just inside the edge.
            Power[] inside = sides.Select(side => SpawnPower(server, side.Direction * (side.Edge - margin))).ToArray();
            foreach (Power power in inside)
                yield return ExpectAttack(power, "A Power just inside the screen edge never attacked, at " + power.transform.position + ".");
        }

        [UnityTest]
        public IEnumerator AnotherLayer_NoAttackStarts()
        {
            NetworkManager server = StartServer(new Vector3(5f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            LayerService layers = server.GetComponent<LayerService>();
            layers.ServerMoveRaider(raider.Server, OtherLayer);

            Power power = SpawnPower(server, Vector3.zero);
            yield return ExpectNoAttack(server, "A Power attacked a Raider in another Layer.", power);

            layers.ServerMoveRaider(raider.Server, LayerMember.Surface);
            yield return ExpectAttack(power, "The Power never attacked once the Raider was in its Layer.");
        }

        [UnityTest]
        public IEnumerator Bolt_PassesThroughItsOwnSide_AndHitsTheNearestRaider()
        {
            // Different bearings, so a bolt meant for the far Raider could not hit the near one by accident.
            NetworkManager server = StartServer(new Vector3(6f, 1f, 0f), new Vector3(0f, 1f, -10f));
            RaiderHandle near = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, near);
            RaiderHandle far = new RaiderHandle();
            yield return AddNeutralRaider(server, 2, far);

            Health dummy = Spawn(server, DummyTargetPrefabPath, new Vector3(3f, 0f, 0f)).GetComponent<Health>();
            SpawnPower(server, Vector3.zero);

            yield return _harness.WaitUntil(() => near.ServerHealth.CurrentHealth < near.ServerHealth.MaxHealth, "The near Raider was never worn down.", 20f);

            Assert.That(near.ServerHealth.Shield, Is.EqualTo(0), "Health dropped while Shield remained.");
            Assert.That(far.ServerHealth.Shield, Is.EqualTo(far.ServerHealth.MaxShield), "The Power attacked the farther Raider.");
            Assert.That(dummy.Shield, Is.EqualTo(dummy.MaxShield), "A bolt hurt its own side.");
        }

        [UnityTest]
        public IEnumerator Power_DiesAt100Damage_AndDespawnsOnEveryClient()
        {
            NetworkManager server = StartServer(new Vector3(0f, 1f, -5f), new Vector3(-30f, 1f, -30f));
            RaiderHandle shooter = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, shooter);
            RaiderHandle observer = new RaiderHandle();
            yield return AddNeutralRaider(server, 2, observer);

            Power power = SpawnPower(server, Vector3.zero);
            int id = power.ObjectId;
            Health health = power.GetComponent<Health>();
            Assert.That(health.Shield, Is.EqualTo(0), "Choir units have no Shield.");
            Assert.That(health.CurrentHealth, Is.EqualTo(100));
            NetworkManager[] clients = { shooter.Client, observer.Client };
            foreach (NetworkManager client in clients)
                yield return _harness.WaitUntil(() => PowerOnView(client, id) != null, "A client never saw the Power.");

            health.ApplyDamageOnServer(99);
            Assert.That(power.IsSpawned, Is.True, "The Power died before 100 damage.");

            // The last point comes from a real shot, which also proves the Choir physics layer can be hit.
            shooter.Scripted.Intent = new RaiderIntent { AimPoint = Vector3.zero, FirePressed = true };
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.FindOnView(server.ServerManager.Objects.Spawned, id) == null,
                "A Raider's shot never killed the Power.");
            foreach (NetworkManager client in clients)
                yield return _harness.WaitUntil(() => PowerOnView(client, id) == null, "The dead Power stayed on a client.");
        }

        private static readonly float[] PointBlankDistances = { 0.2f, 1.3f };

        /// <summary>Closer than the Raider's muzzle, and inside the Power's body.</summary>
        [UnityTest]
        public IEnumerator Power_CanBeShotAtPointBlank([ValueSource(nameof(PointBlankDistances))] float distance)
        {
            NetworkManager server = StartServer(new Vector3(-distance, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            Health power = SpawnPower(server, Vector3.zero).GetComponent<Health>();

            raider.Scripted.Intent = new RaiderIntent { AimPoint = new Vector3(30f, 0f, 0f), FirePressed = true };

            yield return _harness.WaitUntil(() => power.CurrentHealth < power.MaxHealth, "The Raider's shots started beyond the Power.");
        }

        [UnityTest]
        public IEnumerator HealthBar_OfAUnitWithoutShield_StartsFull()
        {
            NetworkManager server = StartServer(new Vector3(-30f, 1f, -30f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);
            GameObject barsObject = new GameObject("TestWorldBars");
            _sceneObjects.Add(barsObject);
            WorldSpaceHealthBars bars = barsObject.AddComponent<WorldSpaceHealthBars>();
            bars.SetNetworkManager(raider.Client);

            Power power = SpawnPower(server, Vector3.zero);
            int id = power.ObjectId;
            yield return _harness.WaitUntil(() => bars.TryGetFill(id, out float fill) && fill > 0.99f, "The bar of an unhurt Power was not full.");

            power.GetComponent<Health>().ApplyDamageOnServer(PowerTuning.MaxHealth / 2);
            yield return _harness.WaitUntil(
                () => bars.TryGetFill(id, out float fill) && Mathf.Abs(fill - 0.5f) < 0.01f,
                "The bar of a half-dead Power was not half full.");
        }

        [UnityTest]
        public IEnumerator Raider_WalksThroughAPower_WithoutACorrection()
        {
            NetworkManager server = StartServer(new Vector3(-3f, 1f, 0f));
            RaiderHandle raider = new RaiderHandle();
            yield return AddNeutralRaider(server, 1, raider);

            Power power = SpawnPower(server, Vector3.zero);
            yield return _harness.WaitUntil(() => PowerOnView(raider.Client, power.ObjectId) != null, "The client never saw the Power.");

            Transform owned = raider.Owned.transform;
            raider.Scripted.Intent = new RaiderIntent { Move = new Vector2(1f, 0f), AimPoint = new Vector3(30f, 0f, 0f) };

            float startX = owned.position.x;
            float previousX = startX;
            float biggestStepBack = 0f;
            float widestDetour = 0f;
            yield return _harness.WaitUntil(() => owned.position.x > startX + 0.1f, "The Raider never started walking.");
            uint startTick = server.TimeManager.Tick;
            yield return _harness.WaitUntil(() =>
            {
                biggestStepBack = Mathf.Max(biggestStepBack, previousX - owned.position.x);
                previousX = owned.position.x;
                widestDetour = Mathf.Max(widestDetour, Mathf.Abs(owned.position.z), Mathf.Abs(raider.Server.transform.position.z));
                return owned.position.x > 3f && raider.Server.transform.position.x > 3f;
            }, "The Power blocked the Raider.");

            float seconds = (float)((server.TimeManager.Tick - startTick) * server.TimeManager.TickDelta);
            Assert.That(biggestStepBack, Is.LessThan(0.1f), "The owner was pulled back.");
            Assert.That(widestDetour, Is.LessThan(0.1f), "The Raider slid around the Power.");
            Assert.That(seconds, Is.LessThan(6f / RaiderMovement.MoveSpeed + 1f), "The Power slowed the Raider down.");
        }

        // ----- helpers -----

        /// <summary>Handles for a settled, neutral Raider owned by one client, resolved on every view.</summary>
        private sealed class RaiderHandle
        {
            public NetworkManager Client;
            public NetworkObject Owned;         // the client's owned Raider instance
            public NetworkObject Server;        // the server-view instance
            public Health ServerHealth;         // the server-view Health (server truth)
            public ScriptedRaiderIntentProvider Scripted;
        }

        /// <summary>Starts a server whose PlayerSpawner assigns the given spawn points in connection order.</summary>
        private NetworkManager StartServer(params Vector3[] spawnPositions)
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
        private IEnumerator AddNeutralRaider(NetworkManager server, int expectedServerRaiderCount, RaiderHandle handle)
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

        private Power SpawnPower(NetworkManager server, Vector3 position)
            => Spawn(server, PowerPrefabPath, position).GetComponent<Power>();

        private static NetworkObject Spawn(NetworkManager server, string prefabPath, Vector3 position, System.Action<NetworkObject> beforeSpawn = null)
        {
            NetworkObject nob = server.GetPooledInstantiated(LoadPrefab(prefabPath), position, Quaternion.identity, true);
            beforeSpawn?.Invoke(nob);
            server.ServerManager.Spawn(nob);
            return nob;
        }

        private static NetworkObject LoadPrefab(string prefabPath)
        {
            NetworkObject prefab = null;
#if UNITY_EDITOR
            prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(prefabPath);
#endif
            if (prefab == null)
                Assert.Fail(prefabPath + " missing - run 'Light Raiders > Generate Session Assets' or the documented -executeMethod first.");
            return prefab;
        }

        private GameObject CreateBox(string name, Vector3 position, Vector3 scale)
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

        /* Both rely on the start tick, 0 until the first wind-up, so an attack that comes and goes between two
         * polls still counts. */

        /// <summary>Watches Powers that have never attacked for two full attack periods.</summary>
        private IEnumerator ExpectNoAttack(NetworkManager server, string failure, params Power[] powers)
        {
            uint end = server.TimeManager.Tick
                + (uint)Mathf.CeilToInt((float)PowerTuning.AttackPeriodSeconds * 2f * server.TimeManager.TickRate);
            yield return _harness.WaitUntil(() =>
            {
                foreach (Power power in powers)
                    Assert.That(power.StateStartTick, Is.EqualTo(0), failure + " It stood at " + power.transform.position + ".");
                return server.TimeManager.Tick >= end;
            }, "Server ticks never advanced.", 20f);
        }

        private IEnumerator ExpectAttack(Power power, string failure)
        {
            yield return _harness.WaitUntil(() => power.StateStartTick > 0, failure);
        }

        private static Projectile FindBolt(NetworkManager server)
        {
            NetworkObject bolt = NetworkSessionHarness.FindProjectile(server.ServerManager.Objects.Spawned);
            return bolt != null ? bolt.GetComponent<Projectile>() : null;
        }

        private static Power PowerOnView(NetworkManager client, int objectId)
        {
            NetworkObject view = NetworkSessionHarness.FindOnView(client.ClientManager.Objects.Spawned, objectId);
            return view != null ? view.GetComponent<Power>() : null;
        }
    }
}
