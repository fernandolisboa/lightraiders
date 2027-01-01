using FishNet.Serializing;
using LightRaiders.Core;

namespace LightRaiders
{
    /// <summary>FishNet can't generate this: <see cref="ItemStack"/> is read-only. It finds these methods by their shape.</summary>
    public static class ItemStackSerializer
    {
        public static void WriteItemStack(this Writer writer, ItemStack value)
        {
            writer.WriteUInt8Unpacked((byte)value.Id);
            if (value.IsEmpty)
                return;
            writer.WriteInt32(value.Count);
            writer.WriteInt32(value.Rounds);
            writer.WriteBoolean(value.IsFree);
            writer.WriteBoolean(value.Heat != default);
            if (value.Heat == default)
                return;
            writer.WriteSingle(value.Heat.Level);
            writer.WriteUInt32(value.Heat.ShotTick);
        }

        public static ItemStack ReadItemStack(this Reader reader)
        {
            var id = (ItemId)reader.ReadUInt8Unpacked();
            if (id == ItemId.None)
                return default;

            var stack = new ItemStack(id, reader.ReadInt32(), reader.ReadInt32(), reader.ReadBoolean());
            return reader.ReadBoolean() ? stack.WithHeat(new WeaponHeat(reader.ReadSingle(), reader.ReadUInt32())) : stack;
        }
    }
}
