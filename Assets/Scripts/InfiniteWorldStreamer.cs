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
    [SerializeField, Min(0f)] private float minimumPropSpacing = 3f;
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
    private Sprite generatedGroundSprite;
    private Texture2D generatedGroundTexture;
    private readonly HashSet<GameObject> invalidPropPrefabs = new HashSet<GameObject>();
    private readonly HashSet<GameObject> reportedInvalidPropPrefabs = new HashSet<GameObject>();
    [SerializeField] private Color flatGroundColor = new Color32(49, 43, 59, 255);

    private void Update()
    {
        if (player == null && Time.unscaledTime >= nextPlayerScanTime)
        {
            nextPlayerScanTime = Time.unscaledTime + .5f;
            FindLocalPlayer();
        }

        if (player == null)
        {
            StopStreaming();
            return;
        }

        if (!streaming && !StartStreaming()) return;
        UpdateChunkWindow();
    }

    private void FindLocalPlayer()
    {
        PlayerMovement candidate = PlayerMovement.FindLocalPlayer();
        if (candidate != null) player = candidate.transform;
    }

    private bool StartStreaming()
    {
        if (groundTemplate == null || environmentPrefabs == null || environmentPrefabs.Length == 0)
            return false;

        if (groundTemplate.sprite == null) CreateFallbackGround();
        if (groundTemplate.sprite == null) return false;

        originalGroundEnabled = groundTemplate.enabled;
        originalDecorationsActive = staticEnvironmentRoot != null && staticEnvironmentRoot.activeSelf;
        if (generatedGroundSprite != null)
        {
            groundTemplate.drawMode = SpriteDrawMode.Simple;
            groundTemplate.transform.localScale = new Vector3(chunkSize.x, chunkSize.y, 1f);
        }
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
        invalidPropPrefabs.Clear();
        reportedInvalidPropPrefabs.Clear();
        if (groundTemplate != null) groundTemplate.enabled = originalGroundEnabled;
        if (staticEnvironmentRoot != null) staticEnvironmentRoot.SetActive(originalDecorationsActive);
        streaming = false;
        hasCenter = false;
    }

    private void CreateFallbackGround()
    {
        const int textureSize = 1;
        generatedGroundTexture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false)
        {
            name = "GeneratedDarkGroundTile",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat,
            hideFlags = HideFlags.DontSave
        };

        // A single white texel lets the scene's SpriteRenderer tint define one
        // seamless flat ground color across every streamed chunk.
        generatedGroundTexture.SetPixel(0, 0, Color.white);
        generatedGroundTexture.Apply(false, true);
        generatedGroundSprite = Sprite.Create(generatedGroundTexture,
            new Rect(0, 0, textureSize, textureSize), new Vector2(.5f, .5f), textureSize);
        generatedGroundSprite.name = "GeneratedDarkGroundTile";
        generatedGroundSprite.hideFlags = HideFlags.DontSave;
        groundTemplate.sprite = generatedGroundSprite;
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
        renderer.color = generatedGroundSprite != null ? flatGroundColor : groundTemplate.color;
        renderer.sharedMaterial = groundTemplate.sharedMaterial;
        renderer.sortingLayerID = groundTemplate.sortingLayerID;
        renderer.sortingOrder = groundTemplate.sortingOrder;
        renderer.drawMode = generatedGroundSprite != null ? SpriteDrawMode.Simple : SpriteDrawMode.Tiled;
        if (generatedGroundSprite != null)
            tile.transform.localScale = new Vector3(chunkSize.x, chunkSize.y, 1f);
        else
            renderer.size = chunkSize;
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
        const int columns = 3;
        const int rows = 2;
        List<int> cells = new List<int>(columns * rows);
        for (int i = 0; i < columns * rows; i++) cells.Add(i);
        for (int i = cells.Count - 1; i > 0; i--)
        {
            int swapIndex = random.Next(i + 1);
            (cells[i], cells[swapIndex]) = (cells[swapIndex], cells[i]);
        }

        float cellWidth = chunkSize.x / columns;
        float cellHeight = chunkSize.y / rows;
        int placed = 0;
        for (int i = 0; i < cells.Count && placed < count; i++)
        {
            int column = cells[i] % columns;
            int row = cells[i] / columns;
            GameObject prefab = environmentPrefabs[random.Next(environmentPrefabs.Length)];
            if (prefab == null || invalidPropPrefabs.Contains(prefab)) continue;

            Vector3 position = Vector3.zero;
            bool foundPosition = false;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                float jitterX = ((float)random.NextDouble() - .5f) * cellWidth * .5f;
                float jitterY = ((float)random.NextDouble() - .5f) * cellHeight * .5f;
                float x = coordinate.x * chunkSize.x - chunkSize.x * .5f + (column + .5f) * cellWidth + jitterX;
                float y = coordinate.y * chunkSize.y - chunkSize.y * .5f + (row + .5f) * cellHeight + jitterY;
                position = new Vector3(x, y, 0f);
                // Keep the spawn area deterministic on every peer; both players begin near world origin.
                bool clear = coordinate != Vector2Int.zero || Vector2.Distance(position, Vector3.zero) >= playerSafeRadius;
                for (int propIndex = 0; clear && propIndex < slot.props.Count; propIndex++)
                {
                    Vector3 other = slot.props[propIndex].instance.transform.position;
                    if (Vector2.Distance(position, other) < minimumPropSpacing) clear = false;
                }
                if (!clear) continue;
                foundPosition = true;
                break;
            }
            if (!foundPosition) continue;

            GameObject instance;
            try
            {
                instance = GetProp(prefab);
            }
            catch (System.InvalidCastException)
            {
                invalidPropPrefabs.Add(prefab);
                if (reportedInvalidPropPrefabs.Add(prefab))
                    Debug.LogError($"Environment prefab '{prefab.name}' could not be instantiated and will be skipped. Re-save or replace this prefab asset.", prefab);
                continue;
            }
            if (instance == null) continue;
            instance.transform.SetParent(streamedRoot, true);
            instance.transform.position = position;
            instance.SetActive(true);
            slot.props.Add(new PooledProp { prefab = prefab, instance = instance });
            placed++;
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

    private void OnDestroy()
    {
        if (generatedGroundSprite != null) Destroy(generatedGroundSprite);
        if (generatedGroundTexture != null) Destroy(generatedGroundTexture);
    }
}
