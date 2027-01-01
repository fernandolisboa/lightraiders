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
    /// PlayMode tests for the in-raid inventory screen and for dropping and taking (#89), driven by the clicks a player
    /// would make. The rules of the slots and of a pile are tested in the core (InventoryTests, LootPileTests).
    /// </summary>
    [TestFixture]
    public class InventoryScreenTests
    {
        public enum Ending { Death, Extraction, LayerChange }

        private const string LootBagPrefabPath = "Assets/LightRaiders/Prefabs/LootBag.prefab";
        private const int OtherLayer = 5;
        private const int First = InventorySlots.FirstCarried;
        private const int Pocket = InventorySlots.FirstSafePocket;

        private static readonly Vector3 SpawnA = new Vector3(-0.6f, 1f, 0f);
        private static readonly Vector3 CloseToA = new Vector3(0.6f, 1f, 0f);
        private static readonly Vector3 FarFromA = new Vector3(8f, 1f, 0f);

        private NetworkSessionHarness _harness;
        private List<GameObject> _sceneObjects;
        private NetworkManager _server;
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
        public IEnumerator WhileOpen_TheRaiderWalks_ButDoesNotTurnOrFire()
        {
            yield return Arrange(CloseToA);
            _a.Screen.Open();
            Assert.That(_a.Screen.IsOpen);

            Vector3 start = _a.Server.transform.position;
            Vector3 facing = _a.Server.transform.forward;
            _a.Scripted.Intent = new RaiderIntent { Move = Vector2.left, AimPoint = start + Vector3.left * 100f, FirePressed = true };
            yield return _harness.WaitUntil(() => _a.Server.transform.position.x < start.x - 1f, "The Raider could not walk.");
            Assert.That(NetworkSessionHarness.CountProjectiles(_server.ServerManager.Objects.Spawned), Is.Zero, "The Raider fired.");
            Assert.That(NetworkSessionHarness.PlanarAngle(_a.Server.transform.forward, facing), Is.LessThan(1f), "The Raider turned to the cursor.");

            // Positive control: the same intent turns and fires once the screen is closed.
            _a.Screen.Close();
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.CountProjectiles(_server.ServerManager.Objects.Spawned) > 0, "Firing never resumed.");
            Assert.That(NetworkSessionHarness.PlanarAngle(_a.Server.transform.forward, Vector3.left), Is.LessThan(1f));
        }

        [UnityTest]
        public IEnumerator Clicks_MoveAndWearItems()
        {
            yield return Arrange(CloseToA);
            yield return Carry(_a, new ItemStack(ItemId.GoldRing), new ItemStack(ItemId.ShieldTier2));
            _a.Screen.Open();

            _a.Screen.ClickSlot(First);
            Assert.That(_a.Screen.Selected, Is.EqualTo(First));
            _a.Screen.ClickSlot(Pocket);
            Assert.That(_a.Screen.Selected, Is.EqualTo(-1));
            yield return _harness.WaitUntil(
                () => _a.Inventory.Slots[Pocket].Id == ItemId.GoldRing && _a.Inventory.Slots[First].IsEmpty, "The Ring never moved.");

            _a.Screen.ClickSlot(First + 1);
            _a.Screen.EquipSelected();
            yield return _harness.WaitUntil(
                () => _a.Inventory.Slots[InventorySlots.Shield].Id == ItemId.ShieldTier2
                    && _a.Inventory.Slots[First + 1].Id == ItemId.ShieldTier1,
                "The Shields never traded places.");
            Assert.That(_a.Server.GetComponent<Health>().MaxShield, Is.EqualTo(75));
        }

        [UnityTest]
        public IEnumerator ARefusedRequest_LeavesTheTrueState_AndSaysWhy()
        {
            yield return Arrange(CloseToA);
            yield return Carry(_a, new ItemStack(ItemId.Pistol, rounds: 5), new ItemStack(ItemId.Scrap, 3));
            ItemStack[] before = _a.Inventory.Slots.ToArray();
            _a.Screen.Open();

            _a.Screen.ClickSlot(First);
            _a.Screen.ClickSlot(Pocket);
            yield return _harness.WaitUntil(() => _a.Screen.Message != string.Empty, "The refusal never came back.");

            Assert.That(_a.Screen.Message, Is.EqualTo(ItemText.Of(Refusal.SafePocketForbids)));
            Assert.That(_a.Inventory.Slots, Is.EqualTo(before));
            Assert.That(_a.Server.GetComponent<RaiderInventory>().Slots, Is.EqualTo(before));

            // Positive control: the next request works.
            _a.Screen.ClickSlot(First + 1);
            _a.Screen.ClickSlot(Pocket);
            yield return _harness.WaitUntil(() => _a.Inventory.Slots[Pocket].Id == ItemId.Scrap, "A valid request did nothing.");
        }

        [UnityTest]
        public IEnumerator ADroppedItem_CanBeTakenByASquadmate()
        {
            yield return Arrange(CloseToA);
            yield return Carry(_a, new ItemStack(ItemId.Scrap, 3), new ItemStack(ItemId.Pistol, rounds: 5));
            yield return Carry(_b);
            _a.Screen.Open();
            _b.Screen.Open();

            _a.Screen.ClickSlot(First);
            _a.Screen.DropOneSelected();
            yield return _harness.WaitUntil(() => _b.Screen.Loot != null, "The squadmate never saw the bag.");
            Assert.That(_a.Screen.Selected, Is.EqualTo(First), "Dropping one of a stack keeps it selected.");

            _a.Screen.ClickSlot(First);
            _a.Screen.ClickSlot(First + 1);
            _a.Screen.DropSelected();
            yield return _harness.WaitUntil(
                () => _b.Screen.Loot.Slots.SequenceEqual(new[] { new ItemStack(ItemId.Scrap), new ItemStack(ItemId.Pistol, rounds: 5) }),
                "The second item never joined the first.");
            Assert.That(NetworkSessionHarness.CountLootBags(_server.ServerManager.Objects.Spawned), Is.EqualTo(1));
            Assert.That(_a.CountOnServer(ItemId.Scrap), Is.EqualTo(2));
            Assert.That(_a.CountOnServer(ItemId.Pistol), Is.EqualTo(0));

            _b.Screen.ClickLoot(1);
            yield return _harness.WaitUntil(() => _b.Inventory.CountOf(ItemId.Pistol) == 1, "The squadmate never got the Pistol.");
            Assert.That(_b.Inventory.Slots[First].Rounds, Is.EqualTo(5), "The rounds were lost.");

            yield return _harness.WaitUntil(() => _b.Screen.Loot != null && _b.Screen.Loot.Slots[1].IsEmpty, "The bag never showed the change.");
            yield return null;
            _b.Screen.ClickLoot(0);
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.CountLootBags(_server.ServerManager.Objects.Spawned) == 0
                    && NetworkSessionHarness.CountLootBags(_a.Client.ClientManager.Objects.Spawned) == 0,
                "The empty bag stayed.");
            Assert.That(_b.CountOnServer(ItemId.Scrap), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator TwoRaidersTakingTheSameItem_GetOneBetweenThem()
        {
            yield return Arrange(CloseToA);
            yield return Carry(_a);
            yield return Carry(_b);
            SpawnBag(Vector3.zero, LayerMember.Surface, new ItemStack(ItemId.GoldRing), new ItemStack(ItemId.Scrap));
            _a.Screen.Open();
            _b.Screen.Open();
            yield return _harness.WaitUntil(() => _a.Screen.Loot != null && _b.Screen.Loot != null, "The bag never replicated.");

            _a.Screen.ClickLoot(0);
            _b.Screen.ClickLoot(0);

            yield return _harness.WaitUntil(
                () => _a.Screen.Message != string.Empty || _b.Screen.Message != string.Empty, "Nobody was refused.");
            Assert.That(_a.CountOnServer(ItemId.GoldRing) + _b.CountOnServer(ItemId.GoldRing), Is.EqualTo(1));
            string refused = _a.Screen.Message != string.Empty ? _a.Screen.Message : _b.Screen.Message;
            Assert.That(refused, Is.EqualTo(ItemText.Of(Refusal.AlreadyTaken)));
        }

        [UnityTest]
        public IEnumerator ABag_IsOnlyForItsLayer_AndOnlyInReach()
        {
            yield return Arrange(FarFromA);
            yield return Carry(_a);
            yield return Carry(_b);
            NetworkObject bag = SpawnBag(SpawnA, LayerMember.Surface, new ItemStack(ItemId.GoldRing));
            yield return _harness.WaitUntil(() => _b.ViewOf(bag) != null, "The bag never replicated.");

            _b.Screen.Open();
            Assert.That(_b.Screen.Loot, Is.Null, "Offered out of reach.");
            _b.Inventory.RequestTake(_b.ViewOf(bag), 0, ItemId.GoldRing);
            yield return _harness.WaitUntil(
                () => _b.Screen.Message == ItemText.Of(Refusal.OutOfReach), "Taking from too far away was not refused.");

            NetworkObject elsewhere = SpawnBag(FarFromA, OtherLayer, new ItemStack(ItemId.Camera));
            yield return _harness.WaitForServerTicks(_server, 10);
            Assert.That(_b.ViewOf(elsewhere), Is.Null, "Seen from another Layer.");
            _server.GetComponent<LayerService>().ServerMove(_b.Server, OtherLayer);
            yield return _harness.WaitUntil(() => _b.ViewOf(elsewhere) != null && _b.ViewOf(bag) == null, "The view never followed the Layer.");

            Assert.That(_b.CountOnServer(ItemId.GoldRing) + _b.CountOnServer(ItemId.Camera), Is.EqualTo(0));
            // Positive control: in the right Layer and in reach, it works.
            yield return _harness.WaitUntil(() => !_b.Screen.IsOpen, "The screen stayed open across Layers.");
            _b.Screen.Open();
            yield return _harness.WaitUntil(() => _b.Screen.Loot != null, "The bag in reach was never offered.");
            _b.Screen.ClickLoot(0);
            yield return _harness.WaitUntil(() => _b.Inventory.CountOf(ItemId.Camera) == 1, "The item was never taken.");
        }

        [UnityTest]
        public IEnumerator TheScreen_Closes_WhenItsOwner([Values(Ending.Death, Ending.Extraction, Ending.LayerChange)] Ending ending)
        {
            yield return Arrange(CloseToA);
            _a.Screen.Open();
            yield return _harness.WaitForServerTicks(_server, 5);
            Assert.That(_a.Screen.IsOpen, "It closed by itself.");

            switch (ending)
            {
                case Ending.Death:
                    _a.Server.GetComponent<Health>().ApplyDamageOnServer(Health.DefaultMaxShield + Health.DefaultMaxHealth);
                    break;
                case Ending.Extraction:
                    ExtractionService.Of(_server).ServerExtract(_a.Server, ExtractionRoute.Exfil);
                    break;
                default:
                    _server.GetComponent<LayerService>().ServerMove(_a.Server, OtherLayer);
                    break;
            }

            yield return _harness.WaitUntil(() => !_a.Screen.IsOpen, "The screen stayed open.");
        }

        [UnityTest]
        public IEnumerator ABagWithItems_OutlivesAnEmptyOne_ButNotTheRaid()
        {
            yield return Arrange(CloseToA);
            NetworkObject empty = SpawnBag(FarFromA, LayerMember.Surface);
            NetworkObject full = SpawnBag(FarFromA, LayerMember.Surface, new ItemStack(ItemId.GoldRing));
            yield return _harness.WaitUntil(() => empty == null || !empty.IsSpawned, "The empty bag stayed.");
            yield return _harness.WaitForServerTicks(_server, 10);
            Assert.That(full != null && full.IsSpawned, "A bag with an item went away.");

            ExtractionService.Of(_server).ServerExtract(_a.Server, ExtractionRoute.Exfil);
            ExtractionService.Of(_server).ServerExtract(_b.Server, ExtractionRoute.Exfil);
            yield return _harness.WaitUntil(() => full == null || !full.IsSpawned, "The bag outlived the raid.");
        }

        /// <summary>A server and two clients, each with a Raider and a screen.</summary>
        private IEnumerator Arrange(Vector3 spawnB)
        {
            var spawns = new List<Transform>();
            foreach (Vector3 position in new[] { SpawnA, spawnB })
            {
                GameObject spawn = new GameObject("TestSpawn");
                spawn.transform.position = position;
                _sceneObjects.Add(spawn);
                spawns.Add(spawn.transform);
            }

            _server = _harness.CreateNetworkManager(withSpawner: true, spawns: spawns.ToArray());
            _server.ServerManager.StartConnection();
            yield return _harness.WaitUntil(() => _server.ServerManager.Started, "Server did not start.");

            _a = new Player();
            yield return AddPlayer(_a);
            _b = new Player();
            yield return AddPlayer(_b);
        }

        private IEnumerator AddPlayer(Player player)
        {
            player.Client = _harness.CreateNetworkManager(withSpawner: false);
            player.Client.ClientManager.StartConnection();
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.FindOwnedRaider(player.Client) != null, "A client never saw its Raider.");

            NetworkObject owned = NetworkSessionHarness.FindOwnedRaider(player.Client);
            owned.GetComponent<RaiderMovement>().SetIntentProvider(player.Scripted);
            player.Inventory = owned.GetComponent<RaiderInventory>();
            player.Server = NetworkSessionHarness.FindOnView(_server.ServerManager.Objects.Spawned, owned.ObjectId);

            GameObject screen = new GameObject("InventoryScreen");
            _sceneObjects.Add(screen);
            player.Screen = screen.AddComponent<InventoryScreen>();
            player.Screen.SetNetworkManager(player.Client);

            yield return _harness.SettleServerRaider(player.Server);
            yield return _harness.WaitUntil(() => player.Inventory.Slots.Count == InventorySlots.Count, "The inventory never reached its owner.");
        }

        private IEnumerator Carry(Player player, params ItemStack[] carried)
        {
            ItemStack[] slots = NetworkSessionHarness.Carrying(carried);
            player.Server.GetComponent<RaiderInventory>().ServerLoad(slots);
            yield return _harness.WaitUntil(() => player.Inventory.Slots.SequenceEqual(slots), "The items never reached their owner.");
        }

        /// <summary>A bag that goes away within a second if it is empty.</summary>
        private NetworkObject SpawnBag(Vector3 position, int layer, params ItemStack[] items)
        {
            NetworkObject prefab = null;
#if UNITY_EDITOR
            prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(LootBagPrefabPath);
#endif
            position.y = 0f;
            NetworkObject bag = _server.GetPooledInstantiated(prefab, position, Quaternion.identity, true);
            bag.GetComponent<LootBag>().ServerInitLifetime(0.5f);
            foreach (ItemStack item in items)
                bag.GetComponent<LootHolder>().ServerAdd(item);
            LayerMember.StampBeforeSpawn(bag, layer);
            _server.ServerManager.Spawn(bag);
            return bag;
        }

        private sealed class Player
        {
            public readonly ScriptedRaiderIntentProvider Scripted = new ScriptedRaiderIntentProvider();
            public NetworkManager Client;
            public NetworkObject Server;
            /// <summary>As its owner sees it.</summary>
            public RaiderInventory Inventory;
            public InventoryScreen Screen;

            public int CountOnServer(ItemId item) => Server.GetComponent<RaiderInventory>().CountOf(item);

            public NetworkObject ViewOf(NetworkObject onServer) =>
                NetworkSessionHarness.FindOnView(Client.ClientManager.Objects.Spawned, onServer.ObjectId);
        }
    }
}
