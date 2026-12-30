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
        /// <summary>The blow lands on <see cref="ChoristerAction.RaiderId"/>.</summary>
        Strike
    }

    public readonly struct ChoristerAction
    {
        public readonly ChoristerActionKind Kind;
        /// <summary>The Raider to approach, face or strike. Zero for the other actions.</summary>
        public readonly int RaiderId;
        /// <summary>That Raider, as an offset from the unit.</summary>
        public readonly float TargetX;
        public readonly float TargetZ;

        public ChoristerAction(ChoristerActionKind kind)
        {
            Kind = kind;
            RaiderId = 0;
            TargetX = 0;
            TargetZ = 0;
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
    /// The blow lands at the end of the wind-up, and only if the Raider it was meant for is still within reach.
    /// </summary>
    public sealed class ChoristerBrain
    {
        private readonly Hunter _hunter;
        private readonly AttackCycle _attack;
        private int _strikeTarget;

        public ChoristerBrain(int ticksPerSecond, ChoirGroup group)
        {
            _hunter = new Hunter(group, ticksPerSecond, CanStartStrike);
            _attack = new AttackCycle(ticksPerSecond, ChoristerTuning.WindUpSeconds, ChoristerTuning.AttackPeriodSeconds);
        }

        public bool IsWindingUp => _attack.IsWindingUp;
        public uint StateStartTick => _attack.StateStartTick;

        public static uint WindUpTicks(int ticksPerSecond) => Ticks.FromSeconds(ChoristerTuning.WindUpSeconds, ticksPerSecond);

        public ChoristerAction Next(uint tick, IReadOnlyList<PerceivedRaider> raiders)
        {
            _hunter.Notice(tick, raiders);

            if (_attack.IsWindingUp)
                return _attack.TryFinish(tick) ? Land(raiders) : default;

            if (!_hunter.TryPickTarget(tick, raiders, out PerceivedRaider target, out bool canStrike))
                return new ChoristerAction(ChoristerActionKind.Patrol);
            if (!canStrike)
                return new ChoristerAction(ChoristerActionKind.Approach, target);
            if (!_attack.TryBegin(tick))
                return default;

            _strikeTarget = target.Id;
            return new ChoristerAction(ChoristerActionKind.BeginWindUp, target);
        }

        /// <summary>Call when the unit is gone.</summary>
        public void Leave() => _hunter.Leave();

        private ChoristerAction Land(IReadOnlyList<PerceivedRaider> raiders)
        {
            for (int i = 0; i < raiders.Count; i++)
            {
                PerceivedRaider raider = raiders[i];
                if (raider.Id == _strikeTarget && raider.InLineOfSight && raider.IsWithin(ChoristerTuning.ReachMeters))
                    return new ChoristerAction(ChoristerActionKind.Strike, raider);
            }

            return default;
        }

        private static bool CanStartStrike(PerceivedRaider raider) =>
            raider.InLineOfSight && raider.IsWithin(ChoristerTuning.StrikeStartMeters);
    }
}
