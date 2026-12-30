using System;

namespace LightRaiders.Core
{
    /// <summary>The starting tuning of the Phase 3 PRD (#51).</summary>
    public static class ChoirTuning
    {
        public const int MaxEscalation = 100;
        public const int TimeRampEscalation = 80;
        public const int TimeRampSeconds = 12 * 60;
        public const int ExfilCallStep = 10;
        public const int HeraldSongStep = 5;
        public const int DebugJumpStep = 10;
        public const int SoloBudgetAtStart = 6;
        public const int SoloBudgetAtMax = 40;
        public const double BudgetPerExtraRaider = 0.5;
        public const int MaxSquadSize = 3;
        public const int UnitCap = 45;

        /* How every rank notices Raiders. The PRD fixes only the hearing. Sight is about what a Raider sees
         * up-screen, so that a patrol can be spotted first and avoided. */
        public const float SightMeters = 16f;
        public const float HearingMeters = 12f;
        /// <summary>How long a group keeps hunting a Raider whom none of them notices any more.</summary>
        public const double MemorySeconds = 5;

        /// <summary>The Escalation from which Choristers follow Raiders into the Undercroft.</summary>
        public const int ChoristerUndercroftEscalation = 20;
        /// <summary>How far a hunter stays from the door of a Raider it may not follow.</summary>
        public const float RefugeMeters = 15f;

        /// <summary>Half the width of a unit's graybox body: the room it needs on the far side of a door.</summary>
        public static float BodyRadiusMeters(ChoirRank rank) => rank == ChoirRank.Dominion ? 1f : 0.5f;

        /// <summary>Budget points. The Throne costs none: it is limited to one alive instead.</summary>
        public static int Cost(ChoirRank rank)
        {
            switch (rank)
            {
                case ChoirRank.Chorister: return 1;
                case ChoirRank.Power: return 3;
                case ChoirRank.Herald: return 4;
                case ChoirRank.Dominion: return 10;
                case ChoirRank.Throne: return 0;
                default: throw new ArgumentOutOfRangeException(nameof(rank), rank, null);
            }
        }

        /// <summary>The chance that a corpse of this rank leaves a Choir Remnant.</summary>
        public static double RemnantDropChance(ChoirRank rank)
        {
            switch (rank)
            {
                case ChoirRank.Chorister: return 0.1;
                case ChoirRank.Power:
                case ChoirRank.Herald:
                case ChoirRank.Dominion:
                case ChoirRank.Throne: return 1;
                default: throw new ArgumentOutOfRangeException(nameof(rank), rank, null);
            }
        }

        /// <summary>The Escalation from which a rank may appear.</summary>
        public static float UnlocksAt(ChoirRank rank)
        {
            switch (rank)
            {
                case ChoirRank.Chorister:
                case ChoirRank.Power: return 0;
                case ChoirRank.Herald: return 20;
                case ChoirRank.Dominion: return 45;
                case ChoirRank.Throne: return 80;
                default: throw new ArgumentOutOfRangeException(nameof(rank), rank, null);
            }
        }
    }
}
