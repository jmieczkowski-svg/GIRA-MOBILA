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
        if (IsSpawned && !IsServer) return;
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
        if (IsSpawned)
        {
            if (netObj == null)
            {
                Debug.LogError("Enemy bullet prefab needs a NetworkObject component.", bullet);
                Destroy(bullet);
                return;
            }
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
        PlayerMovement closest = EnemyMovement.FindClosestPlayer(transform.position);
        target = closest != null ? closest.transform : null;
    }
}
