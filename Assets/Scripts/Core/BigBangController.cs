using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;

public class BigBangController : MonoBehaviour
{
    [Header("Elementos visuales")]
    [SerializeField] private GameObject introRoot; // Opcional: objeto padre si agrupas la secuencia
    [SerializeField] private GameObject singularity;
    [SerializeField] private GameObject singularityHalo;
    [SerializeField] private GameObject singularityParticles;
    [SerializeField] private GameObject shockwave;
    [SerializeField] private GameObject explosionFlash;

    [Header("Impacto extra (opcionales)")]
    [SerializeField] private Light2D globalLight;
    [SerializeField] private float lightPeakIntensity = 2.8f;
    [SerializeField] private float lightRecoveryDuration = 0.5f;
    [SerializeField] private ParticleSystem explosionBurstParticles;
    [SerializeField] private int burstCount = 220;

    [Header("Crecimiento del núcleo")]
    [SerializeField] private float initialSize = 0.03f;
    [SerializeField] private float finalSize = 0.55f;

    [Header("Crecimiento del halo")]
    [SerializeField] private float haloInitialSize = 0.05f;
    [SerializeField] private float haloFinalSize = 1.4f;

    [Header("Duración")]
    [SerializeField] private float growthDuration = 8f;

    [Header("Pulsación y rotación del halo")]
    [SerializeField] private float pulseSpeed = 1.8f;
    [SerializeField] private float pulseIntensity = 0.08f;
    [SerializeField] private float haloAlpha = 0.55f;
    [SerializeField] private float haloRotationSpeed = 25f;

    [Header("Contracción de la singularidad")]
    [SerializeField] private float contractionDuration = 2f;
    [SerializeField] private float contractedCoreSize = 0.045f;
    [SerializeField] private float contractedHaloSize = 0.12f;
    [SerializeField] private float pauseBeforeExplosion = 0.35f;
    [SerializeField] private float coreJitterAmount = 0.015f;

    [Header("Cámara progresiva (tensión -> explosión)")]
    [SerializeField] private Camera targetCamera;
    [SerializeField] private float startShakeIntensity = 0.02f;
    [SerializeField] private float growthEndShakeIntensity = 0.09f;
    [SerializeField] private float contractionPeakShakeIntensity = 0.22f;
    [SerializeField] private float preExplosionShakeIntensity = 0.32f;
    [SerializeField] private float explosionShakeIntensity = 0.75f;
    [SerializeField] private float explosionShakeDuration = 0.55f;
    [SerializeField] private float cameraZoomOutAmount = 0.6f;
    [SerializeField] private float cameraZoomDuration = 0.85f;

    [Header("Suavizado de cámara")]
    [SerializeField] private float shakeNoiseFrequency = 2.2f;
    [SerializeField] private float cameraReturnSmoothness = 12f;

    [Header("Explosión")]
    [SerializeField] private float flashDuration = 0.25f;
    [SerializeField] private float shockwaveDelay = 0.03f;
    [SerializeField] private float shockwaveStartSize = 0.5f;
    [SerializeField] private float shockwaveDuration = 1.15f;
    [SerializeField] private float shockwaveFinalSize = 16f;
    [SerializeField][Range(0f, 0.9f)] private float shockwaveFadeStart = 0.2f;

    [Header("Capas extra de la explosión")]
    [SerializeField][Range(0, 4)] private int secondaryShockwaveCount = 3;
    [SerializeField] private float secondaryShockwaveDelay = 0.16f;
    [SerializeField] private float secondaryShockwaveSpacing = 0.18f;
    [SerializeField] private float secondaryShockwaveDuration = 1.35f;
    [SerializeField][Range(0.05f, 1f)] private float secondaryShockwaveAlpha = 0.32f;

    [Header("Partículas del universo")]
    [SerializeField] private CursorTrailParticles cursorTrail;

    public event Action OnBigBangFinished;

