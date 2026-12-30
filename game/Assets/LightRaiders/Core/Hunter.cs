using System;
using System.Collections.Generic;

namespace LightRaiders.Core
{
    /// <summary>
    /// One unit's share of its group's hunt: it notices Raiders for everyone, and picks its own target among those
    /// the group remembers. Every rank that hunts can use it.
    /// </summary>
    public sealed class Hunter
    {
        private readonly ChoirGroup _group;
        private readonly Func<PerceivedRaider, bool> _canAttack;
        private readonly uint _memoryTicks;

        public Hunter(ChoirGroup group, int ticksPerSecond, Func<PerceivedRaider, bool> canAttack)
        {
            _group = group;
            _canAttack = canAttack;
            _memoryTicks = Ticks.FromSeconds(ChoirTuning.MemorySeconds, ticksPerSecond);
        }

        /// <summary>Call every tick: a shot or a hit is perceived only once.</summary>
        public void Notice(uint tick, IReadOnlyList<PerceivedRaider> raiders)
        {
            for (int i = 0; i < raiders.Count; i++)
            {
                if (IsNoticeable(raiders[i]))
                    _group.Notice(raiders[i].Id, tick);
            }
        }

        /// <summary>
        /// Picks a Raider who can be attacked right now if there is one, then the one with the fewest other hunters,
        /// then the nearest.
        /// </summary>
        public bool TryPickTarget(uint tick, IReadOnlyList<PerceivedRaider> raiders, out PerceivedRaider target, out bool canAttack)
        {
            target = default;
            canAttack = false;
            int hunters = 0;
            bool found = false;

            for (int i = 0; i < raiders.Count; i++)
            {
                PerceivedRaider raider = raiders[i];
                if (!_group.Remembers(raider.Id, tick, _memoryTicks))
                    continue;

                bool attackable = _canAttack(raider);
                int others = _group.CountOthersHunting(raider.Id, this);
                bool isBetter = !found
                    || (attackable != canAttack ? attackable
                        : others != hunters ? others < hunters
                        : raider.SqrDistance < target.SqrDistance);
                if (!isBetter)
                    continue;

                target = raider;
                canAttack = attackable;
                hunters = others;
                found = true;
            }

            if (found)
                _group.SetTarget(this, target.Id);
            else
                _group.ClearTarget(this);
            return found;
        }

        /// <summary>Call when the unit is gone, so that the group stops counting it.</summary>
        public void Leave() => _group.ClearTarget(this);

        private static bool IsNoticeable(PerceivedRaider raider) =>
            raider.HasHurtUnit
            || (raider.InLineOfSight && raider.IsWithin(ChoirTuning.SightMeters))
            || (raider.HasFired && raider.IsWithin(ChoirTuning.HearingMeters));
    }
}
