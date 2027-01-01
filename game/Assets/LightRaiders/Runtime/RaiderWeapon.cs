using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// The guns a Raider wears (#88, #94), on the server only (ADR-0005). RaiderMovement's Replicate passes the intent
    /// in on the server branch, so firing, reloading and swapping are never predicted. <see cref="WeaponHandling"/> decides;
    /// this spends the shots, rolls the spread and spawns the Projectiles along the authoritative facing.
    /// </summary>
    [RequireComponent(typeof(RaiderInventory))]
    public sealed class RaiderWeapon : NetworkBehaviour
    {
        // Clears the CharacterController (radius 0.5) AND the AimIndicator tip (local z 0.9+0.4=1.3), so the bolt visibly emerges past the indicator.
        public const float MuzzleForwardOffset = 1.4f;
        /* Back of the Raider's own body to the muzzle. Raiders can stand inside a Choir unit, and a sweep that
         * began at the muzzle, or within the unit's collider, would miss it. */
        private const float UnsweptDistance = MuzzleForwardOffset + 0.5f;
        // Matches the CC center / Visual capsule center / AimIndicator height: shots leave at chest height and fly flat at y=1 over flat ground.
        public const float MuzzleHeight = 1f;

        [SerializeField]
        private NetworkObject _projectilePrefab;   // wired by RaiderPrefabGenerator; generation-time fail-fast is the null contract (same as _actions)

        /* What a Raider carries is for its owner alone, and so is this. */
        private readonly SyncVar<byte> _slot = new(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<bool> _isReloading = new(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<uint> _reloadStartTick = new(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<uint> _reloadEndTick = new(new SyncTypeSettings(ReadPermission.OwnerOnly));

        /// <summary>Server only.</summary>
        private WeaponHandling _handling;
        private System.Random _spread;
        private RaiderInventory _inventory;
        private RaiderItemUse _itemUse;
        /* A held control reloads or swaps once; it must be released first. */
        private bool _reloadLatched;
        private bool _swapLatched;

        /// <summary>The gun in hand, on the server and the owner; empty without one.</summary>
        public ItemStack InHand => _slot.Value < _inventory.Slots.Count ? _inventory.Slots[_slot.Value] : default;

        /// <summary>On the server and the owner.</summary>
        public bool IsReloading => _isReloading.Value;

        /// <summary>0..1 by this peer's view of the server tick; 0 when idle.</summary>
        public float ReloadProgress => IsReloading && base.TimeManager != null
            ? TickProgress.Of(base.TimeManager.Tick, _reloadStartTick.Value, _reloadEndTick.Value)
            : 0f;

        /// <summary>0..1, how hot the gun in hand is by this peer's view of the server tick.</summary>
        public float Heat => TryGetHot(out WeaponDefinition weapon)
            ? weapon.HeatAt(InHand.Heat, base.TimeManager.Tick, base.TimeManager.TickRate)
            : 0f;

        /// <summary>Whether the gun in hand is locked until it is cold, by this peer's view of the server tick.</summary>
        public bool IsOverheated => TryGetHot(out WeaponDefinition weapon)
            && weapon.IsOverheated(InHand.Heat, base.TimeManager.Tick, base.TimeManager.TickRate);

        private bool TryGetHot(out WeaponDefinition weapon) =>
            WeaponCatalog.TryGet(InHand.Id, out weapon) && weapon.Overheats && base.TimeManager != null;

        /// <summary>Server only: the tick of the latest shot, 0 before any. The Choir hears it.</summary>
        public uint LastShotTick { get; private set; }

        private void Awake()
        {
            _inventory = GetComponent<RaiderInventory>();
            _itemUse = GetComponent<RaiderItemUse>();
        }

        /* PostTick, as in RaiderItemUse: a swap or an item used in the final tick still cancels the reload. */
        public override void OnStartServer()
        {
            _handling = new WeaponHandling(base.TimeManager.TickRate);
            _spread = new System.Random();
            _reloadLatched = false;
            _swapLatched = false;
            Publish();
            base.TimeManager.OnPostTick += ServerTick;
        }

        public override void OnStopServer()
        {
            if (base.TimeManager != null)
                base.TimeManager.OnPostTick -= ServerTick;
        }

        /// <summary>
        /// Server: the level-state weapon controls for one tick of real input, after that tick's item use. Using an
        /// item takes both hands, so it ends a reload.
        /// </summary>
        internal void ServerHandleWeaponIntent(bool reload, bool swap)
        {
            if (!IsServerInitialized)
                return;

            if (_itemUse != null && _itemUse.IsUsing)
            {
                _handling.CancelReload();
            }
            else
            {
                if (swap && !_swapLatched)
                    _handling.Swap(_inventory.Slots);
                if (reload && !_reloadLatched)
                    _handling.BeginReload(_inventory.Slots, base.TimeManager.Tick);
            }

            _reloadLatched = reload;
            _swapLatched = swap;
            Publish();
        }

        /// <summary>
        /// Called by RaiderMovement's Replicate on the server branch - the single
        /// intent pipe. Level semantics: firePressed is true on every tick the control
        /// is held; the gun in hand owns the fire rate (held button = autofire).
        /// </summary>
        internal void TryFireOnServer(bool firePressed)
        {
            if (!IsServerInitialized || !firePressed)
                return;

            // Hands are busy while an item is in use (#53).
            if (_itemUse != null && _itemUse.IsUsing)
                return;

            uint tick = base.TimeManager.Tick;
            if (!_handling.TryFire(_inventory.Slots, tick, out WeaponDefinition weapon))
                return;
            _inventory.ServerSpendShot(_handling.Slot);
            LastShotTick = tick;

            for (int pellet = 0; pellet < weapon.Pellets; pellet++)
                SpawnPellet(weapon, Quaternion.Euler(0f, weapon.PelletDegrees(pellet, _spread), 0f) * transform.rotation);
        }

        private void SpawnPellet(WeaponDefinition weapon, Quaternion rotation)
        {
            // Every pellet comes from the middle of the Raider, so the unswept part of its path stays inside their body.
            Vector3 origin = transform.position
                + rotation * Vector3.forward * MuzzleForwardOffset
                + Vector3.up * MuzzleHeight;

            /* Canonical FishNet instantiate-then-spawn (PlayerSpawner pattern).
             * asServer: true - the server is creating it. No owner connection:
             * the projectile is server-owned; no client has authority and no
             * RPCs exist on it. */
            NetworkObject nob = base.NetworkManager.GetPooledInstantiated(_projectilePrefab, origin, rotation, true);

            // The spawn message carries the scale, so every client sees it.
            nob.transform.localScale = ShotScale(weapon.Id);

            /* Stamp the shot BEFORE spawning so hit detection has its side/damage
             * from the first tick: on the Raider side, so it damages hostile-side
             * targets only - never the shooter, never other Raiders. */
            nob.GetComponent<Projectile>().ServerInitCombat(
                Side.Raider, weapon.Damage, UnsweptDistance, NetworkObject, weapon.RangeMeters, weapon.BurstMeters);
            // The shot lives in the shooter's Layer (ADR-0008): only that Layer observes it.
            LayerMember.StampBeforeSpawn(nob, LayerMember.ServerLayerOf(this));
            base.ServerManager.Spawn(nob);
        }

        /// <summary>Until Phase 6 gives each gun its own shot: a big bolt, and a beam of bars that touch end to end.</summary>
        private static Vector3 ShotScale(ItemId gun)
        {
            switch (gun)
            {
                case ItemId.BoltCaster: return Vector3.one * 2.5f;
                case ItemId.BeamProjector: return new Vector3(0.6f, 0.6f, 4f);
                default: return Vector3.one;
            }
        }

        private void ServerTick()
        {
            // An extraction earlier in the same PostTick has already despawned this Raider.
            if (!IsServerInitialized)
                return;

            if (_handling.Advance(_inventory.Slots, base.TimeManager.Tick))
                _inventory.ServerReload(_handling.Slot);
            Publish();
        }

        private void Publish()
        {
            _slot.Value = (byte)_handling.Slot;
            _isReloading.Value = _handling.IsReloading;
            _reloadStartTick.Value = _handling.ReloadStartTick;
            _reloadEndTick.Value = _handling.ReloadEndTick;
        }
    }
}
