using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : NetworkBehaviour
{
    [Header("Movement")]
    [Min(0.1f)] public float moveSpeed = 5f;
    public Joystick joystick;

    private readonly NetworkVariable<bool> isReady = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<int> selectedCharacter = new NetworkVariable<int>(0,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<int> roundState = new NetworkVariable<int>(0,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<float> roundTimeLeft = new NetworkVariable<float>(120f,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private static readonly HashSet<PlayerMovement> ActivePlayers = new HashSet<PlayerMovement>();
    private Rigidbody2D rb;
    private Vector2 input;
    private Vector2 serverInput;
    private bool previousKinematic;

    public static IReadOnlyCollection<PlayerMovement> Players => ActivePlayers;
    public NetworkVariable<bool> IsReady => isReady;
    public NetworkVariable<int> CharacterChoice => selectedCharacter;
    public NetworkVariable<int> RoundState => roundState;
    public NetworkVariable<float> RoundTimeLeft => roundTimeLeft;
    public int Score => GetComponent<PlayerScore>() != null ? GetComponent<PlayerScore>().score : 0;
    public bool IsAlive => !TryGetComponent(out Health health) || health.currentHealth.Value > 0;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.gravityScale = 0f;
            previousKinematic = rb.bodyType == RigidbodyType2D.Kinematic;
        }
    }

    private void OnEnable() => ActivePlayers.Add(this);
    public override void OnDestroy()
    {
        ActivePlayers.Remove(this);
        base.OnDestroy();
    }

    public override void OnNetworkSpawn()
    {
        ActivePlayers.Add(this);
        if (IsServer)
        {
            transform.position = OwnerClientId == NetworkManager.ServerClientId
                ? new Vector3(-2f, 0f, 0f)
                : new Vector3(2f, 0f, 0f);
            isReady.Value = false;
        }

        if (IsOwner)
        {
            selectedCharacter.Value = GameUIFlow.SelectedCharacterIndex;
            if (joystick == null) joystick = FindFirstObjectByType<Joystick>();
            if (Camera.main != null)
            {
                Camera.main.transform.SetParent(transform);
                Camera.main.transform.localPosition = new Vector3(0f, 0f, -10f);
            }
        }

        if (rb != null && !IsServer) rb.bodyType = RigidbodyType2D.Kinematic;
    }

    public override void OnNetworkDespawn()
    {
        ActivePlayers.Remove(this);
        if (rb != null) rb.bodyType = previousKinematic ? RigidbodyType2D.Kinematic : RigidbodyType2D.Dynamic;
    }

    private void Update()
    {
        if (IsSpawned && !IsOwner) return;
        if (GameUIFlow.IsLocalInputBlocked)
        {
            input = Vector2.zero;
            return;
        }

        input = ReadInput();
        if (!IsSpawned && rb == null)
            transform.position += (Vector3)(input * moveSpeed * Time.deltaTime);
    }

    private void FixedUpdate()
    {
        if (rb == null) return;
        if (!IsSpawned)
        {
            rb.linearVelocity = input * moveSpeed;
            return;
        }

        if (IsOwner)
        {
            if (IsServer) serverInput = input;
            else SubmitInputRpc(input);
        }

        if (IsServer) rb.linearVelocity = serverInput * moveSpeed;
        else rb.linearVelocity = Vector2.zero;
    }

    private Vector2 ReadInput()
    {
        Vector2 value = joystick != null ? new Vector2(joystick.Horizontal, joystick.Vertical) : Vector2.zero;
        if (Keyboard.current != null)
        {
            Vector2 keyboardInput = Vector2.zero;
            if (Keyboard.current.aKey.isPressed) keyboardInput.x -= 1f;
            if (Keyboard.current.dKey.isPressed) keyboardInput.x += 1f;
            if (Keyboard.current.sKey.isPressed) keyboardInput.y -= 1f;
            if (Keyboard.current.wKey.isPressed) keyboardInput.y += 1f;
            if (keyboardInput != Vector2.zero) value = keyboardInput;
        }
        return value.sqrMagnitude > 1f ? value.normalized : value;
    }

    [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
    private void SubmitInputRpc(Vector2 value) => serverInput = Vector2.ClampMagnitude(value, 1f);

    public void SetReady(bool value)
    {
        if (!IsSpawned || !IsOwner) return;
        if (IsServer) isReady.Value = value;
        else SetReadyRpc(value);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SetReadyRpc(bool value, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId == OwnerClientId) isReady.Value = value;
    }

    public static PlayerMovement FindHostPlayer()
    {
        foreach (PlayerMovement player in ActivePlayers)
            if (player != null && player.IsSpawned && player.OwnerClientId == NetworkManager.ServerClientId)
                return player;
        return null;
    }

    public static PlayerMovement FindLocalPlayer()
    {
        foreach (PlayerMovement player in ActivePlayers)
            if (player != null && (!player.IsSpawned || player.IsOwner)) return player;
        return null;
    }

    public static PlayerMovement FindPlayer(ulong clientId)
    {
        foreach (PlayerMovement player in ActivePlayers)
            if (player != null && player.IsSpawned && player.OwnerClientId == clientId) return player;
        return null;
    }

    public static bool AllConnectedPlayersReady()
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) return false;
        foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            PlayerMovement player = FindPlayer(clientId);
            if (player == null || !player.IsReady.Value) return false;
        }
        return NetworkManager.Singleton.ConnectedClientsIds.Count == 2;
    }

    public void RequestStartRound()
    {
        if (!IsSpawned || OwnerClientId != NetworkManager.ServerClientId) return;
        if (IsServer) StartRoundOnServer();
        else RequestStartRoundRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestStartRoundRpc(RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId) return;
        StartRoundOnServer();
    }

    private void StartRoundOnServer()
    {
        if (!IsServer || !AllConnectedPlayersReady()) return;
        foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            PlayerMovement player = FindPlayer(clientId);
            if (player == null) return;
            player.GetComponent<PlayerScore>()?.ResetScore();
            player.GetComponent<Health>()?.ResetHealth();
            player.isReady.Value = false;
        }
        roundTimeLeft.Value = 120f;
        roundState.Value = 1;
    }

    public void SetRoundTimeOnServer(float value)
    {
        if (IsServer && OwnerClientId == NetworkManager.ServerClientId)
            roundTimeLeft.Value = Mathf.Max(0f, value);
    }

    public void FinishRoundOnServer()
    {
        if (IsServer && OwnerClientId == NetworkManager.ServerClientId)
            roundState.Value = 2;
    }
}
