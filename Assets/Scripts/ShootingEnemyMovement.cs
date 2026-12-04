using Unity.Netcode;
using UnityEngine;

public class ShootingEnemyMovement : NetworkBehaviour
{
    public Transform target;
    [Min(0.1f)] public float moveSpeed = 1.5f;
    [Min(0f)] public float stopDistance = 4f;

    private void FixedUpdate()
    {
        if (IsSpawned && !IsServer) return;
        PlayerMovement player = EnemyMovement.FindClosestPlayer(transform.position);
        target = player != null ? player.transform : null;
        if (target == null) return;

        Vector2 offset = (Vector2)target.position - (Vector2)transform.position;
        float distance = offset.magnitude;
        if (distance < .001f) return;
        float direction = distance > stopDistance ? 1f : -1f;
        transform.position += (Vector3)(offset / distance * direction * moveSpeed * Time.fixedDeltaTime);
    }
}
