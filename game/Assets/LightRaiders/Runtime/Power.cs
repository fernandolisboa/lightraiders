using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// The Choir's line soldier (#54, #55): it patrols, hunts the Raiders its group notices, and casts one bolt at a
    /// time after a wind-up everyone can see. On the server it gathers what it perceives, <see cref="PowerBrain"/>
    /// decides, and it carries the answer out (ADR-0005, ADR-0009). Clients see the replicated transform, and draw
    /// the wind-up from the replicated state and the tick it began.
    /// </summary>
    [RequireComponent(typeof(ChoirUnit))]
    public sealed class Power : NetworkBehaviour
    {
        /* Bolts start at the back of the Power's own body, which they pass through. Raiders can stand inside
         * it, and a sweep that began in front of them, or within their collider, would miss. */
        private const float BoltStartOffset = -0.5f;
        private const float MinGlowScale = 0.25f;
        private const float MaxGlowScale = 0.9f;

        [SerializeField]
        private NetworkObject _projectilePrefab;
        [SerializeField]
        private Transform _windUpGlow;

        private readonly SyncVar<PowerState> _state = new();
        private readonly SyncVar<uint> _stateStartTick = new();

        private readonly List<PerceivedRaider> _raiders = new List<PerceivedRaider>();
        private PowerBrain _brain;
        private ChoirUnit _unit;
        private NavMeshWalker _walker;

        public PowerState State => _state.Value;
        public uint StateStartTick => _stateStartTick.Value;
        /// <summary>Whether this peer is drawing the wind-up.</summary>
        public bool IsGlowing => _windUpGlow.gameObject.activeSelf;

        public override void OnStartServer()
        {
            _unit = GetComponent<ChoirUnit>();
            _brain = new PowerBrain(base.TimeManager.TickRate, _unit.Group);
            _walker = new NavMeshWalker(transform, PowerTuning.SpeedMetersPerSecond * (float)base.TimeManager.TickDelta);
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
            bool windingUp = IsSpawned && State == PowerState.WindingUp;
            _windUpGlow.gameObject.SetActive(windingUp);
            if (windingUp)
                _windUpGlow.localScale = Vector3.one * Mathf.Lerp(MinGlowScale, MaxGlowScale, WindUpProgress());
        }

        private float WindUpProgress()
        {
            uint end = StateStartTick + PowerBrain.WindUpTicks(base.TimeManager.TickRate);
            return TickProgress.Of(base.TimeManager.Tick, StateStartTick, end);
        }

        private void ServerTick()
        {
            // A bolt can despawn this unit earlier in the same tick.
            if (!IsServerInitialized)
                return;

            ChoirSenses.PerceiveRaiders(_unit, _raiders);
            PowerAction action = _brain.Next(base.TimeManager.Tick, _raiders);
            switch (action.Kind)
            {
                case PowerActionKind.Patrol:
                    _unit.PatrolStep(_walker);
                    break;
                case PowerActionKind.Approach:
                    _walker.StepToward(transform.position + new Vector3(action.TargetX, 0f, action.TargetZ));
                    break;
                case PowerActionKind.Follow:
                    _unit.Follow(_walker, transform.position + new Vector3(action.TargetX, 0f, action.TargetZ));
                    break;
                case PowerActionKind.Retreat:
                    _unit.Retreat(_walker, _brain.Refuges);
                    break;
                case PowerActionKind.BeginWindUp:
                    Face(new Vector3(action.TargetX, 0f, action.TargetZ));
                    break;
                case PowerActionKind.CastBolt:
                    CastBolt();
                    break;
            }

            PublishState();
        }

        private void PublishState()
        {
            _state.Value = _brain.State;
            _stateStartTick.Value = _brain.StateStartTick;
        }

        private void Face(Vector3 direction)
        {
            // A Raider at the exact center gives no direction; any facing hits them.
            if (direction != Vector3.zero)
                transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }

        private void CastBolt()
        {
            Vector3 origin = transform.position + transform.forward * BoltStartOffset + Vector3.up * ChoirSenses.EyeHeight;
            NetworkObject bolt = base.NetworkManager.GetPooledInstantiated(_projectilePrefab, origin, transform.rotation, true);
            bolt.GetComponent<Projectile>().ServerInitCombat(Side.Hostile, PowerTuning.BoltDamage);
            LayerMember.StampBeforeSpawn(bolt, LayerMember.ServerLayerOf(this));
            base.ServerManager.Spawn(bolt);
        }
    }
}
