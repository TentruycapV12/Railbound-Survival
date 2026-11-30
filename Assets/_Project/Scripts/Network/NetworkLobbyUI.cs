using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;

namespace TrainSimulator.Network
{
    /// <summary>
    /// Compact OnGUI multiplayer lobby for 5-player co-op over Unity Relay (6-character Join Code).
    /// </summary>
    public class NetworkLobbyUI : MonoBehaviour
    {
        [Header("Lobby Settings")]
        [SerializeField] private int maxPlayers = 5;
        [SerializeField] private string relayConnectionType = "dtls";

        private string joinCodeInput = string.Empty;
        private string activeJoinCode = string.Empty;
        private string statusMessage = "Initializing Unity Services...";
        private bool approvalRegistered = false;
        private bool isServicesReady = false;
        private bool isBusy = false;

        public static bool SuppressPreGameOnGUI { get; set; } = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => SuppressPreGameOnGUI = true;
        public string ActiveJoinCode => activeJoinCode;
        public string StatusMessage => statusMessage;
        public bool IsBusy => isBusy;
        public bool IsServicesReady => isServicesReady;
        public int MaxPlayers => maxPlayers;

        public void StartHostFromMenu() => _ = HostRelayGameAsync();
        public void StartJoinFromMenu(string code) => _ = JoinRelayGameAsync(code);

        private async void Start()
        {
            RegisterConnectionApproval();
            await InitializeUnityServicesAsync();
        }

        private void Update()
        {
            if (!approvalRegistered)
            {
                RegisterConnectionApproval();
            }
        }

        private async Task InitializeUnityServicesAsync()
        {
            try
            {
                if (UnityServices.State == ServicesInitializationState.Uninitialized)
                {
                    await UnityServices.InitializeAsync();
                }

                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }

                isServicesReady = true;
                statusMessage = string.Empty;
            }
            catch (Exception ex)
            {
                isServicesReady = false;
                statusMessage = $"Relay init failed: {ex.Message}";
                Debug.LogWarning($"[NetworkLobbyUI] {statusMessage}");
            }
        }

