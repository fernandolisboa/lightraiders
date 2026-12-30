using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// The Choir's heavy (#61): slow and plated, it charges a beam that everyone can see coming and sweeps it after
    /// its target. <see cref="DominionBrain"/> decides for it. Its plates hold most of a shot back, and whoever fired
    /// is shown whether they struck plate or a weak point.
    /// </summary>
    public sealed class Dominion : ChoirHunter, IDamageFilter
    {
        private const float MinGlowScale = 0.3f;
        private const float MaxGlowScale = 1.4f;
        private const float BeamThickness = 0.3f;
        /* Where a spark sits on the side the shot came from. Above the body, so that the camera sees it from
         * any side. */
        private const float SparkMeters = 1.2f;
        private const float SparkHeight = 2.4f;
        private const float SparkSeconds = 0.2f;

        [SerializeField]
        private Transform _chargeGlow;
        [SerializeField]
        private Transform _beam;
        [SerializeField]
        private Transform _plateSpark;
        [SerializeField]
        private Transform _weakPointSpark;

        private readonly SyncVar<DominionState> _state = new();

        private readonly List<NetworkObject> _inLayer = new List<NetworkObject>();
        private DominionBrain _brain;
        private float _sparkEndTime;

        public DominionState State => _state.Value;
        /// <summary>Whether this peer is drawing the charge.</summary>
        public bool IsGlowing => _chargeGlow.gameObject.activeSelf;
        /// <summary>How long a beam this peer is drawing, 0 when none.</summary>
        public float DrawnBeamMeters => _beam.gameObject.activeSelf ? _beam.localScale.z : 0f;
        /// <summary>Whether this peer is showing its own shot bouncing off plate.</summary>
        public bool IsShowingPlateHit => _plateSpark.gameObject.activeSelf;
        /// <summary>Whether this peer is showing its own shot striking a weak point.</summary>
        public bool IsShowingWeakPointHit => _weakPointSpark.gameObject.activeSelf;

        protected override NavMeshWalker CreateWalker(float tickSeconds) => new NavMeshWalker(transform,
            DominionTuning.SpeedMetersPerSecond * tickSeconds, DominionTuning.TurnDegreesPerSecond * tickSeconds);

        protected override void Begin(int ticksPerSecond, ChoirGroup group)
        {
            _brain = new DominionBrain(ticksPerSecond, group);
            PublishState();
        }

        protected override void End() => _brain?.Leave();

        int IDamageFilter.Filter(int amount, NetworkObject attacker, Vector3 from)
        {
            // Damage from nowhere has no side of the armor to meet.
            if (from == Vector3.zero)
                return amount;

            Vector3 facing = transform.forward;
            HitKind kind = DominionArmor.Strike(facing.x, facing.z, from.x, from.z, State != DominionState.Ready);
            if (attacker != null && attacker.Owner.IsActive)
                TargetShowHit(attacker.Owner, kind, from);
            return DominionArmor.Damage(amount, kind);
        }

        [TargetRpc]
        private void TargetShowHit(NetworkConnection shooter, HitKind kind, Vector3 from)
        {
            Transform spark = kind == HitKind.WeakPoint ? _weakPointSpark : _plateSpark;
            HideSparks();
            spark.position = transform.position + Vector3.up * SparkHeight + from.normalized * SparkMeters;
            spark.gameObject.SetActive(true);
            _sparkEndTime = Time.time + SparkSeconds;
        }

        private void HideSparks()
        {
            _plateSpark.gameObject.SetActive(false);
            _weakPointSpark.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (Time.time >= _sparkEndTime)
                HideSparks();
            DrawCharge();
            DrawBeam();
        }

        private void DrawCharge()
        {
            bool charging = IsSpawned && State == DominionState.Charging;
            uint chargeTicks = charging ? DominionBrain.ChargeTicks(base.TimeManager.TickRate) : 0;
            WindUpGlow.Draw(_chargeGlow, charging, charging ? base.TimeManager.Tick : 0, StateStartTick, chargeTicks, MinGlowScale, MaxGlowScale);
        }

        private void DrawBeam()
        {
            bool firing = IsSpawned && State == DominionState.Firing;
            _beam.gameObject.SetActive(firing);
            if (!firing)
                return;

            // Every peer has the same walls, so each finds for itself where the beam ends.
            float length = BeamLength();
            _beam.localPosition = new Vector3(0f, ChoirSenses.EyeHeight, length * 0.5f);
            _beam.localScale = new Vector3(DominionTuning.BeamHalfWidthMeters * 2f, BeamThickness, length);
        }

        /// <summary>How far the beam gets before cover ends it.</summary>
        private float BeamLength()
            => ChoirSenses.CoverDistance(transform.position, transform.forward, DominionTuning.BeamLengthMeters);

        protected override void Act(uint tick, IReadOnlyList<PerceivedRaider> raiders)
        {
            Vector3 facing = transform.forward;
            DominionAction action = _brain.Next(tick, facing.x, facing.z, raiders);
            Vector3 toTarget = new Vector3(action.TargetX, 0f, action.TargetZ);
            switch (action.Kind)
            {
                case DominionActionKind.Patrol:
                    Unit.PatrolStep(Walker);
                    break;
                case DominionActionKind.Approach:
                    Walker.StepToward(transform.position + toTarget);
                    break;
                case DominionActionKind.Turn:
                case DominionActionKind.BeginCharge:
                    Walker.Face(toTarget);
                    break;
                case DominionActionKind.Pulse:
                    Walker.Face(toTarget);
                    StrikeBeam();
                    break;
                case DominionActionKind.Follow:
                    Unit.Follow(Walker, transform.position + toTarget);
                    break;
                case DominionActionKind.Retreat:
                    Unit.Retreat(Walker, _brain.Refuges);
                    break;
            }

            PublishState();
        }

        private void PublishState()
        {
            _state.Value = _brain.State;
            PublishStateStart(_brain.StateStartTick);
        }

        /// <summary>Damages every Raider the beam reaches, not only the one it follows.</summary>
        private void StrikeBeam()
        {
            Vector3 position = transform.position;
            Vector3 facing = transform.forward;
            float length = BeamLength();
            ChoirSenses.RaidersInLayerOf(this, _inLayer);
            foreach (NetworkObject raider in _inLayer)
            {
                Vector3 offset = raider.transform.position - position;
                if (DominionBeam.Covers(facing.x, facing.z, offset.x, offset.z, length)
                    && ChoirSenses.HasLineOfSight(position, raider.transform.position))
                    raider.GetComponent<Health>().ApplyDamageOnServer(DominionTuning.BeamDamage, NetworkObject, -offset);
            }
        }
    }
}
