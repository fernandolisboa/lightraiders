using FishNet.Managing;
using FishNet.Object;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// A Hatch (#39): a networked, Layer-scoped solo exit. A Raider holding a
    /// Hatch Key interacts in reach to start a 5 s channel. Cancelling it
    /// keeps the key; completing it consumes the key and extracts the Raider
    /// through <see cref="ExtractionService"/> (the same path as Exfil).
    /// </summary>
    public sealed class Hatch : ChannelFixture
    {
        public const float ChannelSeconds = 5f;

        /// <summary>
        /// Server: a channel completed and its key was consumed; carries the Raider
        /// and its keys left, just before it extracts.
        /// </summary>
        public event System.Action<NetworkObject, int> ServerChannelCompleted;

        protected override float SecondsToChannel => ChannelSeconds;

        /// <summary>The key is NOT consumed here - only on completion.</summary>
        protected override bool ServerAccepts(NetworkObject raider)
            => raider.TryGetComponent(out RaiderInventory inventory) && inventory.CountOf(ItemId.HatchKey) > 0;

        protected override void ServerComplete(NetworkObject raider)
        {
            if (!raider.TryGetComponent(out RaiderInventory inventory) || !inventory.ServerTryUse(ItemId.HatchKey))
                return;

            ServerChannelCompleted?.Invoke(raider, inventory.CountOf(ItemId.HatchKey));

            ExtractionService extraction = ExtractionService.Of(base.NetworkManager);
            if (extraction == null)
            {
                Debug.LogError("Hatch completed with no ExtractionService beside the NetworkManager.", this);
                return;
            }

            extraction.ServerExtract(raider, ExtractionRoute.Hatch);
        }

        /// <summary>The nearest Hatch within <paramref name="radius"/> belonging to <paramref name="networkManager"/>.</summary>
        public static Hatch FindNearest(Vector3 position, NetworkManager networkManager, float radius)
            => FindNearest<Hatch>(position, networkManager, radius);
    }
}
