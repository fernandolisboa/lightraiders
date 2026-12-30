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
        private readonly bool _knowsEveryRaider;
        private readonly List<PerceivedRaider> _refuges = new List<PerceivedRaider>();
        private uint _now;

        /// <param name="knowsEveryRaider">Whether it hunts them all from the start, noticed or not.</param>
        public Hunter(ChoirGroup group, int ticksPerSecond, Func<PerceivedRaider, bool> canAttack, bool knowsEveryRaider = false)
        {
            _group = group;
            _canAttack = canAttack;
            _memoryTicks = Ticks.FromSeconds(ChoirTuning.MemorySeconds, ticksPerSecond);
            _knowsEveryRaider = knowsEveryRaider;
        }

        /// <summary>The doors found by the last <see cref="TryFindRefuges"/>.</summary>
        public IReadOnlyList<PerceivedRaider> Refuges => _refuges;

        /// <summary>
        /// Call every tick: a shot or a hit is perceived only once. A Raider the group knew about when they went
        /// through a door stays known for as long as they are on the other side.
        /// </summary>
        public void Notice(uint tick, IReadOnlyList<PerceivedRaider> raiders)
        {
            _now = tick;
            for (int i = 0; i < raiders.Count; i++)
            {
                PerceivedRaider raider = raiders[i];
                bool isNoticed = _knowsEveryRaider || (raider.Place == RaiderPlace.Here
                    ? IsNoticeable(raider)
                    : _group.Remembers(raider.Id, tick, _memoryTicks));
                if (isNoticed)
                    _group.Notice(raider.Id, tick);
            }
        }

        /// <summary>Whether the group still knows about a Raider, as of the last <see cref="Notice"/>.</summary>
        public bool Knows(int raiderId) => _group.Remembers(raiderId, _now, _memoryTicks);

        /// <summary>
        /// Picks a Raider who can be attacked right now if there is one, then one in this Layer over one behind a
        /// door, then the one with the fewest other hunters, then the nearest. A Raider in refuge is nobody's target.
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
                if (raider.Place == RaiderPlace.InRefuge || !_group.Remembers(raider.Id, tick, _memoryTicks))
                    continue;

                bool isHere = raider.Place == RaiderPlace.Here;
                bool attackable = isHere && _canAttack(raider);
                int others = _group.CountOthersHunting(raider.Id, this);
                bool isBetter = !found
                    || (attackable != canAttack ? attackable
                        : isHere != (target.Place == RaiderPlace.Here) ? isHere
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

        /// <summary>
        /// Collects in <see cref="Refuges"/> the doors behind which Raiders the group knows about are out of its reach.
        /// </summary>
        /// <param name="isTooClose">Whether the unit is within <see cref="ChoirTuning.RefugeMeters"/> of one of them.</param>
        /// <returns>Whether there is any such door.</returns>
        public bool TryFindRefuges(uint tick, IReadOnlyList<PerceivedRaider> raiders, out bool isTooClose)
        {
            _refuges.Clear();
            isTooClose = false;
            for (int i = 0; i < raiders.Count; i++)
            {
                PerceivedRaider raider = raiders[i];
                if (raider.Place != RaiderPlace.InRefuge || !_group.Remembers(raider.Id, tick, _memoryTicks))
                    continue;

                _refuges.Add(raider);
                isTooClose |= raider.IsWithin(ChoirTuning.RefugeMeters);
            }

            return _refuges.Count > 0;
        }

        /// <summary>Call when the unit is gone, so that the group stops counting it.</summary>
        public void Leave() => _group.ClearTarget(this);

        private static bool IsNoticeable(PerceivedRaider raider) =>
            raider.HasHurtUnit
            || (raider.InLineOfSight && raider.IsWithin(ChoirTuning.SightMeters))
            || (raider.HasFired && raider.IsWithin(ChoirTuning.HearingMeters));
    }
}
