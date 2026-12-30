using System;

namespace LightRaiders.Core
{
    /// <summary>The points of Choir units that may be alive at once.</summary>
    public static class LiveBudget
    {
        public static int Points(float escalation, int raiders)
        {
            if (raiders <= 0)
                return 0;

            double progress = Math.Max(0, Math.Min(escalation, ChoirTuning.MaxEscalation));
            double solo = ChoirTuning.SoloBudgetAtStart
                + (ChoirTuning.SoloBudgetAtMax - ChoirTuning.SoloBudgetAtStart) * progress / ChoirTuning.MaxEscalation;
            int extraRaiders = Math.Min(raiders, ChoirTuning.MaxSquadSize) - 1;

            return (int)Math.Floor(solo * (1 + ChoirTuning.BudgetPerExtraRaider * extraRaiders));
        }
    }
}