    private bool hasStarted = false;
    private Coroutine haloPulseRoutine;
    private float currentRotationSpeed;
    private float currentContinuousShake = 0f;
    private Vector3 cameraBaseLocalPos;
    private bool hasCameraBasePos = false;
    private float baseOrthoSize;
    private bool hasBaseOrthoSize = false;
    private float baseLightIntensity = 1f;
    private float shakeNoiseTime;
    private Vector2 shakeNoiseSeed;
    private readonly List<GameObject> secondaryShockwaves = new List<GameObject>();
    private ParticleSystem singularityParticleSystem;

    private void Awake()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        CacheCameraBaselines();

        if (globalLight != null)
            baseLightIntensity = globalLight.intensity;

        currentRotationSpeed = haloRotationSpeed;
        shakeNoiseSeed = new Vector2(Random.Range(0f, 1000f), Random.Range(0f, 1000f));
        if (singularityParticles != null)
            singularityParticleSystem = singularityParticles.GetComponent<ParticleSystem>();
        HideAllIntroElements();
    }

    public void HideAllIntroElements()
    {
        hasStarted = false;
        currentContinuousShake = 0f;
        currentRotationSpeed = haloRotationSpeed;

        if (haloPulseRoutine != null)
        {
            StopCoroutine(haloPulseRoutine);
            haloPulseRoutine = null;
        }

        if (singularity != null) singularity.SetActive(false);
        if (singularityHalo != null) singularityHalo.SetActive(false);
        if (singularityParticles != null) singularityParticles.SetActive(false);
        if (shockwave != null) shockwave.SetActive(false);
        if (explosionFlash != null) explosionFlash.SetActive(false);
        if (introRoot != null) introRoot.SetActive(false);

        for (int i = secondaryShockwaves.Count - 1; i >= 0; i--)
        {
            if (secondaryShockwaves[i] != null)
                Destroy(secondaryShockwaves[i]);
        }
        secondaryShockwaves.Clear();

        if (targetCamera != null && hasCameraBasePos)
            targetCamera.transform.localPosition = cameraBaseLocalPos;

        if (targetCamera != null && targetCamera.orthographic && hasBaseOrthoSize)
            targetCamera.orthographicSize = baseOrthoSize;

        if (globalLight != null)
            globalLight.intensity = baseLightIntensity;
    }

    public void PrepareIntroForNewGame()
    {
        HideAllIntroElements();
        if (introRoot != null) introRoot.SetActive(true);
    }

    private void CacheCameraBaselines()
    {
        if (targetCamera == null) return;

        if (!hasCameraBasePos)
        {
            cameraBaseLocalPos = targetCamera.transform.localPosition;
            hasCameraBasePos = true;
        }

        if (targetCamera.orthographic && !hasBaseOrthoSize)
        {
            baseOrthoSize = targetCamera.orthographicSize;
            hasBaseOrthoSize = true;
        }
    }

    private void Update()
    {
        if (singularityHalo != null && singularityHalo.activeSelf)
        {
            singularityHalo.transform.Rotate(0f, 0f, currentRotationSpeed * Time.deltaTime);
        }

        // Temblor progresivo durante formación, contracción y tensión previa
        if (targetCamera != null && hasCameraBasePos)
        {
            Vector3 targetPosition = cameraBaseLocalPos;

            if (currentContinuousShake > 0f)
            {
                shakeNoiseTime += Time.deltaTime * shakeNoiseFrequency;
                Vector2 noise = new Vector2(
                    Mathf.PerlinNoise(shakeNoiseSeed.x, shakeNoiseTime) * 2f - 1f,
                    Mathf.PerlinNoise(shakeNoiseSeed.y, shakeNoiseTime) * 2f - 1f
                );
                targetPosition += new Vector3(noise.x, noise.y, 0f) * currentContinuousShake;
            }

            float smoothing = 1f - Mathf.Exp(-cameraReturnSmoothness * Time.deltaTime);
            targetCamera.transform.localPosition = Vector3.Lerp(
                targetCamera.transform.localPosition,
                targetPosition,
                smoothing
            );
        }
    }

    public void RestoreCursor()
    {
        if (cursorTrail != null)
        {
            cursorTrail.ResetCursor();
            Debug.Log("El cursor ha recuperado su rastro.");
        }
    }

    public void StartBigBang()
    {
        if (hasStarted) return;

        hasStarted = true;
        if (introRoot != null) introRoot.SetActive(true);
        currentRotationSpeed = haloRotationSpeed;
        shakeNoiseTime = 0f;
        CacheCameraBaselines();
        StartCoroutine(SingularitySequence());
    }

    private IEnumerator SingularitySequence()
    {
        if (singularity != null) singularity.SetActive(true);
        if (singularityHalo != null) singularityHalo.SetActive(true);
        if (singularityParticles != null) singularityParticles.SetActive(true);

        if (cursorTrail != null)
        {
            cursorTrail.StartAttraction();
        }
        else
        {
            Debug.LogWarning("No hay CursorTrailParticles asignado.");
        }

        if (singularity != null)
            singularity.transform.localScale = Vector3.one * initialSize;

        if (singularityHalo != null)
            singularityHalo.transform.localScale = Vector3.one * haloInitialSize;

        float elapsed = 0f;

        while (elapsed < growthDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / growthDuration);
            float smoothProgress = Mathf.SmoothStep(0f, 1f, progress);

            // Escala progresiva del temblor desde el inicio
            currentContinuousShake = Mathf.Lerp(startShakeIntensity, growthEndShakeIntensity, Mathf.Pow(progress, 1.5f));

            if (singularity != null)
            {
                float pulse = 1f + Mathf.Sin(elapsed * 4.5f) * 0.025f * smoothProgress;
                float coreSize = Mathf.Lerp(initialSize, finalSize, smoothProgress) * pulse;
                singularity.transform.localScale = Vector3.one * coreSize;
            }

            if (singularityHalo != null)
            {
                float haloSize = Mathf.Lerp(haloInitialSize, haloFinalSize, smoothProgress);
                singularityHalo.transform.localScale = Vector3.one * haloSize;
            }

            if (singularityParticleSystem != null)
            {
                var emission = singularityParticleSystem.emission;
                emission.rateOverTime = Mathf.Lerp(8f, 32f, smoothProgress);
                var main = singularityParticleSystem.main;
                main.startSize = Mathf.Lerp(0.08f, 0.18f, smoothProgress);
            }

            yield return null;
        }

        if (singularity != null)
            singularity.transform.localScale = Vector3.one * finalSize;

        if (singularityHalo != null)
            singularityHalo.transform.localScale = Vector3.one * haloFinalSize;

        haloPulseRoutine = StartCoroutine(PulseHalo());

        Debug.Log("Singularidad formada. Comienza la concentración de energía.");

        yield return new WaitForSeconds(0.5f);

        yield return StartCoroutine(ContractSingularity());

        yield return StartCoroutine(PreExplosionTension(pauseBeforeExplosion));

        yield return StartCoroutine(ExplosionSequence());
    }

    private IEnumerator PulseHalo()
    {
        if (singularityHalo == null) yield break;

        SpriteRenderer haloRenderer = singularityHalo.GetComponent<SpriteRenderer>();
        if (haloRenderer != null)
        {
            Color haloColor = haloRenderer.color;
            haloColor.a = haloAlpha;
            haloRenderer.color = haloColor;
        }

        Vector3 baseScale = singularityHalo.transform.localScale;
        float pulseElapsed = 0f;
        float blendInDuration = 0.35f;

        while (true)
        {
            pulseElapsed += Time.deltaTime;
            float blendIn = Mathf.Clamp01(pulseElapsed / blendInDuration);
            float wave = Mathf.Sin(pulseElapsed * pulseSpeed);
            float pulse = 1f + wave * pulseIntensity * blendIn;

            singularityHalo.transform.localScale = baseScale * pulse;

            yield return null;
        }
    }

    private IEnumerator ContractSingularity()
    {
        Debug.Log("¡La singularidad comienza a contraerse!");

        if (haloPulseRoutine != null)
        {
            StopCoroutine(haloPulseRoutine);
            haloPulseRoutine = null;
        }

        Vector3 initialCoreScale = singularity != null ? singularity.transform.localScale : Vector3.one * finalSize;
        Vector3 initialHaloScale = singularityHalo != null ? singularityHalo.transform.localScale : Vector3.one * haloFinalSize;

        Vector3 finalCoreScale = Vector3.one * contractedCoreSize;
        Vector3 finalHaloScale = Vector3.one * contractedHaloSize;

        float elapsed = 0f;

        while (elapsed < contractionDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / contractionDuration);
            float easeIn = Mathf.Pow(progress, 2.4f);

            currentRotationSpeed = Mathf.Lerp(haloRotationSpeed, haloRotationSpeed * 4.5f, easeIn);
            currentContinuousShake = Mathf.Lerp(growthEndShakeIntensity, contractionPeakShakeIntensity, easeIn);

            if (singularity != null)
                singularity.transform.localScale = Vector3.Lerp(initialCoreScale, finalCoreScale, easeIn);

            if (singularityHalo != null)
                singularityHalo.transform.localScale = Vector3.Lerp(initialHaloScale, finalHaloScale, easeIn);

            yield return null;
        }

        if (singularity != null)
            singularity.transform.localScale = finalCoreScale;

        if (singularityHalo != null)
            singularityHalo.transform.localScale = finalHaloScale;

        if (singularityParticleSystem != null)
        {
            var emission = singularityParticleSystem.emission;
            emission.rateOverTime = 3f;
        }

        Debug.Log("La energía está completamente concentrada.");
    }

    private IEnumerator PreExplosionTension(float duration)
    {
        currentContinuousShake = preExplosionShakeIntensity;

        if (duration <= 0f || singularity == null) yield break;

        Vector3 basePos = singularity.transform.localPosition;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float currentJitter = coreJitterAmount * Mathf.Lerp(0.6f, 1.5f, t);

            float jitterTime = Time.time * 8f;
            Vector2 noise = new Vector2(
                Mathf.PerlinNoise(jitterTime, 11.37f) * 2f - 1f,
                Mathf.PerlinNoise(23.81f, jitterTime) * 2f - 1f
            );
            Vector3 targetPosition = basePos + new Vector3(noise.x, noise.y, 0f) * currentJitter;
            singularity.transform.localPosition = Vector3.Lerp(
                singularity.transform.localPosition,
                targetPosition,
                1f - Mathf.Exp(-18f * Time.deltaTime)
            );
            yield return null;
        }

        singularity.transform.localPosition = basePos;
    }

    private IEnumerator ExplosionSequence()
    {
        Debug.Log("¡BIG BANG!");

        // Apagamos el shake continuo porque la explosión toma el control con su propio decaimiento
        currentContinuousShake = 0f;

        if (cursorTrail != null)
        {
            cursorTrail.StopAttraction();
        }

        if (explosionBurstParticles != null && burstCount > 0)
        {
            explosionBurstParticles.Emit(burstCount);
        }

        if (explosionFlash != null)
        {
            explosionFlash.SetActive(true);
            explosionFlash.transform.localScale = Vector3.one * 0.1f;
        }

        if (shockwave != null)
        {
            shockwave.SetActive(false);
            shockwave.transform.localScale = Vector3.one * shockwaveStartSize;
        }

        CreateSecondaryShockwaves();

        SpriteRenderer flashRenderer = explosionFlash != null ? explosionFlash.GetComponent<SpriteRenderer>() : null;
        SpriteRenderer waveRenderer = shockwave != null ? shockwave.GetComponent<SpriteRenderer>() : null;

        Color flashColor = flashRenderer != null ? flashRenderer.color : Color.white;
        Color waveColor = waveRenderer != null ? waveRenderer.color : Color.white;
        float waveInitialAlpha = waveColor.a;

        if (flashRenderer != null)
        {
            flashColor.a = 0f;
            flashRenderer.color = flashColor;
        }

        if (globalLight != null)
        {
            baseLightIntensity = globalLight.intensity;
            globalLight.intensity = lightPeakIntensity;
        }

        CacheCameraBaselines();

        float elapsed = 0f;
        float waveEndTime = shockwaveDelay + shockwaveDuration;
        float maxDuration = Mathf.Max(waveEndTime, flashDuration, explosionShakeDuration, lightRecoveryDuration, cameraZoomDuration);
        bool singularityHidden = false;
        bool waveActivated = false;

        while (elapsed < maxDuration)
        {
            elapsed += Time.deltaTime;

            if (!singularityHidden && elapsed >= Mathf.Min(0.05f, flashDuration * 0.25f))
            {
                singularityHidden = true;
                if (singularity != null) singularity.SetActive(false);
                if (singularityHalo != null) singularityHalo.SetActive(false);
                if (singularityParticles != null) singularityParticles.SetActive(false);
            }

            if (shockwave != null && elapsed >= shockwaveDelay && elapsed <= waveEndTime)
            {
                if (!waveActivated)
                {
                    waveActivated = true;
                    shockwave.SetActive(true);
                }

                float waveProgress = Mathf.Clamp01((elapsed - shockwaveDelay) / Mathf.Max(shockwaveDuration, 0.01f));
                float easeOut = 1f - Mathf.Pow(1f - waveProgress, 3f);
                float waveSize = Mathf.Lerp(shockwaveStartSize, shockwaveFinalSize, easeOut);
                shockwave.transform.localScale = Vector3.one * waveSize;

                if (waveRenderer != null)
                {
                    float fadeDenom = Mathf.Max(1f - shockwaveFadeStart, 0.05f);
                    float fadeProgress = Mathf.Clamp01((waveProgress - shockwaveFadeStart) / fadeDenom);
                    waveColor.a = Mathf.Lerp(waveInitialAlpha, 0f, fadeProgress);
                    waveRenderer.color = waveColor;
                }
            }

            UpdateSecondaryShockwaves(elapsed);

            if (explosionFlash != null && elapsed <= flashDuration)
            {
                float flashProgress = Mathf.Clamp01(elapsed / Mathf.Max(flashDuration, 0.01f));
                float flashAlpha = flashProgress < 0.15f
                    ? Mathf.Lerp(0f, 1f, flashProgress / 0.15f)
                    : Mathf.Pow(1f - ((flashProgress - 0.15f) / 0.85f), 2f);

                if (flashRenderer != null)
                {
                    flashColor.a = flashAlpha;
                    flashRenderer.color = flashColor;
                }

                float flashSize = Mathf.Lerp(0.1f, 4.5f, 1f - Mathf.Pow(1f - flashProgress, 2f));
                explosionFlash.transform.localScale = Vector3.one * flashSize;
            }

            if (globalLight != null)
            {
                float lightProgress = Mathf.Clamp01(elapsed / Mathf.Max(lightRecoveryDuration, 0.01f));
                globalLight.intensity = Mathf.Lerp(lightPeakIntensity, baseLightIntensity, Mathf.SmoothStep(0f, 1f, lightProgress));
            }

            if (targetCamera != null && targetCamera.orthographic && hasBaseOrthoSize)
            {
                float zoomProgress = Mathf.Clamp01(elapsed / Mathf.Max(cameraZoomDuration, 0.01f));
                float zoomCurve = zoomProgress < 0.25f
                    ? 1f - Mathf.Pow(1f - (zoomProgress / 0.25f), 2f)
                    : 1f - Mathf.SmoothStep(0f, 1f, (zoomProgress - 0.25f) / 0.75f);

                targetCamera.orthographicSize = baseOrthoSize + (cameraZoomOutAmount * zoomCurve);
            }

            if (targetCamera != null && hasCameraBasePos)
            {
                if (elapsed <= explosionShakeDuration)
                {
                    float t = Mathf.Clamp01(elapsed / Mathf.Max(explosionShakeDuration, 0.01f));
                    float punchFalloff = Mathf.Pow(1f - t, 2.2f);
                    shakeNoiseTime += Time.deltaTime * (shakeNoiseFrequency * 2.5f);
                    Vector2 noise = new Vector2(
                        Mathf.PerlinNoise(shakeNoiseSeed.x, shakeNoiseTime) * 2f - 1f,
                        Mathf.PerlinNoise(shakeNoiseSeed.y, shakeNoiseTime) * 2f - 1f
                    );
                    Vector2 shake = noise * (explosionShakeIntensity * punchFalloff);
                    targetCamera.transform.localPosition = cameraBaseLocalPos + new Vector3(shake.x, shake.y, 0f);
                }
                else
                {
                    targetCamera.transform.localPosition = cameraBaseLocalPos;
                }
            }

            yield return null;
        }

        if (targetCamera != null && targetCamera.orthographic && hasBaseOrthoSize)
            targetCamera.orthographicSize = baseOrthoSize;

        if (globalLight != null)
            globalLight.intensity = baseLightIntensity;

        if (targetCamera != null && hasCameraBasePos)
            targetCamera.transform.localPosition = cameraBaseLocalPos;

        if (waveRenderer != null)
        {
            waveColor.a = waveInitialAlpha;
            waveRenderer.color = waveColor;
        }

        if (shockwave != null) shockwave.SetActive(false);
        if (explosionFlash != null) explosionFlash.SetActive(false);

        for (int i = secondaryShockwaves.Count - 1; i >= 0; i--)
        {
            if (secondaryShockwaves[i] != null)
                Destroy(secondaryShockwaves[i]);
        }
        secondaryShockwaves.Clear();

        hasStarted = false;
        currentRotationSpeed = haloRotationSpeed;
        Debug.Log("Expansión inicial completada.");

        OnBigBangFinished?.Invoke();
    }

    private void CreateSecondaryShockwaves()
    {
        if (shockwave == null || secondaryShockwaveCount <= 0) return;

        for (int i = 0; i < secondaryShockwaveCount; i++)
        {
            GameObject ring = Instantiate(shockwave, shockwave.transform.parent);
            ring.name = $"SecondaryShockwave_{i + 1}";
            ring.SetActive(false);

            SpriteRenderer renderer = ring.GetComponent<SpriteRenderer>();
            if (renderer != null)
            {
                Color color = renderer.color;
                color.a = secondaryShockwaveAlpha;
                renderer.color = color;
                renderer.sortingOrder = renderer.sortingOrder - 1 - i;
            }

            secondaryShockwaves.Add(ring);
        }
    }

    private void UpdateSecondaryShockwaves(float elapsed)
    {
        for (int i = 0; i < secondaryShockwaves.Count; i++)
        {
            GameObject ring = secondaryShockwaves[i];
            if (ring == null) continue;

            float delay = shockwaveDelay + secondaryShockwaveDelay * (i + 1);
            float progress = Mathf.Clamp01((elapsed - delay) / Mathf.Max(secondaryShockwaveDuration, 0.01f));

            if (elapsed < delay)
            {
                ring.SetActive(false);
                continue;
            }

            ring.SetActive(true);
            float easedProgress = 1f - Mathf.Pow(1f - progress, 3f);
            float startSize = shockwaveStartSize * (0.65f + i * secondaryShockwaveSpacing);
            float finalSize = shockwaveFinalSize * (0.72f + i * 0.12f);
            ring.transform.localScale = Vector3.one * Mathf.Lerp(startSize, finalSize, easedProgress);

            SpriteRenderer renderer = ring.GetComponent<SpriteRenderer>();
            if (renderer != null)
            {
                Color color = renderer.color;
                color.a = Mathf.Lerp(secondaryShockwaveAlpha, 0f, Mathf.SmoothStep(0f, 1f, progress));
                renderer.color = color;
            }
        }
    }
<<<<<<< HEAD
}
=======
}
>>>>>>> 786497b5e7bcc27bd53c93af0a1f295d1f1d5033
