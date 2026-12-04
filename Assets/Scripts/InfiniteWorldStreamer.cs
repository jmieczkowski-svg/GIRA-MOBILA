using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Streams a bounded pool of background chunks and deterministic environment props
/// around the offline player. Network sessions are left to the multiplayer owner.
/// </summary>
public sealed class InfiniteWorldStreamer : MonoBehaviour
{
    [SerializeField] private SpriteRenderer groundTemplate;
    [SerializeField] private GameObject staticEnvironmentRoot;
    [SerializeField] private GameObject[] environmentPrefabs;
    [SerializeField] private Vector2 chunkSize = new Vector2(20f, 11f);
    [SerializeField, Range(1, 3)] private int chunkRadius = 1;
    [SerializeField, Min(0)] private int minimumPropsPerChunk = 2;
    [SerializeField, Min(0)] private int maximumPropsPerChunk = 4;
    [SerializeField, Min(0f)] private float playerSafeRadius = 3f;
    [SerializeField] private int worldSeed = 27491;

    private sealed class ChunkSlot
    {
        public Vector2Int coordinate;
        public bool assigned;
        public GameObject ground;
        public readonly List<PooledProp> props = new List<PooledProp>();
    }

    private sealed class PooledProp
    {
        public GameObject prefab;
        public GameObject instance;
    }

    private readonly List<ChunkSlot> chunks = new List<ChunkSlot>();
    private readonly Dictionary<GameObject, Stack<GameObject>> propPools = new Dictionary<GameObject, Stack<GameObject>>();
    private readonly HashSet<Vector2Int> requiredChunks = new HashSet<Vector2Int>();
    private readonly List<Vector2Int> missingChunks = new List<Vector2Int>();
    private Transform player;
    private Transform streamedRoot;
    private Vector2Int currentCenter;
    private bool hasCenter;
    private bool streaming;
    private float nextPlayerScanTime;
    private bool originalGroundEnabled;
    private bool originalDecorationsActive;

