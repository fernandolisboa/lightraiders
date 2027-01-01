using System.Collections.Generic;
using System.Linq;

namespace LightRaiders.Core
{
    /// <summary>CONTEXT.md "Recycler".</summary>
    public static class Recycler
    {
        /// <summary>What recycling a stack of the Stash would give.</summary>
        public static IReadOnlyList<ItemStack> Gives(ItemStack stack) =>
            EconomyTuning.Yields(stack.Id).Select(one => one.WithCount(one.Count * stack.Count)).ToArray();

        /// <summary>
        /// Breaks a stack of the Stash into what it <see cref="Gives"/>, or changes nothing. A gun is named
        /// with its rounds, which are lost. Never refused for room, as recycling is how room is made.
        /// </summary>
        public static StationRefusal Recycle(Profile profile, ItemStack stack)
        {
            StationRefusal refusal = StationRules.CheckGivenUp(profile, stack);
            if (refusal != StationRefusal.None)
                return refusal;

            return profile.Stash.Exchange(new[] { stack }, Gives(stack), mustFit: false);
        }
    }
}
