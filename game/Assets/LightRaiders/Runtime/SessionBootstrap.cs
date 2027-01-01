using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Starts the networked session automatically: the main editor instance (and builds)
    /// hosts server+client, while MPPM virtual-player clones connect as client only.
    /// Lives next to the NetworkManager in the generated arena scene.
    /// </summary>
    public sealed class SessionBootstrap : MonoBehaviour
    {
        private NetworkManager _networkManager;
        private bool _subscribedToServerState;

        private void Start()
        {
            _networkManager = GetComponent<NetworkManager>();

            // Null-guard keeps the console clean; NetworkManager logs its own init errors.
            if (_networkManager == null || !_networkManager.Initialized)
                return;

            if (VirtualPlayer.Name.Length > 0)
            {
                _networkManager.ClientManager.StartConnection();
                return;
            }

            _networkManager.ServerManager.OnServerConnectionState += OnServerConnectionState;
            _subscribedToServerState = true;
            _networkManager.ServerManager.StartConnection();
        }

        private void OnDestroy()
        {
            if (_subscribedToServerState && _networkManager != null)
            {
                _networkManager.ServerManager.OnServerConnectionState -= OnServerConnectionState;
                _subscribedToServerState = false;
            }
        }

        private void OnServerConnectionState(ServerConnectionStateArgs args)
        {
            /* Guard against double-starts: if the server ever stops and restarts,
             * this fires on every Started transition, but the client may already
             * be connected. Cheaper and restart-safe versus unsubscribing once. */
            if (args.ConnectionState == LocalConnectionState.Started && !_networkManager.ClientManager.Started)
                _networkManager.ClientManager.StartConnection();
        }
    }
}
