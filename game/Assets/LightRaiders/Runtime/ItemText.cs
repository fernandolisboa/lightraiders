using System.Text.RegularExpressions;
using LightRaiders.Core;

namespace LightRaiders
{
    /// <summary>What players read about items.</summary>
    public static class ItemText
    {
        /// <summary>"ShieldTier1" becomes "Shield Tier 1".</summary>
        public static string NameOf(ItemId id) =>
            id == ItemId.Smg ? "SMG" : Regex.Replace(id.ToString(), "(?<=[a-z])(?=[A-Z0-9])", " ");

        /// <summary>The name, how many there are if the item stacks, and whether it is from the free kit.</summary>
        public static string Of(ItemStack stack)
        {
            string name = NameOf(stack.Id);
            if (ItemCatalog.Get(stack.Id).StackSize > 1)
                return name + "\nx" + stack.Count + (stack.IsFree ? " free kit" : string.Empty);
            return stack.IsFree ? name + "\nfree kit" : name;
        }

        public static string Of(Refusal refusal)
        {
            switch (refusal)
            {
                case Refusal.NoRoom: return "No room for it.";
                case Refusal.AlreadyTaken: return "Somebody already took it.";
                case Refusal.OutOfReach: return "Too far away.";
                case Refusal.StackFull: return "That stack is full.";
                case Refusal.NotWearable: return "You can't wear that.";
                case Refusal.WrongSlot: return "It doesn't go there.";
                case Refusal.SafePocketForbids: return "Equipment doesn't go in the Safe Pocket.";
                case Refusal.BackpackTooSmall: return "You carry too much for that backpack.";
                case Refusal.SameSlot: return "You already wear it.";
                default: return "That didn't work.";
            }
        }
    }
}
