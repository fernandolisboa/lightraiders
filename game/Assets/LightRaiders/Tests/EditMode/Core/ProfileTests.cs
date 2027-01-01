using System;
using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class ProfileTests
    {
        private const int Pocket = InventorySlots.FirstSafePocket;
        private const int First = InventorySlots.FirstCarried;

        private static readonly ItemStack Smg = new ItemStack(ItemId.Smg, rounds: 30);
        private static readonly ItemStack Cells = new ItemStack(ItemId.ShieldCell, 3);
        private static readonly ItemStack Ring = new ItemStack(ItemId.GoldRing);
        private static readonly ItemStack FreePistol = new ItemStack(ItemId.Pistol, rounds: 12, isFree: true);

        private static Inventory With(params (int Slot, ItemStack Stack)[] items)
        {
            var slots = new ItemStack[InventorySlots.Count];
            foreach ((int slot, ItemStack stack) in items)
                slots[slot] = stack;
            Assert.That(Inventory.TryRestore(slots, out Inventory inventory), Is.True, "the arranged inventory breaks a rule");
            return inventory;
        }

        private static Profile Owning(params ItemStack[] stacks)
        {
            var profile = new Profile();
            foreach (ItemStack stack in stacks)
                profile.Stash.Add(stack);
            return profile;
        }

        private static int Start(Profile profile, Inventory loadout)
        {
            Assert.That(profile.StartRaid(loadout, out int raidId), Is.EqualTo(RaidRefusal.None));
            return raidId;
        }

        private static void AssertRefused(Profile profile, RaidRefusal expected, Inventory loadout)
        {
            string before = ProfileFormat.Write(profile);
            Assert.That(profile.StartRaid(loadout, out _), Is.EqualTo(expected));
            Assert.That(ProfileFormat.Write(profile), Is.EqualTo(before));
        }

        [Test]
        public void StartingARaid_MovesTheLoadoutFromTheStashIntoTheRecord()
        {
            Profile profile = Owning(Smg, Cells, Ring);

            Start(profile, With((0, Smg), (First, Cells.WithCount(2))));

            Assert.That(profile.IsInRaid, Is.True);
            Assert.That(profile.Brought, Is.EqualTo(new[] { Smg, Cells.WithCount(2) }));
            Assert.That(profile.Stash.Slots, Is.EqualTo(new[] { Cells.WithCount(1), Ring }));
        }

        [Test]
        public void AnEmptyStash_StartsARaid()
        {
            Profile profile = Owning();

            Start(profile, new Inventory());

            Assert.That(profile.IsInRaid, Is.True);
            Assert.That(profile.Brought, Is.Empty);
        }

        [Test]
        public void ALoadout_IsRefusedIfItIsNotAllInTheStash()
        {
            AssertRefused(Owning(Smg, Cells), RaidRefusal.NotInStash, With((0, Smg), (First, Cells.WithCount(4))));
        }

        [Test]
        public void ALoadout_CannotClaimFreeItems()
        {
            AssertRefused(Owning(Smg), RaidRefusal.FreeItemInLoadout, With((0, FreePistol)));
        }

        [Test]
        public void ASecondRaid_IsRefusedWhileOneIsInProgress()
        {
            Profile profile = Owning(Smg, Cells);
            Start(profile, With((0, Smg)));

            AssertRefused(profile, RaidRefusal.AlreadyInRaid, With((First, Cells)));
        }

        [Test]
        public void Extraction_KeepsEverythingButTheFreeKit()
        {
            Profile profile = Owning(Smg);
            int raidId = Start(profile, With((0, Smg)));
            ItemStack emptied = new ItemStack(ItemId.Smg);

            Assert.That(
                profile.FinishRaid(RaidResult.Extracted(raidId, With((0, emptied), (1, FreePistol), (Pocket, Ring), (First, Cells)))),
                Is.True);

            Assert.That(profile.Stash.Slots, Is.EqualTo(new[] { emptied, Ring, Cells }));
            Assert.That(profile.IsInRaid, Is.False);
        }

        [Test]
        public void ADeathForGood_KeepsOnlyTheSafePocket()
        {
            Profile profile = Owning(Smg, Cells);
            int raidId = Start(profile, With((0, Smg), (Pocket, Cells)));
            var freeCell = new ItemStack(ItemId.ShieldCell, isFree: true);

            profile.FinishRaid(RaidResult.Died(raidId, With((0, Smg), (Pocket, Ring), (Pocket + 1, freeCell), (First, Cells))));

            Assert.That(profile.Stash.Slots, Is.EqualTo(new[] { Ring }));
        }

        [Test]
        public void ALostConnection_ReturnsWhatWasBrought_AndNothingFound()
        {
            Profile profile = Owning(Smg, Cells);
            Inventory inventory = With((0, Smg), (First, Cells));
            int raidId = Start(profile, inventory);
            inventory.Add(Ring);
            inventory.TryUse(ItemId.ShieldCell, 2);

            profile.FinishRaid(RaidResult.ConnectionLost(raidId));

            Assert.That(profile.Stash.Slots, Is.EqualTo(new[] { Smg, Cells }));
        }

        [Test]
        public void AResultAppliedTwice_ChangesNothingTheSecondTime()
        {
            Profile profile = Owning(Smg);
            int raidId = Start(profile, With((0, Smg)));

            foreach (RaidResult result in new[]
            {
                RaidResult.Extracted(raidId, With((0, Smg), (First, Ring))),
                RaidResult.Extracted(raidId, With((0, Smg), (First, Ring))),
                RaidResult.Died(raidId, With((Pocket, Ring))),
                RaidResult.ConnectionLost(raidId)
            })
            {
                profile.FinishRaid(result);
                Assert.That(profile.Stash.Slots, Is.EqualTo(new[] { Smg, Ring }));
            }
        }

        [Test]
        public void AResultOfAnEarlierRaid_DoesNotCloseTheNextOne()
        {
            Profile profile = Owning(Smg);
            int first = Start(profile, With((0, Smg)));
            profile.FinishRaid(RaidResult.ConnectionLost(first));
            int second = Start(profile, With((0, Smg)));

            Assert.That(second, Is.Not.EqualTo(first));
            Assert.That(profile.FinishRaid(RaidResult.Extracted(first, With((First, Ring)))), Is.False);
            Assert.That(profile.IsInRaid, Is.True);
            Assert.That(profile.Stash.Slots, Is.Empty);
        }

        [Test]
        public void ExtractionIntoAFullStash_IsAccepted_AndTheNextRaidWaitsForRoom()
        {
            Profile profile = Owning(Enumerable.Repeat(Ring, 80).ToArray());
            int raidId = Start(profile, new Inventory());

            profile.FinishRaid(RaidResult.Extracted(raidId, With((First, Ring), (First + 1, Cells))));

            Assert.That(profile.Stash.Slots.Count, Is.EqualTo(82));
            AssertRefused(profile, RaidRefusal.StashOverCapacity, new Inventory());
            // Taking the excess along as the loadout does not count as making room.
            AssertRefused(profile, RaidRefusal.StashOverCapacity, With((First, Ring), (First + 1, Cells)));

            profile.Stash.TryTake(Ring, Cells);
            Start(profile, new Inventory());
        }

        [Test]
        public void NoSequenceOfRaids_CreatesOrDestroysAnItem()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var random = new Random(seed);
                Profile profile = Owning(Enumerable.Range(0, 30).Select(_ => RandomStack(random)).ToArray());

                for (int raid = 0; raid < 30; raid++)
                {
                    Dictionary<ItemId, int> expected = Totals(profile.Stash.Slots);
                    var inventory = new Inventory();
                    foreach (ItemStack stack in profile.Stash.Slots.Where(_ => random.Next(8) == 0))
                        inventory.Add(stack.WithCount(random.Next(1, stack.Count + 1)));
                    if (profile.Stash.IsOverCapacity)
                        break;

                    int raidId = Start(profile, inventory);
                    List<ItemStack> lost = new List<ItemStack>();
                    List<ItemStack> found = new List<ItemStack>();
                    RaidResult result = RaidResult.ConnectionLost(raidId);
                    int end = random.Next(4);
                    if (end < 2)
                    {
                        ItemStack offered = RandomStack(random);
                        ItemStack left = inventory.Add(offered);
                        found.Add(offered.WithCount(offered.Count - left.Count));
                        inventory.Move(First, Pocket);
                        result = end == 0 ? RaidResult.Extracted(raidId, inventory) : RaidResult.Died(raidId, inventory);
                        if (end == 1)
                            lost = inventory.TakeAllButSafePocket();
                    }

                    if (end == 3)
                        Assert.That(ProfileFormat.Read(ProfileFormat.Write(profile), out profile), Is.EqualTo(ProfileProblem.None));
                    else
                        profile.FinishRaid(result);

                    foreach (ItemStack stack in found.Where(stack => !stack.IsEmpty))
                        expected[stack.Id] = (expected.TryGetValue(stack.Id, out int had) ? had : 0) + stack.Count;
                    foreach (ItemStack stack in lost)
                        expected[stack.Id] -= stack.Count;
                    Assert.That(
                        Totals(profile.Stash.Slots), Is.EquivalentTo(expected.Where(pair => pair.Value > 0)),
                        $"seed {seed} raid {raid} end {end}");
                }
            }
        }

        private static ItemStack RandomStack(Random random)
        {
            ItemDefinition item = ItemCatalog.All[random.Next(ItemCatalog.All.Count)];
            return new ItemStack(item.Id, random.Next(1, item.StackSize + 1), random.Next(0, item.Magazine + 1));
        }

        private static Dictionary<ItemId, int> Totals(IEnumerable<ItemStack> stacks) =>
            stacks.GroupBy(stack => stack.Id).ToDictionary(group => group.Key, group => group.Sum(stack => stack.Count));
    }
}
