using System.Collections.Generic;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;

namespace LightRaiders
{
    internal static class SlotReplication
    {
        /// <summary>Server: brings the replicated slots up to date, sending only what changed. Slots never go away.</summary>
        public static void Mirror(SyncList<ItemStack> replicated, IReadOnlyList<ItemStack> slots)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                if (i == replicated.Count)
                    replicated.Add(slots[i]);
                else if (replicated[i] != slots[i])
                    replicated[i] = slots[i];
            }
        }
    }
}
