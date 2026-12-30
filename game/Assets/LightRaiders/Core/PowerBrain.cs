using System.Collections.Generic;

namespace LightRaiders.Core
{
    public enum PowerState : byte
    {
        Ready,
        WindingUp
    }

    public enum PowerActionKind
    {
        /// <summary>Stand still.</summary>
        None,
        Patrol,
        Approach,
        BeginWindUp,
        CastBolt,
        /// <summary>Walk to the door at the target offset and go through it.</summary>
        Follow,
        /// <summary>Move away from the doors in <see cref="PowerBrain.Refuges"/>.</summary>
        Retreat
    }

    public readonly struct PowerAction
    {
        public readonly PowerActionKind Kind;
        /// <summary>
        /// The Raider to approach or aim at, or the door to follow them through, as an offset from the unit. Zero for
        /// the other actions.
        /// </summary>
        public readonly float TargetX;
        public readonly float TargetZ;

        public PowerAction(PowerActionKind kind)
        {
            Kind = kind;
            TargetX = 0;
            TargetZ = 0;
        }

        public PowerAction(PowerActionKind kind, PerceivedRaider target)
        {
            Kind = kind;
            TargetX = target.X;
            TargetZ = target.Z;
        }
    }

    /// <summary>
    /// Decides what one Power does each tick: patrol until its group notices a Raider, approach until it may attack,
    /// then attack. The aim is fixed when the wind-up begins and the bolt follows it whatever happens next, which is
    /// what makes the attack possible to sidestep. It follows a Raider through a door it may take, and keeps away
    /// from one it may not.
    /// </summary>
    public sealed class PowerBrain
    {
        private readonly Hunter _hunter;
        private readonly uint _windUpTicks;
        private readonly uint _attackPeriodTicks;
        private uint _nextAttackTick;

        public PowerBrain(int ticksPerSecond, ChoirGroup group)
        {
            _hunter = new Hunter(group, ticksPerSecond, CanAttack);
            _windUpTicks = WindUpTicks(ticksPerSecond);
            _attackPeriodTicks = Ticks.FromSeconds(PowerTuning.AttackPeriodSeconds, ticksPerSecond);
        }

        public PowerState State { get; private set; }
        public uint StateStartTick { get; private set; }

        /// <summary>What a <see cref="PowerActionKind.Retreat"/> moves away from.</summary>
        public IReadOnlyList<PerceivedRaider> Refuges => _hunter.Refuges;

        public static uint WindUpTicks(int ticksPerSecond) => Ticks.FromSeconds(PowerTuning.WindUpSeconds, ticksPerSecond);

        public PowerAction Next(uint tick, IReadOnlyList<PerceivedRaider> raiders)
        {
            _hunter.Notice(tick, raiders);

            if (State == PowerState.WindingUp)
            {
                if (tick - StateStartTick < _windUpTicks)
                    return default;

                Enter(PowerState.Ready, tick);
                return new PowerAction(PowerActionKind.CastBolt);
            }

            if (!_hunter.TryPickTarget(tick, raiders, out PerceivedRaider target, out bool canAttack))
            {
                if (!_hunter.TryFindRefuges(tick, raiders, out bool isTooClose))
                    return new PowerAction(PowerActionKind.Patrol);
                return isTooClose ? new PowerAction(PowerActionKind.Retreat) : default;
            }

            if (target.Place == RaiderPlace.BeyondDoor)
                return new PowerAction(PowerActionKind.Follow, target);
            if (!canAttack)
                return new PowerAction(PowerActionKind.Approach, target);
            if (tick < _nextAttackTick)
                return default;

            _nextAttackTick = tick + _attackPeriodTicks;
            Enter(PowerState.WindingUp, tick);
            return new PowerAction(PowerActionKind.BeginWindUp, target);
        }

        /// <summary>Call when the unit is gone.</summary>
        public void Leave() => _hunter.Leave();

        private static bool CanAttack(PerceivedRaider raider) =>
            raider.InLineOfSight && raider.HasUnitOnScreen && raider.IsWithin(PowerTuning.RangeMeters);

        private void Enter(PowerState state, uint tick)
        {
            State = state;
            StateStartTick = tick;
        }
    }
}
