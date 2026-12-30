using FishNet.Managing;
using FishNet.Transporting;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Client side of the raid's announcements (#57): a short line when a rank of the Choir unlocks, and
    /// whenever a Throne manifests (#63). Client-local presentation on the camera rig; IMGUI until Phase 6.
    /// </summary>
    public sealed class RaidAnnouncements : MonoBehaviour
    {
        public const float ShowSeconds = 5f;

        [SerializeField]
        private NetworkManager _networkManager;

        private bool _registered;
        private float _hideAt;
        private string _text;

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
            _networkManager.ClientManager.RegisterBroadcast<ThroneManifestedBroadcast>(OnThroneManifested);
        }

        private void OnDestroy()
        {
            if (!_registered || _networkManager == null)
                return;
            _networkManager.ClientManager.UnregisterBroadcast<RankUnlockedBroadcast>(OnRankUnlocked);
            _networkManager.ClientManager.UnregisterBroadcast<ThroneManifestedBroadcast>(OnThroneManifested);
        }

        private void OnRankUnlocked(RankUnlockedBroadcast message, Channel channel)
            => Show(message.Rank, $"A {message.Rank} is stirring");

        private void OnThroneManifested(ThroneManifestedBroadcast message, Channel channel)
            => Show(ChoirRank.Throne, "A Throne has manifested. Death is final.");

        private void Show(ChoirRank rank, string text)
        {
            LastRank = rank;
            _text = text;
            _hideAt = Time.unscaledTime + ShowSeconds;
        }

        private void OnGUI()
        {
            if (LastRank == null || Time.unscaledTime >= _hideAt)
                return;

            GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(0f, 80f, Screen.width, 40f), _text, style);
        }
    }
}
