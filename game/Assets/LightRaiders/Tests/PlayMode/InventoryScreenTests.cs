using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Managing;
using FishNet.Object;
using LightRaiders.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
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

        private static readonly Ending[] Endings = { Ending.Death, Ending.Extraction, Ending.LayerChange };

        private const string ActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string LootBagPrefabPath = "Assets/LightRaiders/Prefabs/LootBag.prefab";
        private const int OtherLayer = 5;
        private const int First = InventorySlots.FirstCarried;
        private const int Pocket = InventorySlots.FirstSafePocket;
        /// <summary>Where the test loadout has Shield Cells that are not free, so that they can be dropped.</summary>
        private const int OwnCells = First + 2;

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
        public IEnumerator ADroppedItem_StaysInTheLayerOfItsRaider()
        {
            yield return Arrange(CloseToA);
            _server.GetComponent<LayerService>().ServerMove(_a.Server, OtherLayer);
            yield return _harness.WaitUntil(
                () => _a.Inventory.GetComponent<LayerMember>().LayerId == OtherLayer, "The owner never saw its new Layer.");
            _a.Screen.Open();

            _a.Screen.ClickSlot(OwnCells);
            _a.Screen.DropSelected();
            yield return _harness.WaitUntil(() => _a.Screen.Loot != null, "The Raider never saw its own bag.");

            NetworkObject bag = NetworkSessionHarness.FindLootBag(_server.ServerManager.Objects.Spawned);
            Assert.That(LayerMember.ServerLayerOf(bag), Is.EqualTo(OtherLayer));
            yield return _harness.WaitForServerTicks(_server, 10);
            Assert.That(_b.ViewOf(bag), Is.Null, "Seen from the Surface.");
        }

        [UnityTest]
        public IEnumerator OnAHost_AnItemDroppedOnABagThatJustWent_GetsANewBag()
        {
            yield return ArrangeHost();
            RaiderInventory inventory = _a.Inventory;
            NetworkObject old = SpawnBag(_a.Server.transform.position, LayerMember.Surface, new ItemStack(ItemId.GoldRing));
            yield return _harness.WaitForServerTicks(_server, 10);

            _server.ServerManager.Despawn(old);
            inventory.RequestDrop(OwnCells, onlyOne: false);

            yield return _harness.WaitUntil(() => inventory.Slots[OwnCells].IsEmpty, "The drop was never applied.");
            yield return _harness.WaitForServerTicks(_server, 10);
            NetworkObject bag = NetworkSessionHarness.FindLootBag(_server.ServerManager.Objects.Spawned);
            Assert.That(bag, Is.Not.Null, "The item was lost.");
            Assert.That(bag.GetComponent<LootHolder>().Slots, Is.EqualTo(new[] { NetworkSessionHarness.TestLoadout[OwnCells] }));
        }

        [UnityTest]
        public IEnumerator AFreeItem_VanishesWhenDropped_AndTheButtonsSaySo()
        {
            yield return Arrange(CloseToA);
            yield return Carry(_a, new ItemStack(ItemId.ShieldCell, 2, isFree: true), new ItemStack(ItemId.ShieldCell));
            (ItemTile Tile, Button Button, Text Label)[] tiles = GiveView(_a);
            _a.Screen.Open();
            Assert.That(tiles[First].Label.text, Is.EqualTo("Shield Cell\nx2 free kit"));
            Assert.That(tiles[First + 1].Label.text, Is.EqualTo("Shield Cell\nx1"));

            _a.Screen.ClickSlot(First + 1);
            yield return null;
            Assert.That(ButtonTexts(), Is.EqualTo(new[] { "Drop", "Drop one" }));
            _a.Screen.ClickSlot(First + 1);

            _a.Screen.ClickSlot(First);
            yield return null;
            Assert.That(ButtonTexts(), Is.EqualTo(new[] { "Discard", "Discard one" }));
            _a.Screen.DropOneSelected();
            yield return _harness.WaitUntil(() => _a.Inventory.Slots[First].Count == 1, "One was never dropped.");
            _a.Screen.DropSelected();
            yield return _harness.WaitUntil(() => _a.Inventory.Slots[First].IsEmpty, "The rest was never dropped.");
            yield return _harness.WaitForServerTicks(_server, 5);
            Assert.That(NetworkSessionHarness.CountLootBags(_server.ServerManager.Objects.Spawned), Is.Zero, "The free item lies in a bag.");
            Assert.That(_a.CountOnServer(ItemId.ShieldCell), Is.EqualTo(1));

            string[] ButtonTexts() => new[] { "Drop", "DropOne" }
                .Select(button => _a.Screen.transform.Find("View/" + button).GetComponentInChildren<Text>().text)
                .ToArray();
        }

        [UnityTest]
        public IEnumerator TheTiles_ShowTheTrueState_AndClickTheirOwnSlots()
        {
            yield return Arrange(CloseToA);
            yield return Carry(_a, new ItemStack(ItemId.Pistol), new ItemStack(ItemId.Scrap, 3));
            (ItemTile Tile, Button Button, Text Label)[] tiles = GiveView(_a);
            _a.Screen.Open();
            Assert.That(tiles[First].Label.text, Is.EqualTo(ItemText.Of(new ItemStack(ItemId.Pistol))));
            Assert.That(tiles[InventorySlots.Relic].Label.text, Is.EqualTo("Relic"), "An empty worn slot says what it is for.");
            Assert.That(tiles[First + InventorySlots.BaseCarried - 1].Tile.gameObject.activeSelf);
            Assert.That(tiles[First + InventorySlots.BaseCarried].Tile.gameObject.activeSelf, Is.False, "A slot without a backpack for it.");

            tiles[First].Button.onClick.Invoke();
            tiles[Pocket].Button.onClick.Invoke();
            yield return _harness.WaitUntil(() => _a.Screen.Message != string.Empty, "The refusal never came back.");
            yield return null;
            Assert.That(tiles[First].Label.text, Is.EqualTo(ItemText.Of(new ItemStack(ItemId.Pistol))));
            Assert.That(tiles[Pocket].Label.text, Is.Empty);

            tiles[First + 1].Button.onClick.Invoke();
            tiles[Pocket].Button.onClick.Invoke();
            yield return _harness.WaitUntil(
                () => tiles[Pocket].Label.text == ItemText.Of(new ItemStack(ItemId.Scrap, 3)) && tiles[First + 1].Label.text == string.Empty,
                "The tiles never showed the move.");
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
        public IEnumerator TheScreen_Closes_WhenItsOwner([ValueSource(nameof(Endings))] Ending ending)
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
                    FoldService.Of(_server).ServerExtract(_a.Server, ExtractionRoute.Exfil);
                    break;
                default:
                    _server.GetComponent<LayerService>().ServerMove(_a.Server, OtherLayer);
                    break;
            }

            yield return _harness.WaitUntil(() => !_a.Screen.IsOpen, "The screen stayed open.");
        }

        [UnityTest]
        public IEnumerator ABag_LastsUntilTheRaidEnds()
        {
            yield return Arrange(CloseToA);
            NetworkObject bag = SpawnBag(FarFromA, LayerMember.Surface, new ItemStack(ItemId.GoldRing));
            FoldService.Of(_server).ServerExtract(_a.Server, ExtractionRoute.Exfil);
            yield return _harness.WaitForServerTicks(_server, 30);
            Assert.That(bag != null && bag.IsSpawned, "The bag went away with a Raider still in the raid.");

            FoldService.Of(_server).ServerExtract(_b.Server, ExtractionRoute.Exfil);
            yield return _harness.WaitUntil(() => bag == null || !bag.IsSpawned, "The bag outlived the raid.");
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

        /// <summary>One process that serves and plays, as the released game does.</summary>
        private IEnumerator ArrangeHost()
        {
            GameObject spawn = new GameObject("TestSpawn");
            spawn.transform.position = SpawnA;
            _sceneObjects.Add(spawn);
            _server = _harness.CreateNetworkManager(withSpawner: true, spawns: new[] { spawn.transform });
            _server.ServerManager.StartConnection();
            yield return _harness.WaitUntil(() => _server.ServerManager.Started, "Server did not start.");
            _server.ClientManager.StartConnection();
            yield return _harness.WaitUntil(() => NetworkSessionHarness.FindOwnedRaider(_server) != null, "The host never saw its Raider.");

            NetworkObject raider = NetworkSessionHarness.FindOwnedRaider(_server);
            _a = new Player { Client = _server, Server = raider, Inventory = raider.GetComponent<RaiderInventory>() };
            raider.GetComponent<RaiderMovement>().SetIntentProvider(_a.Scripted);
            yield return _harness.SettleServerRaider(raider);
        }

        /// <summary>Replaces a player's screen with one that draws, and returns the tiles of its slots.</summary>
        private (ItemTile Tile, Button Button, Text Label)[] GiveView(Player player)
        {
            InputActionAsset actions = null;
#if UNITY_EDITOR
            actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
#endif
            GameObject root = new GameObject("DrawnInventoryScreen");
            _sceneObjects.Add(root);
            // Inactive while configuring: the screen hooks its tiles up in Awake.
            root.SetActive(false);
            GameObject view = CreateChild("View", root);
            GameObject lootView = CreateChild("Loot", view);
            var tiles = Enumerable.Range(0, InventorySlots.Count).Select(_ => CreateTile(view)).ToArray();

            player.Screen = root.AddComponent<InventoryScreen>();
            player.Screen.SetNetworkManager(player.Client);
            player.Screen.SetView(
                actions, view, tiles.Select(tile => tile.Tile).ToArray(), lootView, new ItemTile[0],
                CreateButton("Wear", view), CreateButton("Drop", view), CreateButton("DropOne", view), CreateChild("Message", view).AddComponent<Text>());
            root.SetActive(true);
            return tiles;
        }

        private static (ItemTile Tile, Button Button, Text Label) CreateTile(GameObject view)
        {
            GameObject go = CreateChild("Tile", view);
            Button button = go.AddComponent<Button>();
            Text label = CreateChild("Label", go).AddComponent<Text>();
            ItemTile tile = go.AddComponent<ItemTile>();
            tile.SetParts(button, go.AddComponent<Image>(), label);
            return (tile, button, label);
        }

        private static Button CreateButton(string name, GameObject view)
        {
            Button button = CreateChild(name, view).AddComponent<Button>();
            CreateChild("Label", button.gameObject).AddComponent<Text>();
            return button;
        }

        private static GameObject CreateChild(string name, GameObject parent)
        {
            GameObject child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        private IEnumerator Carry(Player player, params ItemStack[] carried)
        {
            ItemStack[] slots = NetworkSessionHarness.Carrying(carried);
            player.Server.GetComponent<RaiderInventory>().ServerLoad(slots);
            yield return _harness.WaitUntil(() => player.Inventory.Slots.SequenceEqual(slots), "The items never reached their owner.");
        }

        private NetworkObject SpawnBag(Vector3 position, int layer, params ItemStack[] items)
        {
            NetworkObject prefab = null;
#if UNITY_EDITOR
            prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(LootBagPrefabPath);
#endif
            position.y = 0f;
            NetworkObject bag = _server.GetPooledInstantiated(prefab, position, Quaternion.identity, true);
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
