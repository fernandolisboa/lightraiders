using System.Collections.Generic;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// The Choir's caller (#60): it never attacks. It keeps its distance and sings, and a finished song raises
    /// Escalation and brings reinforcements. Any damage breaks the song. <see cref="HeraldBrain"/> decides for it.
    /// It looks airborne, but walks the NavMesh and its hit volume reaches the floor.
    /// </summary>
    public sealed class Herald : ChoirHunter
    {
        private const float MinGlowScale = 0.5f;
        private const float MaxGlowScale = 2.2f;

        [SerializeField]
        private Transform _songGlow;

        private readonly SyncVar<HeraldState> _state = new();
        private readonly List<Vector3> _threats = new List<Vector3>();
        private HeraldBrain _brain;
        private Health _health;

        public HeraldState State => _state.Value;
        /// <summary>Whether this peer is drawing the song.</summary>
        public bool IsGlowing => _songGlow.gameObject.activeSelf;

        protected override NavMeshWalker CreateWalker(float tickSeconds) =>
            new NavMeshWalker(transform, HeraldTuning.SpeedMetersPerSecond * tickSeconds);

        protected override void Begin(int ticksPerSecond, ChoirGroup group)
        {
            _brain = new HeraldBrain(ticksPerSecond, group);
            _health = GetComponent<Health>();
            // As it lands, so that a hit on the song's last tick still breaks it.
            _health.Damaged += OnDamaged;
            PublishState();
        }

        protected override void End()
        {
            _brain?.Leave();
            if (_health != null)
                _health.Damaged -= OnDamaged;
        }

        private void Update()
        {
            bool singing = IsSpawned && State == HeraldState.Singing;
            uint songTicks = singing ? HeraldBrain.SongTicks(base.TimeManager.TickRate) : 0;
            WindUpGlow.Draw(_songGlow, singing, singing ? base.TimeManager.Tick : 0, StateStartTick, songTicks, MinGlowScale, MaxGlowScale);
        }

        protected override void Act(uint tick, IReadOnlyList<PerceivedRaider> raiders)
        {
            HeraldAction action = _brain.Next(tick, raiders);
            Vector3 toTarget = new Vector3(action.TargetX, 0f, action.TargetZ);
            switch (action.Kind)
            {
                case HeraldActionKind.None:
                    Walker.Face(toTarget);
                    break;
                case HeraldActionKind.Patrol:
                    Unit.PatrolStep(Walker);
                    break;
                case HeraldActionKind.Approach:
                case HeraldActionKind.Reposition:
                    Walker.StepToward(transform.position + toTarget);
                    break;
                case HeraldActionKind.KeepAway:
                    KeepAway();
                    break;
                case HeraldActionKind.Follow:
                    Unit.Follow(Walker, transform.position + toTarget);
                    break;
                case HeraldActionKind.Retreat:
                    Unit.Retreat(Walker, _brain.Refuges);
                    break;
            }

            if (action.FinishesSong)
                Summon();

            PublishState();
        }

        private void KeepAway()
        {
            _threats.Clear();
            foreach (PerceivedRaider threat in _brain.Threats)
                _threats.Add(transform.position + new Vector3(threat.X, 0f, threat.Z));
            Walker.StepAway(_threats, HeraldTuning.KeepMeters);
        }

        /// <summary>The Power first, so that it is the last thing a full map leaves out.</summary>
        private void Summon()
        {
            if (base.NetworkManager.TryGetComponent(out RaidService raid))
                raid.ServerFinishSong();
            if (base.NetworkManager.TryGetComponent(out EscalationDirector director))
            {
                director.ServerReinforce(ChoirRank.Power, HeraldTuning.SongPowers, Unit.SurfacePosition);
                director.ServerReinforce(ChoirRank.Chorister, HeraldTuning.SongChoristers, Unit.SurfacePosition);
            }
        }

        private void OnDamaged()
        {
            _brain.Interrupt(base.TimeManager.Tick);
            PublishState();
        }

        private void PublishState()
        {
            _state.Value = _brain.State;
            PublishStateStart(_brain.StateStartTick);
        }
    }
}
