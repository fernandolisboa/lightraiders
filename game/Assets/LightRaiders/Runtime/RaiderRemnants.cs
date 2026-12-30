using FishNet.Object;
using FishNet.Object.Synchronizing;

namespace LightRaiders
{
    /// <summary>
    /// The Choir Remnants a Raider carries (#64): a replicated count until the Phase 4 inventory. Death despawns
    /// the Raider and the count with it.
    /// </summary>
    public sealed class RaiderRemnants : NetworkBehaviour
    {
        private readonly SyncVar<int> _count = new();

        public int Count => _count.Value;

        public override void OnStartServer() => _count.Value = 0;

        /// <summary>Server: one more Remnant collected.</summary>
        public void ServerAdd()
        {
            if (IsServerInitialized)
                _count.Value++;
        }
    }
}
