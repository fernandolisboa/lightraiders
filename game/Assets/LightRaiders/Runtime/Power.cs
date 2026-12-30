using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// The Choir's line soldier (#54, #55): it patrols, hunts the Raiders its group notices, and casts one bolt at a
    /// time after a wind-up everyone can see. <see cref="PowerBrain"/> decides for it.
    /// </summary>
    public sealed class Power : ChoirHunter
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

        private PowerBrain _brain;

        public PowerState State => _state.Value;
        /// <summary>Whether this peer is drawing the wind-up.</summary>
        public bool IsGlowing => _windUpGlow.gameObject.activeSelf;

        protected override NavMeshWalker CreateWalker(float tickSeconds) =>
            new NavMeshWalker(transform, PowerTuning.SpeedMetersPerSecond * tickSeconds);

        protected override void Begin(int ticksPerSecond, ChoirGroup group)
        {
            _brain = new PowerBrain(ticksPerSecond, group);
            PublishState();
        }

        protected override void End() => _brain?.Leave();

        private void Update()
        {
            bool windingUp = IsSpawned && State == PowerState.WindingUp;
            uint windUpTicks = windingUp ? PowerBrain.WindUpTicks(base.TimeManager.TickRate) : 0;
            WindUpGlow.Draw(_windUpGlow, windingUp, windingUp ? base.TimeManager.Tick : 0, StateStartTick, windUpTicks, MinGlowScale, MaxGlowScale);
        }

        protected override void Act(uint tick, IReadOnlyList<PerceivedRaider> raiders)
        {
            PowerAction action = _brain.Next(tick, raiders);
            switch (action.Kind)
            {
                case PowerActionKind.Patrol:
                    Unit.PatrolStep(Walker);
                    break;
                case PowerActionKind.Approach:
                    Walker.StepToward(transform.position + new Vector3(action.TargetX, 0f, action.TargetZ));
                    break;
                case PowerActionKind.Follow:
                    Unit.Follow(Walker, transform.position + new Vector3(action.TargetX, 0f, action.TargetZ));
                    break;
                case PowerActionKind.Retreat:
                    Unit.Retreat(Walker, _brain.Refuges);
                    break;
                case PowerActionKind.BeginWindUp:
                    // A Raider at the exact center gives no direction; any facing hits them.
                    Walker.Face(new Vector3(action.TargetX, 0f, action.TargetZ));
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
            PublishStateStart(_brain.StateStartTick);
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
