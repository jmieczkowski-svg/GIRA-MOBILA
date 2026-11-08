using Unity.Netcode;
using UnityEngine;

public class EnemySpawner : NetworkBehaviour
{
    public GameObject enemyPrefab;
    public float spawnInterval = 3f;
    private float timer;

    void Update()
    {
        // ZASADA HOSTA:
        // Jeśli nie jesteśmy Hostem/Serwerem, nic nie spawnujemy!
        if (!IsServer) return;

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

        // Losowa pozycja wokół mapy
        Vector3 spawnPos = new Vector3(Random.Range(-8f, 8f), Random.Range(-4f, 4f), 0f);

        // 1. Host tworzy obiekt u siebie na scenie:
        GameObject enemy = Instantiate(enemyPrefab, spawnPos, Quaternion.identity);

        // 2. Netcode automatycznie klonuje tego potwora na telefon Clienta:
        NetworkObject netObj = enemy.GetComponent<NetworkObject>();
        if (netObj != null)
        {
            netObj.Spawn();
        }
    }
}