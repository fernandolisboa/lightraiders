using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class FoldTests
    {
        private const int AnasConnection = 0;
        private const int BiasConnection = 1;
        private const int OtherConnection = 2;

        private static readonly Guid Ana = new Guid("11111111-1111-1111-1111-111111111111");
        private static readonly Guid Bia = new Guid("22222222-2222-2222-2222-222222222222");
        private static readonly ItemStack Smg = new ItemStack(ItemId.Smg, rounds: 17);
        private static readonly ItemStack Key = new ItemStack(ItemId.HatchKey);
        private static readonly ItemStack Ring = new ItemStack(ItemId.GoldRing);

        private TestStore _store;
        private Fold _fold;

        [SetUp]
        public void SetUp()
        {
            _store = new TestStore();
            _fold = NewFold();
        }

        [Test]
        public void Join_LoadsAProfileOnce_HoweverOftenThePlayerComesBack()
        {
            Join(AnasConnection, Ana);
            Profile profile = _fold.PlayerOf(AnasConnection).Profile;
            Join(AnasConnection, Ana);
            _fold.Leave(AnasConnection);
            Join(OtherConnection, Ana);

            Assert.That(_fold.PlayerOf(OtherConnection).Profile, Is.SameAs(profile));
            Assert.That(_store.Loads, Is.EqualTo(1));
        }

        [Test]
        public void Join_GivesEachPlayerTheirOwnProfile()
        {
            Own(Ana, Smg);
            Own(Bia, Ring);
            Join(AnasConnection, Ana);
            Join(BiasConnection, Bia);

            Assert.That(StashOf(AnasConnection), Is.EqualTo(new[] { Smg }));
            Assert.That(StashOf(BiasConnection), Is.EqualTo(new[] { Ring }));
            Assert.That(_fold.PlayerOf(OtherConnection), Is.Null);
        }

        [Test]
        public void ASecondConnectionOfAPlayer_IsRefused_AndCannotEnter_UntilTheFirstIsGone()
        {
            Own(Ana, Smg);
            Join(AnasConnection, Ana);
            Enter(AnasConnection, Smg);

            Assert.That(_fold.Join(OtherConnection, Ana), Is.EqualTo(JoinRefusal.AlreadyConnected));
            Assert.That(_fold.Enter(OtherConnection, new[] { Smg }, out _), Is.EqualTo(RaidRefusal.NotInFold));

            _fold.Leave(AnasConnection);
            Join(OtherConnection, Ana);
            Assert.That(StashOf(OtherConnection), Is.EqualTo(new[] { Smg }));
        }

        [Test]
        public void AConnection_CannotChangeItsPlayer_OrJoinWithoutOne()
        {
            Join(AnasConnection, Ana);

            Assert.That(_fold.Join(AnasConnection, Bia), Is.EqualTo(JoinRefusal.AlreadyConnected));
            Assert.That(_fold.Join(OtherConnection, Guid.Empty), Is.EqualTo(JoinRefusal.NoPlayerId));
        }

        [Test]
        public void Join_WhenTheStoreFails_IsRefusedAndReported_AndWorksLater()
        {
            _store.IsBroken = true;
            Assert.That(_fold.Join(AnasConnection, Ana), Is.EqualTo(JoinRefusal.StorageFailed));
            Assert.That(_store.Reported, Is.EqualTo(1));

            _store.IsBroken = false;
            Join(AnasConnection, Ana);
        }

        [Test]
        public void Enter_TakesTheLoadoutFromTheStash_SavesIt_AndAddsTheFreeKit()
        {
            Own(Ana, Smg, Ring);
            Join(AnasConnection, Ana);

            Assert.That(_fold.Enter(AnasConnection, new[] { Smg }, out IReadOnlyList<ItemStack> entering), Is.EqualTo(RaidRefusal.None));

            Inventory.TryRestore(new[] { Smg }, out Inventory brought);
            Assert.That(entering, Is.EqualTo(Loadouts.WithFreeKit(brought)));
            Assert.That(StashOf(AnasConnection), Is.EqualTo(new[] { Ring }));
            Assert.That(_store.Saved(Ana), Does.Contain("<brought>"));
        }

        [Test]
        public void Enter_WithAnEmptyStash_GivesTheFreeKit()
        {
            Join(AnasConnection, Ana);

            Assert.That(_fold.Enter(AnasConnection, new ItemStack[0], out IReadOnlyList<ItemStack> entering), Is.EqualTo(RaidRefusal.None));

            Assert.That(entering, Is.EqualTo(Loadouts.FreeKit));
        }

        [Test]
        public void Enter_WithAForbiddenLoadout_ChangesNothing()
        {
            Own(Ana, Smg, Key);
            Join(AnasConnection, Ana);
            var inTheSafePocket = new ItemStack[InventorySlots.Count];
            inTheSafePocket[InventorySlots.FirstSafePocket] = Smg;

            AssertRefused(RaidRefusal.ForbiddenLoadout, null);
            AssertRefused(RaidRefusal.ForbiddenLoadout, inTheSafePocket);
            AssertRefused(RaidRefusal.ForbiddenLoadout, new ItemStack[InventorySlots.Count + 1]);
            AssertRefused(RaidRefusal.ForbiddenLoadout, new[] { new ItemStack((ItemId)255) });
            AssertRefused(RaidRefusal.ForbiddenLoadout, new[] { new ItemStack(ItemId.Smg, -1) });
            AssertRefused(RaidRefusal.NotInStash, new[] { Smg, Smg });
            AssertRefused(RaidRefusal.NotInStash, new[] { new ItemStack(ItemId.Smg, rounds: 30) });
            AssertRefused(RaidRefusal.FreeItemInLoadout, new[] { new ItemStack(ItemId.Smg, rounds: 17, isFree: true) });

            void AssertRefused(RaidRefusal refusal, ItemStack[] loadout)
            {
                Assert.That(_fold.Enter(AnasConnection, loadout, out IReadOnlyList<ItemStack> entering), Is.EqualTo(refusal));
                Assert.That(entering, Is.Null);
                Assert.That(StashOf(AnasConnection), Is.EqualTo(new[] { Smg, Key }));
                Assert.That(_store.Saves, Is.EqualTo(0));
            }
        }

        [Test]
        public void Enter_TwiceInARow_IsRefused()
        {
            Join(AnasConnection, Ana);
            Enter(AnasConnection);

            Assert.That(_fold.Enter(AnasConnection, new ItemStack[0], out _), Is.EqualTo(RaidRefusal.AlreadyInRaid));
        }

        [Test]
        public void Enter_WhenTheSaveFails_IsRefused_AndReturnsTheLoadout()
        {
            Own(Ana, Smg);
            Join(AnasConnection, Ana);
            _store.IsBroken = true;

            Assert.That(_fold.Enter(AnasConnection, new[] { Smg }, out _), Is.EqualTo(RaidRefusal.NotSaved));
            Assert.That(StashOf(AnasConnection), Is.EqualTo(new[] { Smg }));
            Assert.That(_store.Reported, Is.EqualTo(1));

            _store.IsBroken = false;
            Enter(AnasConnection, Smg);
        }

        [Test]
        public void WhatIsExtracted_IsInTheStash_AfterARestart()
        {
            Join(AnasConnection, Ana);
            Enter(AnasConnection);

            Assert.That(_fold.Extract(AnasConnection, Carrying(Ring, Smg)), Is.EquivalentTo(new[] { Ring, Smg }));

            Restart();
            Join(AnasConnection, Ana);
            Assert.That(StashOf(AnasConnection), Is.EquivalentTo(new[] { Ring, Smg }));
        }

        [Test]
        public void AHostKilledInTheMiddleOfARaid_ReturnsWhatWasBrought()
        {
            Own(Ana, Smg, Ring);
            Join(AnasConnection, Ana);
            Enter(AnasConnection, Smg);

            Restart();
            Join(AnasConnection, Ana);

            Assert.That(StashOf(AnasConnection), Is.EquivalentTo(new[] { Smg, Ring }));
            Enter(AnasConnection, Smg);
        }

        [Test]
        public void Leaving_ReturnsWhatWasBrought_ExactlyOnce()
        {
            Own(Ana, Smg);
            Join(AnasConnection, Ana);
            Enter(AnasConnection, Smg);

            _fold.Leave(AnasConnection);
            _fold.Leave(AnasConnection);

            Join(AnasConnection, Ana);
            Assert.That(StashOf(AnasConnection), Is.EqualTo(new[] { Smg }));
            Restart();
            Join(AnasConnection, Ana);
            Assert.That(StashOf(AnasConnection), Is.EqualTo(new[] { Smg }));
        }

        [Test]
        public void AResult_CountsOnce_WhateverComesAfterIt()
        {
            Own(Ana, Smg);
            Join(AnasConnection, Ana);
            Enter(AnasConnection, Smg);

            _fold.Extract(AnasConnection, Carrying(Ring));
            _fold.Extract(AnasConnection, Carrying(Ring));
            _fold.Fall(AnasConnection, Carrying(Ring));
            _fold.Leave(AnasConnection);

            Join(AnasConnection, Ana);
            Assert.That(StashOf(AnasConnection), Is.EqualTo(new[] { Ring }));
        }

        [Test]
        public void AFallenPlayer_KeepsTheSafePocket_AndWaitsForTheEndOfTheRaid_EvenIfTheyReconnect()
        {
            Join(AnasConnection, Ana);
            Join(BiasConnection, Bia);
            Enter(AnasConnection);
            Enter(BiasConnection);
            var died = new ItemStack[InventorySlots.Count];
            died[InventorySlots.FirstWeapon] = Smg;
            died[InventorySlots.FirstSafePocket] = Key;
            Inventory.TryRestore(died, out Inventory inventory);

            Assert.That(_fold.Fall(AnasConnection, inventory), Is.EqualTo(new[] { Key }));

            Assert.That(_fold.Enter(AnasConnection, new ItemStack[0], out _), Is.EqualTo(RaidRefusal.Fallen));
            _fold.Leave(AnasConnection);
            Join(OtherConnection, Ana);
            Assert.That(_fold.Enter(OtherConnection, new ItemStack[0], out _), Is.EqualTo(RaidRefusal.Fallen));
            Assert.That(StashOf(OtherConnection), Is.EqualTo(new[] { Key }));

            Assert.That(_fold.RaidEnded(), Is.EqualTo(new[] { OtherConnection }));
            Enter(OtherConnection);
        }

        [Test]
        public void AFallenPlayer_WhoIsAwayWhenTheRaidEnds_MayEnterTheNextOne()
        {
            Join(AnasConnection, Ana);
            Enter(AnasConnection);
            _fold.Fall(AnasConnection, new Inventory());
            _fold.Leave(AnasConnection);

            Assert.That(_fold.RaidEnded(), Is.Empty);

            Join(AnasConnection, Ana);
            Enter(AnasConnection);
        }

        [Test]
        public void AResultThatCannotBeSaved_StaysInMemory_AndGoesOutWithTheNextSave()
        {
            Join(AnasConnection, Ana);
            Enter(AnasConnection);
            _store.IsBroken = true;
            _fold.Extract(AnasConnection, Carrying(Ring));
            Assert.That(_fold.PlayerOf(AnasConnection).IsSaved, Is.False);
            Assert.That(StashOf(AnasConnection), Is.EqualTo(new[] { Ring }));

            _store.IsBroken = false;
            Enter(AnasConnection);
            Assert.That(_fold.PlayerOf(AnasConnection).IsSaved, Is.True);

            Restart();
            Join(AnasConnection, Ana);
            Assert.That(StashOf(AnasConnection), Is.EqualTo(new[] { Ring }));
        }

        [Test]
        public void AResultThatCannotBeSaved_IsSavedWhenThePlayerLeaves()
        {
            Own(Ana, Smg);
            Join(AnasConnection, Ana);
            Enter(AnasConnection, Smg);
            _store.IsBroken = true;
            _fold.Extract(AnasConnection, Carrying(Smg, Ring));

            _store.IsBroken = false;
            _fold.Leave(AnasConnection);

            Restart();
            Join(AnasConnection, Ana);
            Assert.That(StashOf(AnasConnection), Is.EquivalentTo(new[] { Smg, Ring }));
        }

        [Test]
        public void SaveUnsaved_SavesWhatIsOnlyInMemory_AndLeavesARaidInProgressOnRecord()
        {
            Own(Ana, Smg);
            Own(Bia, Smg);
            Join(AnasConnection, Ana);
            Join(BiasConnection, Bia);
            Enter(AnasConnection, Smg);
            Enter(BiasConnection, Smg);
            _store.IsBroken = true;
            _fold.Extract(AnasConnection, Carrying(Smg, Ring));
            _fold.Leave(AnasConnection);

            _store.IsBroken = false;
            _store.Saves = 0;
            _fold.SaveUnsaved();

            Assert.That(_store.Saves, Is.EqualTo(1));
            Assert.That(_store.Saved(Bia), Does.Contain("<brought>"));
            Restart();
            Join(AnasConnection, Ana);
            Assert.That(StashOf(AnasConnection), Is.EquivalentTo(new[] { Smg, Ring }));
        }

        private Fold NewFold() => new Fold(_store, _ => _store.Reported++);

        /// <summary>Only what was saved is left.</summary>
        private void Restart() => _fold = NewFold();

        private void Own(Guid player, params ItemStack[] stacks)
        {
            var profile = new Profile();
            foreach (ItemStack stack in stacks)
                profile.Stash.Add(stack);
            _store.Save(player, profile);
            _store.Saves = 0;
        }

        private void Join(int connection, Guid player) => Assert.That(_fold.Join(connection, player), Is.EqualTo(JoinRefusal.None));

        private void Enter(int connection, params ItemStack[] loadout) =>
            Assert.That(_fold.Enter(connection, loadout, out _), Is.EqualTo(RaidRefusal.None));

        private IReadOnlyList<ItemStack> StashOf(int connection) => _fold.PlayerOf(connection).Profile.Stash.Slots;

        /// <summary>These, and the free kit, which never comes home.</summary>
        private static Inventory Carrying(params ItemStack[] stacks)
        {
            Inventory.TryRestore(Loadouts.FreeKit, out Inventory inventory);
            foreach (ItemStack stack in stacks)
                inventory.Add(stack);
            return inventory;
        }

        [Test]
        public void AStationRequest_IsSaved_AndSurvivesARestart()
        {
            Own(Ana, Ring);
            Join(AnasConnection, Ana);

            Assert.That(_fold.Use(AnasConnection, StationAction.Sell, Ring), Is.EqualTo(StationRefusal.None));

            _fold = NewFold();
            Join(AnasConnection, Ana);
            Assert.That(StashOf(AnasConnection), Is.Empty);
            Assert.That(_fold.PlayerOf(AnasConnection).Profile.Lumens.Amount, Is.EqualTo(300));
        }

        [Test]
        public void ARefusedStationRequest_SavesNothing()
        {
            Own(Ana, Ring);
            Join(AnasConnection, Ana);
            int saves = _store.Saves;

            Assert.That(_fold.Use(AnasConnection, StationAction.Buy, new ItemStack(ItemId.Pistol)), Is.EqualTo(StationRefusal.TooFewLumens));

            Assert.That(_store.Saves, Is.EqualTo(saves));
        }

        [Test]
        public void AStationRequest_NeedsAJoinedPlayer_WhoIsNotInARaid()
        {
            Own(Ana, Smg, Ring);

            Assert.That(_fold.Use(AnasConnection, StationAction.Sell, Ring), Is.EqualTo(StationRefusal.NotInFold));

            Join(AnasConnection, Ana);
            Enter(AnasConnection, Smg);
            Assert.That(_fold.Use(AnasConnection, StationAction.Sell, Ring), Is.EqualTo(StationRefusal.InRaid));
            Assert.That(StashOf(AnasConnection), Is.EqualTo(new[] { Ring }));
        }

        [Test]
        public void AStationRequest_WhoseSaveFails_IsKept_AndSavedLater()
        {
            Own(Ana, Ring);
            Join(AnasConnection, Ana);
            _store.IsBroken = true;

            Assert.That(_fold.Use(AnasConnection, StationAction.Sell, Ring), Is.EqualTo(StationRefusal.None));
            Assert.That(_fold.PlayerOf(AnasConnection).IsSaved, Is.False);

            _store.IsBroken = false;
            _fold.Leave(AnasConnection);
            _fold = NewFold();
            Join(AnasConnection, Ana);
            Assert.That(_fold.PlayerOf(AnasConnection).Profile.Lumens.Amount, Is.EqualTo(300));
        }

        /// <summary>The exit criterion of Phase 4 (#82), as far as the rules go.</summary>
        [Test]
        public void TheMetaLoop_CanBePlayedFromAnEmptyStash()
        {
            Join(AnasConnection, Ana);

            // A first raid with the free kit brings home junk.
            RaidAndExtract(
                Ring, new ItemStack(ItemId.Camera), new ItemStack(ItemId.Scrap, 10), new ItemStack(ItemId.Fabric, 2));

            Use(StationAction.Sell, Ring);
            Use(StationAction.Recycle, new ItemStack(ItemId.Camera));
            Use(StationAction.Buy, new ItemStack(ItemId.ShieldTier1));
            Use(StationAction.Craft, new ItemStack(ItemId.Smg));

            // And the next raid starts better equipped.
            var picker = new LoadoutPicker(StashOf(AnasConnection));
            foreach (ItemId item in new[] { ItemId.Smg, ItemId.ShieldTier1 })
                Assert.That(picker.Pick(picker.Stash.Select(stack => stack.Id).ToList().IndexOf(item)), Is.EqualTo(Refusal.None));
            Assert.That(_fold.Enter(AnasConnection, picker.Loadout, out var entering), Is.EqualTo(RaidRefusal.None));
            Assert.That(entering.Select(stack => stack.Id), Is.SupersetOf(new[] { ItemId.Smg, ItemId.ShieldTier1 }));
        }

        private void Use(StationAction action, ItemStack item) =>
            Assert.That(_fold.Use(AnasConnection, action, item), Is.EqualTo(StationRefusal.None), action + " " + item);

        /// <summary>Enters with nothing, and extracts with the free kit and this loot in the carried slots.</summary>
        private void RaidAndExtract(params ItemStack[] loot)
        {
            Assert.That(_fold.Enter(AnasConnection, new ItemStack[InventorySlots.Count], out var entering), Is.EqualTo(RaidRefusal.None));
            ItemStack[] slots = entering.ToArray();
            int free = InventorySlots.FirstCarried;
            foreach (ItemStack stack in loot)
            {
                while (!slots[free].IsEmpty)
                    free++;
                slots[free] = stack;
            }

            Assert.That(Inventory.TryRestore(slots, out Inventory inventory), Is.True);
            _fold.Extract(AnasConnection, inventory);
        }

        private sealed class TestStore : IProfileStore
        {
            private readonly Dictionary<Guid, string> _texts = new Dictionary<Guid, string>();

            public bool IsBroken { get; set; }

            public int Loads { get; private set; }

            public int Saves { get; set; }

            public int Reported { get; set; }

            public string Saved(Guid playerId) => _texts[playerId];

            public LoadedProfile Load(Guid playerId)
            {
                ThrowIfBroken();
                Loads++;
                if (!_texts.TryGetValue(playerId, out string text))
                    return new LoadedProfile(new Profile());

                Assert.That(ProfileFormat.Read(text, out Profile profile), Is.EqualTo(ProfileProblem.None));
                return new LoadedProfile(profile);
            }

            public void Save(Guid playerId, Profile profile)
            {
                ThrowIfBroken();
                Saves++;
                _texts[playerId] = ProfileFormat.Write(profile);
            }

            private void ThrowIfBroken()
            {
                if (IsBroken)
                    throw new IOException("The disk is full.");
            }
        }
    }
}
