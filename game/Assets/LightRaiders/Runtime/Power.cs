using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// The Choir's line soldier (#54), stationary for now: a wind-up everyone can see, then one bolt. On the
    /// server it gathers what it perceives, <see cref="PowerBrain"/> decides, and it carries the answer out
    /// (ADR-0005, ADR-0009). Clients draw the wind-up from the replicated state and the tick it began.
    /// </summary>
    [RequireComponent(typeof(Health))]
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
        private Health _health;

        public PowerState State => _state.Value;
        public uint StateStartTick => _stateStartTick.Value;
        /// <summary>Whether this peer is drawing the wind-up.</summary>
        public bool IsGlowing => _windUpGlow.gameObject.activeSelf;

        public override void OnStartServer()
        {
            _brain = new PowerBrain(base.TimeManager.TickRate);
            PublishState();
            _health = GetComponent<Health>();
            _health.Died += OnDied;
            base.TimeManager.OnTick += ServerTick;
        }

        public override void OnStopServer()
        {
            if (_health != null)
                _health.Died -= OnDied;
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
            uint tick = base.TimeManager.Tick;
            uint start = StateStartTick;
            return tick <= start ? 0f : (float)(tick - start) / PowerBrain.WindUpTicks(base.TimeManager.TickRate);
        }

        private void ServerTick()
        {
            // A bolt can despawn this unit earlier in the same tick.
            if (!IsServerInitialized)
                return;

            ChoirSenses.PerceiveRaiders(this, _raiders);
            PowerAction action = _brain.Next(base.TimeManager.Tick, _raiders);
            switch (action.Kind)
            {
                case PowerActionKind.BeginWindUp:
                    Face(new Vector3(action.AimX, 0f, action.AimZ));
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

        private void OnDied() => Despawn();
    }
}
