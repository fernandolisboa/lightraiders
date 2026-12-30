using System;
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
        None,
        BeginWindUp,
        CastBolt
    }

    public readonly struct PowerAction
    {
        public readonly PowerActionKind Kind;
        /// <summary>Where a wind-up aims, as an offset from the unit. Zero for the other actions.</summary>
        public readonly float AimX;
        public readonly float AimZ;

        public PowerAction(PowerActionKind kind, float aimX = 0, float aimZ = 0)
        {
            Kind = kind;
            AimX = aimX;
            AimZ = aimZ;
        }
    }

    /// <summary>
    /// Decides what one Power does each tick. The aim is fixed when the wind-up begins and the bolt follows it
    /// whatever happens next, which is what makes the attack possible to sidestep.
    /// </summary>
    public sealed class PowerBrain
    {
        private readonly uint _windUpTicks;
        private readonly uint _attackPeriodTicks;
        private uint _nextAttackTick;

        public PowerBrain(int ticksPerSecond)
        {
            _windUpTicks = WindUpTicks(ticksPerSecond);
            _attackPeriodTicks = Ticks(PowerTuning.AttackPeriodSeconds, ticksPerSecond);
        }

        public PowerState State { get; private set; }
        public uint StateStartTick { get; private set; }

        public static uint WindUpTicks(int ticksPerSecond) => Ticks(PowerTuning.WindUpSeconds, ticksPerSecond);

        public PowerAction Next(uint tick, IReadOnlyList<PerceivedRaider> raiders)
        {
            if (State == PowerState.WindingUp)
            {
                if (tick - StateStartTick < _windUpTicks)
                    return default;

                Enter(PowerState.Ready, tick);
                return new PowerAction(PowerActionKind.CastBolt);
            }

            if (tick < _nextAttackTick || !TryPickTarget(raiders, out PerceivedRaider target))
                return default;

            _nextAttackTick = tick + _attackPeriodTicks;
            Enter(PowerState.WindingUp, tick);
            return new PowerAction(PowerActionKind.BeginWindUp, target.X, target.Z);
        }

        private static bool TryPickTarget(IReadOnlyList<PerceivedRaider> raiders, out PerceivedRaider nearest)
        {
            nearest = default;
            bool found = false;

            for (int i = 0; i < raiders.Count; i++)
            {
                PerceivedRaider raider = raiders[i];
                if (CanAttack(raider) && (!found || raider.SqrDistance < nearest.SqrDistance))
                {
                    nearest = raider;
                    found = true;
                }
            }

            return found;
        }

        private static bool CanAttack(PerceivedRaider raider) =>
            raider.InLineOfSight && raider.HasUnitOnScreen
            && raider.SqrDistance <= PowerTuning.RangeMeters * PowerTuning.RangeMeters;

        private void Enter(PowerState state, uint tick)
        {
            State = state;
            StateStartTick = tick;
        }

        private static uint Ticks(double seconds, int ticksPerSecond) => (uint)Math.Ceiling(seconds * ticksPerSecond);
    }
}
