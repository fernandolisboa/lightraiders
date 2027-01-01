using System;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// The single damage model: one replicated Shield-over-Health bar carried by
    /// every damageable. Server-authoritative per ADR-0005 - only the server
    /// mutates the bars, through ApplyDamageOnServer; clients read the replicated
    /// SyncVar values. Shield fully depletes before Health, and neither bar
    /// self-regenerates: the Shield rises only through a Shield Cell
    /// (ServerRefillShield) and Health only through healing items (ServerHeal). Death is signalled, not enacted: the owner of
    /// the damageable decides what zero Health means (a target respawns, a Raider
    /// drops a loot bag in #18).
    /// </summary>
    public sealed class Health : NetworkBehaviour
    {
        /// <summary>The Raider's bars; other prefabs may set their own.</summary>
        public const int DefaultMaxShield = 50;
        public const int DefaultMaxHealth = 100;

        [SerializeField]
        private Side _side = Side.Hostile;   // per-prefab; dummy targets are Hostile
        [SerializeField]
        private int _maxShield = DefaultMaxShield;
        [SerializeField]
        private int _maxHealth = DefaultMaxHealth;

        /* First SyncVars in the project. Default settings: server-writable,
         * readable by every observer, so a connected client sees Shield/Health
         * with no explicit RPC. FishNet's required shape is a readonly field
         * initialised with new() (the code generator wires the rest). */
        private readonly SyncVar<int> _shield = new();
        private readonly SyncVar<int> _health = new();
        /// <summary>The size of a Raider's Shield, from what it wears; -1 where the prefab's own stands.</summary>
        private readonly SyncVar<int> _wornMaxShield = new(-1);

        private IDamageFilter _filter;

        public Side Side => _side;
        public int MaxShield => _wornMaxShield.Value >= 0 ? _wornMaxShield.Value : _maxShield;
        public int MaxHealth => _maxHealth;
        public int Shield => _shield.Value;
        public int CurrentHealth => _health.Value;
        public bool IsAlive => _health.Value > 0;

        /// <summary>
        /// Raised on the server the tick Health first reaches zero (never on
        /// clients, never twice - see the dead guard in ApplyDamageOnServer).
        /// </summary>
        public event Action Died;

        /// <summary>
        /// Raised on the server whenever damage lands on a living target (before
        /// <see cref="Died"/> on a killing blow). Hatch channels (#39) cancel on it.
        /// </summary>
        public event Action Damaged;

        /// <summary>Server only: who dealt the latest damage, or null when nobody claimed it.</summary>
        public NetworkObject LastAttacker { get; private set; }
        /// <summary>Server only: the tick of the latest damage, 0 before any.</summary>
        public uint LastDamageTick { get; private set; }

        public override void OnStartServer()
        {
            /* Full bars from the server, the source of truth; the values
             * replicate to clients as the SyncVars' initial state. */
            _shield.Value = MaxShield;
            _health.Value = MaxHealth;
            _filter = GetComponent<IDamageFilter>();
        }

        /// <summary>Server: restores the full Shield of a living target; Health is untouched.</summary>
        public void ServerRefillShield()
        {
            if (IsServerInitialized && IsAlive)
                _shield.Value = MaxShield;
        }

        /// <summary>Server: changes the size of the Shield. What no longer fits is lost; a bigger one does not fill itself.</summary>
        public void ServerSetMaxShield(int maxShield)
        {
            if (!IsServerInitialized)
                return;
            _wornMaxShield.Value = Mathf.Max(0, maxShield);
            _shield.Value = Mathf.Min(_shield.Value, MaxShield);
        }

        /// <summary>Server: gives a living target Health back, never past the maximum; the Shield is untouched.</summary>
        public void ServerHeal(int amount)
        {
            if (IsServerInitialized && IsAlive && amount > 0)
                _health.Value = Mathf.Min(MaxHealth, _health.Value + amount);
        }

        /// <summary>
        /// Applies damage server-side, less whatever an <see cref="IDamageFilter"/> beside this holds back: Shield
        /// absorbs first, any overflow spills into Health, both clamped at zero. A no-op when already dead, so
        /// Died fires exactly once on the transition to zero. <paramref name="from"/> is the direction the hit
        /// came from, as seen from the target.
        /// </summary>
        public void ApplyDamageOnServer(int amount, NetworkObject attacker = null, Vector3 from = default)
        {
            if (!IsServerInitialized || amount <= 0 || _health.Value <= 0)
                return;

            LastAttacker = attacker;
            LastDamageTick = base.TimeManager.Tick;

            int remaining = _filter != null ? _filter.Filter(amount, attacker, from) : amount;
            if (_shield.Value > 0)
            {
                int absorbed = Mathf.Min(_shield.Value, remaining);
                _shield.Value -= absorbed;
                remaining -= absorbed;
            }

            if (remaining > 0)
                _health.Value = Mathf.Max(0, _health.Value - remaining);

            Damaged?.Invoke();

            if (_health.Value == 0)
                Died?.Invoke();
        }
    }
}
