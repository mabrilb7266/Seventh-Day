using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class WorldStatsUI : MonoBehaviour
{
    [Serializable]
    public class WorldStatRowBinding
    {
        public string statId;
        public string label;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI valueText;
        public TextMeshProUGUI productionText;
        public TextMeshProUGUI consumptionText;
        public TextMeshProUGUI netRateText;
        public TextMeshProUGUI statusText;
        public Image fillBar;
        public Slider slider;
    }

    [Header("References")]
    [SerializeField] private WorldManager worldManager;

    [Header("Open / Close Controls")]
    [SerializeField] private GameObject worldViewRoot;
    [SerializeField] private Button openViewButton;
    [SerializeField] private Button closeViewButton;
    [SerializeField] private bool hideWhenWorldInactive = true;

    [Header("World & Era Summary")]
    [SerializeField] private TextMeshProUGUI worldNameText;
    [SerializeField] private TextMeshProUGUI eraNameText;
    [SerializeField] private TextMeshProUGUI eraProgressText;
    [SerializeField] private Image eraProgressFill;
    [SerializeField] private Slider eraProgressSlider;
    [SerializeField] private TextMeshProUGUI generalStateText;

    [Header("World Stats Rows")]
    [SerializeField] private List<WorldStatRowBinding> statRows = new List<WorldStatRowBinding>();

    private bool isOpen;

    private void Awake()
    {
        if (worldManager == null)
            worldManager = FindFirstObjectByType<WorldManager>();

        EnsureDefaultRows();
        SetViewVisible(false, invokeRefresh: false);
    }

    private void OnEnable()
    {
        if (worldManager == null)
            worldManager = FindFirstObjectByType<WorldManager>();

        if (worldManager != null)
        {
            worldManager.OnWorldCreated += HandleWorldUpdated;
            worldManager.OnWorldSimulated += HandleWorldUpdated;
        }

        WorldEvents.OnWorldCreated += HandleWorldCreatedEvent;
        WorldEvents.OnWorldStatsChanged += HandleStatsChangedEvent;

        if (openViewButton != null)
            openViewButton.onClick.AddListener(OpenView);

        if (closeViewButton != null)
            closeViewButton.onClick.AddListener(CloseView);

        if (isOpen)
            RefreshView();
    }

    private void OnDisable()
    {
        if (worldManager != null)
        {
            worldManager.OnWorldCreated -= HandleWorldUpdated;
            worldManager.OnWorldSimulated -= HandleWorldUpdated;
        }

        WorldEvents.OnWorldCreated -= HandleWorldCreatedEvent;
        WorldEvents.OnWorldStatsChanged -= HandleStatsChangedEvent;

        if (openViewButton != null)
            openViewButton.onClick.RemoveListener(OpenView);

        if (closeViewButton != null)
            closeViewButton.onClick.RemoveListener(CloseView);
    }

    private void EnsureDefaultRows()
    {
        if (statRows != null && statRows.Count > 0) return;

        statRows = new List<WorldStatRowBinding>
        {
            new WorldStatRowBinding { statId = WorldStats.Water, label = "Agua" },
            new WorldStatRowBinding { statId = WorldStats.Oxygen, label = "Oxígeno" },
            new WorldStatRowBinding { statId = WorldStats.Carbon, label = "Carbono" },
            new WorldStatRowBinding { statId = WorldStats.Biomass, label = "Biomasa" },
            new WorldStatRowBinding { statId = WorldStats.Stability, label = "Estabilidad" }
        };
    }

    public void OpenView()
    {
        if (worldManager == null || !worldManager.IsSimulating)
            return;

        SetViewVisible(true, invokeRefresh: true);
    }

    public void CloseView()
    {
        SetViewVisible(false, invokeRefresh: false);
    }

    public void ToggleView()
    {
        if (isOpen)
            CloseView();
        else
            OpenView();
    }

    private void SetViewVisible(bool open, bool invokeRefresh)
    {
        isOpen = open && (worldManager == null || worldManager.IsSimulating);

        if (worldViewRoot != null)
            worldViewRoot.SetActive(isOpen);

        if (isOpen && invokeRefresh)
            RefreshView();
    }

    private void HandleWorldUpdated(WorldState world)
    {
        if (openViewButton != null)
            openViewButton.gameObject.SetActive(worldManager != null && worldManager.IsSimulating);

        if (hideWhenWorldInactive && (worldManager == null || !worldManager.IsSimulating))
        {
            CloseView();
            return;
        }

        if (isOpen)
            RefreshView();
    }

    private void HandleWorldCreatedEvent(WorldCreatedEvent evt)
    {
        HandleWorldUpdated(worldManager != null ? worldManager.ActiveWorld : null);
    }

    private void HandleStatsChangedEvent(WorldStatsChangedEvent evt)
    {
        if (isOpen)
            RefreshView();
    }

    public void RefreshView()
    {
        if (!isOpen) return;

        if (worldManager == null || !worldManager.IsSimulating || worldManager.ActiveWorld == null)
        {
            CloseView();
            return;
        }

        WorldState world = worldManager.ActiveWorld;
        float crit = worldManager.Config != null ? worldManager.Config.criticalThreshold : 0.15f;
        float deadzone = worldManager.Config != null ? worldManager.Config.trendDeadzone : 0.0005f;

        if (worldNameText != null)
            worldNameText.text = $"Mundo: {world.worldName}";

        string eraName = world.currentEra != null && !string.IsNullOrWhiteSpace(world.currentEra.name)
            ? world.currentEra.name
            : "Formation";
        float eraProgress = world.currentEra != null ? Mathf.Clamp01(world.currentEra.progress) : 0f;

        if (eraNameText != null)
            eraNameText.text = $"Era actual: {eraName}";

        if (eraProgressText != null)
            eraProgressText.text = $"Progreso de era: {eraProgress * 100f:0.#}%";

        if (eraProgressFill != null)
            eraProgressFill.fillAmount = eraProgress;

        if (eraProgressSlider != null)
            eraProgressSlider.value = eraProgress;

        if (generalStateText != null)
            generalStateText.text = $"Estado general: {EvaluateGeneralState(world.stats, crit, deadzone)}";

        foreach (WorldStatRowBinding row in statRows)
        {
            if (row == null) continue;

            WorldStatEntry stat = world.stats != null ? world.stats.GetStat(row.statId) : null;
            bool exists = stat != null;

            if (row.nameText != null)
                row.nameText.gameObject.SetActive(exists);
            if (row.valueText != null)
                row.valueText.gameObject.SetActive(exists);
            if (row.productionText != null)
                row.productionText.gameObject.SetActive(exists);
            if (row.consumptionText != null)
                row.consumptionText.gameObject.SetActive(exists);
            if (row.netRateText != null)
                row.netRateText.gameObject.SetActive(exists);
            if (row.statusText != null)
                row.statusText.gameObject.SetActive(exists);
            if (row.fillBar != null)
                row.fillBar.gameObject.SetActive(exists);
            if (row.slider != null)
                row.slider.gameObject.SetActive(exists);

            if (!exists) continue;

            float normalized = Mathf.Clamp01(stat.currentValue);
            StatTrendState trend = stat.GetTrendState(crit, deadzone);

            if (row.nameText != null)
                row.nameText.text = string.IsNullOrWhiteSpace(row.label) ? stat.id : row.label;

            if (row.valueText != null)
                row.valueText.text = $"{normalized * 100f:0.#}%";

            if (row.productionText != null)
                row.productionText.text = $"Prod: +{stat.productionPerSecond:0.###}/s";

            if (row.consumptionText != null)
                row.consumptionText.text = $"Cons: -{stat.consumptionPerSecond:0.###}/s";

            if (row.netRateText != null)
                row.netRateText.text = $"Neto: {FormatRate(stat.NetRatePerSecond)}";

            if (row.statusText != null)
                row.statusText.text = GetStatusLabel(trend);

            if (row.fillBar != null)
                row.fillBar.fillAmount = normalized;

            if (row.slider != null)
                row.slider.value = normalized;
        }
    }

    private string EvaluateGeneralState(WorldStats stats, float crit, float deadzone)
    {
        if (stats == null) return "Sin datos";

        WorldStatEntry stability = stats.GetStat(WorldStats.Stability);
        float stabilityVal = stability != null ? stability.currentValue : 0.5f;

        bool anyCritical = false;
        int growingCount = 0;
        int decreasingCount = 0;

        for (int i = 0; i < stats.entries.Count; i++)
        {
            WorldStatEntry entry = stats.entries[i];
            if (entry == null) continue;

            StatTrendState trend = entry.GetTrendState(crit, deadzone);
            if (trend == StatTrendState.Critical)
                anyCritical = true;
            else if (trend == StatTrendState.Growing)
                growingCount++;
            else if (trend == StatTrendState.Decreasing)
                decreasingCount++;
        }

        if (stabilityVal <= crit || anyCritical)
            return "Frágil / Crítico";

        if (growingCount > decreasingCount && stabilityVal >= 0.4f)
            return "En desarrollo";

        if (decreasingCount > growingCount)
            return "Inestable";

        return "Equilibrado";
    }

    private string FormatRate(float ratePerSec)
    {
        if (Mathf.Abs(ratePerSec) < 0.00005f)
            return "+0.000/s";

        string sign = ratePerSec >= 0f ? "+" : "";
        return $"{sign}{ratePerSec:0.###}/s";
    }

    private string GetStatusLabel(StatTrendState state)
    {
        return state switch
        {
            StatTrendState.Growing => "Creciendo",
            StatTrendState.Decreasing => "Disminuyendo",
            StatTrendState.Critical => "Crítico",
            _ => "Estable"
        };
    }
}
