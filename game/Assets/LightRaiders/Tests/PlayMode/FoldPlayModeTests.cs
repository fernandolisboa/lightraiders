using System;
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
    /// PlayMode tests for the way from the Fold into a raid and back (#92) and for its stations (#93), with real
    /// profiles on disk. Who may enter with what, and the rules of the stations, are tested in the core (FoldTests,
    /// LoadoutPickerTests, StationTests).
    /// </summary>
    [TestFixture]
    public class FoldPlayModeTests
    {
        private const int Lethal = 10000;

        private static readonly ItemStack Smg = new ItemStack(ItemId.Smg, rounds: 7);
        private static readonly ItemStack Ring = new ItemStack(ItemId.GoldRing);
        private static readonly ItemStack Key = new ItemStack(ItemId.HatchKey);

        private NetworkSessionHarness _harness;
        private List<GameObject> _sceneObjects;
        private NetworkManager _server;

        /// <summary>One player at one computer.</summary>
        private sealed class Player
        {
            public Guid Id;
            public NetworkManager Client;
            public FoldClient Fold;
        }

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
                UnityEngine.Object.Destroy(sceneObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator NothingSpawns_UntilThePlayerEnters_WithTheFreeKitIfTheyHaveNothing()
        {
            yield return StartServer();
            Player player = NewPlayer();
            yield return Connect(player);
            yield return _harness.WaitForServerTicks(_server, 30);
            Assert.That(RaidersOnServer, Is.Zero);
            Assert.That(_server.GetComponent<RaidService>().InProgress, Is.False);
            Assert.That(player.Fold.IsInFold, Is.True);

            player.Fold.RequestRaid();

            yield return WaitForRaider(player);
            Assert.That(OnServer(player).GetComponent<RaiderInventory>().Slots, Is.EqualTo(Loadouts.FreeKit));
            yield return _harness.WaitUntil(() => !player.Fold.IsInFold, "The client still shows the Fold.");
        }

        [UnityTest]
        public IEnumerator ClickingAnItem_ThenRaid_TakesItFromTheStash()
        {
            Player player = NewPlayer(Smg, Ring);
            yield return StartServer();
            yield return Connect(player);
            FoldScreen screen = player.Client.gameObject.AddComponent<FoldScreen>();
            yield return null;

            screen.ClickStash(0);
            screen.ClickStash(0);
            screen.ClickSlot(InventorySlots.FirstCarried);
            screen.PutBackSelected();
            Assert.That(screen.Message, Is.Empty);
            screen.ClickRaid();
            yield return WaitForRaider(player);

            RaiderInventory raider = OnServer(player).GetComponent<RaiderInventory>();
            Assert.That(raider.Slots[InventorySlots.FirstWeapon], Is.EqualTo(Smg));
            Assert.That(raider.Slots.Count(stack => stack.Id == ItemId.Pistol), Is.Zero);
            yield return _harness.WaitUntil(() => !player.Fold.IsInFold, "The client still shows the Fold.");
            Assert.That(player.Fold.Profile.Stash, Is.EqualTo(new[] { Ring }));
        }

        [UnityTest]
        public IEnumerator AForbiddenLoadout_IsRefused_AndNothingLeavesTheStash()
        {
            Player player = NewPlayer(Smg);
            yield return StartServer();
            yield return Connect(player);

            // The screen can't ask for this, but a changed client can.
            player.Client.ClientManager.Broadcast(new EnterRaidBroadcast { Loadout = new[] { Smg, Smg } });

            yield return _harness.WaitUntil(() => player.Fold.RaidRefusal == RaidRefusal.NotInStash, "The loadout was not refused.");
            yield return _harness.WaitForServerTicks(_server, 10);
            Assert.That(RaidersOnServer, Is.Zero);
            Assert.That(SavedStashOf(player), Is.EqualTo(new[] { Smg }));
            Assert.That(player.Fold.MayEnterRaid, Is.True);
        }

        [UnityTest]
        public IEnumerator WhatIsExtracted_IsSavedInTheStash_AndListedInTheFold()
        {
            Player player = NewPlayer(Smg);
            yield return StartServer();
            yield return Connect(player);
            yield return EnterRaid(player);
            OnServer(player).GetComponent<RaiderInventory>().ServerAdd(Ring);

            FoldService.Of(_server).ServerExtract(OnServer(player), ExtractionRoute.Exfil);

            Assert.That(SavedStashOf(player), Is.EquivalentTo(new[] { Smg, Ring }));
            yield return _harness.WaitUntil(() => player.Fold.IsInFold && player.Fold.LastRaid != null, "The client never came back to the Fold.");
            Assert.That(player.Fold.LastRaid.Value.IsExtracted, Is.True);
            Assert.That(player.Fold.LastRaid.Value.Kept, Is.EquivalentTo(new[] { Smg, Ring }));
            Assert.That(player.Fold.Picker.Stash, Is.EquivalentTo(new[] { Smg, Ring }));
        }

        [UnityTest]
        public IEnumerator KillingTheHostInTheMiddleOfARaid_ReturnsWhatWasBrought()
        {
            Player player = NewPlayer(Smg);
            yield return StartServer();
            yield return Connect(player);
            yield return EnterRaid(player);
            OnServer(player).GetComponent<RaiderInventory>().ServerAdd(Ring);
            Assert.That(player.Fold.Profile.Stash, Is.Empty, "Precondition: the SMG is in the raid.");

            // A host that starts now finds the files as they are, with the raid still on record.
            Assert.That(SavedStashOf(player), Is.EqualTo(new[] { Smg }));
        }

        [UnityTest]
        public IEnumerator ALostConnection_ReturnsWhatWasBrought_AndThePlayerCanComeBack()
        {
            Player player = NewPlayer(Smg);
            yield return StartServer();
            yield return Connect(player);
            yield return EnterRaid(player);

            player.Client.ClientManager.StopConnection();
            yield return _harness.WaitUntil(() => RaidersOnServer == 0, "The Raider never left.");
            yield return _harness.WaitUntil(
                () => !player.Client.ClientManager.Started && !player.Fold.HasProfile, "The client still shows its old profile.");

            player.Client.ClientManager.StartConnection();
            yield return _harness.WaitUntil(() => player.Fold.MayEnterRaid, "The player never got back into the Fold.");
            Assert.That(player.Fold.Profile.Stash, Is.EqualTo(new[] { Smg }));
        }

        [UnityTest]
        public IEnumerator ASecondConnectionOfAPlayer_GetsNoProfileAndNoRaider_UntilTheFirstIsGone()
        {
            Player player = NewPlayer(Smg);
            yield return StartServer();
            yield return Connect(player);
            yield return EnterRaid(player);

            Player again = new Player { Id = player.Id };
            StartClient(again);
            yield return _harness.WaitUntil(() => again.Fold.JoinRefusal == JoinRefusal.AlreadyConnected, "The second connection was not refused.");
            again.Client.ClientManager.Broadcast(new EnterRaidBroadcast { Loadout = new[] { Smg } });
            yield return _harness.WaitUntil(() => again.Fold.RaidRefusal == RaidRefusal.NotInFold, "The second connection could ask for a raid.");
            Assert.That(again.Fold.HasProfile, Is.False);
            Assert.That(RaidersOnServer, Is.EqualTo(1));

            player.Client.ClientManager.StopConnection();
            yield return _harness.WaitUntil(() => again.Fold.HasProfile, "The second connection was never let in.");
            Assert.That(again.Fold.Profile.Stash, Is.EqualTo(new[] { Smg }));
        }

        [UnityTest]
        public IEnumerator AFallenPlayer_KeepsTheSafePocket_AndWaits_WhileOthersJoinTheRaidInProgress()
        {
            Player fallen = NewPlayer();
            Player second = NewPlayer();
            Player late = NewPlayer();
            yield return StartServer();
            yield return Connect(fallen);
            yield return Connect(second);
            yield return Connect(late);
            yield return EnterRaid(fallen);
            yield return EnterRaid(second);
            RaidService raid = _server.GetComponent<RaidService>();
            yield return _harness.WaitUntil(() => raid.Raiders == 2, "The raid never began.");
            ItemStack[] slots = Loadouts.FreeKit.ToArray();
            slots[InventorySlots.FirstSafePocket] = Key;
            OnServer(fallen).GetComponent<RaiderInventory>().ServerLoad(slots);
            raid.ServerThroneManifested();

            OnServer(fallen).GetComponent<Health>().ApplyDamageOnServer(Lethal);

            yield return _harness.WaitUntil(() => fallen.Fold.Profile.IsFallen && fallen.Fold.IsInFold, "The Fallen player never came back to the Fold.");
            Assert.That(fallen.Fold.LastRaid.Value.IsExtracted, Is.False);
            Assert.That(SavedStashOf(fallen), Is.EqualTo(new[] { Key }));
            Assert.That(fallen.Fold.MayEnterRaid, Is.False);

            yield return EnterRaid(late);
            Assert.That(raid.InProgress && raid.DeathIsFinal, "The late player started another raid.");

            FoldService.Of(_server).ServerExtract(OnServer(second), ExtractionRoute.Exfil);
            yield return _harness.WaitForServerTicks(_server, 10);
            Assert.That(fallen.Fold.MayEnterRaid, Is.False, "The raid goes on with the late player.");
            FoldService.Of(_server).ServerExtract(OnServer(late), ExtractionRoute.Exfil);
            yield return _harness.WaitUntil(() => fallen.Fold.MayEnterRaid, "The Fallen player was never released.");
        }

        [UnityTest]
        public IEnumerator ADeathThatIsNotFinal_KeepsThePlayerInTheRaid()
        {
            Player player = NewPlayer(Smg);
            yield return StartServer();
            yield return Connect(player);
            yield return EnterRaid(player);
            int first = OnServer(player).ObjectId;

            OnServer(player).GetComponent<Health>().ApplyDamageOnServer(Lethal);
            yield return _harness.WaitUntil(() => NetworkSessionHarness.FindOwnedRaider(player.Client) == null, "The dead Raider never left the client.");
            Assert.That(player.Fold.IsInFold, Is.False, "The Fold opened during the respawn delay.");

            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.FindOwnedRaider(player.Client) is NetworkObject raider && raider.ObjectId != first, "The Raider never respawned.");
            Assert.That(player.Fold.IsInFold, Is.False);
        }

        [UnityTest]
        public IEnumerator AClient_OnlyReceivesItsOwnProfile()
        {
            Player a = NewPlayer(Smg);
            Player b = NewPlayer(Ring);
            yield return StartServer();
            yield return Connect(a);
            yield return Connect(b);
            var seenByB = new List<ItemStack>();
            b.Client.ClientManager.RegisterBroadcast<ProfileBroadcast>((profile, _) => seenByB.AddRange(profile.Stash));

            yield return EnterRaid(a);
            FoldService.Of(_server).ServerExtract(OnServer(a), ExtractionRoute.Exfil);
            yield return _harness.WaitUntil(() => a.Fold.LastRaid != null && a.Fold.IsInFold, "A never came back to the Fold.");
            yield return _harness.WaitForServerTicks(_server, 10);

            Assert.That(seenByB, Is.Empty);
            Assert.That(b.Fold.LastRaid, Is.Null);
            Assert.That(a.Fold.Profile.Stash, Is.EqualTo(new[] { Smg }));
            Assert.That(b.Fold.Profile.Stash, Is.EqualTo(new[] { Ring }));
        }

        [UnityTest]
        public IEnumerator TheHost_EntersFromTheFoldToo()
        {
            yield return StartServer();
            Player host = new Player { Id = Guid.NewGuid(), Client = _server, Fold = NetworkSessionHarness.AddFold(_server) };
            _server.ClientManager.StartConnection();
            yield return _harness.WaitUntil(() => host.Fold.MayEnterRaid, "The host never got into the Fold.");
            Assert.That(RaidersOnServer, Is.Zero);

            yield return EnterRaid(host);
            FoldService.Of(_server).ServerExtract(OnServer(host), ExtractionRoute.Hatch);

            yield return _harness.WaitUntil(() => host.Fold.MayEnterRaid && host.Fold.LastRaid != null, "The host never came back to the Fold.");
        }

        [UnityTest]
        public IEnumerator CraftingRecyclingBuyingAndSelling_FromAClient_AreSaved()
        {
            var profile = new Profile();
            foreach (ItemStack stack in new[] { new ItemStack(ItemId.Fabric, 3), new ItemStack(ItemId.Chemicals, 4), Ring, Smg })
                profile.Stash.Add(stack);
            Player player = NewPlayer();
            _harness.Profiles.Save(player.Id, profile);
            yield return StartServer();
            yield return Connect(player);
            FoldScreen screen = player.Client.gameObject.AddComponent<FoldScreen>();
            StationScreen stations = player.Client.GetComponent<StationScreen>();
            yield return null;

            screen.OpenTab(FoldTab.Workbench);
            stations.ClickOffer(IndexOf(stations, ItemId.Smg));
            Assert.That(stations.Details, Does.Contain("Scrap: need 8, you have 0 (8 missing)"));
            Assert.That(stations.MayAct, Is.False);
            stations.ClickOffer(IndexOf(stations, ItemId.Medkit));
            yield return Act(player, stations);
            Assert.That(stations.Message, Is.EqualTo("Crafted: Medkit."));

            screen.OpenTab(FoldTab.Trader);
            screen.ClickStash(SlotOf(player, ItemId.GoldRing));
            Assert.That(stations.Details, Does.Contain("pays 300 Lumens"));
            yield return Act(player, stations);
            stations.ClickOffer(IndexOf(stations, ItemId.Bandage));
            yield return Act(player, stations);

            screen.OpenTab(FoldTab.Recycler);
            screen.ClickStash(SlotOf(player, ItemId.Smg));
            Assert.That(stations.Details, Does.Contain("4 Scrap").And.Contain("rounds"));
            yield return Act(player, stations);

            Assert.That(
                SavedStashOf(player).Select(stack => stack.Id),
                Is.EquivalentTo(new[] { ItemId.Medkit, ItemId.Bandage, ItemId.Scrap, ItemId.Fabric, ItemId.Electronics }));
            Assert.That(_harness.Profiles.Load(player.Id).Profile.Lumens.Amount, Is.EqualTo(285));
            Assert.That(player.Fold.Profile.Stash, Is.EqualTo(SavedStashOf(player)));
        }

        [UnityTest]
        public IEnumerator UsingAStation_KeepsTheLoadoutBeingChosen()
        {
            Player player = NewPlayer(Smg, Ring);
            yield return StartServer();
            yield return Connect(player);
            FoldScreen screen = player.Client.gameObject.AddComponent<FoldScreen>();
            StationScreen stations = player.Client.GetComponent<StationScreen>();
            yield return null;
            screen.ClickStash(SlotOf(player, ItemId.Smg));

            screen.OpenTab(FoldTab.Trader);
            screen.ClickStash(SlotOf(player, ItemId.GoldRing));
            yield return Act(player, stations);

            Assert.That(player.Fold.Picker.Loadout[InventorySlots.FirstWeapon], Is.EqualTo(Smg));
            Assert.That(player.Fold.Picker.Stash, Is.Empty);
        }

        [UnityTest]
        public IEnumerator ARepeatedClick_AppliesAnActionOnce()
        {
            var profile = new Profile();
            profile.Lumens.Earn(100);
            Player player = NewPlayer();
            _harness.Profiles.Save(player.Id, profile);
            yield return StartServer();
            yield return Connect(player);
            FoldScreen screen = player.Client.gameObject.AddComponent<FoldScreen>();
            StationScreen stations = player.Client.GetComponent<StationScreen>();
            yield return null;
            screen.OpenTab(FoldTab.Trader);
            stations.ClickOffer(IndexOf(stations, ItemId.Bandage));

            stations.Act();
            stations.Act();
            Assert.That(player.Fold.MayEnterRaid, Is.False, "The host has not answered yet.");
            yield return _harness.WaitUntil(() => !player.Fold.IsAwaitingStation, "The host never answered.");
            stations.Act(); // late: the answer dropped the pick
            yield return _harness.WaitForServerTicks(_server, 10);

            Assert.That(_harness.Profiles.Load(player.Id).Profile.Lumens.Amount, Is.EqualTo(85));
            Assert.That(SavedStashOf(player), Is.EqualTo(new[] { new ItemStack(ItemId.Bandage) }));
        }

        [UnityTest]
        public IEnumerator AStationRequestTheRulesRefuse_ChangesNothing()
        {
            Player player = NewPlayer(Ring);
            yield return StartServer();
            yield return Connect(player);

            // The screen can't ask for this, but a changed client can.
            Assert.That(player.Fold.RequestStation(StationAction.Buy, new ItemStack(ItemId.Pistol)), Is.True);

            yield return _harness.WaitUntil(() => !player.Fold.IsAwaitingStation, "The host never answered.");
            Assert.That(player.Fold.StationRefusal, Is.EqualTo(StationRefusal.TooFewLumens));
            Assert.That(SavedStashOf(player), Is.EqualTo(new[] { Ring }));
        }

        private static int IndexOf(StationScreen stations, ItemId offer) => stations.Offers.ToList().IndexOf(offer);

        private static int SlotOf(Player player, ItemId item) => player.Fold.Profile.Stash.Select(stack => stack.Id).ToList().IndexOf(item);

        private IEnumerator Act(Player player, StationScreen stations)
        {
            Assert.That(stations.MayAct, Is.True, stations.Details);
            stations.Act();
            yield return _harness.WaitUntil(() => !player.Fold.IsAwaitingStation, "The host never answered.");
        }

        private int RaidersOnServer => NetworkSessionHarness.CountRaiders(_server.ServerManager.Objects.Spawned);

        private NetworkObject OnServer(Player player) => NetworkSessionHarness.FindOnView(
            _server.ServerManager.Objects.Spawned, NetworkSessionHarness.FindOwnedRaider(player.Client).ObjectId);

        /// <summary>What a host that starts now would find.</summary>
        private IReadOnlyList<ItemStack> SavedStashOf(Player player) => _harness.Profiles.Load(player.Id).Profile.Stash.Slots;

        /// <summary>A player whose profile on disk has these in the Stash.</summary>
        private Player NewPlayer(params ItemStack[] stash)
        {
            var profile = new Profile();
            foreach (ItemStack stack in stash)
                profile.Stash.Add(stack);
            Player player = new Player { Id = Guid.NewGuid() };
            _harness.Profiles.Save(player.Id, profile);
            return player;
        }

        private IEnumerator StartServer()
        {
            Transform[] spawns = new Transform[3];
            for (int i = 0; i < spawns.Length; i++)
            {
                GameObject spawn = new GameObject("TestSpawn");
                spawn.transform.position = new Vector3(5f * i, 1f, 0f);
                _sceneObjects.Add(spawn);
                spawns[i] = spawn.transform;
            }

            _server = _harness.CreateNetworkManager(withSpawner: true, spawns: spawns, spawnOnConnect: false);
            _server.ServerManager.StartConnection();
            yield return _harness.WaitUntil(() => _server.ServerManager.Started, "Server did not start.");
        }

        private void StartClient(Player player)
        {
            player.Client = _harness.CreateNetworkManager(withSpawner: false);
            player.Fold = NetworkSessionHarness.AddFold(player.Client, player.Id);
            player.Client.ClientManager.StartConnection();
        }

        private IEnumerator Connect(Player player)
        {
            StartClient(player);
            yield return _harness.WaitUntil(() => player.Fold.HasProfile, "A player never got into the Fold.");
        }

        /// <summary>With the first item of the Stash, if there is one.</summary>
        private IEnumerator EnterRaid(Player player)
        {
            player.Fold.Picker.Pick(0);
            player.Fold.RequestRaid();
            yield return WaitForRaider(player);
        }

        private IEnumerator WaitForRaider(Player player)
        {
            yield return _harness.WaitUntil(
                () => NetworkSessionHarness.FindOwnedRaider(player.Client) != null && !player.Fold.IsInFold, "A player never entered the raid.");
            // Neutral: in an interactive editor run, the default provider reads the real devices.
            NetworkSessionHarness.FindOwnedRaider(player.Client).GetComponent<RaiderMovement>().SetIntentProvider(new ScriptedRaiderIntentProvider());
        }
    }
}
