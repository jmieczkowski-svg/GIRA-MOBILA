using Unity.Netcode;
using UnityEngine;

public class EnemySpawner : NetworkBehaviour
{
    public GameObject enemyPrefab;
    public GameObject[] enemyPrefabs;
    [Min(.1f)] public float spawnInterval = 4.2f;
    [Min(.1f)] public float minimumSpawnInterval = 3f;
    [Min(0f)] public float difficultyIncrease = .08f;
    [Min(1f)] public float difficultyEverySeconds = 15f;
    [Min(1)] public int maximumAliveEnemies = 12;
    [Range(.1f, 1f)] public float twoPlayerSpawnIntervalMultiplier = .55f;
    [Min(1f)] public float twoPlayerEnemyCapMultiplier = 2f;
    [Min(1f)] public float minimumSpawnDistance = 9f;
    [Min(1f)] public float maximumSpawnDistance = 12f;

    private float spawnTimer;
    private float difficultyTimer;
    private float currentSpawnInterval;

    private void OnEnable() => currentSpawnInterval = Mathf.Max(minimumSpawnInterval, spawnInterval);

    private void Update()
    {
        bool networkActive = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        if (networkActive)
        {
            if (!IsServer) return;
            PlayerMovement hostPlayer = PlayerMovement.FindHostPlayer();
            if (hostPlayer == null || hostPlayer.RoundState.Value != 1) return;
        }

        difficultyTimer += Time.deltaTime;
        while (difficultyTimer >= difficultyEverySeconds)
        {
            difficultyTimer -= difficultyEverySeconds;
            currentSpawnInterval = Mathf.Max(minimumSpawnInterval, currentSpawnInterval - difficultyIncrease);
        }

        int activePlayers = CountAlivePlayers(networkActive);
        if (activePlayers == 0) return;
        float playerMultiplier = activePlayers > 1 ? twoPlayerSpawnIntervalMultiplier : 1f;
        float effectiveSpawnInterval = Mathf.Max(.1f, currentSpawnInterval * playerMultiplier);

        spawnTimer += Time.deltaTime;
        if (spawnTimer < effectiveSpawnInterval) return;
        spawnTimer = 0f;
        int enemyCap = activePlayers > 1
            ? Mathf.CeilToInt(maximumAliveEnemies * twoPlayerEnemyCapMultiplier)
            : maximumAliveEnemies;
        SpawnEnemy(networkActive, enemyCap);
    }

    private int CountAlivePlayers(bool networkActive)
    {
        int count = 0;
        foreach (PlayerMovement player in PlayerMovement.Players)
            if (player != null && player.enabled && player.IsAlive && (!networkActive || player.IsSpawned)) count++;
        return count;
    }

    private void SpawnEnemy(bool networkActive, int enemyCap)
    {
        EnemyHealth[] alive = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
        if (alive.Length >= enemyCap) return;

        GameObject prefab = ChoosePrefab();
        if (prefab == null) return;

        PlayerMovement target = ChooseSpawnTarget();
        if (target == null) return;

        Vector2 direction = Random.insideUnitCircle.normalized;
        if (direction.sqrMagnitude < .001f) direction = Vector2.right;
        float distance = Random.Range(minimumSpawnDistance, Mathf.Max(minimumSpawnDistance, maximumSpawnDistance));
        Vector3 position = target.transform.position + (Vector3)(direction * distance);
        GameObject enemy = Instantiate(prefab, position, Quaternion.identity);

        if (!networkActive) return;
        NetworkObject networkObject = enemy.GetComponent<NetworkObject>();
        if (networkObject == null)
        {
            Debug.LogError($"Enemy prefab '{prefab.name}' needs a NetworkObject component.", prefab);
            Destroy(enemy);
            return;
        }
        networkObject.Spawn(true);
    }

    private static PlayerMovement ChooseSpawnTarget()
    {
        PlayerMovement selected = null;
        int eligibleCount = 0;
        foreach (PlayerMovement candidate in PlayerMovement.Players)
        {
            if (candidate == null || !candidate.enabled || !candidate.IsAlive) continue;
            eligibleCount++;
            if (Random.Range(0, eligibleCount) == 0) selected = candidate;
        }
        return selected;
    }

    private GameObject ChoosePrefab()
    {
        if (enemyPrefabs != null && enemyPrefabs.Length > 0)
        {
            int start = Random.Range(0, enemyPrefabs.Length);
            for (int i = 0; i < enemyPrefabs.Length; i++)
            {
                GameObject candidate = enemyPrefabs[(start + i) % enemyPrefabs.Length];
                if (candidate != null) return candidate;
            }
        }
        return enemyPrefab;
    }
}
