using System;
using System.Collections.Generic;

namespace LightRaiders.Core
{
    public enum ChoristerActionKind
    {
        /// <summary>Stand still.</summary>
        None,
        Patrol,
        Approach,
        BeginWindUp,
        /// <summary>Move straight along <see cref="ChoristerAction.TargetX"/> and Z, a direction of length one.</summary>
        Lunge,
        /// <summary>The blow lands on <see cref="ChoristerAction.RaiderId"/>.</summary>
        Strike,
        /// <summary>Walk to the door at the target offset and go through it.</summary>
        Follow,
        /// <summary>Move away from the doors in <see cref="ChoristerBrain.Refuges"/>.</summary>
        Retreat
    }

    public readonly struct ChoristerAction
    {
        public readonly ChoristerActionKind Kind;
        /// <summary>The Raider to approach, face or strike. Zero for the other actions.</summary>
        public readonly int RaiderId;
        /// <summary>That Raider, as an offset from the unit. For a lunge, its direction.</summary>
        public readonly float TargetX;
        public readonly float TargetZ;

        public ChoristerAction(ChoristerActionKind kind)
        {
            Kind = kind;
            RaiderId = 0;
            TargetX = 0;
            TargetZ = 0;
        }

        public ChoristerAction(ChoristerActionKind kind, float directionX, float directionZ)
        {
            Kind = kind;
            RaiderId = 0;
            TargetX = directionX;
            TargetZ = directionZ;
        }

        public ChoristerAction(ChoristerActionKind kind, PerceivedRaider target)
        {
            Kind = kind;
            RaiderId = target.Id;
            TargetX = target.X;
            TargetZ = target.Z;
        }
    }

    /// <summary>
    /// Decides what one Chorister does each tick: patrol until its pack notices a Raider, run at them, and strike.
    /// The strike is aimed when the wind-up begins: the unit follows through that way after a Raider who pulls ahead.
    /// The blow lands at the end of the wind-up, and only if the Raider it was meant for is still within reach.
    /// </summary>
    public sealed class ChoristerBrain
    {
        private readonly Hunter _hunter;
        private readonly AttackCycle _attack;
        private int _strikeTarget;
        private float _headingX;
        private float _headingZ;

        public ChoristerBrain(int ticksPerSecond, ChoirGroup group)
        {
            _hunter = new Hunter(group, ticksPerSecond, CanStartStrike);
            _attack = new AttackCycle(ticksPerSecond, ChoristerTuning.WindUpSeconds, ChoristerTuning.AttackPeriodSeconds);
        }

        public bool IsWindingUp => _attack.IsWindingUp;
        public uint StateStartTick => _attack.StateStartTick;

        /// <summary>What a <see cref="ChoristerActionKind.Retreat"/> moves away from.</summary>
        public IReadOnlyList<PerceivedRaider> Refuges => _hunter.Refuges;

        public static uint WindUpTicks(int ticksPerSecond) => Ticks.FromSeconds(ChoristerTuning.WindUpSeconds, ticksPerSecond);

        public ChoristerAction Next(uint tick, IReadOnlyList<PerceivedRaider> raiders)
        {
            _hunter.Notice(tick, raiders);

            if (_attack.IsWindingUp)
                return _attack.TryFinish(tick) ? Land(raiders) : Lunge(raiders);

            if (!_hunter.TryPickTarget(tick, raiders, out PerceivedRaider target, out bool canStrike))
            {
                if (!_hunter.TryFindRefuges(tick, raiders, out bool isTooClose))
                    return new ChoristerAction(ChoristerActionKind.Patrol);
                return isTooClose ? new ChoristerAction(ChoristerActionKind.Retreat) : default;
            }

            if (target.Place == RaiderPlace.BeyondDoor)
                return new ChoristerAction(ChoristerActionKind.Follow, target);
            if (!canStrike)
                return new ChoristerAction(ChoristerActionKind.Approach, target);
            if (!_attack.TryBegin(tick))
                return default;

            _strikeTarget = target.Id;
            float distance = (float)Math.Sqrt(target.SqrDistance);
            _headingX = distance > 0 ? target.X / distance : 0;
            _headingZ = distance > 0 ? target.Z / distance : 0;
            return new ChoristerAction(ChoristerActionKind.BeginWindUp, target);
        }

        /// <summary>Call when the unit is gone.</summary>
        public void Leave() => _hunter.Leave();

        private ChoristerAction Land(IReadOnlyList<PerceivedRaider> raiders) =>
            TryFindStrikeTarget(raiders, out PerceivedRaider target) && target.IsWithin(ChoristerTuning.ReachMeters)
                ? new ChoristerAction(ChoristerActionKind.Strike, target)
                : default;

        private ChoristerAction Lunge(IReadOnlyList<PerceivedRaider> raiders) =>
            TryFindStrikeTarget(raiders, out PerceivedRaider target)
            && target.X * _headingX + target.Z * _headingZ > ChoristerTuning.StrikeStartMeters
                ? new ChoristerAction(ChoristerActionKind.Lunge, _headingX, _headingZ)
                : default;

        private bool TryFindStrikeTarget(IReadOnlyList<PerceivedRaider> raiders, out PerceivedRaider target)
        {
            for (int i = 0; i < raiders.Count; i++)
            {
                target = raiders[i];
                if (target.Id == _strikeTarget && target.InLineOfSight)
                    return true;
            }

            target = default;
            return false;
        }

        private static bool CanStartStrike(PerceivedRaider raider) =>
            raider.InLineOfSight && raider.IsWithin(ChoristerTuning.StrikeStartMeters);
    }
}
