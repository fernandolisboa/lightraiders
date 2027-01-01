using System.Collections;
using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Object;
using LightRaiders.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LightRaiders.Tests
{
    /// <summary>
    /// PlayMode tests for the inventory of a Raider (#87): who receives it, and what follows from it. The rules of the
    /// slots are tested in the core (InventoryTests).
    /// </summary>
    [TestFixture]
    public class RaiderInventoryTests
    {
        private NetworkSessionHarness _harness;
        private List<GameObject> _sceneObjects;

        private NetworkManager _server;
        private NetworkManager _clientA;
        private RaiderInventory _onServer;
        private RaiderInventory _onOwner;
        private RaiderInventory _onOther;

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
        public IEnumerator OnlyTheOwner_ReceivesTheContents()
        {
            yield return Arrange();
            Assert.That(_onServer.Slots, Is.EqualTo(NetworkSessionHarness.TestLoadout), "A Raider starts with the test loadout.");
            yield return _harness.WaitUntil(() => SameSlots(_onOwner, _onServer), "The loadout never reached its owner.");

            _onServer.ServerAdd(new ItemStack(ItemId.GoldRing));
            _onServer.ServerAdd(new ItemStack(ItemId.Scrap, 4));
            _onServer.ServerTryUse(ItemId.HatchKey);
            _onServer.GetComponent<Health>().ApplyDamageOnServer(7);

            yield return _harness.WaitUntil(() => SameSlots(_onOwner, _onServer), "The changes never reached the owner.");
            Assert.That(_onOwner.CountOf(ItemId.GoldRing), Is.EqualTo(1));
            Assert.That(_onOwner.CountOf(ItemId.HatchKey), Is.EqualTo(0));

            // The damage shows that the other client does receive what is public.
            yield return _harness.WaitUntil(
                () => _onOther.GetComponent<Health>().Shield == _onServer.GetComponent<Health>().Shield, "The other client gets no updates.");
            yield return _harness.WaitForServerTicks(_server, 10);
            Assert.That(_onOther.Slots, Is.Empty, "Another client received the contents.");
        }

        [UnityTest]
        public IEnumerator TheWornShield_SetsTheSizeOfTheShield_ForEveryone()
        {
            yield return Arrange();
            Health onServer = _onServer.GetComponent<Health>();
            Health onOther = _onOther.GetComponent<Health>();
            Assert.That(onServer.MaxShield, Is.EqualTo(50), "The free Shield is tier 1.");
            Assert.That(onServer.Shield, Is.EqualTo(50), "A Raider starts with a full Shield.");

            foreach ((ItemId shield, int size) in new[] { (ItemId.ShieldTier2, 75), (ItemId.ShieldTier3, 100), (ItemId.None, 0) })
            {
                ItemStack[] slots = NetworkSessionHarness.Carrying();
                slots[InventorySlots.Shield] = shield == ItemId.None ? default : new ItemStack(shield);
                _onServer.ServerLoad(slots);

                Assert.That(onServer.MaxShield, Is.EqualTo(size));
                Assert.That(onServer.Shield, Is.EqualTo(size));
                yield return _harness.WaitUntil(
                    () => onOther.MaxShield == size && onOther.Shield == size, "The other client never saw a Shield of " + size + ".");
            }

            onServer.ApplyDamageOnServer(10);
            Assert.That(onServer.CurrentHealth, Is.EqualTo(onServer.MaxHealth - 10), "Without a Shield, damage goes to Health.");
        }

        [UnityTest]
        public IEnumerator ABiggerShield_DoesNotFillItself_AndASmallerOneLosesTheRest()
        {
            yield return Arrange();
            Health health = _onServer.GetComponent<Health>();

            health.ServerSetMaxShield(100);
            Assert.That(health.Shield, Is.EqualTo(50));

            health.ServerSetMaxShield(20);
            health.ServerSetMaxShield(100);
            Assert.That(health.Shield, Is.EqualTo(20));
        }

        [UnityTest]
        public IEnumerator TheHud_ShowsWhatTheOwnerCarries()
        {
            yield return Arrange();
            GameObject go = new GameObject("RaidHud");
            _sceneObjects.Add(go);
            RaidHud hud = go.AddComponent<RaidHud>();
            hud.SetNetworkManager(_clientA);

            yield return _harness.WaitUntil(
                () => hud.ItemsText == "Shield Cells: 4 (Q) | Bandages: 2, Medkits: 0 (F) | Hatch Keys: 1 | Choir Remnants: 0",
                () => "The HUD shows: " + hud.ItemsText);

            _onServer.ServerLoad(NetworkSessionHarness.Carrying(
                new ItemStack(ItemId.Medkit, 2), new ItemStack(ItemId.PowerRemnant, 3), new ItemStack(ItemId.ThroneRemnant)));
            yield return _harness.WaitUntil(
                () => hud.ItemsText == "Shield Cells: 0 (Q) | Bandages: 0, Medkits: 2 (F) | Hatch Keys: 0 | Choir Remnants: 4",
                () => "The HUD shows: " + hud.ItemsText);
        }

        /// <summary>A Raider of client A, as the server, its owner and a client that joined later see it.</summary>
        private IEnumerator Arrange()
        {
            Transform[] spawns = new Transform[2];
            for (int i = 0; i < spawns.Length; i++)
            {
                GameObject spawn = new GameObject("TestSpawn");
                spawn.transform.position = new Vector3(10f - 20f * i, 1f, 0f);
                _sceneObjects.Add(spawn);
                spawns[i] = spawn.transform;
            }

            _server = _harness.CreateNetworkManager(withSpawner: true, spawns: spawns);
            _server.ServerManager.StartConnection();
            yield return _harness.WaitUntil(() => _server.ServerManager.Started, "Server did not start.");

            _clientA = _harness.CreateNetworkManager(withSpawner: false);
            _clientA.ClientManager.StartConnection();
            yield return _harness.WaitUntil(() => NetworkSessionHarness.FindOwnedRaider(_clientA) != null, "Client A never saw its Raider.");
            NetworkObject owned = NetworkSessionHarness.FindOwnedRaider(_clientA);
            owned.GetComponent<RaiderMovement>().SetIntentProvider(new ScriptedRaiderIntentProvider());

            NetworkManager clientB = _harness.CreateNetworkManager(withSpawner: false);
            clientB.ClientManager.StartConnection();
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.FindOwnedRaider(clientB) != null
                    && NetworkSessionHarness.FindOnView(clientB.ClientManager.Objects.Spawned, owned.ObjectId) != null,
                "Client B never saw both Raiders.");
            NetworkSessionHarness.FindOwnedRaider(clientB).GetComponent<RaiderMovement>().SetIntentProvider(new ScriptedRaiderIntentProvider());

            _onServer = NetworkSessionHarness.FindOnView(_server.ServerManager.Objects.Spawned, owned.ObjectId).GetComponent<RaiderInventory>();
            _onOwner = owned.GetComponent<RaiderInventory>();
            _onOther = NetworkSessionHarness.FindOnView(clientB.ClientManager.Objects.Spawned, owned.ObjectId).GetComponent<RaiderInventory>();
        }

        private static bool SameSlots(RaiderInventory a, RaiderInventory b)
        {
            if (a.Slots.Count != b.Slots.Count)
                return false;
            for (int i = 0; i < a.Slots.Count; i++)
            {
                if (a.Slots[i] != b.Slots[i])
                    return false;
            }

            return true;
        }
    }
}
