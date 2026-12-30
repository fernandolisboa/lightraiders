using System;
using System.Collections.Generic;

namespace LightRaiders.Core
{
    public enum DominionState : byte
    {
        Ready,
        Charging,
        Firing
    }

    public enum DominionActionKind
    {
        /// <summary>Stand still.</summary>
        None,
        Patrol,
        Approach,
        /// <summary>Stand and turn toward the target.</summary>
        Turn,
        BeginCharge,
        /// <summary>Turn toward the target, and strike everything in the beam.</summary>
        Pulse,
        /// <summary>Walk to the door at the target offset and go through it.</summary>
        Follow,
        /// <summary>Move away from the doors in <see cref="DominionBrain.Refuges"/>.</summary>
        Retreat
    }

    public readonly struct DominionAction
    {
        public readonly DominionActionKind Kind;
        /// <summary>The Raider to approach or turn toward, as an offset from the unit. Zero means there is none.</summary>
        public readonly float TargetX;
        public readonly float TargetZ;

        public DominionAction(DominionActionKind kind)
        {
            Kind = kind;
            TargetX = 0;
            TargetZ = 0;
        }

        public DominionAction(DominionActionKind kind, PerceivedRaider target)
        {
            Kind = kind;
            TargetX = target.X;
            TargetZ = target.Z;
        }
    }

    /// <summary>
    /// Decides what one Dominion does each tick: patrol until its group notices a Raider, approach until it may
    /// attack, charge, then fire. It keeps turning toward its target through charge and beam, so the beam sweeps
    /// after a Raider who moves. It turns slowly, which is what lets a Raider up close get behind it, and it loses
    /// track of one behind cover.
    /// </summary>
    public sealed class DominionBrain
    {
        /* A charge starts only on a Raider it can have lined up on by the time the beam opens. */
        private static readonly double LineUpCosine =
            Math.Cos(DominionTuning.TurnDegreesPerSecond * DominionTuning.ChargeSeconds * Math.PI / 180);

        private readonly Hunter _hunter;
        private readonly AttackCycle _attack;
        private readonly uint _beamTicks;
        private readonly uint _pulseTicks;
        private bool _isFiring;
        private int _targetId;

        public DominionBrain(int ticksPerSecond, ChoirGroup group)
        {
            _hunter = new Hunter(group, ticksPerSecond, CanAttack);
            _attack = new AttackCycle(ticksPerSecond, DominionTuning.ChargeSeconds, DominionTuning.AttackPeriodSeconds);
            _beamTicks = BeamTicks(ticksPerSecond);
            _pulseTicks = Ticks.FromSeconds(DominionTuning.BeamPulseSeconds, ticksPerSecond);
        }

        public DominionState State =>
            _attack.IsWindingUp ? DominionState.Charging : _isFiring ? DominionState.Firing : DominionState.Ready;
        public uint StateStartTick { get; private set; }

        /// <summary>What a <see cref="DominionActionKind.Retreat"/> moves away from.</summary>
        public IReadOnlyList<PerceivedRaider> Refuges => _hunter.Refuges;

        public static uint ChargeTicks(int ticksPerSecond) => Ticks.FromSeconds(DominionTuning.ChargeSeconds, ticksPerSecond);

        public static uint BeamTicks(int ticksPerSecond) => Ticks.FromSeconds(DominionTuning.BeamSeconds, ticksPerSecond);

        /// <param name="facingX">The unit vector the Dominion faces.</param>
        public DominionAction Next(uint tick, float facingX, float facingZ, IReadOnlyList<PerceivedRaider> raiders)
        {
            _hunter.Notice(tick, raiders);

            if (_attack.IsWindingUp)
            {
                if (!_attack.TryFinish(tick))
                    return Track(DominionActionKind.Turn, raiders);
                _isFiring = true;
                StateStartTick = tick;
            }

            if (_isFiring)
            {
                uint elapsed = tick - StateStartTick;
                if (elapsed < _beamTicks)
                    return Track(elapsed % _pulseTicks == 0 ? DominionActionKind.Pulse : DominionActionKind.Turn, raiders);
                _isFiring = false;
                StateStartTick = tick;
            }

            if (!_hunter.TryPickTarget(tick, raiders, out PerceivedRaider target, out bool canAttack))
            {
                if (!_hunter.TryFindRefuges(tick, raiders, out bool isTooClose))
                    return new DominionAction(DominionActionKind.Patrol);
                return isTooClose ? new DominionAction(DominionActionKind.Retreat) : default;
            }

            if (target.Place == RaiderPlace.BeyondDoor)
                return new DominionAction(DominionActionKind.Follow, target);
            if (!canAttack)
                return new DominionAction(DominionActionKind.Approach, target);
            if (!IsLinedUp(facingX, facingZ, target) || !_attack.TryBegin(tick))
                return new DominionAction(DominionActionKind.Turn, target);

            _targetId = target.Id;
            StateStartTick = tick;
            return new DominionAction(DominionActionKind.BeginCharge, target);
        }

        /// <summary>Call when the unit is gone.</summary>
        public void Leave() => _hunter.Leave();

        /// <summary>The action with the Raider it charged at, while they are still in sight.</summary>
        private DominionAction Track(DominionActionKind kind, IReadOnlyList<PerceivedRaider> raiders)
        {
            for (int i = 0; i < raiders.Count; i++)
            {
                if (raiders[i].Id == _targetId && raiders[i].InLineOfSight)
                    return new DominionAction(kind, raiders[i]);
            }

            return new DominionAction(kind);
        }

        private static bool CanAttack(PerceivedRaider raider) =>
            raider.InLineOfSight && raider.HasUnitOnScreen && raider.IsWithin(DominionTuning.AttackRangeMeters);

        private static bool IsLinedUp(float facingX, float facingZ, PerceivedRaider target) =>
            facingX * target.X + facingZ * target.Z >= LineUpCosine * Math.Sqrt(target.SqrDistance);
    }
}
