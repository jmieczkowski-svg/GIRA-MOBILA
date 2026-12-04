using Unity.Netcode;
using UnityEngine;

public class EnemyMovement : NetworkBehaviour
{
    [Min(0.1f)] public float moveSpeed = 2f;
    public Transform target;

    private Rigidbody2D rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb != null) rb.gravityScale = 0f;
    }

    public override void OnNetworkSpawn()
    {
        if (rb != null && !IsServer) rb.bodyType = RigidbodyType2D.Kinematic;
    }

    private void FixedUpdate()
    {
        if (IsSpawned && !IsServer) return;
        target = FindClosestPlayer(transform.position)?.transform;
        if (target == null)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 direction = ((Vector2)target.position - (Vector2)transform.position).normalized;
        if (rb != null) rb.linearVelocity = direction * moveSpeed;
        else transform.position += (Vector3)(direction * moveSpeed * Time.fixedDeltaTime);
    }

    public static PlayerMovement FindClosestPlayer(Vector2 position)
    {
        PlayerMovement closest = null;
        float minimumDistanceSquared = float.PositiveInfinity;
        foreach (PlayerMovement player in PlayerMovement.Players)
        {
            if (player == null || !player.enabled || !player.IsAlive) continue;
            float distanceSquared = ((Vector2)player.transform.position - position).sqrMagnitude;
            if (distanceSquared < minimumDistanceSquared)
            {
                minimumDistanceSquared = distanceSquared;
                closest = player;
            }
        }
        return closest;
    }
}
