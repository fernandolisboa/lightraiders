using System.Collections.Generic;

namespace LightRaiders.Core
{
    /// <summary>One control heals, so the game picks the item.</summary>
    public static class HealingRules
    {
        /// <summary>
        /// A Bandage while it covers all the missing Health, and otherwise a Medkit; the other of the two when only
        /// that is held. None when nothing is missing or held.
        /// </summary>
        public static ItemId Choose(IReadOnlyList<ItemStack> slots, int missingHealth)
        {
            if (missingHealth <= 0)
                return ItemId.None;

            bool hasBandage = Inventory.CountOf(slots, ItemId.Bandage) > 0;
            bool hasMedkit = Inventory.CountOf(slots, ItemId.Medkit) > 0;
            if (hasBandage && (!hasMedkit || missingHealth <= ItemCatalog.Get(ItemId.Bandage).Heals))
                return ItemId.Bandage;

            return hasMedkit ? ItemId.Medkit : ItemId.None;
        }
    }
}
