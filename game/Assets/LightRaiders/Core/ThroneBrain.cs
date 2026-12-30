using System.Collections.Generic;

namespace LightRaiders.Core
{
    public enum ThroneActionKind
    {
        /// <summary>Stand still.</summary>
        None,
        Patrol,
        Approach,
        /// <summary>Put a circle under each Raider in <see cref="ThroneBrain.CastAt"/>, where they stand now.</summary>
        BeginCast,
        /// <summary>Strike everyone in the circles.</summary>
        Strike,
        /// <summary>Walk to the door at the target offset and go through it.</summary>
        Follow,
        /// <summary>Move away from the doors in <see cref="ThroneBrain.Refuges"/>.</summary>
        Retreat
    }

    public readonly struct ThroneAction
    {
        public readonly ThroneActionKind Kind;
        /// <summary>
        /// The Raider to approach, or the door to follow them through, as an offset from the unit. Zero for the other
        /// actions.
        /// </summary>
        public readonly float TargetX;
        public readonly float TargetZ;

        public ThroneAction(ThroneActionKind kind)
        {
            Kind = kind;
            TargetX = 0;
            TargetZ = 0;
        }

        public ThroneAction(ThroneActionKind kind, PerceivedRaider target)
        {
            Kind = kind;
            TargetX = target.X;
            TargetZ = target.Z;
        }
    }

    /// <summary>
    /// Decides what one Throne does each tick. It needs no patrol to find a Raider: it knows where all of them are,
    /// and goes after them through every door it may take. It stands still to cast a circle under each Raider nearby,
    /// cover or not, and a circle stays where it was cast, so a Raider who keeps moving is never in it when it lands.
    /// </summary>
    public sealed class ThroneBrain
    {
        private readonly Hunter _hunter;
        private readonly AttackCycle _attack;
        private readonly List<PerceivedRaider> _castAt = new List<PerceivedRaider>();

        public ThroneBrain(int ticksPerSecond, ChoirGroup group)
        {
            _hunter = new Hunter(group, ticksPerSecond, CanAttack, knowsEveryRaider: true);
            _attack = new AttackCycle(ticksPerSecond, ThroneTuning.WindUpSeconds, ThroneTuning.AttackPeriodSeconds);
        }

        /// <summary>The Raiders under whom the latest <see cref="ThroneActionKind.BeginCast"/> put a circle.</summary>
        public IReadOnlyList<PerceivedRaider> CastAt => _castAt;

        /// <summary>What a <see cref="ThroneActionKind.Retreat"/> moves away from.</summary>
        public IReadOnlyList<PerceivedRaider> Refuges => _hunter.Refuges;

        public static uint WindUpTicks(int ticksPerSecond) => Ticks.FromSeconds(ThroneTuning.WindUpSeconds, ticksPerSecond);

        /// <summary>Whether a Raider is in a circle, given their offset in metres from its center.</summary>
        public static bool CircleCovers(float x, float z) =>
            x * x + z * z <= ThroneTuning.CircleRadiusMeters * ThroneTuning.CircleRadiusMeters;

        public ThroneAction Next(uint tick, IReadOnlyList<PerceivedRaider> raiders)
        {
            _hunter.Notice(tick, raiders);

            if (_attack.IsWindingUp)
                return _attack.TryFinish(tick) ? new ThroneAction(ThroneActionKind.Strike) : default;

            if (!_hunter.TryPickTarget(tick, raiders, out PerceivedRaider target, out bool canAttack))
            {
                if (!_hunter.TryFindRefuges(tick, raiders, out bool isTooClose))
                    return new ThroneAction(ThroneActionKind.Patrol);
                return isTooClose ? new ThroneAction(ThroneActionKind.Retreat) : default;
            }

            if (target.Place == RaiderPlace.BeyondDoor)
                return new ThroneAction(ThroneActionKind.Follow, target);

            if (canAttack && _attack.TryBegin(tick))
            {
                _castAt.Clear();
                for (int i = 0; i < raiders.Count; i++)
                {
                    if (CanAttack(raiders[i]))
                        _castAt.Add(raiders[i]);
                }

                return new ThroneAction(ThroneActionKind.BeginCast);
            }

            return target.IsWithin(ThroneTuning.StandOffMeters) ? default : new ThroneAction(ThroneActionKind.Approach, target);
        }

        /// <summary>Call when the unit is gone.</summary>
        public void Leave() => _hunter.Leave();

        private static bool CanAttack(PerceivedRaider raider) =>
            raider.Place == RaiderPlace.Here && raider.HasUnitOnScreen && raider.IsWithin(ThroneTuning.RangeMeters);
    }
}
