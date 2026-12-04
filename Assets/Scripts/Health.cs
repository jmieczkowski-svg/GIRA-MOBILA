using Unity.Netcode;
using UnityEngine;

public class Health : NetworkBehaviour
{
    public int maxHealth = 5;
    public float invulnerabilityTime = 0.8f; // Ochrona przed utratą całego HP w 1 sekundę

    public NetworkVariable<int> currentHealth = new NetworkVariable<int>(
        5,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private float lastDamageTime = -10f;
    private bool isDead = false;

    private void Start()
    {
        if (!IsSpawned)
        {
            currentHealth.Value = maxHealth;
        }
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            currentHealth.Value = maxHealth;
        }

        currentHealth.OnValueChanged += OnHealthChanged;
    }

    public override void OnNetworkDespawn()
    {
        currentHealth.OnValueChanged -= OnHealthChanged;
    }

    public void TakeDamage(int damage)
    {
        // Obrażenia nalicza wyłącznie serwer/host
        if (IsSpawned && !IsServer) return;
        if (isDead) return;

        // Krótki cooldown między trafieniami
        if (Time.time - lastDamageTime < invulnerabilityTime) return;
        lastDamageTime = Time.time;

        currentHealth.Value = Mathf.Max(0, currentHealth.Value - damage);
        if (!IsSpawned && currentHealth.Value <= 0)
        {
            HandleGameOver();
        }
    }

    private void OnHealthChanged(int oldHealth, int newHealth)
    {
        Debug.Log($"HP gracza: {newHealth}/{maxHealth}");

        if (newHealth <= 0 && !isDead)
        {
            HandleGameOver();
        }
    }

    private void HandleGameOver()
    {
        isDead = true;

        // Zatrzymaj ruch postaci
        PlayerMovement movement = GetComponent<PlayerMovement>();
        if (movement != null) movement.enabled = false;

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        if (!IsSpawned)
        {
            GameUIFlow offlineUi = FindFirstObjectByType<GameUIFlow>();
            if (offlineUi != null) offlineUi.ShowResultsScreen();
            return;
        }

        // Pokaż panel Game Over tylko temu graczowi, który zginął
        if (IsOwner)
        {
            Debug.Log("GAME OVER!");
            Canvas canvas = FindFirstObjectByType<Canvas>();
            if (canvas != null)
            {
                Transform gameOverPanel = canvas.transform.Find("GameOverPanel");
                if (gameOverPanel != null)
                {
                    gameOverPanel.gameObject.SetActive(true);
                }
            }
        }
    }
}
