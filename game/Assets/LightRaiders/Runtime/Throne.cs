using System;
using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>One cast of a Throne. The default value is no cast at all.</summary>
    public struct ThroneCast
    {
        public uint StartTick;
        /// <summary>The middle of each circle on the floor, null when there is no cast.</summary>
        public Vector3[] Circles;
    }

    /// <summary>
    /// The Choir's elite (#63), which ends raids: it hunts Raiders across Layers and strikes the ground under each one
    /// nearby, cover or not. On the server it gathers what it perceives, <see cref="ThroneBrain"/> decides, and it
    /// carries the answer out (ADR-0005, ADR-0009). Clients draw the circles from the replicated cast: the edge at
    /// once, and a light that fills it until it lands.
    /// </summary>
    [RequireComponent(typeof(ChoirUnit))]
    public sealed class Throne : NetworkBehaviour
    {
        /* Just above the floor, the fill over the edge. */
        private const float EdgeHeight = 0.03f;
        private const float FillHeight = 0.06f;

        [SerializeField]
        private Transform _circleEdge;
        [SerializeField]
        private Transform _circleFill;

        /* One value, so that a client never draws old circles with a new start. */
        private readonly SyncVar<ThroneCast> _cast = new();

        private readonly List<PerceivedRaider> _raiders = new List<PerceivedRaider>();
        private readonly List<NetworkObject> _inLayer = new List<NetworkObject>();
        private readonly List<Transform> _edges = new List<Transform>();
        private readonly List<Transform> _fills = new List<Transform>();
        private ThroneBrain _brain;
        private ChoirUnit _unit;
        private NavMeshWalker _walker;

        /// <summary>The circles about to land.</summary>
        public IReadOnlyList<Vector3> Circles => _cast.Value.Circles ?? Array.Empty<Vector3>();
        /// <summary>How many circles this peer is drawing.</summary>
        public int DrawnCircles => _edges.Count(edge => edge.gameObject.activeSelf);

        public override void OnStartServer()
        {
            _unit = GetComponent<ChoirUnit>();
            _brain = new ThroneBrain(base.TimeManager.TickRate, _unit.Group);
            _walker = new NavMeshWalker(transform, ThroneTuning.SpeedMetersPerSecond * (float)base.TimeManager.TickDelta);
            _cast.Value = default;
            base.TimeManager.OnTick += ServerTick;
        }

        public override void OnStopServer()
        {
            _brain?.Leave();
            if (base.TimeManager != null)
                base.TimeManager.OnTick -= ServerTick;
        }

        private void Update()
        {
            IReadOnlyList<Vector3> circles = IsSpawned ? Circles : Array.Empty<Vector3>();
            float progress = 0f;
            if (circles.Count > 0)
            {
                uint start = _cast.Value.StartTick;
                progress = TickProgress.Of(base.TimeManager.Tick, start, start + ThroneBrain.WindUpTicks(base.TimeManager.TickRate));
            }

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

        private void ServerTick()
        {
            // A shot can despawn this unit earlier in the same tick.
            if (!IsServerInitialized || _unit.IsManifesting)
                return;

            ChoirSenses.PerceiveRaiders(_unit, _raiders);
            ThroneAction action = _brain.Next(base.TimeManager.Tick, _raiders);
            Vector3 target = transform.position + new Vector3(action.TargetX, 0f, action.TargetZ);
            switch (action.Kind)
            {
                case ThroneActionKind.Patrol:
                    _unit.PatrolStep(_walker);
                    break;
                case ThroneActionKind.Approach:
                    _walker.StepToward(target);
                    break;
                case ThroneActionKind.BeginCast:
                    BeginCast();
                    break;
                case ThroneActionKind.Strike:
                    Strike();
                    break;
                case ThroneActionKind.Follow:
                    _unit.Follow(_walker, target);
                    break;
                case ThroneActionKind.Retreat:
                    _unit.Retreat(_walker, _brain.Refuges);
                    break;
            }
        }

        private void BeginCast()
        {
            Vector3 position = transform.position;
            _cast.Value = new ThroneCast
            {
                StartTick = base.TimeManager.Tick,
                Circles = _brain.CastAt.Select(raider => position + new Vector3(raider.X, 0f, raider.Z)).ToArray()
            };
        }

        /// <summary>Damages every Raider in a circle, once, whoever it was cast at.</summary>
        private void Strike()
        {
            IReadOnlyList<Vector3> circles = Circles;
            _cast.Value = default;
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
