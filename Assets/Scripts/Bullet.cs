using Unity.Netcode;
using UnityEngine;

public class Bullet : NetworkBehaviour
{
    [Min(1)] public int damage = 1;
    [Min(.1f)] public float lifeTime = 3f;

    private Rigidbody2D rb;

    private void Awake() => rb = GetComponent<Rigidbody2D>();

    private void Start()
    {
        bool networkActive = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        if (!networkActive) Destroy(gameObject, lifeTime);
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer) Invoke(nameof(Despawn), lifeTime);
        if (rb != null && !IsServer) rb.bodyType = RigidbodyType2D.Kinematic;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (IsSpawned && !IsServer) return;
        EnemyHealth enemy = collision.GetComponentInParent<EnemyHealth>();
        if (enemy == null) return;

        enemy.TakeDamage(damage, IsSpawned ? OwnerClientId : NetworkManager.ServerClientId);
        if (IsSpawned) Despawn();
        else Destroy(gameObject);
    }

    private void Despawn()
    {
        if (IsServer && IsSpawned) NetworkObject.Despawn(true);
        else if (!IsSpawned) Destroy(gameObject);
    }
}
