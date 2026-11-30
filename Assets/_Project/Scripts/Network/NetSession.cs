using Unity.Netcode;
using TrainSimulator.Core;
using TrainSimulator.Player;

namespace TrainSimulator.Network
{
    /// <summary>
    /// Single place gameplay scripts ask "who owns the simulation on this machine?".
    /// Offline (no NetworkManager, or tests): this machine is the authority.
    /// Host / server: authority. Connected client: replica that only requests changes.
    /// </summary>
    public static class NetSession
    {
        /// <summary>Sentinel for "nobody" when a client id is expected.</summary>
        public const ulong NoClient = ulong.MaxValue;

        public static SharedTrainNetworkManager Shared => SharedTrainNetworkManager.Instance;

        /// <summary>The Inventory of the player controlled on this machine (set by NetworkPlayerController).</summary>
        public static Inventory LocalInventory { get; set; }

        /// <summary>True once a host, server or client session is running.</summary>
        public static bool IsOnline
        {
            get
            {
                NetworkManager nm = NetworkManager.Singleton;
                return nm != null && nm.IsListening;
            }
        }

        public static bool IsServer
        {
            get
            {
                NetworkManager nm = NetworkManager.Singleton;
                return nm != null && nm.IsListening && nm.IsServer;
            }
        }

        /// <summary>A connected client that is not the host: it must never simulate shared state itself.</summary>
        public static bool IsReplica
        {
            get
            {
                NetworkManager nm = NetworkManager.Singleton;
                return nm != null && nm.IsListening && !nm.IsServer;
            }
        }

        /// <summary>Offline, or the host/server: allowed to change shared state directly.</summary>
        public static bool IsAuthority => !IsReplica;

        /// <summary>A NetworkManager exists but no session has started: the shared world is frozen until Host/Join.</summary>
        public static bool IsInLobby
        {
            get
            {
                NetworkManager nm = NetworkManager.Singleton;
                return nm != null && !nm.IsListening;
            }
        }

        /// <summary>The shared network object is spawned, so RPCs can be sent.</summary>
        public static bool Ready
        {
            get
            {
                SharedTrainNetworkManager s = SharedTrainNetworkManager.Instance;
                return s != null && s.IsSpawned;
            }
        }

        public static ulong LocalClientId
        {
            get
            {
                NetworkManager nm = NetworkManager.Singleton;
                return nm != null && nm.IsListening ? nm.LocalClientId : NoClient;
            }
        }

        /// <summary>
        /// Shows a message to every player when called by the host, or only locally when offline / on a client.
        /// </summary>
        public static void Notify(string message)
        {
            if (IsServer && Ready)
            {
                Shared.BroadcastNotification(message);
            }
            else
            {
                EventBus.RaiseNotification(message);
            }
        }

        /// <summary>Unlocks a tech tier for the whole crew (or just locally when offline).</summary>
        public static void UnlockTier(int tier)
        {
            if (IsOnline && Ready)
            {
                Shared.RequestUnlockTierServerRpc(tier);
            }
            else if (GameManager.Instance != null)
            {
                GameManager.Instance.UnlockTier(tier);
            }
        }
    }
}
