using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Planar intent per ADR-0001: Move.x maps to world X, Move.y to world Z.
    /// FirePressed is level-state: true on every tick the fire control is held;
    /// the gun in hand (RaiderWeapon, on the server) owns the fire rate.
    /// Interact is level-state too; RaiderMovement's interact cooldown owns its rate.
    /// UseShieldCell and Heal are level-state as well; RaiderItemUse latches each until release.
    /// RaiderWeapon does the same with Reload and SwapWeapon.
    /// </summary>
    public struct RaiderIntent
    {
        // Public FIELDS only: FishNet codegen serializes public fields of RPC structs; do not convert to properties.
        public Vector2 Move;
        public Vector3 AimPoint;
        public bool FirePressed;
        /// <summary>Level-state "use" (doors, and later Exfil/Hatch/Waygate): true on every tick the control is held.</summary>
        public bool Interact;
        /// <summary>Level-state Shield Cell use; one use per press, decided by the server.</summary>
        public bool UseShieldCell;
        /// <summary>Level-state healing; one use per press, and the server picks the item.</summary>
        public bool Heal;
        /// <summary>Level-state reload of the gun in hand; one per press, decided by the server.</summary>
        public bool Reload;
        /// <summary>Level-state change to the other gun; one per press, decided by the server.</summary>
        public bool SwapWeapon;
    }
}
