using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRaiders.Core
{
    /// <summary>What the caller must carry out after a tick.</summary>
    public readonly struct RaidTick
    {
        public RaidTick(bool reset, IReadOnlyList<ChoirRank> unlocked)
        {
            Reset = reset;
            Unlocked = unlocked;
        }

        /// <summary>The raid has just ended: clear the Choir.</summary>
        public bool Reset { get; }

        /// <summary>
        /// Ranks to announce. Those available from the start of a raid never unlock, and a Throne is announced when it
        /// manifests instead.
        /// </summary>
        public IReadOnlyList<ChoirRank> Unlocked { get; }
    }

    /// <summary>
    /// The raid of one session. It begins when the first Raider is in play and resets when no Raider is in play
    /// or waiting to respawn.
    /// </summary>
    public sealed class Raid
    {
        private static readonly ChoirRank[] Ranks = (ChoirRank[])Enum.GetValues(typeof(ChoirRank));

        private Escalation _escalation;
        private float _announcedUpTo;

        public bool InProgress => _escalation != null;

        public float Escalation => InProgress ? _escalation.Value : 0f;

        /// <summary>Raiders in play or waiting to respawn.</summary>
        public int Raiders { get; private set; }

        /// <summary>Whether a Raider who dies now stays out of this raid, instead of respawning.</summary>
        public bool DeathIsFinal { get; private set; }

        public int Budget => LiveBudget.Points(Escalation, Raiders);

        public RaidTick Tick(double seconds, int inPlay, int waiting)
        {
            bool wasInProgress = InProgress;
            Raiders = wasInProgress || inPlay > 0 ? inPlay + waiting : 0;

            if (Raiders == 0)
            {
                _escalation = null;
                DeathIsFinal = false;
                return new RaidTick(wasInProgress, Array.Empty<ChoirRank>());
            }

            if (!wasInProgress)
            {
                _escalation = new Escalation();
                _announcedUpTo = 0f;
                return new RaidTick(false, Array.Empty<ChoirRank>());
            }

            _escalation.Advance(seconds);
            return new RaidTick(false, TakeUnlocked());
        }

        /// <summary>A Herald finished a song. Does nothing while no raid is in progress.</summary>
        public void FinishSong() => _escalation?.FinishSong();

        /// <summary>From the first Throne on, death is final. Does nothing while no raid is in progress.</summary>
        public void ThroneManifested() => DeathIsFinal = InProgress;

        /// <summary>Does nothing while no raid is in progress.</summary>
        public void CallExfil() => _escalation?.CallExfil();

        /// <summary>Does nothing while no raid is in progress.</summary>
        public void DebugJump() => _escalation?.DebugJump();

        private IReadOnlyList<ChoirRank> TakeUnlocked()
        {
            float from = _announcedUpTo;
            _announcedUpTo = Escalation;

            return Ranks
                .Where(rank => rank != ChoirRank.Throne && ChoirTuning.UnlocksAt(rank) > from && ChoirTuning.UnlocksAt(rank) <= _announcedUpTo)
                .ToList();
        }
    }
}
