using System;
using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// The Choir's elite (#63), which ends raids: it hunts Raiders across Layers and strikes the ground under each one
    /// nearby, cover or not. <see cref="ThroneBrain"/> decides for it. Clients draw the replicated circles: the edge
    /// at once, and a light that fills it until it lands.
    /// </summary>
    public sealed class Throne : ChoirHunter
    {
        /* Just above the floor, the fill over the edge. */
        private const float EdgeHeight = 0.03f;
        private const float FillHeight = 0.06f;

        [SerializeField]
        private Transform _circleEdge;
        [SerializeField]
        private Transform _circleFill;

        /* The middle of each circle on the floor, null between casts. Always a new array: a changed one is not sent. */
        private readonly SyncVar<Vector3[]> _circles = new();

        private readonly List<NetworkObject> _inLayer = new List<NetworkObject>();
        private readonly List<Transform> _edges = new List<Transform>();
        private readonly List<Transform> _fills = new List<Transform>();
        private ThroneBrain _brain;

        /// <summary>The circles about to land.</summary>
        public IReadOnlyList<Vector3> Circles => _circles.Value ?? Array.Empty<Vector3>();
        /// <summary>How many circles this peer is drawing.</summary>
        public int DrawnCircles => _edges.Count(edge => edge.gameObject.activeSelf);

        protected override NavMeshWalker CreateWalker(float tickSeconds) =>
            new NavMeshWalker(transform, ThroneTuning.SpeedMetersPerSecond * tickSeconds);

        protected override void Begin(int ticksPerSecond, ChoirGroup group)
        {
            _brain = new ThroneBrain(ticksPerSecond, group);
            _circles.Value = null;
        }

        protected override void End() => _brain?.Leave();

        private void Update()
        {
            IReadOnlyList<Vector3> circles = IsSpawned ? Circles : Array.Empty<Vector3>();
            float progress = circles.Count == 0
                ? 0f
                : TickProgress.Of(base.TimeManager.Tick, StateStartTick, StateStartTick + ThroneBrain.WindUpTicks(base.TimeManager.TickRate));

            DrawDiscs(_circleEdge, _edges, circles, EdgeHeight, ThroneTuning.CircleRadiusMeters);
            DrawDiscs(_circleFill, _fills, circles, FillHeight, ThroneTuning.CircleRadiusMeters * progress);
        }

        /// <summary>Lays one copy of a flat disc on each circle, and hides those left over from a larger cast.</summary>
        private void DrawDiscs(Transform disc, List<Transform> copies, IReadOnlyList<Vector3> circles, float height, float radius)
        {
            while (copies.Count < circles.Count)
                copies.Add(Instantiate(disc, transform));

            for (int i = 0; i < copies.Count; i++)
            {
                copies[i].gameObject.SetActive(i < circles.Count);
                if (i >= circles.Count)
                    continue;
                copies[i].position = circles[i] + Vector3.up * height;
                copies[i].localScale = new Vector3(radius * 2f, disc.localScale.y, radius * 2f);
            }
        }

        protected override void Act(uint tick, IReadOnlyList<PerceivedRaider> raiders)
        {
            ThroneAction action = _brain.Next(tick, raiders);
            Vector3 target = transform.position + new Vector3(action.TargetX, 0f, action.TargetZ);
            switch (action.Kind)
            {
                case ThroneActionKind.Patrol:
                    Unit.PatrolStep(Walker);
                    break;
                case ThroneActionKind.Approach:
                    Walker.StepToward(target);
                    break;
                case ThroneActionKind.BeginCast:
                    BeginCast(tick);
                    break;
                case ThroneActionKind.Strike:
                    Strike();
                    break;
                case ThroneActionKind.Follow:
                    Unit.Follow(Walker, target);
                    break;
                case ThroneActionKind.Retreat:
                    Unit.Retreat(Walker, _brain.Refuges);
                    break;
            }
        }

        private void BeginCast(uint tick)
        {
            Vector3 position = transform.position;
            _circles.Value = _brain.CastAt.Select(raider => position + new Vector3(raider.X, 0f, raider.Z)).ToArray();
            PublishStateStart(tick);
        }

        /// <summary>Damages every Raider in a circle, once, whoever it was cast at.</summary>
        private void Strike()
        {
            IReadOnlyList<Vector3> circles = Circles;
            _circles.Value = null;
            ChoirSenses.RaidersInLayerOf(this, _inLayer);
            foreach (NetworkObject raider in _inLayer)
            {
                Vector3 position = raider.transform.position;
                if (circles.Any(circle => ThroneBrain.CircleCovers(position.x - circle.x, position.z - circle.z)))
                    raider.GetComponent<Health>().ApplyDamageOnServer(ThroneTuning.CircleDamage, base.NetworkObject);
            }
        }
    }
}
