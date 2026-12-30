using FishNet.Managing;
using FishNet.Transporting;
using LightRaiders.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LightRaiders
{
    /// <summary>
    /// Development builds only (#57): shows the Escalation, budget and live units the server reports, and F7 asks the
    /// server to jump Escalation forward. Client-local, on the camera rig beside <see cref="LatencyToggle"/>.
    /// </summary>
    public sealed class RaidDebugOverlay : MonoBehaviour
    {
        [SerializeField]
        private NetworkManager _networkManager;

        private bool _registered;

        /// <summary>The server's last report.</summary>
        public RaidDebugBroadcast Latest { get; private set; }

        public void SetNetworkManager(NetworkManager networkManager)
        {
            _networkManager = networkManager;
            TryRegister();
        }

        private void Awake()
        {
            if (!Debug.isDebugBuild)
                enabled = false;
        }

        private void Start() => TryRegister();

        private void TryRegister()
        {
            if (_registered || _networkManager == null || !_networkManager.Initialized)
                return;
            _registered = true;
            _networkManager.ClientManager.RegisterBroadcast<RaidDebugBroadcast>(OnReport);
        }

        private void OnDestroy()
        {
            if (_registered && _networkManager != null)
                _networkManager.ClientManager.UnregisterBroadcast<RaidDebugBroadcast>(OnReport);
        }

        private void OnReport(RaidDebugBroadcast message, Channel channel) => Latest = message;

        public void RequestJump()
        {
            if (_networkManager != null && _networkManager.ClientManager.Started)
                _networkManager.ClientManager.Broadcast(new EscalationJumpBroadcast());
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f7Key.wasPressedThisFrame)
                RequestJump();
        }

        private void OnGUI()
        {
            string text = $"Escalation {Latest.Escalation:0.0}   Budget {Latest.Budget}   Units {Latest.LiveUnits}"
                + $"   [F7 +{ChoirTuning.DebugJumpStep}]";
            GUI.Label(new Rect(Screen.width - 370f, 10f, 360f, 24f), text);
        }
    }
}
