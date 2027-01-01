using FishNet.Managing.Timing;
using FishNet.Object;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// A bag on the ground: what a Raider dropped (#89), or the marker of where one died, which holds nothing until
    /// #91. A bag with items stays until the last one is taken or the raid ends, and an empty one goes away by itself.
    /// Server-simulated only, like Projectile; FishNet's despawn removes it on every view.
    /// </summary>
    [RequireComponent(typeof(LootHolder))]
    public sealed class LootBag : NetworkBehaviour
    {
        // ~60s: long enough for a returning player to find a fallen bag, short enough to keep the graybox arena clear.
        public const float DefaultLifetimeSeconds = 60f;

        private float _lifetimeSeconds = DefaultLifetimeSeconds;
        private uint _despawnAtTick;
        private LootHolder _holder;

        /// <summary>Lifetime-in-ticks for a seconds value; tests use the same conversion.</summary>
        public static uint LifetimeTicks(TimeManager timeManager, float seconds)
            => (uint)Mathf.CeilToInt(seconds * timeManager.TickRate);

        /// <summary>
        /// Overrides how long an empty bag stays, server-side, before the bag is spawned:
        /// the death path leaves the default (~60s); a test passes a short value to
        /// observe the despawn quickly. Must be called prior to ServerManager.Spawn.
        /// </summary>
        public void ServerInitLifetime(float seconds) => _lifetimeSeconds = seconds;

        public override void OnStartServer()
        {
            _holder = GetComponent<LootHolder>();
            _holder.ServerEmptied += OnEmptied;
            _despawnAtTick = base.TimeManager.Tick + LifetimeTicks(base.TimeManager, _lifetimeSeconds);
            base.TimeManager.OnTick += TimeManager_OnTick;
        }

        public override void OnStopServer()
        {
            _holder.ServerEmptied -= OnEmptied;
            if (base.TimeManager != null)
                base.TimeManager.OnTick -= TimeManager_OnTick;
        }

        private void TimeManager_OnTick()
        {
            if (!IsServerInitialized || _holder.HasItems)
                return;

            if (base.TimeManager.Tick >= _despawnAtTick)
                Despawn();
        }

        private void OnEmptied() => Despawn();
    }
}
