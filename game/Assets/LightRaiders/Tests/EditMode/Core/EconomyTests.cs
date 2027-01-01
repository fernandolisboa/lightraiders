using System;
using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    /* The money rules of the Phase 4 PRD (#82). */
    public sealed class EconomyTests
    {
        /* The most Lumens one of an item can ever turn into: sold as it is, or as what it breaks into. */
        private static long Worth(ItemId item) => Math.Max(ItemCatalog.Get(item).Value, Worth(EconomyTuning.Yields(item)));

        private static long Worth(IEnumerable<ItemStack> stacks) => stacks.Sum(stack => Worth(stack.Id) * stack.Count);

        /*
         * If no request ever adds to Lumens plus the worth of the Stash, no loop of any length ends with more Lumens.
         * Selling and recycling cannot add to it, by what worth means. These are the other two.
         */
        [Test]
        public void NoLoopOfTrades_EndsWithMoreLumens()
        {
            foreach (TraderOffer offer in EconomyTuning.Offers.Values)
                Assert.That(Worth(new[] { offer.Lot }), Is.LessThanOrEqualTo((long)offer.Price), $"Buying {offer.Lot}");

            foreach (ItemId item in EconomyTuning.Recipes.Keys)
                Assert.That(Worth(item), Is.LessThanOrEqualTo(Worth(EconomyTuning.Recipes[item])), $"Crafting {item}");
        }

        /* The same through the stations themselves: a long random run of requests. */
        [Test]
        public void ARandomRunOfTrades_NeverGainsAnything()
        {
            var random = new Random(84);
            var succeeded = new int[4];

            for (int run = 0; run < 50; run++)
            {
                Profile profile = Stocked();
                long total = profile.Lumens.Amount + Worth(profile.Stash.Slots);

                for (int step = 0; step < 200; step++)
                {
                    int station = random.Next(succeeded.Length);
                    if (Request(profile, station, random) == StationRefusal.None)
                        succeeded[station]++;

                    long after = profile.Lumens.Amount + Worth(profile.Stash.Slots);
                    Assert.That(after, Is.LessThanOrEqualTo(total), $"Run {run}, step {step}, station {station}");
                    total = after;
                }
            }

            Assert.That(succeeded, Is.All.GreaterThan(0));
        }

        private static Profile Stocked()
        {
            var profile = new Profile();
            profile.Lumens.Earn(1000);
            foreach (ItemDefinition item in ItemCatalog.All)
                profile.Stash.Add(new ItemStack(item.Id, item.Family == LootFamily.Materials ? 40 : item.StackSize));
            return profile;
        }

        private static StationRefusal Request(Profile profile, int station, Random random)
        {
            switch (station)
            {
                case 0: return Workbench.Craft(profile, Any(EconomyTuning.Recipes.Keys, random));
                case 1: return Trader.Buy(profile, Any(EconomyTuning.Offers.Keys, random));
                case 2: return Recycler.Recycle(profile, Any(profile.Stash.Slots, random));
                default:
                    /* The Trader refuses most slots, so ask for what it buys. */
                    return Trader.Sell(profile, Any(profile.Stash.Slots.Where(stack => ItemCatalog.Get(stack.Id).Value > 0), random));
            }
        }

        private static T Any<T>(IEnumerable<T> items, Random random)
        {
            T[] all = items.ToArray();
            return all.Length == 0 ? default : all[random.Next(all.Length)];
        }
    }
}
