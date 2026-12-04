using Unity.Netcode;
using UnityEngine;

public class EnemyMeleeAttack : NetworkBehaviour
{
    public int damage = 1;

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (IsSpawned && !IsServer) return;

        Health player = collision.gameObject.GetComponentInParent<Health>();
        if (player != null)
        {
            player.TakeDamage(damage);
        }
    }
}
