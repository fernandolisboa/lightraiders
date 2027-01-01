using System.Collections.Generic;

namespace LightRaiders.Core
{
    /// <summary>CONTEXT.md "Workbench".</summary>
    public static class Workbench
    {
        /// <summary>Makes one of an item from what is in the Stash, or changes nothing.</summary>
        public static StationRefusal Craft(Profile profile, ItemId item)
        {
            if (profile.IsInRaid)
                return StationRefusal.InRaid;
            if (!EconomyTuning.Recipes.TryGetValue(item, out IReadOnlyList<ItemStack> inputs))
                return StationRefusal.NotOffered;

            return profile.Stash.Exchange(inputs, new[] { ItemCatalog.NewStack(item) }, mustFit: true);
        }
    }
}
