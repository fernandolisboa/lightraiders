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
        /// <summary>The share of the live budget that an Exfil call sends to the site.</summary>
        public const double ExfilWaveBudgetShare = 0.5;
        /* The PRD fixes neither of these two. */
        /// <summary>Over how many of the manifest points nearest to a place the groups sent there are spread.</summary>
        public const int ReinforcementSites = 3;
        /// <summary>How far from the site the groups of a wave after the first one wait.</summary>
        public const float ExfilWaveSpreadMeters = 4f;

        /// <summary>How long a unit glows before it can move or attack.</summary>
        public const double ManifestSeconds = 1.5;
        /// <summary>How far from every Raider a unit manifests when it cannot do so off their screens.</summary>
        public const float VisibleManifestMeters = 12f;
        /* The PRD fixes none of these three. */
        /// <summary>Between one group and the next, however much budget is free.</summary>
        public const double GroupPeriodSeconds = 3;
        /// <summary>How long the points of a dead unit stay spent.</summary>
        public const double ReplacementSeconds = 20;
        /// <summary>At full Escalation, the share of new groups that head for Raiders instead of patrolling.</summary>
        public const double MaxSeekingShare = 0.8;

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

        /// <summary>The room a unit needs on the far side of a door: about half the width of its graybox body.</summary>
        public static float BodyRadiusMeters(ChoirRank rank) => rank == ChoirRank.Dominion || rank == ChoirRank.Throne ? 1f : 0.5f;

        /// <summary>Rises evenly from none at the start of a raid.</summary>
        public static double SeekingShare(float escalation) => MaxSeekingShare * escalation / MaxEscalation;

        /// <summary>How many units of a rank manifest together.</summary>
        public static (int Min, int Max) GroupSize(ChoirRank rank)
        {
            switch (rank)
            {
                case ChoirRank.Chorister: return (ChoristerTuning.MinPackSize, ChoristerTuning.MaxPackSize);
                case ChoirRank.Power: return (1, 2);
                case ChoirRank.Herald:
                case ChoirRank.Dominion:
                case ChoirRank.Throne: return (1, 1);
                default: throw new ArgumentOutOfRangeException(nameof(rank), rank, null);
            }
        }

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
