using FishNet.Managing;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// A place to loot (#90). A Raider searches it for 1.5 s, and then what it holds lies open to everyone in its Layer,
    /// through its <see cref="LootHolder"/>, until the raid ends. Its loot is rolled when a search completes, so before
    /// that there is nothing to replicate, nor to read in the memory of a host.
    /// </summary>
    [RequireComponent(typeof(LootHolder))]
    public sealed class LootContainer : ChannelFixture
    {
        public const float SearchSeconds = 1.5f;

        private readonly SyncVar<bool> _isOpen = new();

        /// <summary>Shown until somebody has searched it.</summary>
        [SerializeField]
        private GameObject _lid;

        /// <summary>Server only. One for the whole session, so that the next raid rolls other loot.</summary>
        private System.Random _random;

        /// <summary>Whether somebody has searched it in this raid. It may be empty again.</summary>
        public bool IsOpen => _isOpen.Value;

        protected override float SecondsToChannel => SearchSeconds;

        /// <summary>Authoring seam: the generator hands the lid here.</summary>
        public void SetLid(GameObject lid) => _lid = lid;

        /// <summary>Server, before the first search: a test passes a seed to know the loot beforehand. The game sets none.</summary>
        public void ServerInitSeed(int seed) => _random = new System.Random(seed);

        public override void OnStartNetwork()
        {
            base.OnStartNetwork();
            _isOpen.OnChange += OnOpenChanged;
            ShowLid();
        }

        public override void OnStopNetwork()
        {
            base.OnStopNetwork();
            _isOpen.OnChange -= OnOpenChanged;
        }

        /// <summary>Server: the raid is over. Whatever was left is gone, and the next raid finds it unsearched.</summary>
        public void ServerClose()
        {
            ServerEndChannel();
            GetComponent<LootHolder>().ServerClear();
            _isOpen.Value = false;
        }

        protected override bool ServerAccepts(NetworkObject raider) => !IsOpen;

        protected override void ServerComplete(NetworkObject raider)
        {
            _random ??= new System.Random();
            LootHolder holder = GetComponent<LootHolder>();
            foreach (ItemStack stack in LootRules.Container(LayerInfo.KindOf(LayerMember.ServerLayerOf(this)), _random))
                holder.ServerAdd(stack);
            _isOpen.Value = true;
        }

        private void OnOpenChanged(bool previous, bool next, bool asServer) => ShowLid();

        private void ShowLid()
        {
            if (_lid != null)
                _lid.SetActive(!IsOpen);
        }

        /// <summary>The nearest container within <paramref name="radius"/> belonging to <paramref name="networkManager"/>.</summary>
        public static LootContainer FindNearest(Vector3 position, NetworkManager networkManager, float radius)
            => FindNearest<LootContainer>(position, networkManager, radius);
    }
}
