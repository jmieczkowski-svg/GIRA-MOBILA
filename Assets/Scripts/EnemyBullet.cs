using Unity.Netcode;
using UnityEngine;

public class EnemyBullet : NetworkBehaviour
{
    public int damage = 1;
    public float lifeTime = 3f;

    private void Start()
    {
        bool networkActive = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        if (!networkActive) Destroy(gameObject, lifeTime);
    }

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
        Health player = collision.GetComponentInParent<Health>();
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
        else if (!IsSpawned)
        {
            Destroy(gameObject);
        }
    }
}
