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
            new Color(1.0f, 0.92f, 0.65f, 1f),
            new Color(0.65f, 0.85f, 1.0f, 1f),
            new Color(1.0f, 0.72f, 0.35f, 1f)
        };
        public float minScale = 0.25f;
        public float maxScale = 0.55f;
        public float spawnRadius = 3.2f;
        public float orbitSpeed = 0.12f;
        public int sortingOrder = 5;
    }

    private class SpawnedSpaceObject
    {
        public string groupId;
        public Transform transform;
        public float orbitAngle;
        public float orbitRadius;
        public float orbitSpeed;
        public float baseScale;
        public float pulseOffset;
    }

    [Header("References")]
    [SerializeField] private Transform spaceCenter;
    [SerializeField] private List<VisualSpawnGroup> groups = new List<VisualSpawnGroup>();

    private readonly List<SpawnedSpaceObject> spawnedObjects = new List<SpawnedSpaceObject>();
    private Sprite fallbackPixelSprite;

    private void Awake()
    {
        if (spaceCenter == null)
            spaceCenter = transform;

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

            obj.orbitAngle += obj.orbitSpeed * Time.deltaTime;
            Vector3 center = spaceCenter != null ? spaceCenter.position : Vector3.zero;
            Vector3 offset = new Vector3(
                Mathf.Cos(obj.orbitAngle) * obj.orbitRadius,
                Mathf.Sin(obj.orbitAngle) * obj.orbitRadius * 0.75f,
                0f
            );
            obj.transform.position = center + offset;

            float pulse = 1f + Mathf.Sin(Time.time * 2.2f + obj.pulseOffset) * 0.08f;
            obj.transform.localScale = Vector3.one * (obj.baseScale * pulse);
        }
    }

    public void SyncGroupCount(string groupId, int targetCount)
    {
        targetCount = Mathf.Max(0, targetCount);

        int currentCount = 0;
        for (int i = 0; i < spawnedObjects.Count; i++)
        {
            if (spawnedObjects[i].groupId == groupId)
                currentCount++;
        }

        if (currentCount == targetCount) return;

        if (currentCount > targetCount)
        {
            ClearGroup(groupId);
            currentCount = 0;
        }

        VisualSpawnGroup group = GetGroup(groupId);
        if (group == null) return;

        while (currentCount < targetCount)
        {
            SpawnSingle(group);
            currentCount++;
        }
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

    private void SpawnSingle(VisualSpawnGroup group)
    {
        GameObject go = new GameObject($"SpaceVisual_{group.groupId}");
        go.transform.SetParent(transform);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        if (group.sprites != null && group.sprites.Length > 0)
            sr.sprite = group.sprites[Random.Range(0, group.sprites.Length)];
        else
            sr.sprite = fallbackPixelSprite;

        if (group.tintPalette != null && group.tintPalette.Length > 0)
            sr.color = group.tintPalette[Random.Range(0, group.tintPalette.Length)];
        else
            sr.color = Color.white;

        sr.sortingOrder = group.sortingOrder;

        float radius = Random.Range(0.6f, Mathf.Max(0.7f, group.spawnRadius));
        float angle = Random.Range(0f, Mathf.PI * 2f);
        float scale = Random.Range(group.minScale, group.maxScale);
        float speed = group.orbitSpeed * Random.Range(0.7f, 1.35f) * (Random.value < 0.5f ? -1f : 1f);

        Vector3 center = spaceCenter != null ? spaceCenter.position : Vector3.zero;
        go.transform.position = center + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * 0.75f, 0f);
        go.transform.localScale = Vector3.one * scale;

        spawnedObjects.Add(new SpawnedSpaceObject
        {
            groupId = group.groupId,
            transform = go.transform,
            orbitAngle = angle,
            orbitRadius = radius,
            orbitSpeed = speed,
            baseScale = scale,
            pulseOffset = Random.Range(0f, Mathf.PI * 2f)
        });
    }
}
