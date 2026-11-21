using Unity.Netcode;
using UnityEngine;

public class EnemyBullet : NetworkBehaviour
{
    public int damage = 1;
    public float lifeTime = 3f;

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            Invoke(nameof(DespawnBullet), lifeTime);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (IsSpawned && !IsServer) return;

        // Przeciwnicy mają EnemyHealth, a gracze Health – pocisk trafi tylko gracza
        Health player = collision.GetComponent<Health>();
        if (player != null)
        {
            player.TakeDamage(damage);
            DespawnBullet();
        }
    }

    private void DespawnBullet()
    {
        if (IsServer && IsSpawned)
        {
            NetworkObject.Despawn();
        }
    }
}