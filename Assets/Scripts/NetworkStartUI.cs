using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

public sealed class NetworkStartUI : MonoBehaviour
{
    public event Action<string> StatusChanged;
    public event Action<string> RoomCodeCreated;
    public event Action Connected;
    public event Action Disconnected;

    public bool IsBusy { get; private set; }
    public string LastStatus { get; private set; } = "Offline";
    private NetworkManager manager;
    private bool suppressDisconnectCallback;

    private void Awake()
    {
        manager = NetworkManager.Singleton;
        if (manager == null) manager = FindFirstObjectByType<NetworkManager>();
        if (manager == null) return;

        manager.OnClientConnectedCallback += HandleClientConnected;
        manager.OnClientDisconnectCallback += HandleClientDisconnected;
        manager.ConnectionApprovalCallback = ApproveConnection;
        manager.NetworkConfig.ConnectionApproval = true;
    }

    private void OnDestroy()
    {
        if (manager == null) return;
        manager.OnClientConnectedCallback -= HandleClientConnected;
        manager.OnClientDisconnectCallback -= HandleClientDisconnected;
        manager.ConnectionApprovalCallback = null;
    }

    public async void CreateRoom()
    {
        if (!BeginConnection()) return;
        try
        {
            await InitializeServicesAsync();
            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(1);
            string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
            ConfigureRelay(allocation);
            if (!manager.StartHost()) throw new InvalidOperationException("Netcode could not start the host.");
            RoomCodeCreated?.Invoke(joinCode);
            SetStatus("Room created. Share the code with the other player.");
        }
        catch (Exception exception)
        {
            SetStatus("Could not create room: " + exception.Message);
            Debug.LogException(exception);
        }
        finally { IsBusy = false; }
    }

    public async void JoinRoom(string joinCode)
    {
        joinCode = (joinCode ?? string.Empty).Trim().ToUpperInvariant();
        if (joinCode.Length < 4)
        {
            SetStatus("Enter the room code first.");
            return;
        }
        if (!BeginConnection()) return;

        try
        {
            await InitializeServicesAsync();
            JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(joinCode);
            ConfigureRelay(allocation);
            if (!manager.StartClient()) throw new InvalidOperationException("Netcode could not start the client.");
            SetStatus("Connecting to room " + joinCode + "...");
        }
        catch (Exception exception)
        {
            SetStatus("Could not join room: " + exception.Message);
            Debug.LogException(exception);
        }
        finally { IsBusy = false; }
    }

    public void Disconnect()
    {
        suppressDisconnectCallback = true;
        if (manager != null && manager.IsListening) manager.Shutdown();
        SetStatus("Disconnected.");
        Disconnected?.Invoke();
        suppressDisconnectCallback = false;
    }

    private bool BeginConnection()
    {
        if (manager == null)
        {
            SetStatus("NetworkManager is missing from this scene.");
            return false;
        }
        if (manager.IsListening || IsBusy)
        {
            SetStatus("A network connection is already active.");
            return false;
        }
        IsBusy = true;
        SetStatus("Connecting to Unity services...");
        return true;
    }

    private static async Task InitializeServicesAsync()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
            await UnityServices.InitializeAsync();
        if (!AuthenticationService.Instance.IsSignedIn)
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    private void ConfigureRelay(Allocation allocation)
    {
        UnityTransport transport = manager.GetComponent<UnityTransport>();
        if (transport == null) throw new InvalidOperationException("UnityTransport is missing from NetworkManager.");
        transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "dtls"));
    }

    private void ConfigureRelay(JoinAllocation allocation)
    {
        UnityTransport transport = manager.GetComponent<UnityTransport>();
        if (transport == null) throw new InvalidOperationException("UnityTransport is missing from NetworkManager.");
        transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "dtls"));
    }

    private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
        NetworkManager.ConnectionApprovalResponse response)
    {
        bool slotAvailable = manager.ConnectedClientsIds.Count < 2;
        response.Approved = slotAvailable;
        response.CreatePlayerObject = slotAvailable;
        response.Pending = false;
        if (!slotAvailable) response.Reason = "This room already has two players.";
    }

    private void HandleClientConnected(ulong clientId)
    {
        int count = manager.ConnectedClientsIds.Count;
        SetStatus($"Connected players: {count}/2");
        if (count == 2) Connected?.Invoke();
    }

    private void HandleClientDisconnected(ulong clientId)
    {
        if (suppressDisconnectCallback) return;
        SetStatus("A player disconnected.");
        Disconnected?.Invoke();
    }

    private void SetStatus(string status)
    {
        LastStatus = status;
        StatusChanged?.Invoke(status);
    }
}
