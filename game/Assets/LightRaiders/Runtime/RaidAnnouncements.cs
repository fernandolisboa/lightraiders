using FishNet.Managing;
using FishNet.Transporting;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Client side of the raid's announcements (#57): a short line when a rank of the Choir unlocks. Client-local
    /// presentation on the camera rig; IMGUI until Phase 6.
    /// </summary>
    public sealed class RaidAnnouncements : MonoBehaviour
    {
        public const float ShowSeconds = 5f;

        [SerializeField]
        private NetworkManager _networkManager;

        private bool _registered;
        private float _hideAt;

        /// <summary>The last rank announced to this client, or null.</summary>
        public ChoirRank? LastRank { get; private set; }

        public void SetNetworkManager(NetworkManager networkManager)
        {
            _networkManager = networkManager;
            TryRegister();
        }

        private void Start() => TryRegister();

        private void TryRegister()
        {
            if (_registered || _networkManager == null || !_networkManager.Initialized)
                return;
            _registered = true;
            _networkManager.ClientManager.RegisterBroadcast<RankUnlockedBroadcast>(OnRankUnlocked);
        }

        private void OnDestroy()
        {
            if (_registered && _networkManager != null)
                _networkManager.ClientManager.UnregisterBroadcast<RankUnlockedBroadcast>(OnRankUnlocked);
        }

        private void OnRankUnlocked(RankUnlockedBroadcast message, Channel channel)
        {
            LastRank = message.Rank;
            _hideAt = Time.unscaledTime + ShowSeconds;
        }

        private void OnGUI()
        {
            if (LastRank == null || Time.unscaledTime >= _hideAt)
                return;

            GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(0f, 80f, Screen.width, 40f), LastRank + "s have joined the Choir", style);
        }
    }
}
