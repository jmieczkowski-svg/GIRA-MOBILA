using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class EnemyHealth : NetworkBehaviour
{
    [Min(1)] public int maxHealth = 3;
    [Min(0)] public int points = 1;

    private readonly NetworkVariable<int> networkHealth = new NetworkVariable<int>(3,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private SpriteRenderer spriteRenderer;
    private Color originalColor;
    private Coroutine hitFlashRoutine;

    public int currentHealth => IsSpawned ? networkHealth.Value : offlineHealth;
    private int offlineHealth;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) originalColor = spriteRenderer.color;
    }

    private void Start()
    {
        if (!IsSpawned) offlineHealth = maxHealth;
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer) networkHealth.Value = maxHealth;
        networkHealth.OnValueChanged += OnHealthChanged;
    }

    public override void OnNetworkDespawn()
    {
        networkHealth.OnValueChanged -= OnHealthChanged;
    }

    public void TakeDamage(int damage) => TakeDamage(damage, NetworkManager.ServerClientId);

    public void TakeDamage(int damage, ulong attackerClientId)
    {
        if (damage <= 0 || (IsSpawned && !IsServer)) return;
        if (IsSpawned) networkHealth.Value = Mathf.Max(0, networkHealth.Value - damage);
        else offlineHealth = Mathf.Max(0, offlineHealth - damage);

        if (currentHealth > 0) PlayHitFlash();
        else Defeat(attackerClientId);
    }

    private void OnHealthChanged(int previous, int current)
    {
        if (current > 0) PlayHitFlash();
    }

    private void Defeat(ulong attackerClientId)
    {
        if (IsSpawned)
        {
            if (!IsServer) return;
            if (NetworkManager.Singleton.ConnectedClients.TryGetValue(attackerClientId, out NetworkClient client))
                client.PlayerObject?.GetComponent<PlayerScore>()?.AddPoints(points);
            NetworkObject.Despawn(true);
        }
        else
        {
            PlayerScore scorer = PlayerMovement.FindLocalPlayer()?.GetComponent<PlayerScore>();
            if (scorer != null) scorer.AddPoints(points);
            Destroy(gameObject);
        }
    }

    private void PlayHitFlash()
    {
        if (spriteRenderer == null) return;
        if (hitFlashRoutine != null) StopCoroutine(hitFlashRoutine);
        hitFlashRoutine = StartCoroutine(HitFlash());
    }

    private IEnumerator HitFlash()
    {
        spriteRenderer.color = new Color32(255, 190, 148, 255);
        yield return new WaitForSecondsRealtime(.08f);
        if (spriteRenderer != null) spriteRenderer.color = originalColor;
        hitFlashRoutine = null;
    }
}
