using Unity.Netcode;
using UnityEngine;

public class Health : NetworkBehaviour
{
    [Min(1)] public int maxHealth = 5;
    [Min(0f)] public float invulnerabilityTime = .8f;

    public readonly NetworkVariable<int> currentHealth = new NetworkVariable<int>(5,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private float lastDamageTime = -10f;
    private bool isDead;
    private bool subscribed;

    private void Start()
    {
        if (!IsSpawned) currentHealth.Value = maxHealth;
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer) currentHealth.Value = maxHealth;
        currentHealth.OnValueChanged += OnHealthChanged;
        subscribed = true;
        if (currentHealth.Value <= 0) HandleDeath();
    }

    public override void OnNetworkDespawn()
    {
        if (subscribed) currentHealth.OnValueChanged -= OnHealthChanged;
        subscribed = false;
    }

    public void TakeDamage(int damage)
    {
        if (damage <= 0 || isDead || (IsSpawned && !IsServer)) return;
        if (Time.time - lastDamageTime < invulnerabilityTime) return;
        lastDamageTime = Time.time;
        currentHealth.Value = Mathf.Max(0, currentHealth.Value - damage);
        if (!IsSpawned && currentHealth.Value == 0) HandleDeath();
    }

    public void ResetHealth()
    {
        if (IsSpawned && !IsServer) return;
        isDead = false;
        lastDamageTime = -10f;
        currentHealth.Value = Mathf.Max(1, maxHealth);
        EnableCombat(true);
    }

    private void OnHealthChanged(int oldHealth, int newHealth)
    {
        if (newHealth > 0 && isDead)
        {
            isDead = false;
            EnableCombat(true);
        }
        if (newHealth <= 0 && !isDead) HandleDeath();
    }

    private void HandleDeath()
    {
        if (isDead) return;
        isDead = true;
        EnableCombat(false);

        if (!IsSpawned)
        {
            GameUIFlow ui = FindFirstObjectByType<GameUIFlow>();
            if (ui != null) ui.ShowResultsScreen();
        }
        else if (IsOwner)
        {
            GameUIFlow ui = FindFirstObjectByType<GameUIFlow>();
            if (ui != null) ui.ShowEliminatedMessage();
        }
    }

    private void EnableCombat(bool enabled)
    {
        PlayerMovement movement = GetComponent<PlayerMovement>();
        if (movement != null) movement.enabled = enabled;
        PlayerAttack attack = GetComponent<PlayerAttack>();
        if (attack != null) attack.enabled = enabled;
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null && !enabled) rb.linearVelocity = Vector2.zero;
    }
}
