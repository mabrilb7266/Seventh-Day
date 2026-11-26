using System.Collections.Generic;
using UnityEngine;

public class SpaceVisualSpawner : MonoBehaviour
{
    [System.Serializable]
    public class VisualSpawnGroup
    {
        public string groupId;
        [Tooltip("Sprites to randomly pick from (e.g. Aseprite star/orb sprites). If empty, a basic pixel sprite is generated.")]
        public Sprite[] sprites;
        public Color[] tintPalette = new Color[]
        {
            new Color(1.0f, 0.96f, 0.85f, 1f),
            new Color(0.80f, 0.90f, 1.0f, 1f),
            new Color(1.0f, 1.0f, 1.0f, 1f)
        };
        [Header("Density & Spread")]
        [Tooltip("Multiplies targetCount so each skill level populates a fuller starfield.")]
        [Min(1)] public int objectsMultiplier = 8;
        [Tooltip("Used as fallback area radius if camera bounds aren't available.")]
        public float spawnRadius = 6f;
        [Tooltip("Spread factor (0.1 to 1.0) across the visible camera area.")]
        [Range(0.1f, 1f)] public float screenCoverage = 0.95f;
        public float minScale = 0.25f;
        public float maxScale = 0.55f;

        [Header("Centered / Fixed Placement")]
        [Tooltip("If true, places the object at spaceCenter (+ centerOffset) instead of scattering across the background.")]
        public bool centerInSpace = false;
        [Tooltip("Offset applied when centerInSpace is enabled.")]
        public Vector2 centerOffset = Vector2.zero;
        [Tooltip("If true, ignores objectsMultiplier and uses targetCount directly (or caps to 1 when centerInSpace is active).")]
        public bool exactCount = false;

        [Header("Glow / Twinkle Effect")]
        public float glowSpeed = 2.4f;
        [Range(0f, 0.5f)] public float glowScaleAmount = 0.18f;
        [Range(0f, 0.8f)] public float glowAlphaAmount = 0.35f;
        [Tooltip("HDR brightness boost for URP Bloom (1 = normal, >1 = glows if Post-Processing/Bloom is active).")]
        public float hdrGlowBoost = 1.35f;
        public int sortingOrder = 5;
    }

    private class SpawnedSpaceObject
    {
        public string groupId;
        public Transform transform;
        public SpriteRenderer renderer;
        public Color baseColor;
        public float baseScale;
        public float pulseOffset;
        public float glowSpeed;
        public float glowScaleAmount;
        public float glowAlphaAmount;
        public float hdrGlowBoost;
        public float spawnAnimTimer;
        public float spawnAnimDuration;
    }

    [Header("References")]
    [SerializeField] private Transform spaceCenter;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private bool fillCameraBackground = true;
    [SerializeField] private float cameraMargin = 0.45f;
    [SerializeField] private ParticleSystem onSpawnBurst;
    [SerializeField] private int burstParticlesPerSpawn = 12;
    [SerializeField] private float spawnPopDuration = 0.35f;
    [SerializeField] private List<VisualSpawnGroup> groups = new List<VisualSpawnGroup>();

    private readonly List<SpawnedSpaceObject> spawnedObjects = new List<SpawnedSpaceObject>();
    private Sprite fallbackPixelSprite;

    private void Awake()
    {
        if (spaceCenter == null)
            spaceCenter = transform;

        if (targetCamera == null)
            targetCamera = Camera.main;

        Texture2D tex = new Texture2D(1, 1);
        tex.filterMode = FilterMode.Point;
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        fallbackPixelSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
    }

    private void Update()
    {
        for (int i = 0; i < spawnedObjects.Count; i++)
        {
            SpawnedSpaceObject obj = spawnedObjects[i];
            if (obj.transform == null) continue;

            // Entrada suave (pop-in)
            obj.spawnAnimTimer += Time.unscaledDeltaTime;
            float popT = Mathf.Clamp01(obj.spawnAnimTimer / Mathf.Max(0.01f, obj.spawnAnimDuration));
            float popEase = 1f - Mathf.Pow(1f - popT, 3f);

            // Onda de glow (0 en valle, 1 en pico)
            float wave01 = (Mathf.Sin(Time.time * obj.glowSpeed + obj.pulseOffset) + 1f) * 0.5f;

            // Pulso sutil de tamaño
            float scaleMultiplier = 1f + (wave01 - 0.5f) * 2f * obj.glowScaleAmount;
            obj.transform.localScale = Vector3.one * (obj.baseScale * popEase * scaleMultiplier);

            // Pulso de brillo / alfa (y boost HDR opcional si usas Bloom en URP)
            if (obj.renderer != null)
            {
                float alpha = Mathf.Clamp01(obj.baseColor.a * (1f - obj.glowAlphaAmount * (1f - wave01)));
                float hdrMult = Mathf.Lerp(1f, Mathf.Max(1f, obj.hdrGlowBoost), wave01);

                Color c = obj.baseColor * hdrMult;
                c.a = alpha;
                obj.renderer.color = c;
            }
        }
    }

