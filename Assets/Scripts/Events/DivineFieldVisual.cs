using UnityEngine;
using UnityEngine.InputSystem;

public class DivineFieldVisual : MonoBehaviour
{
    [Header("Camera")]
    [SerializeField] private Camera targetCamera;

    [Header("Field Appearance")]
    [SerializeField] private float fieldRadius = 0.95f;

    [SerializeField, Range(0.25f, 0.85f)]
    private float attractionRadiusRatio = 0.55f;

    private float attractionRadius;

    [SerializeField] private int circleSegments = 48;
    [SerializeField] private float lineWidth = 0.025f;

    [SerializeField]
    private Color inactiveColor =
        new Color(0.35f, 0.55f, 1f, 0.08f);

    [SerializeField]
    private Color activeColor =
        new Color(0.75f, 0.9f, 1f, 0.75f);

    [SerializeField]
    private Color comboColor =
        new Color(1f, 0.65f, 0.2f, 0.9f);

    [SerializeField]
    private Color readyColor =
        new Color(1f, 0.9f, 0.3f, 1f);

    [Header("Animation")]
    [SerializeField] private float followSmoothness = 18f;
    [SerializeField] private float pulseSpeed = 7f;
    [SerializeField] private float pulseAmount = 0.08f;
    [SerializeField] private float comboScalePerLevel = 0.035f;
    [SerializeField] private float gatheredCoreScale = 0.12f;

    private LineRenderer outerRing;
    private LineRenderer innerRing;

    private bool fieldActive;
    private float pulseTimer;
    private int comboCount;
    private int matterGathered;
    private int matterRequired = 3;
    private Vector3 targetPosition;
    private bool hasTargetPosition;

    private void Awake()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        CreateRings();

