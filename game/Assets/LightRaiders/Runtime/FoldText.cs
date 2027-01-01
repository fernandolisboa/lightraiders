using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;

namespace LightRaiders
{
    /// <summary>What players read in the Fold.</summary>
    public static class FoldText
    {
        /// <summary>What the player needs to know now, the most urgent first; empty if nothing.</summary>
        public static string StatusOf(FoldClient fold)
        {
            if (!fold.IsConnected)
                return "Not connected to a host.";
            if (!fold.HasProfile)
                return Of(fold.JoinRefusal);
            if (fold.IsEntering)
                return "Entering the raid...";
            if (fold.Profile.IsFallen)
                return "You are out until this raid ends.";
            if (fold.RaidRefusal != RaidRefusal.None)
                return Of(fold.RaidRefusal);
            if (!fold.Profile.IsSaved)
                return "The host could not save your latest changes. It tries again later.";
            if (fold.LastRaid == null && fold.Profile.Problem != ProfileProblem.None)
                return Of(fold.Profile.Problem);
            return string.Empty;
        }

        /// <summary>What the player owns, in numbers.</summary>
        public static string OwnedOf(ProfileBroadcast profile) =>
            "Stash: " + (profile.Stash?.Length ?? 0) + " of " + Stash.Capacity + " slots | Lumens: " + profile.Lumens;

        /// <summary>How a raid went, and what came home.</summary>
        public static string Of(RaidEndedBroadcast raid) => raid.IsExtracted
            ? "EXTRACTED via " + (raid.Route == ExtractionRoute.Hatch ? "Hatch" : "Exfil") + "\nBrought home: " + ListOf(raid.Kept)
            : "FALLEN\nKept in the Safe Pocket: " + ListOf(raid.Kept);

        internal static string ListOf(IEnumerable<ItemStack> stacks)
        {
            string[] items = stacks
                .GroupBy(stack => stack.Id)
                .Select(item => item.Sum(stack => stack.Count) + " " + ItemText.NameOf(item.Key))
                .ToArray();
            return items.Length == 0 ? "nothing" : string.Join(", ", items);
        }

        private static string Of(JoinRefusal refusal)
        {
            switch (refusal)
            {
                case JoinRefusal.None: return "Connecting...";
                case JoinRefusal.AlreadyConnected: return "You are already connected to this host. If you just lost the connection, this takes up to a minute.";
                case JoinRefusal.StorageFailed: return "The host could not load your profile. Trying again...";
                default: return "The host did not let you in.";
            }
        }

        private static string Of(RaidRefusal refusal)
        {
            switch (refusal)
            {
                case RaidRefusal.StashOverCapacity: return "Your Stash is too full. Open the Recycler or the Trader.";
                case RaidRefusal.NotSaved: return "The host could not save, so your loadout stayed in the Stash.";
                default: return "You can't enter the raid with that.";
            }
        }

        private static string Of(ProfileProblem problem) => problem == ProfileProblem.NewerVersion
            ? "A newer version of the game saved your profile. The host put it aside, and you start on a new one."
            : "Your saved profile is damaged. The host put it aside, and you start on a new one.";
    }
}