        private void RegisterConnectionApproval()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null) return;

            nm.NetworkConfig.ConnectionApproval = true;
            nm.ConnectionApprovalCallback = ApprovalCheck;
            nm.OnClientDisconnectCallback += HandleClientDisconnected;
            approvalRegistered = true;
        }

        private void OnDestroy()
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm != null && !nm.IsServer && clientId == nm.LocalClientId && !string.IsNullOrEmpty(nm.DisconnectReason))
            {
                statusMessage = nm.DisconnectReason;
            }
        }

        private void ApprovalCheck(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            NetworkManager nm = NetworkManager.Singleton;
            int currentCount = nm != null ? nm.ConnectedClientsIds.Count : 0;

            if (currentCount >= maxPlayers)
            {
                response.Approved = false;
                response.CreatePlayerObject = false;
                response.Reason = $"Server full (Max {maxPlayers} Players).";
                return;
            }

            response.Approved = true;
            response.CreatePlayerObject = true;
            response.Pending = false;
        }

        private void OnGUI()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null) return;

            GUIStyle boxStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 13,
                alignment = TextAnchor.UpperLeft
            };

            if (!nm.IsClient && !nm.IsServer)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (SuppressPreGameOnGUI) return;

                GUILayout.BeginArea(new Rect(Screen.width - 260, 15, 245, 175), "5-Player Co-op Lobby", boxStyle);
                GUILayout.Space(18);

                GUI.enabled = !isBusy;

                if (GUILayout.Button($"Host Game (Max {maxPlayers} Players)", GUILayout.Height(30)))
                {
                    _ = HostRelayGameAsync();
                }

                GUILayout.Space(6);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Join Code:", GUILayout.Width(68));
                joinCodeInput = GUILayout.TextField((joinCodeInput ?? string.Empty).ToUpperInvariant(), 6);
                GUILayout.EndHorizontal();

                GUILayout.Space(4);
                if (GUILayout.Button("Join Game", GUILayout.Height(28)))
                {
                    _ = JoinRelayGameAsync(joinCodeInput);
                }

                GUI.enabled = true;

                if (!string.IsNullOrEmpty(statusMessage))
                {
                    GUILayout.Space(4);
                    GUILayout.Label(statusMessage);
                }

                GUILayout.EndArea();
            }
            else
            {
                if (TrainSimulator.Core.GameManager.Instance != null && TrainSimulator.Core.GameManager.Instance.IsUIOpen)
                    return;

                int playerCount = nm.IsServer
                    ? nm.ConnectedClientsIds.Count
                    : Mathf.Max(1, nm.ConnectedClientsIds.Count);

                if (SharedTrainNetworkManager.Instance != null && SharedTrainNetworkManager.Instance.IsSpawned)
                {
                    playerCount = SharedTrainNetworkManager.Instance.ConnectedPlayerCount.Value;
                }

                string role = nm.IsHost ? "Host" : (nm.IsServer ? "Server" : "Client");

                GUILayout.BeginArea(new Rect(Screen.width - 260, 15, 245, 95), boxStyle);
                GUILayout.Label($"Players: {playerCount}/{maxPlayers} ({role})");
                if (!string.IsNullOrEmpty(activeJoinCode))
                {
                    GUILayout.Label($"Join Code: {activeJoinCode}");
                }
                if (SharedTrainNetworkManager.Instance != null && SharedTrainNetworkManager.Instance.IsSpawned)
                {
                    GUILayout.Label($"Shared: {SharedTrainNetworkManager.Instance.SharedWood.Value}W | {SharedTrainNetworkManager.Instance.SharedOre.Value}O");
                }
                GUILayout.EndArea();
            }
        }

        private async Task HostRelayGameAsync()
        {
            if (isBusy) return;
            isBusy = true;
            statusMessage = "Creating Relay room...";

            try
            {
                if (!isServicesReady)
                {
                    await InitializeUnityServicesAsync();
                }

                if (!isServicesReady)
                {
                    isBusy = false;
                    return;
                }

                NetworkManager nm = NetworkManager.Singleton;
                UnityTransport transport = nm != null ? nm.GetComponent<UnityTransport>() : null;
                if (nm == null || transport == null)
                {
                    statusMessage = "Missing NetworkManager or UnityTransport.";
                    return;
                }

                int maxClientConnections = Mathf.Max(1, maxPlayers - 1);
                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxClientConnections);
                activeJoinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

                RelayServerData relayServerData = CreateRelayServerData(
                    allocation.ServerEndpoints,
                    allocation.AllocationIdBytes,
                    allocation.ConnectionData,
                    allocation.ConnectionData,
                    allocation.Key,
                    relayConnectionType);
                transport.SetRelayServerData(relayServerData);

                RegisterConnectionApproval();
                if (nm.StartHost())
                {
                    statusMessage = string.Empty;
                }
                else
                {
                    statusMessage = "Failed to start Host.";
                }
            }
            catch (Exception ex)
            {
                statusMessage = $"Host failed: {ex.Message}";
                Debug.LogError($"[NetworkLobbyUI] {statusMessage}");
            }
            finally
            {
                isBusy = false;
            }
        }

        private async Task JoinRelayGameAsync(string code)
        {
            if (isBusy) return;

            string trimmedCode = (code ?? string.Empty).Trim().ToUpperInvariant();
            if (trimmedCode.Length != 6)
            {
                statusMessage = "Enter a valid 6-character Join Code.";
                return;
            }

            isBusy = true;
            statusMessage = $"Joining {trimmedCode}...";

            try
            {
                if (!isServicesReady)
                {
                    await InitializeUnityServicesAsync();
                }

                if (!isServicesReady)
                {
                    isBusy = false;
                    return;
                }

                NetworkManager nm = NetworkManager.Singleton;
                UnityTransport transport = nm != null ? nm.GetComponent<UnityTransport>() : null;
                if (nm == null || transport == null)
                {
                    statusMessage = "Missing NetworkManager or UnityTransport.";
                    return;
                }

                JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(trimmedCode);
                activeJoinCode = trimmedCode;

                RelayServerData relayServerData = CreateRelayServerData(
                    joinAllocation.ServerEndpoints,
                    joinAllocation.AllocationIdBytes,
                    joinAllocation.ConnectionData,
                    joinAllocation.HostConnectionData,
                    joinAllocation.Key,
                    relayConnectionType);
                transport.SetRelayServerData(relayServerData);

                if (nm.StartClient())
                {
                    statusMessage = string.Empty;
                }
                else
                {
                    statusMessage = "Failed to start Client.";
                }
            }
            catch (Exception ex)
            {
                statusMessage = $"Join failed: {ex.Message}";
                Debug.LogError($"[NetworkLobbyUI] {statusMessage}");
            }
            finally
            {
                isBusy = false;
            }
        }

        private static RelayServerData CreateRelayServerData(
            List<RelayServerEndpoint> endpoints,
            byte[] allocationIdBytes,
            byte[] connectionData,
            byte[] hostConnectionData,
            byte[] key,
            string preferredConnectionType)
        {
            if (endpoints == null || endpoints.Count == 0)
            {
                throw new InvalidOperationException("No Relay server endpoints returned.");
            }

            RelayServerEndpoint selected = endpoints[0];
            for (int i = 0; i < endpoints.Count; i++)
            {
                if (string.Equals(endpoints[i].ConnectionType, preferredConnectionType, StringComparison.OrdinalIgnoreCase))
                {
                    selected = endpoints[i];
                    break;
                }
            }

            return new RelayServerData(
                selected.Host,
                (ushort)selected.Port,
                allocationIdBytes,
                connectionData,
                hostConnectionData,
                key,
                selected.Secure);
        }
    }
}
