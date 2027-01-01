using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;

namespace LightRaiders
{
    /// <summary>What players read at the stations (#93).</summary>
    public static class StationText
    {
        public static string TitleOf(FoldTab station)
        {
            switch (station)
            {
                case FoldTab.Workbench: return "Workbench: click a recipe to see what it needs.";
                case FoldTab.Recycler: return "Recycler: click an item in your Stash.";
                default: return "Trader: click an offer to buy, or an item in your Stash to sell.";
            }
        }

        public static string VerbOf(StationAction action) => action.ToString();

        /// <summary>What a request would take and give. <paramref name="verdict"/> is what the stations would say to it.</summary>
        public static string Describe(StationAction action, ItemStack item, Profile profile, StationRefusal verdict)
        {
            var lines = new List<string>();
            switch (action)
            {
                case StationAction.Craft:
                    lines.Add(ItemText.NameOf(item.Id));
                    var missing = Workbench.Missing(profile.Stash, item.Id);
                    foreach (ItemStack input in EconomyTuning.Recipes[item.Id])
                    {
                        string line = ItemText.NameOf(input.Id) + ": " + profile.Stash.CountOf(input.Id) + " of " + input.Count;
                        int lacking = missing.Where(stack => stack.Id == input.Id).Sum(stack => stack.Count);
                        lines.Add(lacking > 0 ? line + " (" + lacking + " missing)" : line);
                    }

                    break;

                case StationAction.Buy:
                    TraderOffer offer = EconomyTuning.Offers[item.Id];
                    lines.Add(FoldText.ListOf(new[] { offer.Lot }));
                    lines.Add("Price: " + offer.Price + " Lumens. You have " + profile.Lumens.Amount + ".");
                    if (verdict == StationRefusal.TooFewLumens)
                        lines.Add((offer.Price - profile.Lumens.Amount) + " Lumens missing.");
                    break;

                case StationAction.Recycle:
                    lines.Add(FoldText.ListOf(new[] { item }));
                    lines.Add(GivenBy(item));
                    if (item.Count > 1 && Recycler.Gives(item).Count > 0)
                        lines.Add("One " + GivenBy(item.WithCount(1)).ToLowerInvariant());
                    if (item.Rounds > 0)
                        lines.Add("The rounds in it are lost.");
                    break;

                case StationAction.Sell:
                    lines.Add(FoldText.ListOf(new[] { item }));
                    if (verdict != StationRefusal.NotOffered)
                        lines.Add("The Trader pays " + Trader.Pays(item) + " Lumens.");
                    break;
            }

            if (verdict == StationRefusal.NoRoom || verdict == StationRefusal.FreeItem
                || (action == StationAction.Sell && verdict == StationRefusal.NotOffered))
                lines.Add(Of(verdict, action));
            return string.Join("\n", lines);
        }

        /// <summary>What was done, to say once the server agrees.</summary>
        public static string Done(StationAction action, ItemStack item)
        {
            switch (action)
            {
                case StationAction.Craft: return "Crafted: " + ItemText.NameOf(item.Id) + ".";
                case StationAction.Buy: return "Bought: " + FoldText.ListOf(new[] { EconomyTuning.Offers[item.Id].Lot }) + ".";
                case StationAction.Sell: return "Sold for " + Trader.Pays(item) + " Lumens.";
                default:
                    var given = Recycler.Gives(item);
                    return given.Count > 0 ? "Recycled into " + FoldText.ListOf(given) + "." : "Thrown away.";
            }
        }

        public static string Of(StationRefusal refusal, StationAction action)
        {
            switch (refusal)
            {
                case StationRefusal.InRaid: return "Not while you are in a raid.";
                case StationRefusal.NotOffered:
                    return action == StationAction.Sell ? "The Trader does not buy this." : "That is not offered.";
                case StationRefusal.FreeItem: return "The free kit is worth nothing.";
                case StationRefusal.NotInStash:
                    return action == StationAction.Craft ? "You lack Materials for it." : "That is no longer in your Stash.";
                case StationRefusal.TooFewLumens: return "Not enough Lumens.";
                case StationRefusal.NoRoom: return "No room in your Stash for it.";
                default: return "The host did not do that.";
            }
        }

        private static string GivenBy(ItemStack stack)
        {
            var given = Recycler.Gives(stack);
            return given.Count > 0 ? "Gives: " + FoldText.ListOf(given) : "Gives nothing. It only clears room.";
        }
    }
}
