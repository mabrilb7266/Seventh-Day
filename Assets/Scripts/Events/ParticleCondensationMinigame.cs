using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

public class ParticleCondensationMinigame : MonoBehaviour
{
    private enum MoteState
    {
        Free,
        Charging,
        Captured,
        Launched,
        Collapsing
    }

    private class MatterMote
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public ParticleSystem trailParticles;

        public Color baseColor;

        public MoteState state;

        public float age;
        public float lifetime;
        public float radius;
        public float mass;
        public float condenseProgress;
        public float moveAngle;
        public float moveChangeTimer;
       
        public Vector3 velocity;

        public float orbitAngle;
        public float orbitRadius;
        public float orbitSpeed;
        public float orbitPhase;

        public bool collisionFlash;
        public float collisionFlashTimer;
    }

    public event Action<int, int, int, string>
        OnMinigameStateChanged;
    [SerializeField] private SkillTreeUI skillTreeUI;
    [Header("References")]
    [SerializeField] private ResourceManager resourceManager;
    [SerializeField] private MainMenuController mainMenuController;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private DivineFieldVisual divineFieldVisual;
    [SerializeField] private Sprite moteSprite;
    [SerializeField] private ParticleSystem moteParticlePrefab;

    [Header("Divine Field")]
    [SerializeField, Range(0.25f, 0.85f)]
    private float attractionRadiusRatio = 0.55f;

    [SerializeField] private float attractionStrength = 3.5f;
    [SerializeField] private float cameraEdgeMargin = 0.35f;

    [Header("Mote Generation")]
    [SerializeField] private int maxActiveMotes = 8;
    [SerializeField] private float spawnInterval = 5f;
    [SerializeField] private float spawnRadius = 2f;
    [SerializeField] private float minLifetime = 8f;
    [SerializeField] private float maxLifetime = 12f;
    [SerializeField] private float moteScale = 0.3f;
    [SerializeField] private int sortingOrder = 10;

    [Header("Mote Physics")]
    [SerializeField] private float freeMoteDrag = 0.12f;
    [SerializeField] private float chargingDrag = 0.96f;
    [SerializeField] private float collisionBounce = 0.75f;
    [SerializeField] private float collisionRepulsion = 2.5f;
    [SerializeField] private float collisionCooldown = 0.08f;
    [SerializeField] private float maxMoteSpeed = 5.5f;

    [Header("Matter Gathering")]
    [Tooltip("Right mouse button must be held to activate the divine field.")]
    [SerializeField] private bool requireRightClick = true;

    [Tooltip("Number of captured motes required to collapse a core.")]
    [SerializeField] private int motesPerEssence = 3;

    [SerializeField] private float trackRadius = 0.38f;
    [SerializeField] private float evasiveSpeed = 1.95f;
    [SerializeField] private float directionChangeInterval = 0.45f;
    [SerializeField] private float pushAwayFromCursor = 0.55f;
    [SerializeField] private float condenseHoldTime = 1f;
    [SerializeField] private float progressDecaySpeed = 0.65f;

    [Header("Captured Orbit")]
    [SerializeField] private float capturedOrbitRadius = 0.28f;
    [SerializeField] private float capturedOrbitSpacing = 0.11f;
    [SerializeField] private float capturedOrbitSpeed = 2.5f;
    [SerializeField] private float capturedOrbitWobble = 0.035f;
    [SerializeField] private float capturedFollowStrength = 10f;

    [Header("Core Collapse")]
    [SerializeField] private float collapseDuration = 0.42f;
    [SerializeField] private float collapsePullStrength = 12f;
    [SerializeField] private float comboWindow = 3.5f;
    [SerializeField] private float comboRewardMultiplier = 0.25f;
    [SerializeField] private double essenceReward = 1.0;

    [Header("Warm Luminous Palette")]
    [SerializeField]
    private Color[] warmPalette = new Color[]
    {
        new Color(1.0f, 0.72f, 0.22f, 1f),
        new Color(1.0f, 0.55f, 0.15f, 1f),
        new Color(1.0f, 0.88f, 0.55f, 1f),
        new Color(1.0f, 0.45f, 0.25f, 1f),
        new Color(0.5f, 0.85f, 1f, 1f)
    };

    private readonly List<MatterMote> activeMotes =
        new List<MatterMote>();

    private readonly List<MatterMote> capturedMotes =
        new List<MatterMote>();

    private readonly List<MatterMote> collapsingMotes =
        new List<MatterMote>();

    private readonly Queue<MatterMote> motePool =
        new Queue<MatterMote>();

    private float baseCondenseHoldTime = -1f;
    private bool previousRightClickHeld;
    private Vector3 previousCursorWorldPosition;
    private Vector3 cursorWorldVelocity;
    private double baseEssenceReward = -1.0;
    private float baseSpawnInterval = -1f;
    private int baseMaxActiveMotes = -1;
    private float baseTrackRadius = -1f;

    private Sprite runtimeRectSprite;

    private bool isRunning;
    private float spawnTimer;
    private float comboTimer;
    private float collapseTimer;

    private int comboCount;
    private string currentStatus = "";

    public bool IsRunning
    {
        get { return isRunning; }
    }

    public int MatterGathered
    {
        get { return capturedMotes.Count; }
    }

    public int MatterRequired
    {
        get { return Mathf.Max(3, motesPerEssence); }
    }

    public int ComboCount
    {
        get { return comboCount; }
    }

    private float AttractionRadius
    {
        get
        {
            return trackRadius *
                   attractionRadiusRatio;
        }
    }

    private void Awake()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        motesPerEssence =
            Mathf.Max(
                3,
                motesPerEssence
            );
        if (skillTreeUI == null)
            skillTreeUI = FindFirstObjectByType<SkillTreeUI>();
        if (divineFieldVisual != null)
        {
            divineFieldVisual.SetFieldRadii(
                trackRadius,
                AttractionRadius
            );

            divineFieldVisual.SetCoreProgress(
                0,
                MatterRequired
            );
        }

        Texture2D texture =
            new Texture2D(
                1,
                1
            );

        texture.SetPixel(
            0,
            0,
            Color.white
        );

        texture.Apply();

        runtimeRectSprite =
            Sprite.Create(
                texture,
                new Rect(
                    0f,
                    0f,
                    1f,
                    1f
                ),
                new Vector2(
                    0.5f,
                    0.5f
                ),
                1f
            );

        Vector3 position =
            transform.position;

        position.z = 0f;
        transform.position = position;
    }

    private void OnEnable()
    {
        if (mainMenuController != null)
        {
            mainMenuController.OnGameplayStarted +=
                HandleGameplayStarted;
        }
    }

    private void OnDisable()
    {
        if (mainMenuController != null)
        {
            mainMenuController.OnGameplayStarted -=
                HandleGameplayStarted;
        }

        StopMinigame();
    }

    private void HandleGameplayStarted(
        GameSaveData saveData
    )
    {
        StartMinigame();
    }

    public void StartMinigame()
    {
        if (baseSpawnInterval < 0f)
            baseSpawnInterval = spawnInterval;

        if (baseMaxActiveMotes < 0)
            baseMaxActiveMotes = maxActiveMotes;

        if (baseTrackRadius < 0f)
            baseTrackRadius = trackRadius;

        isRunning = true;

        spawnTimer =
            spawnInterval *
            0.5f;

        comboCount = 0;
        comboTimer = 0f;
        collapseTimer = 0f;

        capturedMotes.Clear();
        collapsingMotes.Clear();

        SetStatus(
            "GATHER MATTER"
        );

        if (divineFieldVisual != null)
        {
            divineFieldVisual.SetCombo(0);

            divineFieldVisual.SetCoreProgress(
                0,
                MatterRequired
            );

            divineFieldVisual.SetFieldActive(false);
        }

        NotifyStateChanged();
    }

    public void StopMinigame()
    {
        isRunning = false;

        for (int i = activeMotes.Count - 1; i >= 0; i--)
        {
            ReturnMoteToPool(
                activeMotes[i]
            );
        }

        activeMotes.Clear();
        capturedMotes.Clear();
        collapsingMotes.Clear();

        comboCount = 0;
        comboTimer = 0f;
        collapseTimer = 0f;
        currentStatus = "";

        if (divineFieldVisual != null)
        {
            divineFieldVisual.SetCombo(0);

            divineFieldVisual.SetCoreProgress(
                0,
                MatterRequired
            );

            divineFieldVisual.SetFieldActive(false);
        }

        NotifyStateChanged();
    }

    public void SetCondenseSpeedBonus(
        float speedMultiplierBonus
    )
    {
        if (baseCondenseHoldTime < 0f)
            baseCondenseHoldTime = condenseHoldTime;

        float clampedBonus =
            Mathf.Max(
                0f,
                speedMultiplierBonus
            );

        condenseHoldTime =
            Mathf.Max(
                0.15f,
                baseCondenseHoldTime /
                (1f + clampedBonus)
            );
    }

    public void SetEssenceRewardBonus(
        double bonusEssence
    )
    {
        if (baseEssenceReward < 0.0)
            baseEssenceReward = essenceReward;

        essenceReward =
            baseEssenceReward +
            Math.Max(
                0.0,
                bonusEssence
            );
    }

    public void SetMoteSpawnBonus(
        float spawnBonus
    )
    {
        if (baseSpawnInterval < 0f)
            baseSpawnInterval = spawnInterval;

        if (baseMaxActiveMotes < 0)
            baseMaxActiveMotes = maxActiveMotes;

        float clampedBonus =
            Mathf.Max(
                0f,
                spawnBonus
            );

        spawnInterval =
            Mathf.Max(
                0.15f,
                baseSpawnInterval /
                (1f + clampedBonus)
            );

        maxActiveMotes =
            Mathf.Max(
                baseMaxActiveMotes,
                Mathf.RoundToInt(
                    baseMaxActiveMotes *
                    (1f + clampedBonus * 0.5f)
                )
            );
    }

    public void SetAttractionBonus(
        float bonusRadius
    )
    {
        if (baseTrackRadius < 0f)
            baseTrackRadius = trackRadius;

        trackRadius =
            Mathf.Max(
                0.25f,
                baseTrackRadius +
                Mathf.Max(
                    0f,
                    bonusRadius
                )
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
        if (skillTreeUI != null &&
    skillTreeUI.IsPanelOpen)
        {
            if (previousRightClickHeld)
            {
                LaunchCapturedMotes(
                    Vector3.zero
                );
            }

            previousRightClickHeld =
                false;

            if (divineFieldVisual != null)
                divineFieldVisual.SetFieldActive(false);

            return;
        }
        if (!isRunning)
            return;

        if (targetCamera == null)
            targetCamera = Camera.main;

        spawnTimer += Time.deltaTime;

        if (spawnTimer >= spawnInterval &&
            activeMotes.Count < maxActiveMotes)
        {
            spawnTimer = 0f;
            SpawnMote();
        }

        UpdateCombo();
        UpdateCollapse();

        bool isRightClickHeld =
    Mouse.current != null &&
    Mouse.current.rightButton.isPressed;
        bool hasPointerInput =
    Mouse.current != null &&
    (!requireRightClick || isRightClickHeld);

        Vector3 cursorWorldPosition =
            GetCursorWorldPosition();

        if (Time.deltaTime > 0.0001f)
        {
            cursorWorldVelocity =
                (
                    cursorWorldPosition -
                    previousCursorWorldPosition
                ) /
                Time.deltaTime;
        }

        previousCursorWorldPosition =
            cursorWorldPosition;

        if (previousRightClickHeld &&
            !isRightClickHeld)
        {
            LaunchCapturedMotes(
                cursorWorldVelocity
            );
        }

        previousRightClickHeld =
            isRightClickHeld;
        if (divineFieldVisual != null)
        {
            divineFieldVisual.SetFieldActive(
                hasPointerInput
            );

            divineFieldVisual.SetCombo(
                comboCount
            );
        }
        UpdateMotes(
            cursorWorldPosition,
            hasPointerInput
        );

        ResolveMoteCollisions();

        if (Keyboard.current != null &&
            Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            TryCollapseCore();
        }

    }

    private void UpdateMotes(
         Vector3 cursorWorldPosition,
         bool hasPointerInput
     )
    {
        for (int i = activeMotes.Count - 1; i >= 0; i--)
        {
            MatterMote mote =
                activeMotes[i];

            if (mote.state ==
                MoteState.Collapsing)
            {
                continue;
            }

            if (mote.state ==
                MoteState.Captured)
            {
                UpdateCapturedMote(mote);
                UpdateMoteVisual(mote);
                continue;
            }

            if (mote.state ==
                MoteState.Launched)
            {
                UpdateLaunchedMote(mote);

                if (hasPointerInput)
                {
                    Vector3 toCursor =
                        mote.transform.position -
                        cursorWorldPosition;
                    toCursor.z = 0f;

                    if (toCursor.magnitude <= AttractionRadius)
                    {
                        CaptureMote(mote);
                        UpdateMoteVisual(mote);
                        continue;
                    }
                }
            }

            mote.age += Time.deltaTime;

            if (mote.age >= mote.lifetime)
            {
                activeMotes.RemoveAt(i);
                ReturnMoteToPool(mote);
                continue;
            }

            Vector3 fromCursor =
                mote.transform.position -
                cursorWorldPosition;

            fromCursor.z = 0f;

            float distance =
                fromCursor.magnitude;

            bool insideOuterField =
                hasPointerInput &&
                distance <= trackRadius;

            bool insideInnerCore =
                insideOuterField &&
                distance <= AttractionRadius;

            if (insideOuterField)
            {
                UpdateChargingMote(
                    mote,
                    fromCursor,
                    distance,
                    insideInnerCore,
                    cursorWorldPosition
                );

                mote.state =
                    MoteState.Charging;

                mote.age =
                    Mathf.Max(
                        0f,
                        mote.age -
                        Time.deltaTime *
                        0.25f
                    );

                if (insideInnerCore)
                {
                    mote.condenseProgress +=
                        Time.deltaTime /
                        Mathf.Max(
                            0.05f,
                            condenseHoldTime
                        );

                    if (mote.condenseProgress >= 1f)
                    {
                        CaptureMote(mote);
                        UpdateMoteVisual(mote);
                        continue;
                    }
                }
            }
            else
            {
                UpdateFreeMote(mote);
            }

            UpdateMoteVisual(mote);
        }
    }

    private void UpdateChargingMote(
        MatterMote mote,
        Vector3 fromCursor,
        float distance,
        bool insideInnerCore,
        Vector3 cursorWorldPosition
    )
    {
        mote.moveChangeTimer -=
            Time.deltaTime;

        if (mote.moveChangeTimer <= 0f)
        {
            mote.moveChangeTimer =
                directionChangeInterval *
                Random.Range(
                    0.75f,
                    1.3f
                );

            mote.moveAngle +=
                Random.Range(
                    -2.4f,
                    2.4f
                );
        }

        Vector3 fleeDirection =
            new Vector3(
                Mathf.Cos(
                    mote.moveAngle
                ),
                Mathf.Sin(
                    mote.moveAngle
                ),
                0f
            );

        Vector3 awayFromCursor =
            distance > 0.001f
                ? fromCursor / distance
                : fleeDirection;

        float resistanceScale =
            Mathf.Lerp(
                0.85f,
                1.35f,
                mote.condenseProgress
            );

        Vector3 resistanceVelocity =
            fleeDirection *
            evasiveSpeed *
            resistanceScale;

        resistanceVelocity +=
            awayFromCursor *
            pushAwayFromCursor;

        if (insideInnerCore)
        {
            Vector3 towardCursor =
                distance > 0.001f
                    ? -fromCursor / distance
                    : Vector3.zero;

            float coreRatio =
                AttractionRadius > 0.001f
                    ? Mathf.Clamp01(
                        distance /
                        AttractionRadius
                    )
                    : 0f;

            float pullStrength =
                Mathf.Lerp(
                    attractionStrength * 1.35f,
                    attractionStrength * 0.75f,
                    coreRatio
                );

            mote.velocity +=
                towardCursor *
                pullStrength *
                Time.deltaTime;

            mote.velocity +=
                resistanceVelocity *
                1.45f *
                Time.deltaTime;
        }
        else
        {
            Vector3 towardCursor =
                distance > 0.001f
                    ? -fromCursor / distance
                    : Vector3.zero;

            float outerPull =
                attractionStrength * 0.65f;

            Vector3 controlledEscape =
                fleeDirection * (evasiveSpeed * 0.65f) +
                awayFromCursor * (pushAwayFromCursor * 0.55f) +
                towardCursor * outerPull;

            mote.velocity +=
                controlledEscape *
                Time.deltaTime;
        }

        mote.velocity =
            Vector3.ClampMagnitude(
                mote.velocity,
                maxMoteSpeed * 0.85f
            );

        float activeDrag =
            insideInnerCore
                ? chargingDrag
                : Mathf.Min(chargingDrag, 0.92f);

        mote.velocity *=
            Mathf.Pow(
                activeDrag,
                Time.deltaTime
            );

        if (targetCamera != null)
        {
            float camDist = Mathf.Abs(targetCamera.transform.position.z - mote.transform.position.z);
            Vector3 bottomLeft = targetCamera.ViewportToWorldPoint(new Vector3(0f, 0f, camDist));
            Vector3 topRight = targetCamera.ViewportToWorldPoint(new Vector3(1f, 1f, camDist));
            Vector3 screenCenter = (bottomLeft + topRight) * 0.5f;
            screenCenter.z = 0f;

            float halfW = Mathf.Abs(topRight.x - bottomLeft.x) * 0.5f - cameraEdgeMargin;
            float halfH = Mathf.Abs(topRight.y - bottomLeft.y) * 0.5f - cameraEdgeMargin;

            float normX = halfW > 0.01f ? (mote.transform.position.x - screenCenter.x) / halfW : 0f;
            float normY = halfH > 0.01f ? (mote.transform.position.y - screenCenter.y) / halfH : 0f;

            float edgeExcessX = Mathf.Max(0f, Mathf.Abs(normX) - 0.82f);
            float edgeExcessY = Mathf.Max(0f, Mathf.Abs(normY) - 0.82f);

            if (edgeExcessX > 0f || edgeExcessY > 0f)
            {
                Vector3 toCenter = (screenCenter - mote.transform.position);
                toCenter.z = 0f;
                if (toCenter.sqrMagnitude > 0.0001f)
                    toCenter.Normalize();

                Vector3 tangentPull = new Vector3(-toCenter.y, toCenter.x, 0f) * 0.6f;
                float pullWeight = (edgeExcessX + edgeExcessY) * 3.2f;

                mote.velocity += (toCenter * 2.4f + tangentPull) * pullWeight * Time.deltaTime;
            }
        }

        mote.transform.position +=
            mote.velocity *
            Time.deltaTime;

        TryWrapAcrossCamera(mote);
    }

    private void UpdateFreeMote(
        MatterMote mote
    )
    {
        mote.state =
            MoteState.Free;

        float driftAngle =
            Mathf.PerlinNoise(
                mote.transform.position.x *
                0.7f,

                Time.time *
                0.45f
            ) *
            Mathf.PI *
            2f;

        Vector3 drift =
            new Vector3(
                Mathf.Cos(driftAngle),
                Mathf.Sin(driftAngle),
                0f
            );

        mote.velocity +=
            drift *
            0.3f *
            Time.deltaTime;

        float effectiveFreeDrag = Mathf.Clamp01(freeMoteDrag > 0.01f ? freeMoteDrag : 0.18f);
        mote.velocity *=
            Mathf.Pow(
                1f - effectiveFreeDrag,
                Time.deltaTime
            );

        mote.velocity =
            Vector3.ClampMagnitude(
                mote.velocity,
                maxMoteSpeed
            );

        mote.transform.position +=
             mote.velocity *
             Time.deltaTime;

        TryWrapAcrossCamera(mote);

        mote.condenseProgress =
            Mathf.Max(
                0f,
                mote.condenseProgress -
                progressDecaySpeed *
                Time.deltaTime
            );
    }

    private void CaptureMote(
        MatterMote mote
    )
    {
        if (mote.state ==
            MoteState.Captured)
        {
            return;
        }

        mote.state =
            MoteState.Captured;

        mote.condenseProgress =
            1f;

        mote.velocity =
            Vector3.zero;

        int capturedIndex =
            capturedMotes.Count;

        mote.orbitAngle =
            Random.Range(
                0f,
                Mathf.PI *
                2f
            );

        mote.orbitRadius =
            capturedOrbitRadius +
            capturedIndex *
            capturedOrbitSpacing;

        mote.orbitSpeed =
            capturedOrbitSpeed *
            Random.Range(
                0.8f,
                1.2f
            );

        mote.orbitPhase =
            Random.Range(
                0f,
                Mathf.PI *
                2f
            );

        capturedMotes.Add(mote);

        if (divineFieldVisual != null)
        {
            divineFieldVisual.SetCoreProgress(
                capturedMotes.Count,
                MatterRequired
            );

            divineFieldVisual.Pulse();
        }

        if (capturedMotes.Count >= MatterRequired)
        {
            SetStatus(
                "CORE READY"
            );
        }
        else
        {
            SetStatus(
                "MATTER CAPTURED"
            );
        }
    }

    private void UpdateCapturedMote(
        MatterMote mote
    )
    {
        mote.orbitAngle +=
            mote.orbitSpeed *
            Time.deltaTime;

        float wobble =
            Mathf.Sin(
                Time.time *
                3f +
                mote.orbitPhase
            ) *
            capturedOrbitWobble;

        float radius =
            mote.orbitRadius +
            wobble;

        Vector3 center =
            divineFieldVisual != null
                ? divineFieldVisual.transform.position
                : transform.position;

        Vector3 targetPosition =
            center +
            new Vector3(
                Mathf.Cos(
                    mote.orbitAngle
                ) * radius,

                Mathf.Sin(
                    mote.orbitAngle
                ) * radius,

                0f
            );

        mote.transform.position =
            Vector3.Lerp(
                mote.transform.position,
                targetPosition,
                1f -
                Mathf.Exp(
                    -capturedFollowStrength *
                    Time.deltaTime
                )
            );

        mote.velocity =
            Vector3.zero;
    }

    private void ResolveMoteCollisions()
    {
        for (int i = 0; i < activeMotes.Count; i++)
        {
            MatterMote first =
                activeMotes[i];

            if (first.state ==
                MoteState.Collapsing ||
                first.state ==
                MoteState.Captured)
            {
                continue;
            }

            for (int j = i + 1; j < activeMotes.Count; j++)
            {
                MatterMote second =
                    activeMotes[j];

                if (second.state ==
                     MoteState.Collapsing ||
                     second.state ==
                     MoteState.Captured)
                {
                    continue;
                }

                ResolveCollision(
                    first,
                    second
                );
            }
        }
    }

    private void ResolveCollision(
        MatterMote first,
        MatterMote second
    )
    {
        Vector3 difference =
            second.transform.position -
            first.transform.position;

        difference.z = 0f;

        float distance =
            difference.magnitude;

        float minimumDistance =
            first.radius +
            second.radius;

        if (distance <= 0.0001f)
        {
            difference =
                Vector3.right;

            distance =
                0.0001f;
        }

        if (distance >= minimumDistance)
        {
            return;
        }

        Vector3 normal =
            difference /
            distance;

        float overlap =
            minimumDistance -
            distance;

        bool firstCaptured =
            first.state ==
            MoteState.Captured;

        bool secondCaptured =
            second.state ==
            MoteState.Captured;

        if (!firstCaptured)
        {
            first.transform.position -=
                normal *
                overlap *
                0.5f;
        }

        if (!secondCaptured)
        {
            second.transform.position +=
                normal *
                overlap *
                0.5f;
        }

        if (firstCaptured &&
            secondCaptured)
        {
            first.orbitAngle +=
                collisionRepulsion *
                Time.deltaTime;

            second.orbitAngle -=
                collisionRepulsion *
                Time.deltaTime;
        }
        else
        {
            Vector3 relativeVelocity =
                second.velocity -
                first.velocity;

            float velocityAlongNormal =
                Vector3.Dot(
                    relativeVelocity,
                    normal
                );

            if (velocityAlongNormal < 0f)
            {
                float impulse =
                    -(
                        1f +
                        collisionBounce
                    ) *
                    velocityAlongNormal;

                impulse /=
                    1f /
                    Mathf.Max(
                        0.01f,
                        first.mass
                    ) +
                    1f /
                    Mathf.Max(
                        0.01f,
                        second.mass
                    );

                if (!firstCaptured)
                {
                    first.velocity -=
                        normal *
                        impulse /
                        Mathf.Max(
                            0.01f,
                            first.mass
                        );
                }

                if (!secondCaptured)
                {
                    second.velocity +=
                        normal *
                        impulse /
                        Mathf.Max(
                            0.01f,
                            second.mass
                        );
                }
            }
        }

        first.collisionFlashTimer =
            collisionCooldown;

        second.collisionFlashTimer =
            collisionCooldown;
    }

    private void TryCollapseCore()
    {
        if (collapsingMotes.Count > 0)
        {
            return;
        }

        if (capturedMotes.Count < MatterRequired)
        {
            SetStatus(
                "CORE NOT READY"
            );

            return;
        }

        int amountToCollapse =
            MatterRequired;

        for (int i = 0; i < amountToCollapse; i++)
        {
            MatterMote mote =
                capturedMotes[0];

            capturedMotes.RemoveAt(0);

            mote.state =
                MoteState.Collapsing;

            collapsingMotes.Add(mote);
        }

        collapseTimer =
            collapseDuration;

        SetStatus(
            "CORE COLLAPSING"
        );

        if (divineFieldVisual != null)
        {
            divineFieldVisual.SetCoreProgress(
                capturedMotes.Count,
                MatterRequired
            );

            divineFieldVisual.Pulse();
        }
    }

    private void UpdateCollapse()
    {
        if (collapsingMotes.Count == 0)
        {
            return;
        }

        collapseTimer -=
            Time.deltaTime;

        Vector3 center =
            divineFieldVisual != null
                ? divineFieldVisual.transform.position
                : transform.position;

        float normalizedTime =
            Mathf.Clamp01(
                1f -
                collapseTimer /
                Mathf.Max(
                    0.01f,
                    collapseDuration
                )
            );

        float pull =
            Mathf.Lerp(
                0.2f,
                collapsePullStrength,
                normalizedTime
            );

        for (int i = 0; i < collapsingMotes.Count; i++)
        {
            MatterMote mote =
                collapsingMotes[i];

            Vector3 direction =
                center -
                mote.transform.position;

            mote.transform.position +=
                direction *
                pull *
                Time.deltaTime;

            float scale =
                Mathf.Lerp(
                    1f,
                    0f,
                    normalizedTime
                );

            mote.transform.localScale =
                Vector3.one *
                moteScale *
                scale;
        }

        if (collapseTimer > 0f)
        {
            return;
        }

        CompleteCoreCollapse();
    }

    private void CompleteCoreCollapse()
    {
        for (int i = collapsingMotes.Count - 1; i >= 0; i--)
        {
            MatterMote mote =
                collapsingMotes[i];

            activeMotes.Remove(
                mote
            );

            ReturnMoteToPool(
                mote
            );
        }

        collapsingMotes.Clear();

        comboCount =
            comboTimer > 0f
                ? comboCount + 1
                : 1;

        comboTimer =
            comboWindow;

        float comboMultiplier =
            1f +
            Mathf.Max(
                0,
                comboCount - 1
            ) *
            comboRewardMultiplier;

        double finalReward =
            essenceReward *
            comboMultiplier;

        if (resourceManager != null)
        {
            resourceManager.AddEssence(
                finalReward
            );
        }

        if (divineFieldVisual != null)
        {
            divineFieldVisual.SetCombo(
                comboCount
            );

            divineFieldVisual.SetCoreProgress(
                capturedMotes.Count,
                MatterRequired
            );

            divineFieldVisual.Pulse();
        }

        SetStatus(
            "ESSENCE CREATED +" +
            finalReward.ToString("0.##") +
            " | DIVINE FOCUS x" +
            comboCount
        );

        Debug.Log(
            "ESSENCE CREATED +" +
            finalReward.ToString("0.##") +
            " | DIVINE FOCUS x" +
            comboCount
        );
    }

    private void UpdateCombo()
    {
        if (comboCount <= 0)
        {
            return;
        }

        comboTimer -=
            Time.deltaTime;

        if (comboTimer > 0f)
        {
            return;
        }

        comboCount = 0;

        if (divineFieldVisual != null)
        {
            divineFieldVisual.SetCombo(
                0
            );
        }

        if (capturedMotes.Count >= MatterRequired)
        {
            SetStatus(
                "CORE READY"
            );
        }
        else
        {
            SetStatus(
                "GATHER MATTER"
            );
        }
    }

    private void SetStatus(
        string status
    )
    {
        currentStatus =
            status;

        NotifyStateChanged();
    }

    private void NotifyStateChanged()
    {
        if (OnMinigameStateChanged == null)
        {
            return;
        }

        OnMinigameStateChanged.Invoke(
            capturedMotes.Count,
            MatterRequired,
            comboCount,
            currentStatus
        );
    }

    private void SpawnMote()
    {
        MatterMote mote =
            GetMoteFromPool();

        Vector2 direction =
            Random.insideUnitCircle.normalized;

        if (direction.sqrMagnitude < 0.01f)
        {
            direction =
                Vector2.right;
        }

        float distance =
            Random.Range(
                0.4f,
                spawnRadius
            );

        Vector3 spawnPosition =
            ClampPositionToCamera(
                new Vector3(
                    transform.position.x +
                    direction.x *
                    distance,

                    transform.position.y +
                    direction.y *
                    distance,

                    0f
                )
            );

        mote.transform.position =
            spawnPosition;

        mote.transform.localScale =
            Vector3.one *
            moteScale;

        mote.age = 0f;

        mote.lifetime =
            Random.Range(
                minLifetime,
                maxLifetime
            );

        mote.radius =
            moteScale *
            0.55f;

        mote.mass =
            Random.Range(
                0.8f,
                1.25f
            );

        mote.moveAngle =
            Random.Range(
                0f,
                Mathf.PI *
                2f
            );

        mote.moveChangeTimer =
            Random.Range(
                0.15f,
                directionChangeInterval
            );

        mote.velocity =
            Random.insideUnitCircle *
            0.35f;

        mote.condenseProgress = 0f;

        mote.state =
            MoteState.Free;

        mote.collisionFlashTimer =
            0f;

        mote.baseColor =
            PickWarmColor();

        if (mote.renderer != null)
        {
            mote.renderer.sprite =
                moteSprite;

            mote.renderer.color =
                mote.baseColor;

            mote.renderer.sortingOrder =
                sortingOrder;
        }

        if (mote.trailParticles != null)
        {
            var main =
                mote.trailParticles.main;

            Color particleColor =
                mote.baseColor;

            particleColor.a =
                1f;

            main.startColor =
                particleColor;

            mote.trailParticles.gameObject.SetActive(
                true
            );

            mote.trailParticles.Play();
        }

        mote.transform.gameObject.SetActive(
            true
        );

        activeMotes.Add(
            mote
        );
    }

    private MatterMote GetMoteFromPool()
    {
        if (motePool.Count > 0)
        {
            return motePool.Dequeue();
        }

        GameObject moteObject =
            new GameObject(
                "MatterMote"
            );

        moteObject.transform.SetParent(
            transform
        );

        SpriteRenderer renderer =
            moteObject.AddComponent<SpriteRenderer>();

        renderer.sprite =
            moteSprite;

        renderer.sortingOrder =
            sortingOrder;

        ParticleSystem trailParticles =
            null;

        if (moteParticlePrefab != null)
        {
            trailParticles =
                Instantiate(
                    moteParticlePrefab,
                    moteObject.transform
                );

            trailParticles.transform.localPosition =
                Vector3.zero;
        }

        MatterMote mote =
            new MatterMote();

        mote.transform =
            moteObject.transform;

        mote.renderer =
            renderer;

        mote.trailParticles =
            trailParticles;

        mote.baseColor =
            Color.white;

        return mote;
    }

    private void ReturnMoteToPool(
        MatterMote mote
    )
    {
        if (mote == null ||
            mote.transform == null)
        {
            return;
        }

        if (mote.trailParticles != null)
        {
            mote.trailParticles.Stop(
                true,
                ParticleSystemStopBehavior
                    .StopEmittingAndClear
            );
        }

        mote.transform.gameObject.SetActive(
            false
        );

        motePool.Enqueue(
            mote
        );
    }

    private Color PickWarmColor()
    {
        if (warmPalette != null &&
            warmPalette.Length > 0)
        {
            Color color =
                warmPalette[
                    Random.Range(
                        0,
                        warmPalette.Length
                    )
                ];

            color.a =
                1f;

            return color;
        }

        return new Color(
            1f,
            0.75f,
            0.25f,
            1f
        );
    }

    private Vector3 GetCursorWorldPosition()
    {
        if (targetCamera == null ||
            Mouse.current == null)
        {
            return Vector3.zero;
        }

        Vector2 pointerPosition =
            Mouse.current.position.ReadValue();

        Vector3 screenPosition =
            new Vector3(
                pointerPosition.x,
                pointerPosition.y,
                Mathf.Abs(
                    targetCamera.transform.position.z -
                    transform.position.z
                )
            );

        Vector3 worldPosition =
            targetCamera.ScreenToWorldPoint(
                screenPosition
            );

        worldPosition.z =
            0f;

        return worldPosition;
    }

    private Vector3 ClampPositionToCamera(
        Vector3 worldPosition
    )
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null)
            return worldPosition;

        float distance =
            Mathf.Abs(
                targetCamera.transform.position.z -
                worldPosition.z
            );

        Vector3 bottomLeft =
            targetCamera.ViewportToWorldPoint(
                new Vector3(
                    0f,
                    0f,
                    distance
                )
            );

        Vector3 topRight =
            targetCamera.ViewportToWorldPoint(
                new Vector3(
                    1f,
                    1f,
                    distance
                )
            );

        float minX =
            Mathf.Min(
                bottomLeft.x,
                topRight.x
            ) +
            cameraEdgeMargin;

        float maxX =
            Mathf.Max(
                bottomLeft.x,
                topRight.x
            ) -
            cameraEdgeMargin;

        float minY =
            Mathf.Min(
                bottomLeft.y,
                topRight.y
            ) +
            cameraEdgeMargin;

        float maxY =
            Mathf.Max(
                bottomLeft.y,
                topRight.y
            ) -
            cameraEdgeMargin;

        if (minX > maxX)
        {
            minX =
                maxX =
                    (
                        bottomLeft.x +
                        topRight.x
                    ) *
                    0.5f;
        }

        if (minY > maxY)
        {
            minY =
                maxY =
                    (
                        bottomLeft.y +
                        topRight.y
                    ) *
                    0.5f;
        }

        worldPosition.x =
            Mathf.Clamp(
                worldPosition.x,
                minX,
                maxX
            );

        worldPosition.y =
            Mathf.Clamp(
                worldPosition.y,
                minY,
                maxY
            );

        worldPosition.z =
            0f;

        return worldPosition;
    }

    private void UpdateMoteVisual(
        MatterMote mote
    )
    {
        if (mote.renderer == null)
            return;

        float flash =
            mote.collisionFlashTimer > 0f
                ? 0.45f
                : 0f;

        mote.collisionFlashTimer =
            Mathf.Max(
                0f,
                mote.collisionFlashTimer -
                Time.deltaTime
            );

        Color color =
            Color.Lerp(
                mote.baseColor,
                Color.white,
                flash
            );

        if (mote.state ==
            MoteState.Captured)
        {
            float pulse =
                1f +
                Mathf.Sin(
                    Time.time *
                    4f +
                    mote.orbitPhase
                ) *
                0.12f;

            mote.transform.localScale =
                Vector3.one *
                moteScale *
                pulse;

            color =
                Color.Lerp(
                    color,
                    Color.white,
                    0.25f
                );
        }
        else if (mote.state ==
                 MoteState.Collapsing)
        {
            color =
                Color.Lerp(
                    color,
                    Color.white,
                    0.8f
                );
        }

        mote.renderer.color =
            color;
    }
    private void LaunchCapturedMotes(
    Vector3 fieldVelocity
)
    {
        for (int i = 0; i < capturedMotes.Count; i++)
        {
            MatterMote mote =
                capturedMotes[i];

            if (mote.state != MoteState.Captured)
                continue;

            Vector3 center =
                divineFieldVisual != null
                    ? divineFieldVisual.transform.position
                    : transform.position;

            Vector3 radialDirection =
                mote.transform.position -
                center;

            radialDirection.z = 0f;

            if (radialDirection.sqrMagnitude < 0.001f)
                radialDirection = Vector3.right;

            radialDirection.Normalize();

            Vector3 tangentDirection =
                new Vector3(
                    -radialDirection.y,
                    radialDirection.x,
                    0f
                );

            float orbitalForce =
                            mote.orbitSpeed *
                            mote.orbitRadius *
                            0.65f;

            mote.velocity =
                tangentDirection *
                orbitalForce +
                radialDirection *
                1.8f +
                fieldVelocity *
                0.65f;

            mote.velocity =
                Vector3.ClampMagnitude(
                    mote.velocity,
                    maxMoteSpeed
                );

            mote.state =
                MoteState.Launched;
            mote.age = 0f;
            mote.lifetime += 6f;
        }

        if (capturedMotes.Count > 0)
        {
            capturedMotes.Clear();
            SetStatus(
                "MATTER RELEASED"
            );

            if (divineFieldVisual != null)
            {
                divineFieldVisual.SetCoreProgress(
                    0,
                    MatterRequired
                );
            }
        }
    }
    private void UpdateLaunchedMote(
      MatterMote mote
  )
    {
        mote.velocity *=
            Mathf.Pow(
                0.72f,
                Time.deltaTime
            );

        mote.transform.position +=
            mote.velocity *
            Time.deltaTime;

        TryWrapAcrossCamera(mote);

        if (mote.velocity.sqrMagnitude < 0.08f)
        {
            mote.state = MoteState.Free;
        }
    }
    private bool IsOutsideCameraView(Vector3 worldPosition)
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null)
            return false;

        Vector3 viewportPos = targetCamera.WorldToViewportPoint(worldPosition);
        float margin = 0.08f;

        return viewportPos.x < -margin ||
               viewportPos.x > 1f + margin ||
               viewportPos.y < -margin ||
               viewportPos.y > 1f + margin;
    }
    private Vector3 UnstickFromCameraEdge(
        MatterMote mote,
        Vector3 cursorWorldPosition
    )
    {
        Vector3 pos = mote.transform.position;
        Vector3 clamped = ClampPositionToCamera(pos);

        bool touchingLeft = pos.x <= clamped.x + 0.01f;
        bool touchingRight = pos.x >= clamped.x - 0.01f;
        bool touchingBottom = pos.y <= clamped.y + 0.01f;
        bool touchingTop = pos.y >= clamped.y - 0.01f;

        if (!touchingLeft && !touchingRight && !touchingBottom && !touchingTop)
            return pos;

        Vector3 fromCursor = pos - cursorWorldPosition;
        fromCursor.z = 0f;

        Vector3 tangent = new Vector3(-fromCursor.y, fromCursor.x, 0f);
        if (tangent.sqrMagnitude < 0.0001f)
            tangent = Vector3.up;
        else
            tangent.Normalize();

        Vector3 slideDir = tangent;
        if (touchingLeft || touchingRight)
            slideDir.x = 0f;
        if (touchingBottom || touchingTop)
            slideDir.y = 0f;

        if (slideDir.sqrMagnitude < 0.001f)
            slideDir = (clamped - pos).normalized;
        else
            slideDir.Normalize();

        mote.velocity += slideDir * (evasiveSpeed * 1.4f) * Time.deltaTime;
        mote.velocity = Vector3.ClampMagnitude(mote.velocity, maxMoteSpeed);

        return pos + slideDir * (0.45f * Time.deltaTime);
    }
    private void TryWrapAcrossCamera(MatterMote mote)
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null)
            return;

        float zPlane = mote.transform.position.z;
        float dist = Mathf.Abs(targetCamera.transform.position.z - zPlane);

        Vector3 minWorld = targetCamera.ViewportToWorldPoint(new Vector3(0f, 0f, dist));
        Vector3 maxWorld = targetCamera.ViewportToWorldPoint(new Vector3(1f, 1f, dist));

        float minX = Mathf.Min(minWorld.x, maxWorld.x);
        float maxX = Mathf.Max(minWorld.x, maxWorld.x);
        float minY = Mathf.Min(minWorld.y, maxWorld.y);
        float maxY = Mathf.Max(minWorld.y, maxWorld.y);

        float inset = 0.15f;
        Vector3 pos = mote.transform.position;
        Vector3 vel = mote.velocity;
        bool wrapped = false;

        if (pos.x <= minX)
        {
            pos.x = maxX - inset;
            vel.x = -Mathf.Abs(vel.x);
            wrapped = true;
        }
        else if (pos.x >= maxX)
        {
            pos.x = minX + inset;
            vel.x = Mathf.Abs(vel.x);
            wrapped = true;
        }

        if (pos.y <= minY)
        {
            pos.y = maxY - inset;
            vel.y = -Mathf.Abs(vel.y);
            wrapped = true;
        }
        else if (pos.y >= maxY)
        {
            pos.y = minY + inset;
            vel.y = Mathf.Abs(vel.y);
            wrapped = true;
        }

        if (wrapped)
        {
            pos.z = zPlane;
            mote.transform.position = pos;
            mote.velocity = vel;
        }
    }
}