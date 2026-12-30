using System;
using System.Collections.Generic;

namespace LightRaiders.Core
{
    public enum HeraldState : byte
    {
        Silent,
        Singing
    }

    public enum HeraldActionKind
    {
        /// <summary>Stand still, facing the target offset when there is one.</summary>
        None,
        Patrol,
        Approach,
        /// <summary>Walk to the target offset: a way around a Raider whose screen the unit is not on.</summary>
        Reposition,
        /// <summary>Move away from the Raiders in <see cref="HeraldBrain.Threats"/>.</summary>
        KeepAway,
        /// <summary>Walk to the door at the target offset and go through it.</summary>
        Follow,
        /// <summary>Move away from the doors in <see cref="HeraldBrain.Refuges"/>.</summary>
        Retreat
    }

    public readonly struct HeraldAction
    {
        public readonly HeraldActionKind Kind;
        /// <summary>The Raider, door or point concerned, as an offset from the unit. Zero for the other actions.</summary>
        public readonly float TargetX;
        public readonly float TargetZ;
        /// <summary>Whether a song ran its full length this tick: its reinforcements are due.</summary>
        public readonly bool FinishesSong;

        public HeraldAction(HeraldActionKind kind, bool finishesSong, PerceivedRaider target = default)
            : this(kind, finishesSong, target.X, target.Z)
        {
        }

        public HeraldAction(HeraldActionKind kind, bool finishesSong, float targetX, float targetZ)
        {
            Kind = kind;
            FinishesSong = finishesSong;
            TargetX = targetX;
            TargetZ = targetZ;
        }
    }

    /// <summary>
    /// Decides what one Herald does each tick. It never attacks: it keeps its distance from the Raiders its group
    /// notices and sings, moving away as they close in. A song begins only on a Raider's screen, so that its tell can
    /// be answered, and any damage breaks it.
    /// </summary>
    public sealed class HeraldBrain
    {
        /* How far around a Raider one step of a reposition aims: short enough to stay clear of them. */
        private const double ArcStepRadians = Math.PI / 9;

        private readonly Hunter _hunter;
        private readonly uint _songTicks;
        private readonly uint _gapTicks;
        private readonly List<PerceivedRaider> _threats = new List<PerceivedRaider>();
        private uint _nextSongTick;

        public HeraldBrain(int ticksPerSecond, ChoirGroup group)
        {
            _hunter = new Hunter(group, ticksPerSecond, CanSingFor);
            _songTicks = Ticks.FromSeconds(HeraldTuning.SongSeconds, ticksPerSecond);
            _gapTicks = Ticks.FromSeconds(HeraldTuning.SongGapSeconds, ticksPerSecond);
        }

        public HeraldState State { get; private set; }
        /// <summary>The tick the latest song began or ended, 0 before the first.</summary>
        public uint StateStartTick { get; private set; }

        /// <summary>What a <see cref="HeraldActionKind.KeepAway"/> moves away from.</summary>
        public IReadOnlyList<PerceivedRaider> Threats => _threats;

        /// <summary>What a <see cref="HeraldActionKind.Retreat"/> moves away from.</summary>
        public IReadOnlyList<PerceivedRaider> Refuges => _hunter.Refuges;

        public static uint SongTicks(int ticksPerSecond) => Ticks.FromSeconds(HeraldTuning.SongSeconds, ticksPerSecond);

        public HeraldAction Next(uint tick, IReadOnlyList<PerceivedRaider> raiders)
        {
            _hunter.Notice(tick, raiders);

            bool finishes = State == HeraldState.Singing && tick - StateStartTick >= _songTicks;
            if (finishes)
                EndSong(tick);

            bool hasTarget = _hunter.TryPickTarget(tick, raiders, out PerceivedRaider target, out bool canSing);
            if (canSing && State == HeraldState.Silent && tick >= _nextSongTick)
            {
                State = HeraldState.Singing;
                StateStartTick = tick;
            }

            if (FindThreats(raiders))
                return new HeraldAction(HeraldActionKind.KeepAway, finishes, target);

            bool singing = State == HeraldState.Singing;
            if (!hasTarget)
            {
                if (_hunter.TryFindRefuges(tick, raiders, out bool isTooClose))
                    return new HeraldAction(isTooClose ? HeraldActionKind.Retreat : HeraldActionKind.None, finishes);
                return new HeraldAction(singing ? HeraldActionKind.None : HeraldActionKind.Patrol, finishes);
            }

            if (target.Place == RaiderPlace.BeyondDoor)
                return singing ? new HeraldAction(HeraldActionKind.None, finishes) : new HeraldAction(HeraldActionKind.Follow, finishes, target);

            if (!singing && target.InLineOfSight && !target.HasUnitOnScreen && target.IsWithin(HeraldTuning.KeepMeters + HeraldTuning.KeepSlackMeters))
                return Around(target, finishes);

            // Out of sight it comes as close as it dares, to find them again.
            float farthest = HeraldTuning.KeepMeters + (target.InLineOfSight ? HeraldTuning.KeepSlackMeters : -HeraldTuning.KeepSlackMeters);
            bool approaches = !singing && !target.IsWithin(farthest);
            return new HeraldAction(approaches ? HeraldActionKind.Approach : HeraldActionKind.None, finishes, target);
        }

        /// <summary>Damage breaks a song. While silent there is none to break.</summary>
        public void Interrupt(uint tick)
        {
            if (State == HeraldState.Singing)
                EndSong(tick);
        }

        /// <summary>Call when the unit is gone.</summary>
        public void Leave() => _hunter.Leave();

        private void EndSong(uint tick)
        {
            State = HeraldState.Silent;
            StateStartTick = tick;
            _nextSongTick = tick + _gapTicks;
        }

        /// <summary>
        /// A Raider sees little below themselves, less than the Herald keeps them at. From down there it circles to
        /// the nearer side of them.
        /// </summary>
        private static HeraldAction Around(PerceivedRaider raider, bool finishesSong)
        {
            double bearing = Math.Atan2(-raider.Z, -raider.X);
            bool toTheRight = -raider.X >= 0;
            bearing += toTheRight ? ArcStepRadians : -ArcStepRadians;
            float x = raider.X + HeraldTuning.KeepMeters * (float)Math.Cos(bearing);
            float z = raider.Z + HeraldTuning.KeepMeters * (float)Math.Sin(bearing);
            return new HeraldAction(HeraldActionKind.Reposition, finishesSong, x, z);
        }

        /// <summary>Collects the Raiders the group knows about who are closer than it keeps them.</summary>
        private bool FindThreats(IReadOnlyList<PerceivedRaider> raiders)
        {
            _threats.Clear();
            for (int i = 0; i < raiders.Count; i++)
            {
                PerceivedRaider raider = raiders[i];
                if (raider.Place == RaiderPlace.Here && raider.IsWithin(HeraldTuning.KeepMeters - HeraldTuning.KeepSlackMeters)
                    && _hunter.Knows(raider.Id))
                    _threats.Add(raider);
            }

            return _threats.Count > 0;
        }

        private static bool CanSingFor(PerceivedRaider raider) => raider.InLineOfSight && raider.HasUnitOnScreen;
    }
}
