using Unity.Netcode;
using UnityEngine;

public class EnemyMovement : NetworkBehaviour
{
    public float moveSpeed = 2f;
    public Transform target;

    private Rigidbody2D rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.gravityScale = 0f;
        }
    }

    private void FixedUpdate()
    {
        // W sieci ruchem przeciwników zarządza wyłącznie Host/Serwer
        if (IsSpawned && !IsServer) return;

        FindClosestPlayer();

        if (target == null)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 direction = ((Vector2)target.position - (Vector2)transform.position).normalized;

        if (rb != null)
        {
            rb.linearVelocity = direction * moveSpeed;
        }
        else
        {
            transform.position += (Vector3)(direction * moveSpeed * Time.fixedDeltaTime);
        }
    }

    private void FindClosestPlayer()
    {
        PlayerMovement[] players = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);

        Transform closest = null;
        float minDistance = Mathf.Infinity;

        foreach (PlayerMovement player in players)
        {
            if (player == null) continue;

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