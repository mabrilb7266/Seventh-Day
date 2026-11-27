using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

public class ParticleCondensationMinigame : MonoBehaviour
{
    private class MatterMote
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public ParticleSystem trailParticles;

        public Transform barRoot;
        public Transform barFill;
        public SpriteRenderer barBgRenderer;
        public SpriteRenderer barFillRenderer;

        public Color baseColor;
        public float age;
        public float lifetime;
        public float condenseProgress;
        public float moveAngle;
        public float moveChangeTimer;
        public float turnSpeed;
        public bool isBeingTracked;
    }

    private float baseCondenseHoldTime = -1f;
    private double baseEssenceReward = -1.0;

    public void SetCondenseSpeedBonus(float speedMultiplierBonus)
    {
        if (baseCondenseHoldTime < 0f)
            baseCondenseHoldTime = condenseHoldTime;

        float clampedBonus = Mathf.Max(0f, speedMultiplierBonus);
        condenseHoldTime = Mathf.Max(0.15f, baseCondenseHoldTime / (1f + clampedBonus));
    }

    public void SetEssenceRewardBonus(double bonusEssence)
    {
        if (baseEssenceReward < 0.0)
            baseEssenceReward = essenceReward;

        essenceReward = baseEssenceReward + Math.Max(0.0, bonusEssence);
    }
    private float baseSpawnInterval = -1f;
    private int baseMaxActiveMotes = -1;

    public void SetMoteSpawnBonus(float spawnBonus)
    {
        if (baseSpawnInterval < 0f)
            baseSpawnInterval = spawnInterval;

        if (baseMaxActiveMotes < 0)
            baseMaxActiveMotes = maxActiveMotes;

        float clampedBonus = Mathf.Max(0f, spawnBonus);

        // Más bonus = menos segundos entre motas (mínimo 0.15s para no saturar)
        spawnInterval = Mathf.Max(0.15f, baseSpawnInterval / (1f + clampedBonus));

        // Opcional: sube un poco el máximo de motas simultáneas según el bonus
        maxActiveMotes = Mathf.Max(baseMaxActiveMotes, Mathf.RoundToInt(baseMaxActiveMotes * (1f + clampedBonus * 0.5f)));
    }
    [Header("References")]
    [SerializeField] private ResourceManager resourceManager;
    [Tooltip("Fraction of the outer field used as the attraction core.")]
    [SerializeField]
    [Range(0.25f, 0.85f)]
    private float attractionRadiusRatio = 0.55f;

    [Tooltip("Strength of the pull inside the attraction core.")]
    [SerializeField]
    private float attractionStrength = 3.5f;
    [SerializeField] private MainMenuController mainMenuController;

    [SerializeField] private Camera targetCamera;
    [SerializeField] private float cameraEdgeMargin = 0.35f;
    [SerializeField] private DivineFieldVisual divineFieldVisual;
    [SerializeField] private Sprite moteSprite;
    [Tooltip("Opcional: prefab o ParticleSystem que sigue a cada mota mientras esta activa")]
    [SerializeField] private ParticleSystem moteParticlePrefab;
    
    [Header("Generacion de motas")]
    [SerializeField] private int maxActiveMotes = 5;
    [SerializeField] private float spawnInterval = 1.75f;
    [SerializeField] private float spawnRadius = 1.9f;
    [SerializeField] private float minLifetime = 6.0f;
    [SerializeField] private float maxLifetime = 8.5f;
    [SerializeField] private float moteScale = 0.45f;
    [SerializeField] private int sortingOrder = 20;

    [Header("Paleta calida y luminosa")]
    [SerializeField]
    private Color[] warmPalette = new Color[]
    {
        new Color(1.0f, 0.72f, 0.22f, 1f),
        new Color(1.0f, 0.55f, 0.15f, 1f),
        new Color(1.0f, 0.88f, 0.55f, 1f),
        new Color(1.0f, 0.45f, 0.25f, 1f)
    };

    [Header("Seguimiento por proximidad y resistencia")]
    [Tooltip("Si es false, basta con acercar el cursor sin pulsar ningun boton")]
    [SerializeField] private bool requireHoldClick = false;
    [Tooltip("Distancia maxima entre el raton y la mota para iniciar/mantener la carga")]
    [SerializeField] private float trackRadius = 0.85f;
    [Tooltip("Velocidad a la que se mueve la mota mientras la intentas condensar")]
    [SerializeField] private float evasiveSpeed = 1.65f;
    [Tooltip("Cada cuantos segundos gira su trayectoria al resistirse")]
    [SerializeField] private float directionChangeInterval = 0.45f;
    [Tooltip("Si es > 0, tira un poco hacia afuera del cursor para obligarte a seguirla")]
    [SerializeField] private float pushAwayFromCursor = 0.45f;
    [SerializeField] private float condenseHoldTime = 0.85f;
    [SerializeField] private float progressDecaySpeed = 0.65f;
    [SerializeField] private int motesPerEssence = 3;
    [SerializeField] private double essenceReward = 1.0;

    [Header("Barra de progreso sobre la mota")]
    [SerializeField] private bool showProgressBarAboveMote = true;
    [SerializeField] private float barYOffset = 0.52f;
    [SerializeField] private Vector2 barSize = new Vector2(0.75f, 0.11f);
    [SerializeField] private Color barBgColor = new Color(0.05f, 0.05f, 0.12f, 0.9f);
    [SerializeField] private Color barFillColor = new Color(1.0f, 0.88f, 0.25f, 1.0f);

    private readonly List<MatterMote> activeMotes = new List<MatterMote>();
    private readonly Queue<MatterMote> motePool = new Queue<MatterMote>();

    private Sprite runtimeRectSprite;
    private float baseTrackRadius = -1f;
    private bool isRunning = false;
    private float spawnTimer = 0f;
    private int condensedCount = 0;

    [Header("Divine Combo")]
    [SerializeField] private float comboWindow = 3.5f;
    [SerializeField] private float comboRewardMultiplier = 0.25f;

    private int comboCount = 0;
    private float comboTimer = 0f;
    private Vector3 ClampPositionToCamera(Vector3 worldPos)
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null)
            return worldPos;

        float dist = Mathf.Abs(targetCamera.transform.position.z - worldPos.z);
        Vector3 bottomLeft = targetCamera.ViewportToWorldPoint(new Vector3(0f, 0f, dist));
        Vector3 topRight = targetCamera.ViewportToWorldPoint(new Vector3(1f, 1f, dist));

        float minX = Mathf.Min(bottomLeft.x, topRight.x) + cameraEdgeMargin;
        float maxX = Mathf.Max(bottomLeft.x, topRight.x) - cameraEdgeMargin;
        float minY = Mathf.Min(bottomLeft.y, topRight.y) + cameraEdgeMargin;
        float maxY = Mathf.Max(bottomLeft.y, topRight.y) - cameraEdgeMargin;

        if (minX > maxX) minX = maxX = (bottomLeft.x + topRight.x) * 0.5f;
        if (minY > maxY) minY = maxY = (bottomLeft.y + topRight.y) * 0.5f;

        worldPos.x = Mathf.Clamp(worldPos.x, minX, maxX);
        worldPos.y = Mathf.Clamp(worldPos.y, minY, maxY);
        worldPos.z = 0f;
        return worldPos;
    }
    private void Awake()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (divineFieldVisual != null)
        {
            divineFieldVisual.SetFieldRadii(
                trackRadius,
                AttractionRadius
            );
        }

        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        runtimeRectSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        Vector3 pos = transform.position;
        pos.z = 0f;
        transform.position = pos;
    }
    private float AttractionRadius
    {
        get
        {
            return trackRadius * attractionRadiusRatio;
        }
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
        if (baseSpawnInterval < 0f)
            baseSpawnInterval = spawnInterval;

        if (baseMaxActiveMotes < 0)
            baseMaxActiveMotes = maxActiveMotes;

        isRunning = true;
        spawnTimer = spawnInterval * 0.5f;

        condensedCount = 0;
        comboCount = 0;
        comboTimer = 0f;
        comboTimer = 0f;

        if (divineFieldVisual != null)
        {
            divineFieldVisual.SetCombo(0);
            divineFieldVisual.SetFieldActive(false);
        }
    }

    public void StopMinigame()
    {
        isRunning = false;

        for (int i = activeMotes.Count - 1; i >= 0; i--)
        {
            ReturnMoteToPool(activeMotes[i]);
        }

        activeMotes.Clear();

        condensedCount = 0;
        comboCount = 0;
        comboTimer = 0f;

        if (divineFieldVisual != null)
        {
            divineFieldVisual.SetCombo(0);
            divineFieldVisual.SetFieldActive(false);
        }
    }

    public void SetAttractionBonus(float bonusRadius)
    {
        if (baseTrackRadius < 0f)
            baseTrackRadius = trackRadius;

        trackRadius =
            Mathf.Max(
                0.25f,
                baseTrackRadius + Mathf.Max(0f, bonusRadius)
            );

        if (divineFieldVisual != null)
        {
            divineFieldVisual.SetFieldRadii(
                trackRadius,
                AttractionRadius
            );
        }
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

        bool isHoldingClick =
    Mouse.current != null &&
    Mouse.current.leftButton.isPressed;

        bool hasPointerInput =
            Mouse.current != null &&
            (!requireHoldClick || isHoldingClick);

        Vector3 cursorWorldPos =
            GetCursorWorldPosition();

        if (divineFieldVisual != null)
        {
            divineFieldVisual.SetFieldActive(
                hasPointerInput
            );

            divineFieldVisual.SetCombo(
                comboCount
            );
        }

        if (comboCount > 0)
        {
            comboTimer -= Time.deltaTime;

            if (comboTimer <= 0f)
            {
                comboCount = 0;

                if (divineFieldVisual != null)
                    divineFieldVisual.SetCombo(0);
            }
        }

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

            Vector3 fromCursor = mote.transform.position - cursorWorldPos;
            fromCursor.z = 0f;
            float distance = fromCursor.magnitude;

            bool insideCondensationZone =
    hasPointerInput &&
    distance <= trackRadius;

            bool insideAttractionCore =
                insideCondensationZone &&
                distance <= AttractionRadius;

            if (insideCondensationZone)
            {
                mote.isBeingTracked = true;

                mote.moveChangeTimer -= Time.deltaTime;

                if (mote.moveChangeTimer <= 0f)
                {
                    mote.moveChangeTimer =
                        directionChangeInterval *
                        Random.Range(0.75f, 1.3f);

                    float randomTurn =
                        Random.Range(-2.4f, 2.4f);

                    mote.moveAngle += randomTurn;
                }

                Vector3 fleeDir = new Vector3(
                    Mathf.Cos(mote.moveAngle),
                    Mathf.Sin(mote.moveAngle),
                    0f
                );

                Vector3 awayFromCursorDir =
                    distance > 0.001f
                        ? fromCursor / distance
                        : fleeDir;

                float speedScale =
                    Mathf.Lerp(
                        0.85f,
                        1.35f,
                        mote.condenseProgress
                    );

                Vector3 resistanceVelocity =
                    fleeDir *
                    (evasiveSpeed * speedScale) +
                    awayFromCursorDir *
                    pushAwayFromCursor;

                if (insideAttractionCore)
                {
                    Vector3 towardCursorDirection =
                        distance > 0.001f
                            ? -fromCursor / distance
                            : Vector3.zero;

                    float coreDistanceRatio =
                        AttractionRadius > 0.001f
                            ? Mathf.Clamp01(
                                distance / AttractionRadius
                            )
                            : 0f;

                    float pullStrength =
                        Mathf.Lerp(
                            attractionStrength,
                            attractionStrength * 0.35f,
                            coreDistanceRatio
                        );

                    Vector3 attractionVelocity =
                        towardCursorDirection *
                        pullStrength;

                    mote.transform.position +=
                        (resistanceVelocity * 0.25f +
                         attractionVelocity) *
                        Time.deltaTime;
                }
                else
                {
                    mote.transform.position +=
                        resistanceVelocity *
                        Time.deltaTime;
                }

                mote.condenseProgress +=
                    Time.deltaTime /
                    Mathf.Max(
                        0.05f,
                        condenseHoldTime
                    );

                if (mote.condenseProgress >= 1f)
                {
                    OnMoteCondensed();
                    activeMotes.RemoveAt(i);
                    ReturnMoteToPool(mote);
                    continue;
                }
            }
            else
            {
                mote.isBeingTracked = false;

                mote.condenseProgress =
                    Mathf.Max(
                        0f,
                        mote.condenseProgress -
                        progressDecaySpeed *
                        Time.deltaTime
                    );

                float driftAngle =
                    Mathf.PerlinNoise(
                        mote.transform.position.x * 0.7f,
                        Time.time * 0.45f
                    ) *
                    Mathf.PI *
                    2f;

                mote.transform.position =
                    ClampPositionToCamera(
                        mote.transform.position
                    );

                Vector3 drift = new Vector3(
                    Mathf.Cos(driftAngle),
                    Mathf.Sin(driftAngle),
                    0f
                ) * 0.3f;

                mote.transform.position +=
                    drift * Time.deltaTime;
            }
           

            float lifeRatio = Mathf.Clamp01(mote.age / mote.lifetime);
            float alpha = lifeRatio < 0.75f ? 1f : Mathf.Lerp(1f, 0f, (lifeRatio - 0.75f) / 0.25f);

            float chargePulse = 1f + mote.condenseProgress * 0.35f;
            mote.transform.localScale = Vector3.one * (moteScale * chargePulse);

            if (mote.renderer != null)
            {
                Color c = Color.Lerp(mote.baseColor, Color.white, mote.condenseProgress * 0.45f);
                c.a = alpha;
                mote.renderer.color = c;
            }

            UpdateMoteProgressBar(mote);
        }
    }

    private void UpdateMoteProgressBar(MatterMote mote)
    {
        if (mote.barRoot == null || mote.barFill == null) return;

        bool show = showProgressBarAboveMote && mote.condenseProgress > 0.01f;
        mote.barRoot.gameObject.SetActive(show);
        if (!show) return;

        float parentScale = Mathf.Max(0.0001f, mote.transform.localScale.x);
        mote.barRoot.localScale = Vector3.one / parentScale;
        mote.barRoot.localPosition = new Vector3(0f, barYOffset / parentScale, 0f);

        float p = Mathf.Clamp01(mote.condenseProgress);
        float fillWidth = barSize.x * p;
        mote.barFill.localScale = new Vector3(fillWidth, barSize.y * 0.75f, 1f);
        mote.barFill.localPosition = new Vector3(-barSize.x * 0.5f + fillWidth * 0.5f, 0f, 0f);
    }

    private void SpawnMote()
    {
        MatterMote mote = GetMoteFromPool();

        Vector2 randomDir = Random.insideUnitCircle.normalized;
        float dist = Random.Range(0.4f, spawnRadius);
        Vector3 spawnPos = ClampPositionToCamera(new Vector3(transform.position.x + randomDir.x * dist, transform.position.y + randomDir.y * dist, 0f));

        mote.transform.position = spawnPos;
        mote.transform.localScale = Vector3.one * moteScale;
        mote.age = 0f;
        mote.lifetime = Random.Range(minLifetime, maxLifetime);
        mote.condenseProgress = 0f;
        mote.moveAngle = Random.Range(0f, Mathf.PI * 2f);
        mote.moveChangeTimer = Random.Range(0.15f, directionChangeInterval);
        mote.turnSpeed = Random.Range(1.5f, 3.0f);
        mote.isBeingTracked = false;

        if (mote.barRoot != null)
            mote.barRoot.gameObject.SetActive(false);

        mote.baseColor = PickWarmColor();
        if (mote.renderer != null)
        {
            mote.renderer.sprite = moteSprite;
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

        comboCount++;
        comboTimer = comboWindow;

        if (divineFieldVisual != null)
        {
            divineFieldVisual.SetCombo(comboCount);
            divineFieldVisual.Pulse();
        }

        if (condensedCount < motesPerEssence)
            return;

        condensedCount = 0;

        float comboMultiplier =
            1f +
            Mathf.Max(0, comboCount - 1) *
            comboRewardMultiplier;

        double finalReward =
            essenceReward *
            comboMultiplier;

        if (resourceManager != null)
            resourceManager.AddEssence(finalReward);

        Debug.Log(
            "ESSENCE BURST +" +
            finalReward.ToString("0.##") +
            " | DIVINE FOCUS x" +
            comboCount
        );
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

        MatterMote newMote = new MatterMote
        {
            transform = go.transform,
            renderer = sr,
            trailParticles = ps,
            baseColor = Color.white
        };

        if (showProgressBarAboveMote)
        {
            GameObject barRootGo = new GameObject("ProgressBar");
            barRootGo.transform.SetParent(go.transform);
            barRootGo.transform.localPosition = new Vector3(0f, barYOffset, 0f);
            barRootGo.transform.localScale = Vector3.one;

            GameObject bgGo = new GameObject("Bg");
            bgGo.transform.SetParent(barRootGo.transform);
            bgGo.transform.localPosition = Vector3.zero;
            bgGo.transform.localScale = new Vector3(barSize.x, barSize.y, 1f);
            SpriteRenderer bgSr = bgGo.AddComponent<SpriteRenderer>();
            bgSr.sprite = runtimeRectSprite;
            bgSr.color = barBgColor;
            bgSr.sortingOrder = sortingOrder + 1;

            GameObject fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(barRootGo.transform);
            fillGo.transform.localPosition = new Vector3(-barSize.x * 0.5f, 0f, 0f);
            fillGo.transform.localScale = new Vector3(0f, barSize.y * 0.75f, 1f);
            SpriteRenderer fillSr = fillGo.AddComponent<SpriteRenderer>();
            fillSr.sprite = runtimeRectSprite;
            fillSr.color = barFillColor;
            fillSr.sortingOrder = sortingOrder + 2;

            newMote.barRoot = barRootGo.transform;
            newMote.barFill = fillGo.transform;
            newMote.barBgRenderer = bgSr;
            newMote.barFillRenderer = fillSr;
            barRootGo.SetActive(false);
        }

        return newMote;
    }

    private void ReturnMoteToPool(MatterMote mote)
    {
        if (mote == null || mote.transform == null) return;

        mote.condenseProgress = 0f;

        if (mote.barRoot != null)
            mote.barRoot.gameObject.SetActive(false);

        if (mote.trailParticles != null)
        {
            mote.trailParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        mote.transform.gameObject.SetActive(false);
        motePool.Enqueue(mote);
    }
}