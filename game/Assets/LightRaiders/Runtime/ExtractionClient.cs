using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LightRaiders
{
    /// <summary>
    /// Client side of leaving a raid (#38, PRD #31 Q4): on the server's Extracted
    /// or Fallen (#63) notice it shows a full-screen overlay, and F8 (debug) sends a
    /// rejoin request - after a death, only once that raid is over. The overlay
    /// clears once the client owns a Raider again.
    /// Client-local presentation on the camera rig; IMGUI until Phase 6.
    /// </summary>
    public sealed class ExtractionClient : MonoBehaviour
    {
        [SerializeField]
        private NetworkManager _networkManager;

        private bool _registered;
        private bool _rejoinRequested;
        private float _rejoinRequestedAt;
        /// <summary>A rejoin request with no Raider after this long may be sent again.</summary>
        public const float RejoinRetrySeconds = 3f;
        private Texture2D _backdrop;

        public bool IsExtracted { get; private set; }
        /// <summary>Whether this client's Raider died for good.</summary>
        public bool IsFallen { get; private set; }
        /// <summary>Whether the server would grant a rejoin.</summary>
        public bool MayRejoin { get; private set; }
        public ExtractionRoute LastRoute { get; private set; }
        /// <summary>Choir Remnants the last extraction carried out.</summary>
        public int LastRemnants { get; private set; }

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
            _networkManager.ClientManager.RegisterBroadcast<ExtractedBroadcast>(OnExtracted);
            _networkManager.ClientManager.RegisterBroadcast<FallenBroadcast>(OnFallen);
            _networkManager.ClientManager.RegisterBroadcast<FallenReleasedBroadcast>(OnFallenReleased);
        }

        private void OnDestroy()
        {
            if (_registered && _networkManager != null)
            {
                _networkManager.ClientManager.UnregisterBroadcast<ExtractedBroadcast>(OnExtracted);
                _networkManager.ClientManager.UnregisterBroadcast<FallenBroadcast>(OnFallen);
                _networkManager.ClientManager.UnregisterBroadcast<FallenReleasedBroadcast>(OnFallenReleased);
            }

            if (_backdrop != null)
                Destroy(_backdrop);
        }

        private void OnExtracted(ExtractedBroadcast message, Channel channel)
        {
            IsExtracted = true;
            LastRoute = message.Route;
            LastRemnants = message.Remnants;
            MayRejoin = true;
            _rejoinRequested = false;
        }

        private void OnFallen(FallenBroadcast message, Channel channel)
        {
            IsFallen = true;
            MayRejoin = false;
            _rejoinRequested = false;
        }

        private void OnFallenReleased(FallenReleasedBroadcast message, Channel channel) => MayRejoin = true;

        /// <summary>Debug rejoin: asks the server for a fresh Raider at a spawn point.</summary>
        public void RequestRejoin()
        {
            if (!MayRejoin || _networkManager == null || !_networkManager.ClientManager.Started)
                return;
            if (_rejoinRequested && Time.unscaledTime - _rejoinRequestedAt < RejoinRetrySeconds)
                return;
            _rejoinRequested = true;
            _rejoinRequestedAt = Time.unscaledTime;
            _networkManager.ClientManager.Broadcast(new RejoinRequestBroadcast());
        }

        private void Update()
        {
            TryRegister();
            if (!IsExtracted && !IsFallen)
                return;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f8Key.wasPressedThisFrame)
                RequestRejoin();

            if (HasOwnedRaider())
            {
                IsExtracted = false;
                IsFallen = false;
                MayRejoin = false;
                _rejoinRequested = false;
            }
        }

        private bool HasOwnedRaider()
        {
            if (_networkManager == null || !_networkManager.ClientManager.Started)
                return false;
            foreach (NetworkObject networkObject in _networkManager.ClientManager.Objects.Spawned.Values)
            {
                if (networkObject != null && networkObject.IsOwner && networkObject.GetComponent<Raider>() != null)
                    return true;
            }

            return false;
        }

        private void OnGUI()
        {
            if (!IsExtracted && !IsFallen)
                return;

            if (_backdrop == null)
            {
                _backdrop = new Texture2D(1, 1);
                _backdrop.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.85f));
                _backdrop.Apply();
            }

            GUI.depth = -50;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _backdrop);
            GUIStyle title = new GUIStyle(GUI.skin.label) { fontSize = 48, alignment = TextAnchor.MiddleCenter };
            GUIStyle hint = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            float cy = Screen.height * 0.5f;
            GUI.Label(new Rect(0f, cy - 60f, Screen.width, 60f), IsFallen ? "FALLEN" : "EXTRACTED", title);
            string rejoin = _rejoinRequested ? "Rejoining..." : "F8: rejoin (debug)";
            if (IsFallen)
            {
                GUI.Label(new Rect(0f, cy + 4f, Screen.width, 26f), MayRejoin ? rejoin : "You are out until this raid ends", hint);
                return;
            }

            GUI.Label(new Rect(0f, cy + 4f, Screen.width, 26f), "via " + (LastRoute == ExtractionRoute.Hatch ? "Hatch" : "Exfil"), hint);
            GUI.Label(new Rect(0f, cy + 34f, Screen.width, 26f), "Choir Remnants: " + LastRemnants, hint);
            GUI.Label(new Rect(0f, cy + 64f, Screen.width, 26f), rejoin, hint);
        }
    }
}