        attractionRadius =
            fieldRadius *
            attractionRadiusRatio;

        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!fieldActive)
            return;

        UpdateTargetPosition();
        UpdatePosition();
        UpdateVisuals();
    }

    public void SetFieldRadius(float radius)
    {
        fieldRadius =
            Mathf.Max(
                0.25f,
                radius
            );

        attractionRadius =
            fieldRadius *
            attractionRadiusRatio;
    }

    public void SetFieldRadii(
        float outerRadius,
        float innerRadius
    )
    {
        fieldRadius =
            Mathf.Max(
                0.25f,
                outerRadius
            );

        attractionRadius =
            Mathf.Clamp(
                innerRadius,
                0.1f,
                fieldRadius
            );
    }

    public void SetCoreProgress(
        int gathered,
        int required
    )
    {
        matterRequired =
            Mathf.Max(
                1,
                required
            );

        matterGathered =
            Mathf.Clamp(
                gathered,
                0,
                matterRequired
            );
    }

    public void SetFieldActive(bool active)
    {
        fieldActive = active;

        if (!active)
        {
            comboCount = 0;
            pulseTimer = 0f;
            gameObject.SetActive(false);
            return;
        }

        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        UpdateTargetPosition();

        if (hasTargetPosition)
            transform.position = targetPosition;
    }

    public void SetCombo(int combo)
    {
        comboCount =
            Mathf.Max(
                0,
                combo
            );
    }

    public void Pulse()
    {
        pulseTimer = 1f;
    }

    private void UpdateTargetPosition()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null)
            return;

        if (Mouse.current == null)
            return;

        Vector2 mousePosition =
            Mouse.current.position.ReadValue();

        float distanceFromCamera =
            Mathf.Abs(
                targetCamera.transform.position.z -
                transform.position.z
            );

        Vector3 screenPosition =
            new Vector3(
                mousePosition.x,
                mousePosition.y,
                distanceFromCamera
            );

        targetPosition =
            targetCamera.ScreenToWorldPoint(
                screenPosition
            );

        targetPosition.z =
            transform.position.z;

        hasTargetPosition = true;
    }

    private void UpdatePosition()
    {
        if (!hasTargetPosition)
            return;

        float blend =
            1f -
            Mathf.Exp(
                -followSmoothness *
                Time.deltaTime
            );

        transform.position =
            Vector3.Lerp(
                transform.position,
                targetPosition,
                blend
            );
    }

    private void UpdateVisuals()
    {
        pulseTimer =
            Mathf.Max(
                0f,
                pulseTimer -
                Time.deltaTime *
                pulseSpeed
            );

        float idlePulse =
            Mathf.Sin(
                Time.time *
                pulseSpeed
            ) *
            pulseAmount;

        float activePulse =
            pulseTimer *
            pulseAmount *
            2f;

        float comboScale =
            1f +
            comboCount *
            comboScalePerLevel;

        float outerRadius =
            fieldRadius *
            comboScale *
            (
                1f +
                idlePulse +
                activePulse
            );

        float gatheredRatio =
            matterRequired > 0
                ? Mathf.Clamp01(
                    (float)matterGathered /
                    matterRequired
                )
                : 0f;

        float coreScale =
            1f +
            gatheredRatio *
            gatheredCoreScale;

        Color ringColor =
            GetOuterRingColor(
                gatheredRatio
            );

        UpdateRing(
            outerRing,
            outerRadius,
            ringColor
        );

        float innerRadiusRatio =
            fieldRadius > 0.001f
                ? attractionRadius /
                  fieldRadius
                : attractionRadiusRatio;

        float innerRadius =
            outerRadius *
            innerRadiusRatio *
            coreScale;

        Color innerColor =
            GetInnerRingColor(
                gatheredRatio,
                ringColor
            );

        UpdateRing(
            innerRing,
            innerRadius,
            innerColor
        );
    }

    private Color GetOuterRingColor(
        float gatheredRatio
    )
    {
        if (gatheredRatio >= 1f)
            return readyColor;

        if (comboCount >= 3)
            return comboColor;

        return activeColor;
    }

    private Color GetInnerRingColor(
        float gatheredRatio,
        Color ringColor
    )
    {
        Color baseRingColor =
            Color.Lerp(
                inactiveColor,
                ringColor,
                0.8f
            );

        if (gatheredRatio >= 1f)
        {
            return Color.Lerp(
                baseRingColor,
                readyColor,
                0.75f
            );
        }

        return baseRingColor;
    }

    private void CreateRings()
    {
        outerRing =
            CreateRing(
                "DivineFieldOuterRing",
                lineWidth
            );

        innerRing =
            CreateRing(
                "DivineFieldInnerRing",
                lineWidth *
                0.55f
            );
    }

    private LineRenderer CreateRing(
        string ringName,
        float width
    )
    {
        GameObject ringObject =
            new GameObject(
                ringName
            );

        ringObject.transform.SetParent(
            transform,
            false
        );

        LineRenderer line =
            ringObject.AddComponent<LineRenderer>();

        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount =
            circleSegments;

        line.startWidth =
            width;

        line.endWidth =
            width;

        line.sortingOrder =
            60;

        Shader spriteShader =
            Shader.Find(
                "Sprites/Default"
            );

        if (spriteShader != null)
        {
            line.material =
                new Material(
                    spriteShader
                );
        }

        line.textureMode =
            LineTextureMode.Stretch;

        return line;
    }

    private void UpdateRing(
        LineRenderer ring,
        float radius,
        Color color
    )
    {
        if (ring == null)
            return;

        ring.startColor =
            color;

        ring.endColor =
            color;

        for (int i = 0; i < circleSegments; i++)
        {
            float angle =
                (float)i /
                circleSegments *
                Mathf.PI *
                2f;

            Vector3 position =
                new Vector3(
                    Mathf.Cos(angle) *
                    radius,

                    Mathf.Sin(angle) *
                    radius,

                    0f
                );

            ring.SetPosition(
                i,
                position
            );
        }
    }
}