using System.Collections.Generic;
using System.Linq;

namespace LightRaiders.Core
{
    /// <summary>
    /// How a raid ended for one player, and what comes home with them. A death that only costs a respawn is not a result.
    /// </summary>
    public sealed class RaidResult
    {
        private RaidResult(int raidId, bool returnsBrought, IEnumerable<ItemStack> kept)
        {
            RaidId = raidId;
            ReturnsBrought = returnsBrought;
            Kept = kept.Where(stack => !stack.IsEmpty && !stack.IsFree).ToArray();
        }

        /// <summary>From <see cref="Profile.StartRaid"/>.</summary>
        public int RaidId { get; }

        internal bool ReturnsBrought { get; }

        internal IReadOnlyList<ItemStack> Kept { get; }

        /// <summary>Keeps everything.</summary>
        public static RaidResult Extracted(int raidId, Inventory inventory) => new RaidResult(raidId, false, inventory.Slots);

        /// <summary>A death for good: keeps only the Safe Pocket.</summary>
        public static RaidResult Died(int raidId, Inventory inventory) =>
            new RaidResult(raidId, false, inventory.Slots.Where((_, slot) => InventorySlots.IsSafePocket(slot)));

        /// <summary>Gets back what was brought, and loses what was found.</summary>
        public static RaidResult ConnectionLost(int raidId) => new RaidResult(raidId, true, Enumerable.Empty<ItemStack>());
    }
}
