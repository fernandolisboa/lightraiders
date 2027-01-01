using System;

namespace LightRaiders.Core
{
    /// <summary>CONTEXT.md "Trader".</summary>
    public static class Trader
    {
        /// <summary>Buys one lot of an offer into the Stash, or changes nothing.</summary>
        public static StationRefusal Buy(Profile profile, ItemId item)
        {
            if (profile.IsInRaid)
                return StationRefusal.InRaid;
            if (!EconomyTuning.Offers.TryGetValue(item, out TraderOffer offer))
                return StationRefusal.NotOffered;
            if (offer.Price > profile.Lumens.Amount)
                return StationRefusal.TooFewLumens;

            StationRefusal refusal = profile.Stash.Exchange(Array.Empty<ItemStack>(), new[] { offer.Lot }, mustFit: true);
            if (refusal == StationRefusal.None)
                profile.Lumens.TrySpend(offer.Price);
            return refusal;
        }

        /// <summary>What the Trader would pay for a stack of the Stash; 0 for what it does not buy.</summary>
        public static long Pays(ItemStack stack) => (long)ItemCatalog.Get(stack.Id).Value * stack.Count;

        /// <summary>Sells a stack of the Stash for its value, or changes nothing. Only what has a value is bought.</summary>
        public static StationRefusal Sell(Profile profile, ItemStack stack)
        {
            StationRefusal refusal = StationRules.CheckGivenUp(profile, stack);
            if (refusal != StationRefusal.None)
                return refusal;

            long price = Pays(stack);
            if (price == 0)
                return StationRefusal.NotOffered;

            refusal = profile.Stash.Exchange(new[] { stack }, Array.Empty<ItemStack>(), mustFit: false);
            if (refusal == StationRefusal.None)
                profile.Lumens.Earn(price);
            return refusal;
        }
    }
}
