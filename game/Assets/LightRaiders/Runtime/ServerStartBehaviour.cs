using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>A scene component with something to do each time the session's server starts.</summary>
    public abstract class ServerStartBehaviour : MonoBehaviour
    {
        [SerializeField]
        private NetworkManager _networkManager;

        private bool _hooked;

        protected NetworkManager NetworkManager => _networkManager;

        public void SetNetworkManager(NetworkManager networkManager)
        {
            _networkManager = networkManager;
            TryHook();
        }

        protected abstract void OnServerStarted();

        private void Start() => TryHook();

        private void OnDestroy()
        {
            if (_hooked && _networkManager != null)
                _networkManager.ServerManager.OnServerConnectionState -= OnServerConnectionState;
        }

        private void TryHook()
        {
            if (_hooked || _networkManager == null || !_networkManager.Initialized)
                return;
            _hooked = true;
            _networkManager.ServerManager.OnServerConnectionState += OnServerConnectionState;
            if (_networkManager.ServerManager.Started)
                OnServerStarted();
        }

        private void OnServerConnectionState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started)
                OnServerStarted();
        }
    }
}
