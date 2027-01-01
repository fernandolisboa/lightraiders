namespace LightRaiders.Core
{
    /// <summary>
    /// One index for every slot of an inventory, the same over the network and in a save. Carried slots come last, so
    /// that a bigger backpack moves no index.
    /// </summary>
    public static class InventorySlots
    {
        public const int FirstWeapon = 0;
        public const int WeaponCount = 2;
        public const int Shield = 2;
        public const int Backpack = 3;
        public const int Relic = 4;
        public const int FirstSafePocket = 5;
        public const int SafePocketSize = 2;
        public const int FirstCarried = 7;
        /// <summary>Carried slots without a backpack.</summary>
        public const int BaseCarried = 6;
        /// <summary>Carried slots with the biggest backpack.</summary>
        public const int MaxCarried = 18;
        public const int Count = FirstCarried + MaxCarried;

        public static WornKind WornAt(int slot)
        {
            switch (slot)
            {
                case FirstWeapon:
                case FirstWeapon + 1: return WornKind.Weapon;
                case Shield: return WornKind.Shield;
                case Backpack: return WornKind.Backpack;
                case Relic: return WornKind.Relic;
                default: return WornKind.None;
            }
        }

        public static bool IsSafePocket(int slot) => slot >= FirstSafePocket && slot < FirstSafePocket + SafePocketSize;
    }
}
