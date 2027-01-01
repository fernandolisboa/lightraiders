using System;
using System.Collections.Generic;
using System.Linq;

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

        /// <summary>
        /// How much of each input of a recipe the Stash lacks; empty if it lacks nothing, or there is no such recipe.
        /// </summary>
        public static IReadOnlyList<ItemStack> Missing(Stash stash, ItemId item) =>
            EconomyTuning.Recipes.TryGetValue(item, out IReadOnlyList<ItemStack> inputs)
                ? inputs.Select(input => input.WithCount(input.Count - stash.CountOf(input.Id))).Where(lacking => !lacking.IsEmpty).ToArray()
                : Array.Empty<ItemStack>();
    }
}
