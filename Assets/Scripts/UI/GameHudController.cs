using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GameplayHudController : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private ResourceManager resourceManager;

    [Header("Textos HUD")]
    [SerializeField] private TextMeshProUGUI pointsText;
    [SerializeField] private TextMeshProUGUI perSecondText;
    [SerializeField] private TextMeshProUGUI eraText;

    [Header("Botones básicos")]
    [SerializeField] private Button generateButton;
    [SerializeField] private Button saveButton;

    private void OnEnable()
    {
        if (resourceManager != null)
        {
            resourceManager.OnResourcesChanged += UpdateResourceTexts;
            resourceManager.OnEraChanged += UpdateEraText;
            UpdateResourceTexts(resourceManager.BeliefPoints, resourceManager.PointsPerSecond);
            UpdateEraText(resourceManager.CurrentEra);
        }

        if (generateButton != null)
            generateButton.onClick.AddListener(OnGenerateClicked);

        if (saveButton != null)
            saveButton.onClick.AddListener(OnSaveClicked);
    }

    private void OnDisable()
    {
        if (resourceManager != null)
        {
            resourceManager.OnResourcesChanged -= UpdateResourceTexts;
            resourceManager.OnEraChanged -= UpdateEraText;
        }

        if (generateButton != null)
            generateButton.onClick.RemoveListener(OnGenerateClicked);

        if (saveButton != null)
            saveButton.onClick.RemoveListener(OnSaveClicked);
    }

    private void OnGenerateClicked()
    {
        if (resourceManager != null)
            resourceManager.AddClickPoints();
    }

    private void OnSaveClicked()
    {
        if (resourceManager != null)
            resourceManager.SaveProgress();
    }

    private void UpdateResourceTexts(double points, double perSecond)
    {
        if (pointsText != null)
            pointsText.text = $"Esencia: {ResourceManager.FormatNumber(points)}";

        if (perSecondText != null)
            perSecondText.text = $"+{ResourceManager.FormatNumber(perSecond)}/s";
    }

    private void UpdateEraText(int era)
    {
        if (eraText != null)
            eraText.text = $"Era {era}";
    }
}