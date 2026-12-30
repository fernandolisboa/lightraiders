using System;

namespace LightRaiders.Core
{
    /// <summary>What a Layer is, as far as the Choir's use of doors goes (CONTEXT.md "Layer").</summary>
    public enum LayerKind
    {
        Surface,
        Undercroft,
        SmallInterior,
        LargeInterior
    }

    /// <summary>Which units may go through a door, by where it leads (ADR-0004, #59). Only a hunt takes a unit there.</summary>
    public static class DoorRule
    {
        public static bool Admits(ChoirRank rank, LayerKind destination, float escalation)
        {
            switch (destination)
            {
                case LayerKind.Surface:
                case LayerKind.LargeInterior:
                    return true;
                case LayerKind.SmallInterior:
                    return false;
                case LayerKind.Undercroft:
                    return rank == ChoirRank.Throne
                        || (rank == ChoirRank.Chorister && escalation >= ChoirTuning.ChoristerUndercroftEscalation);
                default:
                    throw new ArgumentOutOfRangeException(nameof(destination), destination, null);
            }
        }
    }
}