    private void Update()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            StopStreaming();
            player = null;
            return;
        }

        if (player == null && Time.unscaledTime >= nextPlayerScanTime)
        {
            nextPlayerScanTime = Time.unscaledTime + .5f;
            FindOfflinePlayer();
        }

        if (player == null)
        {
            StopStreaming();
            return;
        }

        if (!streaming && !StartStreaming()) return;
        UpdateChunkWindow();
    }

    private void FindOfflinePlayer()
    {
        PlayerMovement[] players = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        foreach (PlayerMovement candidate in players)
        {
            if (candidate.IsSpawned) continue;
            player = candidate.transform;
            return;
        }
    }

    private bool StartStreaming()
    {
        if (groundTemplate == null || groundTemplate.sprite == null || environmentPrefabs == null || environmentPrefabs.Length == 0)
            return false;

        originalGroundEnabled = groundTemplate.enabled;
        originalDecorationsActive = staticEnvironmentRoot != null && staticEnvironmentRoot.activeSelf;
        groundTemplate.enabled = false;
        if (staticEnvironmentRoot != null) staticEnvironmentRoot.SetActive(false);

        GameObject root = new GameObject("StreamedWorld");
        root.transform.SetParent(transform, false);
        streamedRoot = root.transform;
        hasCenter = false;
        streaming = true;
        return true;
    }

    private void StopStreaming()
    {
        if (!streaming) return;

        for (int i = 0; i < chunks.Count; i++) ReleaseChunk(chunks[i]);
        chunks.Clear();
        if (streamedRoot != null) Destroy(streamedRoot.gameObject);
        streamedRoot = null;
        propPools.Clear();
        if (groundTemplate != null) groundTemplate.enabled = originalGroundEnabled;
        if (staticEnvironmentRoot != null) staticEnvironmentRoot.SetActive(originalDecorationsActive);
        streaming = false;
        hasCenter = false;
    }

    private void UpdateChunkWindow()
    {
        float width = Mathf.Max(1f, chunkSize.x);
        float height = Mathf.Max(1f, chunkSize.y);
        Vector2Int center = new Vector2Int(
            Mathf.FloorToInt((player.position.x + width * .5f) / width),
            Mathf.FloorToInt((player.position.y + height * .5f) / height));

        if (hasCenter && center == currentCenter) return;
        currentCenter = center;
        hasCenter = true;

        requiredChunks.Clear();
        missingChunks.Clear();
        for (int y = -chunkRadius; y <= chunkRadius; y++)
        {
            for (int x = -chunkRadius; x <= chunkRadius; x++)
            {
                Vector2Int coordinate = center + new Vector2Int(x, y);
                requiredChunks.Add(coordinate);
                if (!HasChunk(coordinate)) missingChunks.Add(coordinate);
            }
        }

        for (int i = 0; i < chunks.Count; i++)
        {
            if (chunks[i].assigned && !requiredChunks.Contains(chunks[i].coordinate))
                ReleaseChunk(chunks[i]);
        }

        for (int i = 0; i < missingChunks.Count; i++)
        {
            ChunkSlot slot = GetFreeChunkSlot();
            if (slot == null) break;
            AssignChunk(slot, missingChunks[i]);
        }
    }

    private bool HasChunk(Vector2Int coordinate)
    {
        for (int i = 0; i < chunks.Count; i++)
            if (chunks[i].assigned && chunks[i].coordinate == coordinate) return true;
        return false;
    }

    private ChunkSlot GetFreeChunkSlot()
    {
        for (int i = 0; i < chunks.Count; i++)
            if (!chunks[i].assigned) return chunks[i];

        int side = chunkRadius * 2 + 1;
        if (chunks.Count >= side * side) return null;

        ChunkSlot slot = new ChunkSlot();
        slot.ground = CreateGroundTile();
        chunks.Add(slot);
        return slot;
    }

    private GameObject CreateGroundTile()
    {
        GameObject tile = new GameObject("GroundChunk");
        tile.transform.SetParent(streamedRoot, false);
        SpriteRenderer renderer = tile.AddComponent<SpriteRenderer>();
        renderer.sprite = groundTemplate.sprite;
        renderer.color = groundTemplate.color;
        renderer.sharedMaterial = groundTemplate.sharedMaterial;
        renderer.sortingLayerID = groundTemplate.sortingLayerID;
        renderer.sortingOrder = groundTemplate.sortingOrder;
        renderer.drawMode = SpriteDrawMode.Simple;
        tile.transform.localScale = new Vector3(chunkSize.x, chunkSize.y, 1f);
        return tile;
    }

    private void AssignChunk(ChunkSlot slot, Vector2Int coordinate)
    {
        slot.coordinate = coordinate;
        slot.assigned = true;
        slot.ground.transform.position = new Vector3(coordinate.x * chunkSize.x, coordinate.y * chunkSize.y, 0f);
        slot.ground.SetActive(true);

        System.Random random = new System.Random(ChunkSeed(coordinate));
        int min = Mathf.Max(0, minimumPropsPerChunk);
        int max = Mathf.Max(min, maximumPropsPerChunk);
        int count = random.Next(min, max + 1);
        float padding = 1f;

        for (int i = 0; i < count; i++)
        {
            GameObject prefab = environmentPrefabs[random.Next(environmentPrefabs.Length)];
            if (prefab == null) continue;

            Vector3 position = Vector3.zero;
            bool foundPosition = false;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float x = coordinate.x * chunkSize.x + (float)random.NextDouble() * (chunkSize.x - padding * 2f)
                    - chunkSize.x * .5f + padding;
                float y = coordinate.y * chunkSize.y + (float)random.NextDouble() * (chunkSize.y - padding * 2f)
                    - chunkSize.y * .5f + padding;
                position = new Vector3(x, y, 0f);
                bool clear = coordinate != Vector2Int.zero || Vector2.Distance(position, player.position) >= playerSafeRadius;
                if (clear)
                {
                    foundPosition = true;
                    break;
                }
            }
            if (!foundPosition) continue;

            GameObject instance = GetProp(prefab);
            instance.transform.SetParent(streamedRoot, true);
            instance.transform.position = position;
            instance.SetActive(true);
            slot.props.Add(new PooledProp { prefab = prefab, instance = instance });
        }
    }

    private GameObject GetProp(GameObject prefab)
    {
        if (propPools.TryGetValue(prefab, out Stack<GameObject> pool) && pool.Count > 0)
            return pool.Pop();
        return Instantiate(prefab, streamedRoot);
    }

    private void ReleaseChunk(ChunkSlot slot)
    {
        for (int i = 0; i < slot.props.Count; i++)
        {
            PooledProp prop = slot.props[i];
            if (prop.instance == null) continue;
            prop.instance.SetActive(false);
            prop.instance.transform.SetParent(streamedRoot, false);
            if (!propPools.TryGetValue(prop.prefab, out Stack<GameObject> pool))
            {
                pool = new Stack<GameObject>();
                propPools.Add(prop.prefab, pool);
            }
            pool.Push(prop.instance);
        }
        slot.props.Clear();
        if (slot.ground != null) slot.ground.SetActive(false);
        slot.assigned = false;
    }

    private int ChunkSeed(Vector2Int coordinate)
    {
        unchecked
        {
            int hash = worldSeed;
            hash = hash * 486187739 + coordinate.x * 16777619;
            hash = hash * 486187739 + coordinate.y * 486187739;
            return hash;
        }
    }

    private void OnDisable()
    {
        StopStreaming();
    }
}
