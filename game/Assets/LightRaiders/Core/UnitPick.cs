using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRaiders.Core
{
    public static class UnitPick
    {
        /// <summary>
        /// The rank to add next, or null for none. <paramref name="availableRanks"/> are those the caller can
        /// spawn now. Live units may already cost more than the budget.
        /// </summary>
        public static ChoirRank? Next(float escalation, int raiders, IReadOnlyList<ChoirRank> liveUnits,
            IReadOnlyCollection<ChoirRank> availableRanks, Random random)
        {
            if (raiders <= 0 || liveUnits.Count >= ChoirTuning.UnitCap)
                return null;

            bool CanAppear(ChoirRank rank) =>
                escalation >= ChoirTuning.UnlocksAt(rank) && availableRanks.Contains(rank);

            if (CanAppear(ChoirRank.Throne) && !liveUnits.Contains(ChoirRank.Throne))
                return ChoirRank.Throne;

            int spare = LiveBudget.Points(escalation, raiders) - liveUnits.Sum(ChoirTuning.Cost);

            // Enum order, so that the same seed picks the same rank however the caller orders availableRanks.
            var candidates = ((ChoirRank[])Enum.GetValues(typeof(ChoirRank)))
                .Where(rank => rank != ChoirRank.Throne && CanAppear(rank) && ChoirTuning.Cost(rank) <= spare)
                .ToList();

            return candidates.Count == 0 ? (ChoirRank?)null : candidates[random.Next(candidates.Count)];
        }
    }
}
