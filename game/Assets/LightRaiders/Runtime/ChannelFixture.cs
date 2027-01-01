using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// A networked, Layer-scoped thing that one Raider at a time holds a channel at: a Hatch (#39) or a loot container
    /// (#90). The server tracks the channel. Leaving the channel radius, changing Layer or taking any damage cancels it.
    /// The channeller and the channel's start and end ticks are SyncVars so the HUD can show progress.
    /// </summary>
    public abstract class ChannelFixture : NetworkBehaviour
    {
        /// <summary>Planar reach for starting a channel (same as doors and gates).</summary>
        public const float UseRadius = 1.5f;
        /// <summary>Planar distance beyond which a running channel cancels: a little slack over UseRadius.</summary>
        public const float ChannelRadius = 2f;
        public const float UseHeightTolerance = 2f;

        private static readonly List<ChannelFixture> _active = new List<ChannelFixture>();

        /// <summary>Object id of the channelling Raider, or -1.</summary>
        private readonly SyncVar<int> _channellerId = new(-1);
        private readonly SyncVar<uint> _channelStartTick = new();
        private readonly SyncVar<uint> _channelEndTick = new();

        /// <summary>Server only.</summary>
        private NetworkObject _channeller;
        private Health _channellerHealth;
        private bool _cancelRequested;

        public bool IsChannelling => _channellerId.Value >= 0;
        public int ChannellerId => _channellerId.Value;

        /// <summary>0..1 by this peer's view of the server tick; 0 when idle.</summary>
        public float ChannelProgress
        {
            get
            {
                if (!IsChannelling || base.TimeManager == null)
                    return 0f;
                return TickProgress.Of(base.TimeManager.Tick, _channelStartTick.Value, _channelEndTick.Value);
            }
        }

        protected abstract float SecondsToChannel { get; }

        /// <summary>Server: whether this Raider, in reach and in this Layer, may start.</summary>
        protected abstract bool ServerAccepts(NetworkObject raider);

        /// <summary>Server: the channel ran to its end.</summary>
        protected abstract void ServerComplete(NetworkObject raider);

        public override void OnStartNetwork()
        {
            if (!_active.Contains(this))
                _active.Add(this);
        }

        public override void OnStopNetwork() => _active.Remove(this);

        /* PostTick, not Tick: every hit of tick T (projectiles resolve in OnTick)
         * has landed before the channel is judged, so a hit on the final tick
         * cancels instead of losing to completion by subscription order. */
        public override void OnStartServer() => base.TimeManager.OnPostTick += ServerTick;

        public override void OnStopServer()
        {
            if (base.TimeManager != null)
                base.TimeManager.OnPostTick -= ServerTick;
            ServerEndChannel();
        }

        /// <summary>
        /// Server: starts a channel for <paramref name="raider"/> if nobody else holds one, the Raider is in reach and
        /// in this Layer, and the fixture accepts it.
        /// </summary>
        public bool ServerTryStartChannel(NetworkObject raider)
        {
            if (!IsServerInitialized || raider == null || IsChannelling)
                return false;
            if (LayerMember.ServerLayerOf(raider) != LayerMember.ServerLayerOf(this))
                return false;
            if (PlanarDistance(raider.transform.position) > UseRadius)
                return false;
            if (!ServerAccepts(raider))
                return false;

            _channeller = raider;
            _channellerHealth = raider.GetComponent<Health>();
            _cancelRequested = false;
            if (_channellerHealth != null)
                _channellerHealth.Damaged += OnChannellerDamaged;

            uint tick = base.TimeManager.Tick;
            _channelStartTick.Value = tick;
            _channelEndTick.Value = tick + (uint)Mathf.CeilToInt(SecondsToChannel * base.TimeManager.TickRate);
            _channellerId.Value = raider.ObjectId;
            return true;
        }

        /* Damage can land mid-tick from a projectile; flag it and resolve in
         * PostTick, where cancel is checked before completion. */
        private void OnChannellerDamaged() => _cancelRequested = true;

        private void ServerTick()
        {
            if (!IsChannelling)
                return;

            NetworkObject raider = _channeller;
            bool gone = raider == null || !raider.IsSpawned;
            if (gone || _cancelRequested
                || LayerMember.ServerLayerOf(raider) != LayerMember.ServerLayerOf(this)
                || PlanarDistance(raider.transform.position) > ChannelRadius)
            {
                ServerEndChannel();
                return;
            }

            if (base.TimeManager.Tick < _channelEndTick.Value)
                return;

            ServerEndChannel();
            ServerComplete(raider);
        }

        /// <summary>Server: leaves no channel running.</summary>
        protected void ServerEndChannel()
        {
            if (_channellerHealth != null)
                _channellerHealth.Damaged -= OnChannellerDamaged;
            _channeller = null;
            _channellerHealth = null;
            _cancelRequested = false;
            if (IsServerInitialized)
                _channellerId.Value = -1;
        }

        private float PlanarDistance(Vector3 position)
        {
            Vector3 offset = transform.position - position;
            if (Mathf.Abs(offset.y) > UseHeightTolerance)
                return float.PositiveInfinity;
            offset.y = 0f;
            return offset.magnitude;
        }

        /// <summary>The nearest fixture of this type within <paramref name="radius"/> belonging to <paramref name="networkManager"/>.</summary>
        public static T FindNearest<T>(Vector3 position, NetworkManager networkManager, float radius) where T : ChannelFixture
        {
            T best = null;
            float bestDistance = radius;
            for (int i = 0; i < _active.Count; i++)
            {
                if (!(_active[i] is T fixture) || fixture == null || fixture.NetworkManager != networkManager)
                    continue;
                float distance = fixture.PlanarDistance(position);
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = fixture;
                }
            }

            return best;
        }
    }
}
