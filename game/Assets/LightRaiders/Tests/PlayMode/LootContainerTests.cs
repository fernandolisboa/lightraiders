using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Connection;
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
    /// PlayMode tests for loot containers (#90): a container on the Surface with a Raider on each side of it. What a
    /// container may hold is tested in the core (LootRulesTests), and where they stand in MatinsLayoutTests.
    /// </summary>
    [TestFixture]
    public class LootContainerTests
    {
        private const string PrefabPath = "Assets/LightRaiders/Prefabs/LootContainer.prefab";
        private const int Seed = 90;
        private const int OtherLayer = 5;

        private static readonly RaiderIntent Interact = new RaiderIntent { Interact = true };

        private NetworkSessionHarness _harness;
        private List<GameObject> _sceneObjects;
        private NetworkManager _server;
        private LootContainer _container;
        private Player _a;
        private Player _b;

        [SetUp]
        public void SetUp()
        {
            _harness = new NetworkSessionHarness();
            _sceneObjects = new List<GameObject>();
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(60f, 1f, 60f);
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
        public IEnumerator ASearch_TakesItsTime_ThenOpensTheContainerToEveryoneInTheLayer()
        {
            yield return Arrange();
            Assert.That(SlotsOf(_container), Is.Empty, "There is loot before any search.");
            Assert.That(LidOf(ViewOf(_b)).activeSelf);

            uint pressed = _server.TimeManager.Tick;
            _a.Scripted.Intent = Interact;
            yield return _harness.WaitUntil(
                () => ViewOf(_b).ChannellerId == _a.Server.ObjectId, "The other Raider never saw the search.");
            Assert.That(_container.IsOpen, Is.False);

            yield return _harness.WaitUntil(() => _container.IsOpen, "The search never completed.");
            Assert.That(_server.TimeManager.Tick - pressed, Is.GreaterThanOrEqualTo(LootContainer.SearchSeconds * _server.TimeManager.TickRate));
            Assert.That(_container.IsChannelling, Is.False);

            ItemStack[] loot = Roll(new System.Random(Seed));
            foreach (Player player in new[] { _a, _b })
            {
                yield return _harness.WaitUntil(
                    () => ViewOf(player).IsOpen && SlotsOf(ViewOf(player)).SequenceEqual(loot), "A Raider never saw the contents.");
                Assert.That(LidOf(ViewOf(player)).activeSelf, Is.False);
            }

            // Whoever searched has no claim on it.
            int before = _b.Inventory.CountOf(loot[0].Id);
            _b.Inventory.RequestTake(ViewOf(_b).NetworkObject, 0, loot[0].Id);
            yield return _harness.WaitUntil(
                () => _b.Inventory.CountOf(loot[0].Id) == before + loot[0].Count, "The other Raider could not take anything.");

            // Searching again neither works nor refills it.
            _a.Scripted.Intent = new RaiderIntent();
            yield return _harness.WaitForServerTicks(_server, 5);
            _a.Scripted.Intent = Interact;
            yield return _harness.WaitForServerTicks(_server, 10);
            Assert.That(_container.IsChannelling, Is.False, "An open container was searched again.");
            Assert.That(SlotsOf(_container)[0].IsEmpty);
        }

        [UnityTest]
        public IEnumerator Damage_InterruptsASearch_AndAHeldControlDoesNotRestartIt()
        {
            yield return Arrange();
            _a.Scripted.Intent = Interact;
            yield return _harness.WaitUntil(() => _container.IsChannelling, "The search never began.");

            _a.Server.GetComponent<Health>().ApplyDamageOnServer(1);
            yield return _harness.WaitUntil(() => !_container.IsChannelling, "Damage did not interrupt the search.");

            yield return _harness.WaitForServerTicks(_server, SearchTicks + 10);
            Assert.That(_container.IsChannelling, Is.False, "Holding the control restarted the search.");
            Assert.That(_container.IsOpen, Is.False, "An interrupted search opened the container.");
            Assert.That(SlotsOf(_container), Is.Empty);

            // Positive control: a new press searches it.
            _a.Scripted.Intent = new RaiderIntent();
            yield return _harness.WaitForServerTicks(_server, 5);
            _a.Scripted.Intent = Interact;
            yield return _harness.WaitUntil(() => _container.IsOpen, "The second search never completed.");
        }

        [UnityTest]
        public IEnumerator WalkingAway_InterruptsASearch()
        {
            yield return Arrange();
            _a.Scripted.Intent = Interact;
            yield return _harness.WaitUntil(() => _container.IsChannelling, "The search never began.");

            _a.Scripted.Intent = new RaiderIntent { Move = Vector2.left };
            yield return _harness.WaitUntil(() => !_container.IsChannelling, "Walking away did not interrupt the search.");

            yield return _harness.WaitForServerTicks(_server, SearchTicks + 10);
            Assert.That(_container.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator TheContents_NeverReachAClientInAnotherLayer()
        {
            yield return Arrange();
            LayerService layers = _server.GetComponent<LayerService>();
            layers.ServerMove(_b.Server, OtherLayer);
            yield return _harness.WaitUntil(() => ViewOf(_b) == null, "A client in another Layer still has the container.");

            _a.Scripted.Intent = Interact;
            yield return _harness.WaitUntil(() => ViewOf(_a).IsOpen, "The search never completed.");
            yield return _harness.WaitForServerTicks(_server, 10);
            Assert.That(ViewOf(_b), Is.Null, "The open container reached another Layer.");

            // Positive control: whoever comes in later sees what is there.
            layers.ServerMove(_b.Server, LayerMember.Surface);
            yield return _harness.WaitUntil(
                () => ViewOf(_b) != null && ViewOf(_b).IsOpen && SlotsOf(ViewOf(_b)).SequenceEqual(SlotsOf(_container)),
                "A Raider who came in later never saw the contents.");
            Assert.That(LidOf(ViewOf(_b)).activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator TheLoot_IsThatOfThePlaceTheContainerStandsIn()
        {
            yield return Arrange();
            GameObject place = new GameObject("LargeInterior");
            _sceneObjects.Add(place);
            place.AddComponent<LayerInfo>().Configure(OtherLayer, "Large interior", LayerSize.Large);
            // Nearer to the Raider than the one on the Surface.
            _container = SpawnContainer(Vector3.left, OtherLayer);
            _server.GetComponent<LayerService>().ServerMove(_a.Server, OtherLayer);

            _a.Scripted.Intent = Interact;
            yield return _harness.WaitUntil(() => _container.IsOpen, "The search never completed.");
            Assert.That(SlotsOf(_container), Is.EqualTo(LootRules.Container(LayerKind.LargeInterior, new System.Random(Seed))));
        }

        [UnityTest]
        public IEnumerator ANewRaid_ClosesTheContainer_AndRollsNewLoot()
        {
            yield return Arrange();
            var random = new System.Random(Seed);
            ItemStack[] first = Roll(random);
            ItemStack[] second = Roll(random);
            Assert.That(second, Is.Not.EqualTo(first), "Precondition: pick a seed whose first two rolls differ.");

            _a.Scripted.Intent = Interact;
            yield return _harness.WaitUntil(() => _container.IsOpen, "The search never completed.");
            Assert.That(Filled(_container), Is.EqualTo(first));

            NetworkConnection connection = _a.Server.Owner;
            // One Raider leaves: the raid goes on, and the container stays open.
            ExtractionService extraction = ExtractionService.Of(_server);
            extraction.ServerExtract(_b.Server, ExtractionRoute.Exfil);
            yield return _harness.WaitForServerTicks(_server, 10);
            Assert.That(_container.IsOpen, "The container closed during the raid.");

            extraction.ServerExtract(_a.Server, ExtractionRoute.Exfil);
            yield return _harness.WaitUntil(
                () => !_container.IsOpen && !ViewOf(_a).IsOpen && !ViewOf(_a).GetComponent<LootHolder>().HasItems, "The container outlived the raid.");
            Assert.That(Filled(_container), Is.Empty);
            Assert.That(LidOf(ViewOf(_a)).activeSelf);

            _server.GetComponent<RaiderRespawner>().RejoinRaider(connection);
            yield return TakeControl(_a);
            yield return _harness.WaitForServerTicks(_server, 5);
            _a.Scripted.Intent = Interact;
            yield return _harness.WaitUntil(() => _container.IsOpen, "The container could not be searched in the next raid.");
            Assert.That(Filled(_container), Is.EqualTo(second));
        }

        private uint SearchTicks => (uint)Mathf.CeilToInt(LootContainer.SearchSeconds * _server.TimeManager.TickRate);

        private static ItemStack[] Roll(System.Random random) => LootRules.Container(LayerKind.Surface, random).ToArray();

        private static IReadOnlyList<ItemStack> SlotsOf(LootContainer container) => container.GetComponent<LootHolder>().Slots;

        private static ItemStack[] Filled(LootContainer container) => SlotsOf(container).Where(stack => !stack.IsEmpty).ToArray();

        private static GameObject LidOf(LootContainer container) => container.transform.Find("Lid").gameObject;

        /// <summary>The container as a client sees it, or null.</summary>
        private LootContainer ViewOf(Player player)
        {
            NetworkObject view = NetworkSessionHarness.FindOnView(player.Client.ClientManager.Objects.Spawned, _container.ObjectId);
            return view != null ? view.GetComponent<LootContainer>() : null;
        }

        /// <summary>A server with the container, and two clients whose Raiders stand in reach of it with empty slots.</summary>
        private IEnumerator Arrange()
        {
            var spawns = new List<Transform>();
            foreach (float x in new[] { -0.8f, 0.8f })
            {
                GameObject spawn = new GameObject("TestSpawn");
                spawn.transform.position = new Vector3(x, 1f, 0f);
                _sceneObjects.Add(spawn);
                spawns.Add(spawn.transform);
            }

            _server = _harness.CreateNetworkManager(withSpawner: true, spawns: spawns.ToArray());
            _server.ServerManager.StartConnection();
            yield return _harness.WaitUntil(() => _server.ServerManager.Started, "Server did not start.");
            _container = SpawnContainer(Vector3.zero, LayerMember.Surface);

            _a = new Player();
            yield return Join(_a);
            _b = new Player();
            yield return Join(_b);
            yield return _harness.WaitUntil(() => ViewOf(_a) != null && ViewOf(_b) != null, "The container never replicated.");
        }

        private LootContainer SpawnContainer(Vector3 position, int layer)
        {
            NetworkObject prefab = null;
#if UNITY_EDITOR
            prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(PrefabPath);
#endif
            Assert.IsNotNull(prefab, "LootContainer prefab missing - run GenerateAll first.");
            NetworkObject nob = _server.GetPooledInstantiated(prefab, position, Quaternion.identity, true);
            nob.GetComponent<LootContainer>().ServerInitSeed(Seed);
            LayerMember.StampBeforeSpawn(nob, layer);
            _server.ServerManager.Spawn(nob);
            return nob.GetComponent<LootContainer>();
        }

        private IEnumerator Join(Player player)
        {
            player.Client = _harness.CreateNetworkManager(withSpawner: false);
            player.Client.ClientManager.StartConnection();
            yield return TakeControl(player);
        }

        /// <summary>Waits for the player's Raider, empties its slots and drives it from the script.</summary>
        private IEnumerator TakeControl(Player player)
        {
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.FindOwnedRaider(player.Client) != null, "A client never saw its Raider.");
            NetworkObject owned = NetworkSessionHarness.FindOwnedRaider(player.Client);
            player.Scripted.Intent = new RaiderIntent();
            owned.GetComponent<RaiderMovement>().SetIntentProvider(player.Scripted);
            player.Inventory = owned.GetComponent<RaiderInventory>();
            player.Server = NetworkSessionHarness.FindOnView(_server.ServerManager.Objects.Spawned, owned.ObjectId);
            yield return _harness.SettleServerRaider(player.Server);

            ItemStack[] slots = NetworkSessionHarness.Carrying();
            player.Server.GetComponent<RaiderInventory>().ServerLoad(slots);
            yield return _harness.WaitUntil(() => player.Inventory.Slots.SequenceEqual(slots), "The slots never reached their owner.");
        }

        private sealed class Player
        {
            public readonly ScriptedRaiderIntentProvider Scripted = new ScriptedRaiderIntentProvider();
            public NetworkManager Client;
            public NetworkObject Server;
            /// <summary>As its owner sees it.</summary>
            public RaiderInventory Inventory;
        }
    }
}
