using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerAttack : NetworkBehaviour
{
    public GameObject bulletPrefab;
    public Transform firePoint;
    [Min(.1f)] public float bulletSpeed = 8f;

    private Animator animator;

    private void Awake() => animator = GetComponent<Animator>();

    private void Update()
    {
        if (IsSpawned && !IsOwner) return;
        if (GameUIFlow.IsLocalInputBlocked) return;
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) Attack();
    }

    public void AttackButtonPressed() => Attack();

    private void Attack()
    {
        if (bulletPrefab == null || GameUIFlow.IsLocalInputBlocked) return;
        if (animator != null) animator.SetTrigger("AttackUp");

        if (!IsSpawned)
        {
            SpawnOfflineBullet();
            return;
        }

        if (!IsOwner) return;
        if (IsServer) SpawnNetworkBullet();
        else FireServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void FireServerRpc() => SpawnNetworkBullet();

    private void SpawnNetworkBullet()
    {
        if (!IsServer || bulletPrefab == null) return;
        Vector3 position = firePoint != null ? firePoint.position : transform.position + Vector3.up * .6f;
        GameObject bullet = Instantiate(bulletPrefab, position, Quaternion.identity);
        NetworkObject networkObject = bullet.GetComponent<NetworkObject>();
        Rigidbody2D body = bullet.GetComponent<Rigidbody2D>();
        if (networkObject == null || body == null)
        {
            Debug.LogError("Network player bullets need NetworkObject and Rigidbody2D components.", bullet);
            Destroy(bullet);
            return;
        }

        networkObject.SpawnWithOwnership(OwnerClientId);
        body.linearVelocity = Vector2.up * bulletSpeed;
        if (IsHost) animator?.SetTrigger("AttackUp");
        AttackVisualClientRpc();
    }

    [Rpc(SendTo.NotServer)]
    private void AttackVisualClientRpc()
    {
        if (animator != null) animator.SetTrigger("AttackUp");
    }

    private void SpawnOfflineBullet()
    {
        Vector3 position = firePoint != null ? firePoint.position : transform.position + Vector3.up * .6f;
        GameObject bullet = Instantiate(bulletPrefab, position, Quaternion.identity);
        Rigidbody2D body = bullet.GetComponent<Rigidbody2D>();
        if (body != null) body.linearVelocity = Vector2.up * bulletSpeed;
    }
}
