using System;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class StationTests
    {
        private static ItemStack Of(ItemId id, int count = 1, int rounds = 0) => new ItemStack(id, count, rounds);

        private static Profile With(long lumens, params ItemStack[] stacks)
        {
            var profile = new Profile();
            profile.Lumens.Earn(lumens);
            foreach (ItemStack stack in stacks)
                profile.Stash.Add(stack);
            return profile;
        }

        /* Gold Rings do not stack, so each takes a slot. */
        private static Profile WithSlotsTaken(int slots, params ItemStack[] stacks)
        {
            Profile profile = With(1000, stacks);
            while (profile.Stash.Slots.Count < slots)
                profile.Stash.Add(Of(ItemId.GoldRing));
            return profile;
        }

        private static void AssertRefused(Profile profile, StationRefusal expected, Func<Profile, StationRefusal> request)
        {
            ItemStack[] stash = profile.Stash.Slots.ToArray();
            long lumens = profile.Lumens.Amount;

            Assert.That(request(profile), Is.EqualTo(expected));

            Assert.That(profile.Stash.Slots, Is.EqualTo(stash));
            Assert.That(profile.Lumens.Amount, Is.EqualTo(lumens));
        }

        [Test]
        public void Workbench_MakesEverythingAboveTier1_TheMedkitAndTheHatchKey()
        {
            Assert.That(EconomyTuning.Recipes.Keys, Is.EquivalentTo(new[]
            {
                ItemId.Smg, ItemId.Shotgun, ItemId.AssaultRifle, ItemId.MarksmanRifle, ItemId.BoltCaster, ItemId.BeamProjector,
                ItemId.ShieldTier2, ItemId.ShieldTier3, ItemId.BackpackTier2, ItemId.BackpackTier3, ItemId.Medkit, ItemId.HatchKey
            }));

            foreach (ItemId item in EconomyTuning.Recipes.Keys)
            {
                Profile profile = With(0, EconomyTuning.Recipes[item].ToArray());

                Assert.That(Workbench.Craft(profile, item), Is.EqualTo(StationRefusal.None), item.ToString());
                Assert.That(
                    profile.Stash.Slots, Is.EqualTo(new[] { Of(item, rounds: ItemCatalog.Get(item).Magazine) }), item.ToString());
            }
        }

        [Test]
        public void Trader_SellsOnlyTheBasics()
        {
            Assert.That(EconomyTuning.Offers.Keys, Is.EquivalentTo(new[]
            {
                ItemId.Pistol, ItemId.ShieldTier1, ItemId.BackpackTier1, ItemId.Bandage, ItemId.ShieldCell, ItemId.LightAmmo,
                ItemId.HeavyAmmo
            }));

            foreach (ItemId item in EconomyTuning.Offers.Keys)
            {
                TraderOffer offer = EconomyTuning.Offers[item];
                Profile profile = With(offer.Price);

                Assert.That(Trader.Buy(profile, item), Is.EqualTo(StationRefusal.None), item.ToString());
                Assert.That(profile.Stash.Slots, Is.EqualTo(new[] { offer.Lot }), item.ToString());
                Assert.That(offer.Lot.Id, Is.EqualTo(item));
                Assert.That(offer.Lot.Rounds, Is.EqualTo(ItemCatalog.Get(item).Magazine), item.ToString());
                Assert.That(profile.Lumens.Amount, Is.Zero, item.ToString());
            }
        }

        [Test]
        public void Trader_PaysTheValueOfValuables()
        {
            Profile profile = With(5, Of(ItemId.GoldRing), Of(ItemId.Camera), Of(ItemId.Camera));

            Assert.That(Trader.Sell(profile, Of(ItemId.Camera, 2)), Is.EqualTo(StationRefusal.None));

            Assert.That(profile.Lumens.Amount, Is.EqualTo(165));
            Assert.That(profile.Stash.Slots, Is.EqualTo(new[] { Of(ItemId.GoldRing) }));
        }

        [Test]
        public void Recycler_GivesTheYieldsOfEveryUnit()
        {
            Profile profile = With(0, Of(ItemId.Bandage, 3), Of(ItemId.Fabric, 8));

            Assert.That(Recycler.Recycle(profile, Of(ItemId.Bandage, 3)), Is.EqualTo(StationRefusal.None));

            Assert.That(profile.Stash.Slots, Is.EqualTo(new[] { Of(ItemId.Fabric, 10), Of(ItemId.Fabric) }));
        }

        [Test]
        public void Recycler_LosesTheRoundsOfAGun()
        {
            Profile profile = With(0, Of(ItemId.Pistol, rounds: 7));

            Assert.That(Recycler.Recycle(profile, Of(ItemId.Pistol, rounds: 7)), Is.EqualTo(StationRefusal.None));

            Assert.That(profile.Stash.Slots, Is.EqualTo(new[] { Of(ItemId.Scrap, 2) }));
        }

        [TestCase(ItemId.Scrap)]
        [TestCase(ItemId.HeavyAmmo)]
        public void Recycler_ThrowsAwayMaterialsAndAmmo(ItemId item)
        {
            Profile profile = With(0, Of(item, 3));

            Assert.That(Recycler.Recycle(profile, Of(item, 3)), Is.EqualTo(StationRefusal.None));

            Assert.That(profile.Stash.Slots, Is.Empty);
        }

        [Test]
        public void ChoirTechWeapons_NeedChoirRemnants()
        {
            foreach (ItemId weapon in new[] { ItemId.BoltCaster, ItemId.BeamProjector })
            {
                Assert.That(EconomyTuning.Recipes[weapon].Any(IsRemnant), Is.True, weapon.ToString());

                Profile profile = With(0, EconomyTuning.Recipes[weapon].Where(input => !IsRemnant(input)).ToArray());
                AssertRefused(profile, StationRefusal.NotInStash, p => Workbench.Craft(p, weapon));
            }
        }

        [Test]
        public void NothingAtAStation_YieldsAChoirRemnant()
        {
            var produced = ItemCatalog.All.SelectMany(item => EconomyTuning.Yields(item.Id))
                .Concat(EconomyTuning.Offers.Values.Select(offer => offer.Lot))
                .Concat(EconomyTuning.Recipes.Keys.Select(item => Of(item)));

            Assert.That(produced.Any(IsRemnant), Is.False);
        }

        [Test]
        public void Recycling_NeverReturnsMoreThanTheCraftCost()
        {
            foreach (ItemId item in EconomyTuning.Recipes.Keys)
            {
                foreach (ItemStack back in EconomyTuning.Yields(item))
                {
                    int paid = EconomyTuning.Recipes[item].Where(input => input.Id == back.Id).Sum(input => input.Count);
                    Assert.That(back.Count, Is.LessThanOrEqualTo(paid), $"{item} gives back {back}");
                }
            }
        }

        [Test]
        public void Recycling_GivesOnlyMaterials()
        {
            foreach (ItemDefinition item in ItemCatalog.All)
            {
                foreach (ItemStack back in EconomyTuning.Yields(item.Id))
                    Assert.That(ItemCatalog.Get(back.Id).Family, Is.EqualTo(LootFamily.Materials), item.Id.ToString());
            }
        }

        [Test]
        public void EveryItemButMaterialsAndAmmo_CanBeRecycledIntoSomething()
        {
            var scrapped = ItemCatalog.All.Where(item => EconomyTuning.Yields(item.Id).Count == 0).Select(item => item.Id);

            Assert.That(scrapped, Is.EquivalentTo(new[]
            {
                ItemId.Scrap, ItemId.Fabric, ItemId.Chemicals, ItemId.Electronics, ItemId.Alloy, ItemId.LightAmmo, ItemId.HeavyAmmo
            }));
        }

        [TestCase(ItemId.Pistol)]
        [TestCase(ItemId.ShieldTier1)]
        [TestCase(ItemId.ShieldCell)]
        public void TheFreeKit_CannotBeSoldOrRecycled(ItemId item)
        {
            /* The Stash holds a paid one, which a free one must not stand for. */
            Profile profile = With(0, Of(item));
            var free = new ItemStack(item, isFree: true);

            AssertRefused(profile, StationRefusal.FreeItem, p => Trader.Sell(p, free));
            AssertRefused(profile, StationRefusal.FreeItem, p => Recycler.Recycle(p, free));
        }

        [Test]
        public void ARefusedRequest_ForTooFewLumens_ChangesNothing()
        {
            AssertRefused(With(99), StationRefusal.TooFewLumens, p => Trader.Buy(p, ItemId.Pistol));
        }

        [Test]
        public void ARefusedRequest_ForAMissingInput_ChangesNothing()
        {
            Profile profile = With(0, Of(ItemId.Fabric, 3), Of(ItemId.Chemicals, 3));

            AssertRefused(profile, StationRefusal.NotInStash, p => Workbench.Craft(p, ItemId.Medkit));
        }

        [TestCase(ItemId.Camera, 2)]
        [TestCase(ItemId.Camera, 0)]
        [TestCase(ItemId.Camera, -1)]
        [TestCase(ItemId.Camera, int.MaxValue)]
        [TestCase(ItemId.Wristwatch, 1)]
        [TestCase(ItemId.None, 1)]
        [TestCase((ItemId)250, 1)]
        public void ARefusedRequest_ForWhatTheStashDoesNotHold_ChangesNothing(ItemId item, int count)
        {
            Profile profile = With(0, Of(ItemId.Camera));

            AssertRefused(profile, StationRefusal.NotInStash, p => Trader.Sell(p, Of(item, count)));
            AssertRefused(profile, StationRefusal.NotInStash, p => Recycler.Recycle(p, Of(item, count)));
        }

        [Test]
        public void ARefusedRequest_ForWhatIsNotOffered_ChangesNothing()
        {
            Profile profile = With(1000, Of(ItemId.Scrap, 5));

            AssertRefused(profile, StationRefusal.NotOffered, p => Workbench.Craft(p, ItemId.Pistol));
            AssertRefused(profile, StationRefusal.NotOffered, p => Trader.Buy(p, ItemId.Smg));
            AssertRefused(profile, StationRefusal.NotOffered, p => Trader.Buy(p, (ItemId)250));
            AssertRefused(profile, StationRefusal.NotOffered, p => Trader.Sell(p, Of(ItemId.Scrap, 5)));
        }

        [Test]
        public void ARefusedRequest_DuringARaid_ChangesNothing()
        {
            Profile profile = With(1000, Of(ItemId.Camera), Of(ItemId.Fabric, 3), Of(ItemId.Chemicals, 4));
            Assert.That(profile.StartRaid(new Inventory(), out _), Is.EqualTo(RaidRefusal.None));

            AssertRefused(profile, StationRefusal.InRaid, p => Workbench.Craft(p, ItemId.Medkit));
            AssertRefused(profile, StationRefusal.InRaid, p => Recycler.Recycle(p, Of(ItemId.Camera)));
            AssertRefused(profile, StationRefusal.InRaid, p => Trader.Buy(p, ItemId.Bandage));
            AssertRefused(profile, StationRefusal.InRaid, p => Trader.Sell(p, Of(ItemId.Camera)));
        }

        [Test]
        public void ARefusedRequest_ForNoRoom_ChangesNothing()
        {
            /* Both Material stacks keep some, so the Medkit would need an 81st slot. */
            Profile profile = WithSlotsTaken(80, Of(ItemId.Fabric, 4), Of(ItemId.Chemicals, 5));

            AssertRefused(profile, StationRefusal.NoRoom, p => Workbench.Craft(p, ItemId.Medkit));
            AssertRefused(profile, StationRefusal.NoRoom, p => Trader.Buy(p, ItemId.Bandage));
        }

        [Test]
        public void Workbench_UsesTheRoomItsOwnInputsFree()
        {
            Profile profile = WithSlotsTaken(80, Of(ItemId.Fabric, 3), Of(ItemId.Chemicals, 4));

            Assert.That(Workbench.Craft(profile, ItemId.Medkit), Is.EqualTo(StationRefusal.None));

            Assert.That(profile.Stash.Slots.Count, Is.EqualTo(79));
        }

        [TestCase(80)]
        [TestCase(85)]
        public void Trader_AddsToAStack_InAStashWithNoFreeSlot(int slots)
        {
            Profile profile = WithSlotsTaken(slots, Of(ItemId.Bandage));

            Assert.That(Trader.Buy(profile, ItemId.Bandage), Is.EqualTo(StationRefusal.None));

            Assert.That(profile.Stash.CountOf(ItemId.Bandage), Is.EqualTo(2));
            Assert.That(profile.Stash.Slots.Count, Is.EqualTo(slots));
        }

        [TestCase(80)]
        [TestCase(85)]
        public void Recycler_IsNeverRefusedForRoom(int slots)
        {
            Profile profile = WithSlotsTaken(slots, Of(ItemId.Smg));

            Assert.That(Recycler.Recycle(profile, Of(ItemId.Smg)), Is.EqualTo(StationRefusal.None));

            Assert.That(profile.Stash.Slots.Count, Is.EqualTo(slots + 2));
        }

        [Test]
        public void AnOverfullStash_CanAlwaysBeClearedByRecycling()
        {
            var profile = new Profile();
            foreach (ItemDefinition item in ItemCatalog.All)
            {
                for (int i = 0; i < 3; i++)
                    profile.Stash.Add(Of(item.Id, item.StackSize));
            }

            Assert.That(profile.Stash.IsOverCapacity, Is.True);

            for (int step = 0; profile.Stash.IsOverCapacity; step++)
            {
                Assert.That(step, Is.LessThan(1000));
                Assert.That(Recycler.Recycle(profile, profile.Stash.Slots[0]), Is.EqualTo(StationRefusal.None));
            }
        }

        [Test]
        public void Missing_SaysHowMuchOfEachInputTheStashLacks()
        {
            Profile profile = With(0, Of(ItemId.Scrap, 3), Of(ItemId.Fabric, 5));

            Assert.That(
                Workbench.Missing(profile.Stash, ItemId.Smg),
                Is.EqualTo(new[] { Of(ItemId.Scrap, 5), Of(ItemId.Electronics, 2) }));
        }

        [Test]
        public void Missing_IsEmpty_WithEveryInputAtHand_OrWithoutARecipe()
        {
            Profile profile = With(0, EconomyTuning.Recipes[ItemId.Smg].ToArray());

            Assert.That(Workbench.Missing(profile.Stash, ItemId.Smg), Is.Empty);
            Assert.That(Workbench.Missing(profile.Stash, ItemId.Pistol), Is.Empty);
        }

        [Test]
        public void AStandIn_AnswersAsTheProfileWould_AndLeavesWhatItWasMadeOfAlone()
        {
            var stash = new[] { Of(ItemId.Fabric, 3), Of(ItemId.Chemicals, 4), Of(ItemId.Camera) };
            Profile standIn = Profile.StandIn(stash, lumens: 20);

            Assert.That(standIn.Stash.Slots, Is.EqualTo(stash));
            Assert.That(Stations.Apply(standIn, StationAction.Buy, Of(ItemId.Pistol)), Is.EqualTo(StationRefusal.TooFewLumens));
            Assert.That(Stations.Apply(standIn, StationAction.Craft, Of(ItemId.Medkit)), Is.EqualTo(StationRefusal.None));
            Assert.That(Stations.Apply(standIn, StationAction.Sell, Of(ItemId.Camera)), Is.EqualTo(StationRefusal.None));
            Assert.That(standIn.Lumens.Amount, Is.EqualTo(100));
            Assert.That(stash, Is.EqualTo(new[] { Of(ItemId.Fabric, 3), Of(ItemId.Chemicals, 4), Of(ItemId.Camera) }));
        }

        [Test]
        public void Apply_RefusesAnActionThatDoesNotExist()
        {
            AssertRefused(With(1000, Of(ItemId.Camera)), StationRefusal.NotOffered, p => Stations.Apply(p, (StationAction)250, Of(ItemId.Camera)));
        }

        private static bool IsRemnant(ItemStack stack) => ItemCatalog.Get(stack.Id).Family == LootFamily.ChoirRemnants;
    }
}
