using UnityEngine;
using UnityEngine.InputSystem;

public class CursorTrailParticles : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Camera targetCamera;
    [SerializeField] private ParticleSystem trailParticles;
    [SerializeField] private Transform attractionPoint;

    [Header("Cursor")]
    [SerializeField] private bool hideSystemCursor = true;
    [SerializeField] private float zOffset = 0f;

    [Header("Densidad del rastro")]
    [SerializeField] private float stepDistance = 0.03f;
    [SerializeField] private int maxParticlesPerFrame = 40;

    [Header("Gravedad")]
    [SerializeField] private bool attractionEnabled = false;
    [SerializeField] private float gravityStrength = 3f;
    [SerializeField] private float gravityAcceleration = 5f;
    [SerializeField] private float absorptionRadius = 0.08f;

    private Vector3 lastPos;
    private bool hasLastPos = false;
    private float distanceAccumulator = 0f;

    private ParticleSystem.Particle[] particles;
    private ParticleSystem.MinMaxCurve defaultStartLifetime;

    private void Awake()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (trailParticles == null)
            trailParticles = GetComponent<ParticleSystem>();

        if (trailParticles != null)
        {
            particles = new ParticleSystem.Particle[
                trailParticles.main.maxParticles
            ];
            defaultStartLifetime = trailParticles.main.startLifetime;
        }
    }

    private void OnEnable()
    {
        if (hideSystemCursor)
            Cursor.visible = false;
    }

    private void OnDisable()
    {
        Cursor.visible = true;
    }

    private void Update()
    {
        UpdateCursor();

        if (attractionEnabled)
            ApplyGravity();
    }

    // SEGUIMIENTO DEL CURSOR

    private void UpdateCursor()
    {
        if (Pointer.current == null ||
            targetCamera == null ||
            trailParticles == null)
            return;

        Vector2 screenPos = Pointer.current.position.ReadValue();

        float distanceToCam = Mathf.Abs(
            targetCamera.transform.position.z - zOffset
        );

        Vector3 currentPos = targetCamera.ScreenToWorldPoint(
            new Vector3(screenPos.x, screenPos.y, distanceToCam)
        );

        currentPos.z = zOffset;
        transform.position = currentPos;

        if (!hasLastPos)
        {
            lastPos = currentPos;
            hasLastPos = true;
            EmitAt(currentPos);
            return;
        }

        float frameDist = Vector3.Distance(lastPos, currentPos);
        distanceAccumulator += frameDist;

        int emittedThisFrame = 0;

        while (distanceAccumulator >= stepDistance &&
               emittedThisFrame < maxParticlesPerFrame)
        {
            distanceAccumulator -= stepDistance;

            float t = frameDist > 0.0001f
                ? 1f - distanceAccumulator / frameDist
                : 1f;

            Vector3 spawnPos = Vector3.Lerp(
                lastPos,
                currentPos,
                Mathf.Clamp01(t)
            );

            EmitAt(spawnPos);
            emittedThisFrame++;
        }

        lastPos = currentPos;
    }

    // ATRACCIÓN GRAVITATORIA

    private void ApplyGravity()
    {
        if (attractionPoint == null || trailParticles == null || particles == null)
            return;

        int count = trailParticles.GetParticles(particles);

        for (int i = 0; i < count; i++)
        {
            Vector3 direction =
                attractionPoint.position - particles[i].position;

            float distance = direction.magnitude;

            if (distance <= absorptionRadius)
            {
                particles[i].remainingLifetime = 0f;
                continue;
            }

            float gravity = gravityStrength *
                (1f + 1f / Mathf.Max(distance, 0.1f));

            Vector3 acceleration =
                direction.normalized * gravity * gravityAcceleration;

            particles[i].velocity +=
                acceleration * Time.deltaTime;
        }

        trailParticles.SetParticles(particles, count);
    }

    // ACTIVAR Y DESACTIVAR GRAVEDAD

    public void StartAttraction()
    {
        attractionEnabled = true;

        if (trailParticles != null)
        {
            var main = trailParticles.main;
            main.startLifetime = 4f;
        }

        Debug.Log("La gravedad de la singularidad está activa.");
    }

    public void StopAttraction()
    {
        attractionEnabled = false;
        distanceAccumulator = 0f;

        if (trailParticles != null)
        {
            var main = trailParticles.main;
            main.startLifetime = defaultStartLifetime;
        }

        Debug.Log("La atracción gravitatoria ha terminado.");
    }

    public void ResetCursor()
    {
        attractionEnabled = false;
        hasLastPos = false;
        distanceAccumulator = 0f;

        if (trailParticles != null)
        {
            trailParticles.Clear();

            var main = trailParticles.main;
            main.startLifetime = defaultStartLifetime;
        }
    }

    private void EmitAt(Vector3 worldPos)
    {
        var emitParams = new ParticleSystem.EmitParams
        {
            position = worldPos
        };

        trailParticles.Emit(emitParams, 1);
    }
}