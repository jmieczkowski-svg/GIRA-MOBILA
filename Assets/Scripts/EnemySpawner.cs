using Unity.Netcode;
using UnityEngine;

public class EnemySpawner : NetworkBehaviour
{
    public GameObject enemyPrefab;
    public float spawnInterval = 3f;
    [Min(1f)] public float offlineMinSpawnDistance = 9f;
    [Min(1f)] public float offlineMaxSpawnDistance = 12f;
    private float timer;

    void Update()
    {
        // W sieci przeciwników tworzy wyłącznie host. Poza sesją sieciową
        // spawner działa w trybie solo offline.
        bool networkSessionActive = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        if (networkSessionActive && !IsServer) return;

        timer += Time.deltaTime;

        if (timer >= spawnInterval)
        {
            timer = 0f;
            SpawnEnemy();
        }
    }

    void SpawnEnemy()
    {
        if (enemyPrefab == null) return;

        bool networkSessionActive = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        Vector3 spawnPos;
        if (networkSessionActive)
        {
            // Zachowaj dotychczasowe zachowanie ścieżki sieciowej.
            spawnPos = new Vector3(Random.Range(-8f, 8f), Random.Range(-4f, 4f), 0f);
        }
        else
        {
            PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
            if (player == null) return;

            Vector2 direction = Random.insideUnitCircle;
            if (direction.sqrMagnitude < .001f) direction = Vector2.right;
            float distance = Random.Range(offlineMinSpawnDistance, Mathf.Max(offlineMinSpawnDistance, offlineMaxSpawnDistance));
            spawnPos = player.transform.position + (Vector3)(direction.normalized * distance);
        }

        // 1. Host tworzy obiekt u siebie na scenie:
        GameObject enemy = Instantiate(enemyPrefab, spawnPos, Quaternion.identity);

        // 2. Netcode automatycznie klonuje tego potwora na telefon Clienta:
        NetworkObject netObj = enemy.GetComponent<NetworkObject>();
        if (networkSessionActive && netObj != null)
        {
            netObj.Spawn();
        }
    }
}