    public void SyncGroupCount(string groupId, int targetCount)
    {
        VisualSpawnGroup group = GetGroup(groupId);
        int desiredTotal = GetDesiredTotal(group, targetCount);

        int currentCount = 0;
        for (int i = 0; i < spawnedObjects.Count; i++)
        {
            if (spawnedObjects[i].groupId == groupId)
                currentCount++;
        }

        if (currentCount == desiredTotal) return;

        if (currentCount > desiredTotal)
        {
            ClearGroup(groupId);
            currentCount = 0;
        }

        if (group == null) return;

        int addedCount = 0;
        while (currentCount < desiredTotal)
        {
            SpawnSingle(group);
            currentCount++;
            addedCount++;
        }

        if (addedCount > 0 && onSpawnBurst != null && burstParticlesPerSpawn > 0)
        {
            Vector3 center = spaceCenter != null ? spaceCenter.position : transform.position;
            onSpawnBurst.transform.position = center;
            onSpawnBurst.Emit(burstParticlesPerSpawn * Mathf.Min(addedCount, 4));
        }
    }

    private int GetDesiredTotal(VisualSpawnGroup group, int targetCount)
    {
        int safeTarget = Mathf.Max(0, targetCount);
        if (group == null) return safeTarget;

        if (group.centerInSpace)
            return safeTarget > 0 ? 1 : 0;

        int mult = group.exactCount ? 1 : Mathf.Max(1, group.objectsMultiplier);
        return safeTarget * mult;
    }

    public void ClearAll()
    {
        for (int i = 0; i < spawnedObjects.Count; i++)
        {
            if (spawnedObjects[i].transform != null)
                Destroy(spawnedObjects[i].transform.gameObject);
        }
        spawnedObjects.Clear();
    }

    private void ClearGroup(string groupId)
    {
        for (int i = spawnedObjects.Count - 1; i >= 0; i--)
        {
            if (spawnedObjects[i].groupId == groupId)
            {
                if (spawnedObjects[i].transform != null)
                    Destroy(spawnedObjects[i].transform.gameObject);
                spawnedObjects.RemoveAt(i);
            }
        }
    }

    private VisualSpawnGroup GetGroup(string groupId)
    {
        for (int i = 0; i < groups.Count; i++)
        {
            if (groups[i].groupId == groupId)
                return groups[i];
        }
        return null;
    }

    private Vector3 GetUniformBackgroundPosition(VisualSpawnGroup group, float zPos)
    {
        Vector3 center = spaceCenter != null ? spaceCenter.position : Vector3.zero;

        if (group != null && group.centerInSpace)
        {
            return new Vector3(
                center.x + group.centerOffset.x,
                center.y + group.centerOffset.y,
                zPos
            );
        }

        if (targetCamera == null)
            targetCamera = Camera.main;

        if (fillCameraBackground && targetCamera != null)
        {
            float dist = Mathf.Abs(targetCamera.transform.position.z - zPos);
            Vector3 bl = targetCamera.ViewportToWorldPoint(new Vector3(0f, 0f, dist));
            Vector3 tr = targetCamera.ViewportToWorldPoint(new Vector3(1f, 1f, dist));

            float minX = Mathf.Min(bl.x, tr.x) + cameraMargin;
            float maxX = Mathf.Max(bl.x, tr.x) - cameraMargin;
            float minY = Mathf.Min(bl.y, tr.y) + cameraMargin;
            float maxY = Mathf.Max(bl.y, tr.y) - cameraMargin;

            float centerX = (minX + maxX) * 0.5f;
            float centerY = (minY + maxY) * 0.5f;
            float halfW = Mathf.Max(0.1f, (maxX - minX) * 0.5f * group.screenCoverage);
            float halfH = Mathf.Max(0.1f, (maxY - minY) * 0.5f * group.screenCoverage);

            return new Vector3(
                Random.Range(centerX - halfW, centerX + halfW),
                Random.Range(centerY - halfH, centerY + halfH),
                zPos
            );
        }

        float radius = Mathf.Max(0.5f, group.spawnRadius) * group.screenCoverage;
        return new Vector3(
            center.x + Random.Range(-radius, radius),
            center.y + Random.Range(-radius, radius),
            zPos
        );
    }

    private void SpawnSingle(VisualSpawnGroup group)
    {
        GameObject go = new GameObject($"SpaceStar_{group.groupId}");
        go.transform.SetParent(transform);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        if (group.sprites != null && group.sprites.Length > 0 && group.sprites[0] != null)
            sr.sprite = group.sprites[Random.Range(0, group.sprites.Length)];
        else
            sr.sprite = fallbackPixelSprite;

        Color chosenColor = (group.tintPalette != null && group.tintPalette.Length > 0)
            ? group.tintPalette[Random.Range(0, group.tintPalette.Length)]
            : Color.white;

        sr.sortingOrder = group.sortingOrder;
        sr.color = chosenColor;

        float zPos = spaceCenter != null ? spaceCenter.position.z : 0f;
        Vector3 pos = GetUniformBackgroundPosition(group, zPos);
        float scale = group.centerInSpace
            ? group.maxScale
            : Random.Range(group.minScale, group.maxScale);

        go.transform.position = pos;
        go.transform.localScale = Vector3.zero;

        spawnedObjects.Add(new SpawnedSpaceObject
        {
            groupId = group.groupId,
            transform = go.transform,
            renderer = sr,
            baseColor = chosenColor,
            baseScale = scale,
            pulseOffset = Random.Range(0f, Mathf.PI * 2f),
            glowSpeed = group.centerInSpace
                ? Mathf.Max(0.2f, group.glowSpeed)
                : Mathf.Max(0.2f, group.glowSpeed * Random.Range(0.75f, 1.35f)),
            glowScaleAmount = group.glowScaleAmount,
            glowAlphaAmount = group.glowAlphaAmount,
            hdrGlowBoost = group.hdrGlowBoost,
            spawnAnimTimer = 0f,
            spawnAnimDuration = Mathf.Max(0.05f, spawnPopDuration)
        });
    }
}