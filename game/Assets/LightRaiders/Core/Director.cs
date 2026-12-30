using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRaiders.Core
{
    /// <summary>A place on the map where a group of the Choir may manifest.</summary>
    public readonly struct ManifestSite
    {
        public readonly int Layer;
        public readonly LayerKind Kind;
        public readonly float X;
        public readonly float Z;

        public ManifestSite(int layer, LayerKind kind, float x, float z)
        {
            Layer = layer;
            Kind = kind;
            X = x;
            Z = z;
        }
    }

    /// <summary>Where a Raider in play stands.</summary>
    public readonly struct RaiderPosition
    {
        public readonly int Layer;
        public readonly float X;
        public readonly float Z;

        public RaiderPosition(int layer, float x, float z)
        {
            Layer = layer;
            X = x;
            Z = z;
        }
    }

    /// <summary>A group of one rank that manifests now, placed by <see cref="GroupFormation"/>.</summary>
    public readonly struct Manifestation
    {
        public readonly ChoirRank Rank;
        public readonly int Count;
        /// <summary>The index of its site.</summary>
        public readonly int Site;
        /// <summary>Whether it heads for the Raiders instead of patrolling.</summary>
        public readonly bool SeeksRaiders;

        public Manifestation(ChoirRank rank, int count, int site, bool seeksRaiders)
        {
            Rank = rank;
            Count = count;
            Site = site;
            SeeksRaiders = seeksRaiders;
        }
    }

    /// <summary>
    /// Spends the live budget of one raid, a group at a time. It chooses the next group before it can afford it and
    /// saves up: buying whatever is affordable would only ever buy the cheapest rank. The points of a unit that
    /// died stay spent for a while, so that a kill buys a pause. A Throne is outside the budget: one is alive at a
    /// time, and a kill buys a longer pause.
    /// </summary>
    public sealed class Director
    {
        private static readonly ChoirRank[] Ranks = (ChoirRank[])Enum.GetValues(typeof(ChoirRank));

        private readonly Random _random;
        private readonly uint _replacementTicks;
        private readonly uint _throneReturnTicks;
        private readonly uint _periodTicks;
        private readonly IReadOnlyCollection<ChoirRank> _availableRanks;
        private readonly IReadOnlyList<ManifestSite> _sites;
        private readonly Queue<(uint BackAtTick, int Points)> _withheld = new Queue<(uint, int)>();
        private (ChoirRank Rank, int Count)? _next;
        private uint _nextGroupTick;
        private uint _nextThroneTick;

        /// <param name="availableRanks">Those the caller can spawn. The others are skipped.</param>
        public Director(int ticksPerSecond, Random random, IReadOnlyCollection<ChoirRank> availableRanks, IReadOnlyList<ManifestSite> sites)
        {
            _random = random;
            _replacementTicks = Ticks.FromSeconds(ChoirTuning.ReplacementSeconds, ticksPerSecond);
            _throneReturnTicks = Ticks.FromSeconds(ThroneTuning.ReturnSeconds, ticksPerSecond);
            _periodTicks = Ticks.FromSeconds(ChoirTuning.GroupPeriodSeconds, ticksPerSecond);
            _availableRanks = availableRanks;
            _sites = sites;
        }

        public static uint ManifestTicks(int ticksPerSecond) => Ticks.FromSeconds(ChoirTuning.ManifestSeconds, ticksPerSecond);

        /// <summary>Whether enough time has passed since the last group. Until then there is no need to ask.</summary>
        public bool IsDue(uint tick) => tick >= _nextGroupTick;

        public void UnitDied(ChoirRank rank, uint tick)
        {
            if (rank == ChoirRank.Throne)
                _nextThroneTick = tick + _throneReturnTicks;
            else
                _withheld.Enqueue((tick + _replacementTicks, ChoirTuning.Cost(rank)));
        }

        /// <param name="raiders">Raiders in play or waiting to respawn: the size of the budget.</param>
        /// <param name="liveUnits">Every unit alive. They may already cost more than the budget.</param>
        /// <param name="inPlay">The Raiders in play. Nothing manifests while there are none.</param>
        public bool TryManifest(uint tick, float escalation, int raiders, IReadOnlyCollection<ChoirRank> liveUnits,
            IReadOnlyList<RaiderPosition> inPlay, out Manifestation manifestation)
        {
            manifestation = default;
            while (_withheld.Count > 0 && _withheld.Peek().BackAtTick <= tick)
                _withheld.Dequeue();
            if (inPlay.Count == 0 || !IsDue(tick))
                return false;

            bool isThrone = tick >= _nextThroneTick && CanAppear(ChoirRank.Throne, escalation) && !liveUnits.Contains(ChoirRank.Throne);
            _next ??= PickGroup(escalation);
            (ChoirRank Rank, int Count)? group = isThrone ? (ChoirRank.Throne, 1) : _next;
            if (group == null)
                return false;

            (ChoirRank rank, int count) = group.Value;
            if (liveUnits.Count + count > ChoirTuning.UnitCap)
                return false;
            int spent = liveUnits.Sum(ChoirTuning.Cost) + _withheld.Sum(withheld => withheld.Points);
            if (!isThrone && spent + ChoirTuning.Cost(rank) * count > LiveBudget.Points(escalation, raiders))
                return false;
            if (!TryPickSite(rank, escalation, inPlay, out int site, out bool seeksRaiders))
                return false;

            _nextGroupTick = tick + _periodTicks;
            manifestation = new Manifestation(rank, count, site, seeksRaiders);
            if (!isThrone)
                _next = null;
            return true;
        }

        private bool CanAppear(ChoirRank rank, float escalation) =>
            escalation >= ChoirTuning.UnlocksAt(rank) && _availableRanks.Contains(rank);

        private (ChoirRank, int)? PickGroup(float escalation)
        {
            // Enum order, so that the same seed picks the same rank however the caller orders its ranks.
            List<ChoirRank> candidates = Ranks.Where(rank => rank != ChoirRank.Throne && CanAppear(rank, escalation)).ToList();
            if (candidates.Count == 0)
                return null;

            ChoirRank picked = candidates[_random.Next(candidates.Count)];
            (int min, int max) = ChoirTuning.GroupSize(picked);
            return (picked, _random.Next(min, max + 1));
        }

        private bool TryPickSite(ChoirRank rank, float escalation, IReadOnlyList<RaiderPosition> inPlay, out int site, out bool seeksRaiders)
        {
            site = -1;
            seeksRaiders = false;
            List<int> open = Enumerable.Range(0, _sites.Count).Where(i => IsOpen(_sites[i], rank, escalation, inPlay)).ToList();
            List<int> candidates = open.Where(i => inPlay.All(raider => !IsOnScreen(_sites[i], raider))).ToList();
            if (candidates.Count == 0)
                candidates = open.Where(i => inPlay.All(raider => !IsTooClose(_sites[i], raider))).ToList();
            if (candidates.Count == 0)
                return false;

            if (_random.NextDouble() < ChoirTuning.SeekingShare(escalation))
            {
                // From another Layer it would have nobody to walk to.
                List<int> withRaiders = candidates.Where(i => inPlay.Any(raider => raider.Layer == _sites[i].Layer)).ToList();
                seeksRaiders = withRaiders.Count > 0;
                if (seeksRaiders)
                    candidates = withRaiders;
            }

            site = candidates[_random.Next(candidates.Count)];
            return true;
        }

        /// <summary>
        /// The Undercroft opens only while a Raider is in it: units that nobody meets would hold on to their share of
        /// the budget for the rest of the raid.
        /// </summary>
        private static bool IsOpen(ManifestSite site, ChoirRank rank, float escalation, IReadOnlyList<RaiderPosition> inPlay)
        {
            switch (site.Kind)
            {
                case LayerKind.Surface: return true;
                case LayerKind.Undercroft:
                    return rank == ChoirRank.Chorister && escalation >= ChoirTuning.ChoristerUndercroftEscalation
                        && inPlay.Any(raider => raider.Layer == site.Layer);
                default: return false;
            }
        }

        private static bool IsOnScreen(ManifestSite site, RaiderPosition raider) =>
            site.Layer == raider.Layer
            && ViewRectangle.MayShow(site.X - raider.X, site.Z - raider.Z, GroupFormation.RadiusMeters);

        private static bool IsTooClose(ManifestSite site, RaiderPosition raider)
        {
            float x = site.X - raider.X;
            float z = site.Z - raider.Z;
            const float clear = ChoirTuning.VisibleManifestMeters + GroupFormation.RadiusMeters;
            return site.Layer == raider.Layer && x * x + z * z < clear * clear;
        }
    }
}
