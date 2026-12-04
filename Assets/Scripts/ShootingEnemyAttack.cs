using Unity.Netcode;
using UnityEngine;

public class ShootingEnemyAttack : NetworkBehaviour
{
    public GameObject bulletPrefab;
    public Transform firePoint;
    public Transform target;
    public float attackInterval = 2f;
    public float bulletSpeed = 5f;
    public float shootRange = 12f;

    private float attackTimer;

    void Update()
    {
        bool networkSessionActive = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        // W sieci strzela wyłącznie Host/Serwer; w trybie offline przeciwnik działa lokalnie.
        if (networkSessionActive && IsSpawned && !IsServer) return;
        if (bulletPrefab == null) return;

        FindClosestPlayer();
        if (target == null) return;

        // Nie strzelaj, jeśli gracz jest poza zasięgiem
        if (Vector2.Distance(transform.position, target.position) > shootRange)
            return;

        attackTimer += Time.deltaTime;

        if (attackTimer >= attackInterval)
        {
            attackTimer = 0f;
            Shoot();
        }
    }

    void Shoot()
    {
        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        Vector2 direction = ((Vector2)target.position - (Vector2)spawnPos).normalized;

        // Jeśli nie przypiszesz FirePoint, pocisk powstanie lekko przed wrogiem
        if (firePoint == null)
        {
            spawnPos += (Vector3)(direction * 0.6f);
        }

        GameObject bullet = Instantiate(bulletPrefab, spawnPos, Quaternion.identity);

        // Wysłanie pocisku przez sieć do wszystkich graczy
        NetworkObject netObj = bullet.GetComponent<NetworkObject>();
        bool networkSessionActive = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        if (networkSessionActive && netObj != null)
        {
            netObj.Spawn();
        }

        Rigidbody2D rb = bullet.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.gravityScale = 0f;
            rb.linearVelocity = direction * bulletSpeed;
        }
    }

    void FindClosestPlayer()
    {
        PlayerMovement[] players = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        Transform closest = null;
        float minDistance = Mathf.Infinity;

        foreach (PlayerMovement player in players)
        {
            // Pomijaj graczy, którzy mają już Game Over (wyłączony PlayerMovement)
            if (player == null || !player.enabled) continue;

            float dist = Vector2.Distance(transform.position, player.transform.position);
            if (dist < minDistance)
            {
                minDistance = dist;
                closest = player.transform;
            }
        }

        target = closest;
    }
}
