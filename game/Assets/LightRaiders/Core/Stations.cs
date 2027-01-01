namespace LightRaiders.Core
{
    /// <summary>What a player can ask of the stations.</summary>
    public enum StationAction : byte
    {
        Craft,
        Recycle,
        Buy,
        Sell
    }

    /// <summary>The Workbench, the Recycler and the Trader behind one call, for whoever passes requests on.</summary>
    public static class Stations
    {
        /// <summary>
        /// Carries out a request, or changes nothing. Craft and Buy read only the id of <paramref name="item"/>;
        /// Recycle and Sell give up that stack of the Stash.
        /// </summary>
        public static StationRefusal Apply(Profile profile, StationAction action, ItemStack item)
        {
            switch (action)
            {
                case StationAction.Craft: return Workbench.Craft(profile, item.Id);
                case StationAction.Recycle: return Recycler.Recycle(profile, item);
                case StationAction.Buy: return Trader.Buy(profile, item.Id);
                case StationAction.Sell: return Trader.Sell(profile, item);
                default: return StationRefusal.NotOffered;
            }
        }
    }
}
