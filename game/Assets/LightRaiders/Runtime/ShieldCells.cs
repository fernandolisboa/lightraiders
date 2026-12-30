using FishNet.Managing.Timing;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Shield Cell placeholder (#53): every Raider inserts with four, held as a
    /// server-written, replicated count like <see cref="HatchKeys"/>. One press
    /// starts a use that refills the Shield, never Health, and consumes the cell
    /// only on completion. Damage does not cancel it; death and extraction despawn
    /// the Raider and so end it unconsumed. The real item arrives with the Phase 4
    /// inventory.
    /// Nothing here is predicted: RaiderMovement forwards the intent on the server
    /// branch only, so a client's replays can never start a use.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class ShieldCells : NetworkBehaviour
    {
        public const int StartingCells = 4;
        public const float UseSeconds = 1.5f;

        private readonly SyncVar<int> _count = new();
        private readonly SyncVar<uint> _useStartTick = new();
        /// <summary>0 while no use is running.</summary>
        private readonly SyncVar<uint> _useEndTick = new();

        private Health _health;
        /* A held control starts at most one use; it must be released first. */
        private bool _latched;

        public int Count => _count.Value;
        public bool IsUsing => _useEndTick.Value != 0;

        /// <summary>0..1 by this peer's view of the server tick; 0 when idle.</summary>
        public float UseProgress => IsUsing && base.TimeManager != null
            ? TickProgress.Of(base.TimeManager.Tick, _useStartTick.Value, _useEndTick.Value)
            : 0f;

        /// <summary>Single source of truth for the use time in ticks; tests use the same conversion.</summary>
        public static uint UseTicks(TimeManager timeManager)
            => (uint)Mathf.CeilToInt(UseSeconds * timeManager.TickRate);

        /* PostTick, as in Hatch: every hit of the final tick lands first, so a
         * lethal one consumes nothing and a survivable one is refilled over. */
        public override void OnStartServer()
        {
            _health = GetComponent<Health>();
            _count.Value = StartingCells;
            _useEndTick.Value = 0;
            _latched = false;
            base.TimeManager.OnPostTick += ServerTick;
        }

        public override void OnStopServer()
        {
            if (base.TimeManager != null)
                base.TimeManager.OnPostTick -= ServerTick;
        }

        /// <summary>Server: the level-state use control for one tick of real input.</summary>
        internal void ServerHandleUseIntent(bool pressed)
        {
            if (!IsServerInitialized)
                return;
            if (pressed && !_latched)
                ServerTryStartUse();
            _latched = pressed;
        }

        /// <summary>Server, tests and future pickups: sets the count directly.</summary>
        public void ServerSetCount(int count)
        {
            if (IsServerInitialized)
                _count.Value = Mathf.Max(0, count);
        }

        private void ServerTryStartUse()
        {
            if (IsUsing || _count.Value <= 0 || !_health.IsAlive || _health.Shield >= _health.MaxShield)
                return;

            _useStartTick.Value = base.TimeManager.Tick;
            _useEndTick.Value = _useStartTick.Value + UseTicks(base.TimeManager);
        }

        private void ServerTick()
        {
            if (!IsUsing || base.TimeManager.Tick < _useEndTick.Value)
                return;

            _useEndTick.Value = 0;
            if (!_health.IsAlive || _count.Value <= 0)
                return;

            _count.Value--;
            _health.ServerRefillShield();
        }
    }
}
