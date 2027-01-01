using System.Linq;

namespace LightRaiders.Core
{
    /// <summary>CONTEXT.md "Recycler".</summary>
    public static class Recycler
    {
        /// <summary>
        /// Breaks a stack of the Stash into its <see cref="EconomyTuning.Yields"/>, or changes nothing. A gun is named
        /// with its rounds, which are lost. Never refused for room, as recycling is how room is made.
        /// </summary>
        public static StationRefusal Recycle(Profile profile, ItemStack stack)
        {
            StationRefusal refusal = StationRules.CheckGivenUp(profile, stack);
            if (refusal != StationRefusal.None)
                return refusal;

            ItemStack[] yields = EconomyTuning.Yields(stack.Id).Select(one => one.WithCount(one.Count * stack.Count)).ToArray();
            return profile.Stash.Exchange(new[] { stack }, yields, mustFit: false);
        }
    }
}
