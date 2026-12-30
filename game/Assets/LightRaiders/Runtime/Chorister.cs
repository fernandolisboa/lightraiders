using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// The Choir's swarmer (#56): it runs at the Raiders its pack notices and strikes in melee after a wind-up
    /// everyone can see, keeping a little distance from the rest of the pack. On the server it gathers what it
    /// perceives, <see cref="ChoristerBrain"/> decides, and it carries the answer out (ADR-0005, ADR-0009).
    /// </summary>
    [RequireComponent(typeof(ChoirUnit))]
    public sealed class Chorister : NetworkBehaviour
    {
        private const float MinGlowScale = 0.2f;
        private const float MaxGlowScale = 0.6f;

        /* Server and clients share one physics scene in the PlayMode harness, so the query also returns other
         * peers' copies of the pack. */
        private static readonly Collider[] _near = new Collider[64];
        private static readonly List<(float X, float Z)> _neighbors = new List<(float X, float Z)>();

        [SerializeField]
        private Transform _windUpGlow;

        private readonly SyncVar<bool> _windingUp = new();
        private readonly SyncVar<uint> _stateStartTick = new();

        private readonly List<PerceivedRaider> _raiders = new List<PerceivedRaider>();
        private ChoristerBrain _brain;
        private ChoirUnit _unit;
        private NavMeshWalker _walker;

        public bool IsWindingUp => _windingUp.Value;
        public uint StateStartTick => _stateStartTick.Value;
        /// <summary>Whether this peer is drawing the wind-up.</summary>
        public bool IsGlowing => _windUpGlow.gameObject.activeSelf;

        public override void OnStartServer()
        {
            _unit = GetComponent<ChoirUnit>();
            _brain = new ChoristerBrain(base.TimeManager.TickRate, _unit.Group);
            _walker = new NavMeshWalker(transform, ChoristerTuning.SpeedMetersPerSecond * (float)base.TimeManager.TickDelta);
            PublishState();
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
            bool windingUp = IsSpawned && IsWindingUp;
            uint windUpTicks = windingUp ? ChoristerBrain.WindUpTicks(base.TimeManager.TickRate) : 0;
            WindUpGlow.Draw(_windUpGlow, windingUp, windingUp ? base.TimeManager.Tick : 0, StateStartTick, windUpTicks, MinGlowScale, MaxGlowScale);
        }

        private void ServerTick()
        {
            // A blow or a bolt can despawn this unit earlier in the same tick.
            if (!IsServerInitialized || _unit.IsManifesting)
                return;

            ChoirSenses.PerceiveRaiders(_unit, _raiders);
            ChoristerAction action = _brain.Next(base.TimeManager.Tick, _raiders);
            Vector3 toTarget = new Vector3(action.TargetX, 0f, action.TargetZ);
            switch (action.Kind)
            {
                case ChoristerActionKind.Patrol:
                    _unit.PatrolStep(_walker);
                    break;
                case ChoristerActionKind.Approach:
                    _walker.StepToward(transform.position + toTarget);
                    break;
                case ChoristerActionKind.BeginWindUp:
                    if (toTarget != Vector3.zero)
                        transform.rotation = Quaternion.LookRotation(toTarget, Vector3.up);
                    break;
                case ChoristerActionKind.Lunge:
                    _walker.MoveStraight(toTarget * (ChoristerTuning.LungeMetersPerSecond * (float)base.TimeManager.TickDelta));
                    break;
                case ChoristerActionKind.Strike:
                    Strike(action.RaiderId);
                    break;
                case ChoristerActionKind.Follow:
                    _unit.Follow(_walker, transform.position + toTarget);
                    break;
                case ChoristerActionKind.Retreat:
                    _unit.Retreat(_walker, _brain.Refuges);
                    break;
            }

            // A striking Chorister is committed to its blow.
            if (!_brain.IsWindingUp)
                KeepApart();

            PublishState();
        }

        private void PublishState()
        {
            _windingUp.Value = _brain.IsWindingUp;
            _stateStartTick.Value = _brain.StateStartTick;
        }

        private void Strike(int raiderId)
        {
            if (base.ServerManager.Objects.Spawned.TryGetValue(raiderId, out NetworkObject raider))
                raider.GetComponent<Health>().ApplyDamageOnServer(ChoristerTuning.MeleeDamage, base.NetworkObject);
        }

        private void KeepApart()
        {
            Vector3 position = transform.position;
            _neighbors.Clear();
            int count = Physics.OverlapSphereNonAlloc(position, ChoristerTuning.SpacingMeters, _near,
                PhysicsLayers.ChoirMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Chorister other = _near[i].GetComponentInParent<Chorister>();
                if (other == null || other == this || !other.IsServerInitialized || other.NetworkManager != base.NetworkManager)
                    continue;

                Vector3 offset = other.transform.position - position;
                _neighbors.Add((offset.x, offset.z));
            }

            if (_neighbors.Count == 0)
                return;

            (float x, float z) = PackSpacing.Push(base.ObjectId, _neighbors,
                ChoristerTuning.SpreadMetersPerSecond * (float)base.TimeManager.TickDelta);
            if (x != 0f || z != 0f)
                _walker.MoveStraight(new Vector3(x, 0f, z));
        }
    }
}
