using System.Collections;
using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;

public class IntroSequence : MonoBehaviour
{
    [Header("Textos")]
    [SerializeField] private TextMeshProUGUI gameTitle;
    [SerializeField] private TextMeshProUGUI introMessage;
    [SerializeField] private TextMeshProUGUI tapMessage;

    [Header("Tiempos (segundos)")]
    [SerializeField] private float initialDelay = 0.5f;
    [SerializeField] private float titleFadeIn = 1.2f;
    [SerializeField] private float delayBeforeSubtitle = 0.5f;
    [SerializeField] private float subtitleFadeIn = 1.2f;
    [SerializeField] private float holdBeforeFadeOut = 2.0f;
    [SerializeField] private float titleAndSubtitleFadeOut = 1.0f;
    [SerializeField] private float tapFadeIn = 0.8f;
    [SerializeField] private float tapFadeOut = 0.6f;

    [Header("Opcional: parpadeo de Touch to Start")]
    [SerializeField] private bool pulseTapText = true;
    [SerializeField] private float pulseSpeed = 2.5f;

    [Header("Big Bang")]
    [SerializeField] private BigBangController bigBangController;

    private bool waitingForTap = false;
    private bool tapTriggered = false;
    private Coroutine sequenceRoutine;
    private Coroutine tapFadeRoutine;

    private void Awake()
    {
        ResetTextsInstant();
    }

    private void Update()
    {
        if (!waitingForTap || tapTriggered) return;

        if (WasScreenTouchedOrClicked())
        {
            tapTriggered = true;
            waitingForTap = false;

            if (tapFadeRoutine != null)
                StopCoroutine(tapFadeRoutine);

            tapFadeRoutine = StartCoroutine(OnTapFadeOut());
        }
    }

    /// <summary>
    /// Llama a este método al iniciar una Nueva Partida.
    /// </summary>
    public void PlayIntro()
    {
        StopAndHideIntro();

        gameObject.SetActive(true);
        if (gameTitle != null) gameTitle.gameObject.SetActive(true);
        if (introMessage != null) introMessage.gameObject.SetActive(true);
        if (tapMessage != null) tapMessage.gameObject.SetActive(true);

        ResetTextsInstant();
        sequenceRoutine = StartCoroutine(PlaySequence());
    }

    /// <summary>
    /// Corta la secuencia y oculta los textos (útil en menú principal o al Continuar).
    /// </summary>
    public void StopAndHideIntro()
    {
        waitingForTap = false;
        tapTriggered = false;

        if (sequenceRoutine != null)
        {
            StopCoroutine(sequenceRoutine);
            sequenceRoutine = null;
        }

        if (tapFadeRoutine != null)
        {
            StopCoroutine(tapFadeRoutine);
            tapFadeRoutine = null;
        }

        ResetTextsInstant();
    }

    private void ResetTextsInstant()
    {
        SetAlpha(gameTitle, 0f);
        SetAlpha(introMessage, 0f);
        SetAlpha(tapMessage, 0f);
    }

    private IEnumerator PlaySequence()
    {
        yield return new WaitForSeconds(initialDelay);

        // 1. Aparece el título
        yield return FadeText(gameTitle, 0f, 1f, titleFadeIn);

        yield return new WaitForSeconds(delayBeforeSubtitle);

        // 2. Aparece el subtítulo
        yield return FadeText(introMessage, 0f, 1f, subtitleFadeIn);

        // 3. Se mantienen un momento en pantalla
        yield return new WaitForSeconds(holdBeforeFadeOut);

        // 4. Desaparecen ambos a la vez
        Coroutine titleOut = StartCoroutine(FadeText(gameTitle, 1f, 0f, titleAndSubtitleFadeOut));
        yield return FadeText(introMessage, 1f, 0f, titleAndSubtitleFadeOut);
        yield return titleOut;

        // 5. Aparece "Touch to start"
        yield return FadeText(tapMessage, 0f, 1f, tapFadeIn);
        waitingForTap = true;

        // Pulso suave mientras espera el toque
        if (pulseTapText)
        {
            float timer = 0f;
            while (waitingForTap)
            {
                timer += Time.deltaTime * pulseSpeed;
                float alpha = Mathf.Lerp(0.3f, 1f, (Mathf.Sin(timer) + 1f) * 0.5f);
                SetAlpha(tapMessage, alpha);
                yield return null;
            }
        }
    }

    private IEnumerator OnTapFadeOut()
    {
        float currentAlpha = tapMessage != null ? tapMessage.color.a : 0f;
        yield return FadeText(tapMessage, currentAlpha, 0f, tapFadeOut);

        Debug.Log("¡Empezando el Big Bang!");

        if (bigBangController != null)
        {
            bigBangController.StartBigBang();
        }
        else
        {
            Debug.LogWarning("No hay ningún BigBangController asignado.");
        }

        sequenceRoutine = null;
        tapFadeRoutine = null;
    }

    private bool WasScreenTouchedOrClicked()
    {
        if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
            return true;

        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            return true;

        return false;
    }

    private IEnumerator FadeText(TMP_Text text, float from, float to, float duration)
    {
        if (text == null) yield break;

        if (duration <= 0f)
        {
            SetAlpha(text, to);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            SetAlpha(text, Mathf.Lerp(from, to, smoothT));
            yield return null;
        }

        SetAlpha(text, to);
    }

    private void SetAlpha(TMP_Text text, float alpha)
    {
        if (text == null) return;
        Color c = text.color;
        c.a = alpha;
        text.color = c;
    }
}