using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishNet.Managing;
using FishNet.Object;
using LightRaiders.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LightRaiders.Tests
{
    /// <summary>
    /// PlayMode tests for what a death leaves behind and what the next Raider starts with (#91). Which items those are
    /// is tested in the core (InventoryTests, LoadoutsTests).
    /// </summary>
    [TestFixture]
    public class RaiderDeathBagTests
    {
        private const int Lethal = 10000;
        private const int OtherLayer = 5;
        private const int First = InventorySlots.FirstCarried;
        private const int Pocket = InventorySlots.FirstSafePocket;

        private static readonly ItemStack Ring = new ItemStack(ItemId.GoldRing);
        private static readonly ItemStack Smg = new ItemStack(ItemId.Smg, rounds: 7);
        private static readonly ItemStack Backpack = new ItemStack(ItemId.BackpackTier1);
        private static readonly ItemStack Scrap = new ItemStack(ItemId.Scrap, 3);

        private NetworkSessionHarness _harness;
        private List<GameObject> _sceneObjects;
        private NetworkManager _server;
        private NetworkManager _clientA;
        private NetworkManager _clientB;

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
        public IEnumerator ADeath_LeavesABagInItsLayer_ThatASquadmateCanTakeFrom_AndTheOwnerRestartsWithTheFreeKit()
        {
            yield return Arrange();
            Load(_clientA, OwnedAndFree());
            _server.GetComponent<LayerService>().ServerMove(OnServer(_clientA), OtherLayer);
            Vector3 fellAt = OnServer(_clientA).transform.position;

            Kill(_clientA);

            NetworkObject bag = NetworkSessionHarness.FindLootBag(_server.ServerManager.Objects.Spawned);
            Assert.That(bag, Is.Not.Null, "No bag was left.");
            Assert.That(bag.GetComponent<LootHolder>().Slots, Is.EqualTo(new[] { Smg, Backpack, Scrap }));
            Assert.That(LayerMember.ServerLayerOf(bag), Is.EqualTo(OtherLayer));
            Assert.That(NetworkSessionHarness.PlanarDistance(bag.transform.position, fellAt), Is.LessThan(0.1f));

            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.FindOwnedRaider(_clientA) != null && OnServer(_clientA) != null, "A never respawned.");
            ItemStack[] expected = Loadouts.FreeKit.ToArray();
            expected[Pocket] = Ring;
            Assert.That(OnServer(_clientA).GetComponent<RaiderInventory>().Slots, Is.EqualTo(expected));
            RaiderInventory asOwner = NetworkSessionHarness.FindOwnedRaider(_clientA).GetComponent<RaiderInventory>();
            yield return _harness.WaitUntil(() => asOwner.Slots.SequenceEqual(expected), "The new kit never reached its owner.");

            _server.GetComponent<LayerService>().ServerMove(OnServer(_clientB), OtherLayer);
            NetworkObject seenByB = null;
            yield return _harness.WaitUntil(
                () => (seenByB = NetworkSessionHarness.FindLootBag(_clientB.ClientManager.Objects.Spawned)) != null, "B never saw the bag.");
            RaiderInventory squadmate = NetworkSessionHarness.FindOwnedRaider(_clientB).GetComponent<RaiderInventory>();
            squadmate.RequestTake(seenByB, 0, ItemId.Smg);
            yield return _harness.WaitUntil(() => squadmate.Slots.Contains(Smg), "The squadmate never got the SMG.");
            Assert.That(bag.GetComponent<LootHolder>().Slots, Is.EqualTo(new[] { default, Backpack, Scrap }));
        }

        [UnityTest]
        public IEnumerator ADeath_WithNothingButTheFreeKit_LeavesNoBag()
        {
            yield return Arrange();
            Load(_clientA, Loadouts.AfterDeath(OwnedAndFree()));

            Kill(_clientA);

            Assert.That(BagsOnServer, Is.Zero);
        }

        [UnityTest]
        public IEnumerator AFinalDeath_LeavesABagToo()
        {
            yield return Arrange();
            Load(_clientA, OwnedAndFree());
            _server.GetComponent<RaidService>().ServerThroneManifested();

            Kill(_clientA);

            NetworkObject bag = NetworkSessionHarness.FindLootBag(_server.ServerManager.Objects.Spawned);
            Assert.That(bag, Is.Not.Null, "No bag was left.");
            Assert.That(bag.GetComponent<LootHolder>().Slots, Is.EqualTo(new[] { Smg, Backpack, Scrap }));
        }

        [UnityTest]
        public IEnumerator ALostConnection_LeavesNoBag_EvenIfTheRaiderDiesWhileItCloses()
        {
            yield return Arrange();
            _clientA.ClientManager.StopConnection();
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.CountRaiders(_server.ServerManager.Objects.Spawned) == 1, "A's Raider never left.");
            Assert.That(BagsOnServer, Is.Zero, "A's Raider left a bag.");

            NetworkObject raiderB = OnServer(_clientB);
            raiderB.Owner.Disconnect(immediately: false);
            raiderB.GetComponent<Health>().ApplyDamageOnServer(Lethal);
            Assert.That(raiderB.IsSpawned, Is.False, "Precondition: B's Raider should have died first.");
            Assert.That(BagsOnServer, Is.Zero, "B's Raider left a bag.");
        }

        private int BagsOnServer => NetworkSessionHarness.CountLootBags(_server.ServerManager.Objects.Spawned);

        /// <summary>Things worn and carried, some of them free, and one of each in the Safe Pocket.</summary>
        private static ItemStack[] OwnedAndFree()
        {
            ItemStack[] slots = Loadouts.FreeKit.ToArray();
            slots[InventorySlots.FirstWeapon + 1] = Smg;
            slots[InventorySlots.Backpack] = Backpack;
            slots[Pocket] = Ring;
            slots[Pocket + 1] = new ItemStack(ItemId.ShieldCell, isFree: true);
            slots[First + 5] = Scrap;
            return slots;
        }

        private void Load(NetworkManager client, IReadOnlyList<ItemStack> slots) =>
            OnServer(client).GetComponent<RaiderInventory>().ServerLoad(slots);

        private void Kill(NetworkManager client) => OnServer(client).GetComponent<Health>().ApplyDamageOnServer(Lethal);

        /// <summary>The Raider this client owns, as the server has it.</summary>
        private NetworkObject OnServer(NetworkManager client) => NetworkSessionHarness.FindOnView(
            _server.ServerManager.Objects.Spawned, NetworkSessionHarness.FindOwnedRaider(client).ObjectId);

        /// <summary>A server and two clients whose Raiders stand within reach of each other.</summary>
        private IEnumerator Arrange()
        {
            Transform[] spawns = new Transform[2];
            for (int i = 0; i < spawns.Length; i++)
            {
                GameObject spawn = new GameObject("TestSpawn");
                spawn.transform.position = new Vector3(1.2f * i, 1f, 0f);
                _sceneObjects.Add(spawn);
                spawns[i] = spawn.transform;
            }

            _server = _harness.CreateNetworkManager(withSpawner: true, spawns: spawns);
            _server.ServerManager.StartConnection();
            yield return _harness.WaitUntil(() => _server.ServerManager.Started, "Server did not start.");

            _clientA = _harness.CreateNetworkManager(withSpawner: false);
            yield return Join(_clientA);
            _clientB = _harness.CreateNetworkManager(withSpawner: false);
            yield return Join(_clientB);
            // The raid begins on the next tick.
            yield return _harness.WaitUntil(() => _server.GetComponent<RaidService>().Raiders == 2, "The raid never began.");
        }

        private IEnumerator Join(NetworkManager client)
        {
            client.ClientManager.StartConnection();
            yield return _harness.WaitUntil(() => NetworkSessionHarness.FindOwnedRaider(client) != null, "A client never saw its Raider.");
            NetworkSessionHarness.FindOwnedRaider(client).GetComponent<RaiderMovement>().SetIntentProvider(new ScriptedRaiderIntentProvider());
            yield return _harness.SettleServerRaider(OnServer(client));
        }
    }
}
