using FishNet.Object;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// A bag on the ground: what a Raider dropped (#89) or had when they died (#91). It stays until the last item is
    /// taken or the raid ends. Server-simulated only, like Projectile; FishNet's despawn removes it on every view.
    /// </summary>
    [RequireComponent(typeof(LootHolder))]
    public sealed class LootBag : NetworkBehaviour
    {
        private LootHolder _holder;

        public override void OnStartServer()
        {
            _holder = GetComponent<LootHolder>();
            base.TimeManager.OnTick += TimeManager_OnTick;
        }

        public override void OnStopServer()
        {
            if (base.TimeManager != null)
                base.TimeManager.OnTick -= TimeManager_OnTick;
        }

        private void TimeManager_OnTick()
        {
            if (IsServerInitialized && !_holder.HasItems)
                Despawn();
        }
    }
}
