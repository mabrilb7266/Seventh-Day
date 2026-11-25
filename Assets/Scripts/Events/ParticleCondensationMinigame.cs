using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class ParticleCondensationMinigame : MonoBehaviour
{
    private class MatterMote
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public ParticleSystem trailParticles;
        public Color baseColor;
        public float age;
        public float lifetime;
        public bool isBeingAttracted;
    }

    [Header("Referencias")]
    [SerializeField] private ResourceManager resourceManager;
    [SerializeField] private MainMenuController mainMenuController;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private Sprite moteSprite;
    [Tooltip("Opcional: prefab o ParticleSystem que sigue a cada mota mientras está activa")]
    [SerializeField] private ParticleSystem moteParticlePrefab;

    [Header("Generación de motas (ritmo lento al inicio)")]
    [SerializeField] private int maxActiveMotes = 4;
    [SerializeField] private float spawnInterval = 2.0f;
    [SerializeField] private float spawnRadius = 1.8f;
    [SerializeField] private float minLifetime = 5.5f;
    [SerializeField] private float maxLifetime = 8.5f;
    [SerializeField] private float moteScale = 0.45f;
    [SerializeField] private int sortingOrder = 20;

    [Header("Paleta cálida y luminosa")]
    [SerializeField]
    private Color[] warmPalette = new Color[]
    {
        new Color(1.0f, 0.72f, 0.22f, 1f), // Dorado cálido
        new Color(1.0f, 0.55f, 0.15f, 1f), // Ámbar fuego
        new Color(1.0f, 0.88f, 0.55f, 1f), // Luz estelar cálida
        new Color(1.0f, 0.45f, 0.25f, 1f)  // Coral cálido
    };

    [Header("Atracción (mantener clic) y condensación")]
    [SerializeField] private bool requireHoldClickToAttract = true;
    [SerializeField] private float attractionRadius = 1.0f;
    [SerializeField] private float pullSpeed = 2.4f;
    [SerializeField] private float condenseDistance = 0.25f;
    [SerializeField] private int motesPerEssence = 3;
    [SerializeField] private double essenceReward = 1.0;

    private readonly List<MatterMote> activeMotes = new List<MatterMote>();
    private readonly Queue<MatterMote> motePool = new Queue<MatterMote>();

    private bool isRunning = false;
    private float spawnTimer = 0f;
    private int condensedCount = 0;

    private void Awake()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        Vector3 pos = transform.position;
        pos.z = 0f;
        transform.position = pos;
    }

    private void OnEnable()
    {
        if (mainMenuController != null)
            mainMenuController.OnGameplayStarted += HandleGameplayStarted;
    }

    private void OnDisable()
    {
        if (mainMenuController != null)
            mainMenuController.OnGameplayStarted -= HandleGameplayStarted;

        StopMinigame();
    }

    private void HandleGameplayStarted(GameSaveData saveData)
    {
        StartMinigame();
    }

    public void StartMinigame()
    {
        isRunning = true;
        spawnTimer = spawnInterval * 0.5f;
    }

    public void StopMinigame()
    {
        isRunning = false;

        for (int i = activeMotes.Count - 1; i >= 0; i--)
        {
            ReturnMoteToPool(activeMotes[i]);
        }
        activeMotes.Clear();
    }

    private void Update()
    {
        if (!isRunning) return;

        if (targetCamera == null)
            targetCamera = Camera.main;

        spawnTimer += Time.deltaTime;
        if (spawnTimer >= spawnInterval && activeMotes.Count < maxActiveMotes)
        {
            spawnTimer = 0f;
            SpawnMote();
        }

        bool isHoldingClick = Mouse.current != null && Mouse.current.leftButton.isPressed;
        bool canAttract = !requireHoldClickToAttract || isHoldingClick;
        Vector3 cursorWorldPos = GetCursorWorldPosition();

        for (int i = activeMotes.Count - 1; i >= 0; i--)
        {
            MatterMote mote = activeMotes[i];
            mote.age += Time.deltaTime;

            if (mote.age >= mote.lifetime)
            {
                activeMotes.RemoveAt(i);
                ReturnMoteToPool(mote);
                continue;
            }

            Vector3 toCursor = cursorWorldPos - mote.transform.position;
            toCursor.z = 0f;
            float distance = toCursor.magnitude;

            if (canAttract && distance <= attractionRadius)
            {
                mote.isBeingAttracted = true;
                Vector3 dir = distance > 0.001f ? toCursor / distance : Vector3.zero;
                mote.transform.position += dir * pullSpeed * Time.deltaTime;

                if (distance <= condenseDistance)
                {
                    OnMoteCondensed();
                    activeMotes.RemoveAt(i);
                    ReturnMoteToPool(mote);
                    continue;
                }
            }
            else
            {
                mote.isBeingAttracted = false;
                float driftAngle = Mathf.PerlinNoise(mote.transform.position.x * 0.7f, Time.time * 0.4f) * Mathf.PI * 2f;
                Vector3 drift = new Vector3(Mathf.Cos(driftAngle), Mathf.Sin(driftAngle), 0f) * 0.2f;
                mote.transform.position += drift * Time.deltaTime;
            }

            float lifeRatio = Mathf.Clamp01(mote.age / mote.lifetime);
            float alpha = lifeRatio < 0.75f ? 1f : Mathf.Lerp(1f, 0f, (lifeRatio - 0.75f) / 0.25f);
            if (mote.renderer != null)
            {
                Color c = mote.baseColor;
                c.a = alpha;
                mote.renderer.color = c;
            }
        }
    }

    private void SpawnMote()
    {
        MatterMote mote = GetMoteFromPool();

        Vector2 randomDir = Random.insideUnitCircle.normalized;
        float dist = Random.Range(0.4f, spawnRadius);
        Vector3 spawnPos = new Vector3(transform.position.x + randomDir.x * dist, transform.position.y + randomDir.y * dist, 0f);

        mote.transform.position = spawnPos;
        mote.transform.localScale = Vector3.one * moteScale;
        mote.age = 0f;
        mote.lifetime = Random.Range(minLifetime, maxLifetime);
        mote.isBeingAttracted = false;

        mote.baseColor = PickWarmColor();
        if (mote.renderer != null)
        {
            mote.renderer.color = mote.baseColor;
            mote.renderer.sortingOrder = sortingOrder;
        }

        if (mote.trailParticles != null)
        {
            var main = mote.trailParticles.main;
            Color pColor = mote.baseColor;
            pColor.a = 1f;
            main.startColor = pColor;
            mote.trailParticles.gameObject.SetActive(true);
            mote.trailParticles.Play();
        }

        mote.transform.gameObject.SetActive(true);
        activeMotes.Add(mote);
    }

    private Color PickWarmColor()
    {
        if (warmPalette != null && warmPalette.Length > 0)
        {
            Color chosen = warmPalette[Random.Range(0, warmPalette.Length)];
            chosen.a = 1f;
            return chosen;
        }

        return new Color(1.0f, 0.75f, 0.25f, 1f);
    }

    private void OnMoteCondensed()
    {
        condensedCount++;

        if (condensedCount >= motesPerEssence)
        {
            condensedCount = 0;
            if (resourceManager != null)
                resourceManager.AddEssence(essenceReward);
        }
    }

    private Vector3 GetCursorWorldPosition()
    {
        if (targetCamera == null || Mouse.current == null) return Vector3.zero;

        Vector2 pointerPos = Mouse.current.position.ReadValue();
        Vector3 screenPos = new Vector3(
            pointerPos.x,
            pointerPos.y,
            Mathf.Abs(targetCamera.transform.position.z - transform.position.z)
        );

        Vector3 worldPos = targetCamera.ScreenToWorldPoint(screenPos);
        worldPos.z = 0f;
        return worldPos;
    }

    private MatterMote GetMoteFromPool()
    {
        if (motePool.Count > 0)
            return motePool.Dequeue();

        GameObject go = new GameObject("MatterMote");
        go.transform.SetParent(transform);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = moteSprite;
        sr.sortingOrder = sortingOrder;

        ParticleSystem ps = null;
        if (moteParticlePrefab != null)
        {
            ps = Instantiate(moteParticlePrefab, go.transform);
            ps.transform.localPosition = Vector3.zero;
        }

        return new MatterMote
        {
            transform = go.transform,
            renderer = sr,
            trailParticles = ps,
            baseColor = Color.white
        };
    }
    private float baseAttractionRadius = -1f;

    public void SetAttractionBonus(float bonusRadius)
    {
        if (baseAttractionRadius < 0f)
            baseAttractionRadius = attractionRadius;

        attractionRadius = Mathf.Max(0.2f, baseAttractionRadius + Mathf.Max(0f, bonusRadius));
    }
    private void ReturnMoteToPool(MatterMote mote)
    {
        if (mote == null || mote.transform == null) return;

        if (mote.trailParticles != null)
        {
            mote.trailParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        mote.transform.gameObject.SetActive(false);
        motePool.Enqueue(mote);
    }
}