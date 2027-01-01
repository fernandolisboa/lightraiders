namespace LightRaiders.Core
{
    /// <summary>Why the Workbench, the Recycler or the Trader changed nothing.</summary>
    public enum StationRefusal
    {
        None,
        /// <summary>The stations are between raids only.</summary>
        InRaid,
        /// <summary>No such recipe, nothing sold by that name, or not something the Trader buys.</summary>
        NotOffered,
        /// <summary>The free kit is worth nothing.</summary>
        FreeItem,
        /// <summary>The Stash does not hold what was named, or what the recipe needs.</summary>
        NotInStash,
        TooFewLumens,
        NoRoom,
        /// <summary>The server does not know yet who this is.</summary>
        NotInFold
    }

    internal static class StationRules
    {
        /// <summary>The checks on a request to give up a stack. Past them, its count can be trusted.</summary>
        public static StationRefusal CheckGivenUp(Profile profile, ItemStack stack)
        {
            if (profile.IsInRaid)
                return StationRefusal.InRaid;
            if (stack.IsFree)
                return StationRefusal.FreeItem;

            return StackRules.IsValid(stack) && stack.Count <= profile.Stash.CountOf(stack.Id)
                ? StationRefusal.None
                : StationRefusal.NotInStash;
        }
    }
}
