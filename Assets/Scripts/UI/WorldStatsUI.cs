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

    [Header("Compact Bar")]
    [SerializeField] private GameObject compactWorldRoot;
    [SerializeField] private TextMeshProUGUI compactWorldHeaderText;
    [SerializeField] private TextMeshProUGUI compactWorldStatsText;

    [Header("Detailed World View")]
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

    [Header("Detailed World Stats Rows")]
    [SerializeField]
    private List<WorldStatRowBinding> statRows =
        new List<WorldStatRowBinding>();

    private bool isOpen;

    private void Awake()
    {
        if (worldManager == null)
            worldManager = FindFirstObjectByType<WorldManager>();

        EnsureDefaultRows();

        SetCompactWorldVisible(false);
        SetDetailedViewVisible(false, false);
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

        RefreshAll();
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
        if (statRows != null && statRows.Count > 0)
            return;

        statRows = new List<WorldStatRowBinding>
        {
            new WorldStatRowBinding
            {
                statId = WorldStats.Water,
                label = "H2O"
            },

            new WorldStatRowBinding
            {
                statId = WorldStats.Oxygen,
                label = "O2"
            },

            new WorldStatRowBinding
            {
                statId = WorldStats.Carbon,
                label = "C"
            },

            new WorldStatRowBinding
            {
                statId = WorldStats.Biomass,
                label = "Biomass"
            },

            new WorldStatRowBinding
            {
                statId = WorldStats.Stability,
                label = "Stability"
            }
        };
    }

    private void HandleWorldUpdated(WorldState world)
    {
        RefreshAll();
    }

    private void HandleWorldCreatedEvent(WorldCreatedEvent evt)
    {
        RefreshAll();
    }

    private void HandleStatsChangedEvent(WorldStatsChangedEvent evt)
    {
        RefreshAll();
    }

    private void RefreshAll()
    {
        bool hasWorld =
            worldManager != null &&
            worldManager.IsSimulating &&
            worldManager.ActiveWorld != null;

        SetCompactWorldVisible(hasWorld);

        if (openViewButton != null)
            openViewButton.gameObject.SetActive(hasWorld);

        if (!hasWorld)
        {
            if (isOpen)
                CloseView();

            return;
        }

        RefreshCompactBar();

        if (isOpen)
            RefreshDetailedView();
    }

    private void SetCompactWorldVisible(bool visible)
    {
        if (compactWorldRoot != null)
            compactWorldRoot.SetActive(visible);
    }

    private void RefreshCompactBar()
    {
        if (worldManager == null ||
            worldManager.ActiveWorld == null ||
            worldManager.ActiveWorld.stats == null)
        {
            return;
        }

        WorldState world = worldManager.ActiveWorld;
        WorldStats stats = world.stats;

        if (compactWorldHeaderText != null)
        {
            compactWorldHeaderText.text =
                $"WORLD — {world.worldName.ToUpperInvariant()}";
        }

        if (compactWorldStatsText != null)
        {
            WorldStatEntry water = stats.GetStat(WorldStats.Water);
            WorldStatEntry oxygen = stats.GetStat(WorldStats.Oxygen);
            WorldStatEntry carbon = stats.GetStat(WorldStats.Carbon);
            WorldStatEntry biomass = stats.GetStat(WorldStats.Biomass);
            WorldStatEntry stability = stats.GetStat(WorldStats.Stability);

            string[] lines =
            {
                FormatCompactStat("H2O", water),
                FormatCompactStat("O2", oxygen),
                FormatCompactStat("C", carbon),
                FormatCompactStat("Biomass", biomass),
                FormatCompactStat("Stability", stability)
            };

            compactWorldStatsText.text = string.Join("\n", lines);
        }
    }

    private string FormatCompactStat(
        string label,
        WorldStatEntry stat)
    {
        if (stat == null)
            return $"{label}: --";

        float percentage = Mathf.Clamp01(stat.currentValue) * 100f;
        string trend = GetCompactTrend(stat);

        return $"{label}: {percentage:0.#}% {trend}";
    }

    private string GetCompactTrend(WorldStatEntry stat)
    {
        if (worldManager == null || worldManager.Config == null)
            return string.Empty;

        StatTrendState trend = stat.GetTrendState(
            worldManager.Config.criticalThreshold,
            worldManager.Config.trendDeadzone
        );

        switch (trend)
        {
            case StatTrendState.Growing:
                return "+";

            case StatTrendState.Decreasing:
                return "-";

            case StatTrendState.Critical:
                return "!";

            default:
                return "=";
        }
    }

    public void OpenView()
    {
        if (worldManager == null ||
            !worldManager.IsSimulating ||
            worldManager.ActiveWorld == null)
        {
            return;
        }

        SetDetailedViewVisible(true, true);
    }

    public void CloseView()
    {
        SetDetailedViewVisible(false, false);
    }

    public void ToggleView()
    {
        if (isOpen)
            CloseView();
        else
            OpenView();
    }

    private void SetDetailedViewVisible(
        bool visible,
        bool refresh)
    {
        isOpen =
            visible &&
            worldManager != null &&
            worldManager.IsSimulating &&
            worldManager.ActiveWorld != null;

        if (worldViewRoot != null)
            worldViewRoot.SetActive(isOpen);

        if (isOpen && refresh)
            RefreshDetailedView();
    }

    public void RefreshDetailedView()
    {
        if (!isOpen)
            return;

        if (worldManager == null ||
            !worldManager.IsSimulating ||
            worldManager.ActiveWorld == null)
        {
            CloseView();
            return;
        }

        WorldState world = worldManager.ActiveWorld;

        float criticalThreshold =
            worldManager.Config != null
                ? worldManager.Config.criticalThreshold
                : 0.15f;

        float trendDeadzone =
            worldManager.Config != null
                ? worldManager.Config.trendDeadzone
                : 0.0005f;

        if (worldNameText != null)
            worldNameText.text = $"Mundo: {world.worldName}";

        string eraName =
            world.currentEra != null &&
            !string.IsNullOrWhiteSpace(world.currentEra.name)
                ? world.currentEra.name
                : "Formation";

        float eraProgress =
            world.currentEra != null
                ? Mathf.Clamp01(world.currentEra.progress)
                : 0f;

        if (eraNameText != null)
            eraNameText.text = $"Era actual: {eraName}";

        if (eraProgressText != null)
        {
            eraProgressText.text =
                $"Progreso de era: {eraProgress * 100f:0.#}%";
        }

        if (eraProgressFill != null)
            eraProgressFill.fillAmount = eraProgress;

        if (eraProgressSlider != null)
            eraProgressSlider.value = eraProgress;

        if (generalStateText != null)
        {
            string generalState = EvaluateGeneralState(
                world.stats,
                criticalThreshold,
                trendDeadzone
            );

            generalStateText.text = $"Estado general: {generalState}";
        }

        RefreshStatRows(
            world.stats,
            criticalThreshold,
            trendDeadzone
        );
    }

    private void RefreshStatRows(
        WorldStats stats,
        float criticalThreshold,
        float trendDeadzone)
    {
        if (stats == null || statRows == null)
            return;

        foreach (WorldStatRowBinding row in statRows)
        {
            if (row == null)
                continue;

            WorldStatEntry stat = stats.GetStat(row.statId);
            bool exists = stat != null;

            SetObjectVisible(row.nameText, exists);
            SetObjectVisible(row.valueText, exists);
            SetObjectVisible(row.productionText, exists);
            SetObjectVisible(row.consumptionText, exists);
            SetObjectVisible(row.netRateText, exists);
            SetObjectVisible(row.statusText, exists);
            SetObjectVisible(row.fillBar, exists);
            SetObjectVisible(row.slider, exists);

            if (!exists)
                continue;

            float normalizedValue = Mathf.Clamp01(stat.currentValue);

            StatTrendState trend =
                stat.GetTrendState(
                    criticalThreshold,
                    trendDeadzone
                );

            if (row.nameText != null)
            {
                row.nameText.text =
                    string.IsNullOrWhiteSpace(row.label)
                        ? stat.id
                        : row.label;
            }

            if (row.valueText != null)
            {
                row.valueText.text =
                    $"{normalizedValue * 100f:0.#}%";
            }

            if (row.productionText != null)
            {
                row.productionText.text =
                    $"Producción: +{stat.productionPerSecond:0.###}/s";
            }

            if (row.consumptionText != null)
            {
                row.consumptionText.text =
                    $"Consumo: -{stat.consumptionPerSecond:0.###}/s";
            }

            if (row.netRateText != null)
            {
                row.netRateText.text =
                    $"Neto: {FormatRate(stat.NetRatePerSecond)}";
            }

            if (row.statusText != null)
                row.statusText.text = GetStatusLabel(trend);

            if (row.fillBar != null)
                row.fillBar.fillAmount = normalizedValue;

            if (row.slider != null)
            {
                row.slider.SetValueWithoutNotify(
                    normalizedValue
                );
            }
        }
    }

    private void SetObjectVisible(
        Component component,
        bool visible)
    {
        if (component != null)
            component.gameObject.SetActive(visible);
    }

    private string EvaluateGeneralState(
        WorldStats stats,
        float criticalThreshold,
        float trendDeadzone)
    {
        if (stats == null || stats.entries == null)
            return "Sin datos";

        WorldStatEntry stability =
            stats.GetStat(WorldStats.Stability);

        float stabilityValue =
            stability != null
                ? stability.currentValue
                : 0.5f;

        bool anyCritical = false;
        int growingCount = 0;
        int decreasingCount = 0;

        foreach (WorldStatEntry entry in stats.entries)
        {
            if (entry == null)
                continue;

            StatTrendState trend =
                entry.GetTrendState(
                    criticalThreshold,
                    trendDeadzone
                );

            if (trend == StatTrendState.Critical)
                anyCritical = true;
            else if (trend == StatTrendState.Growing)
                growingCount++;
            else if (trend == StatTrendState.Decreasing)
                decreasingCount++;
        }

        if (stabilityValue <= criticalThreshold || anyCritical)
            return "Fragile / Critical";

        if (growingCount > decreasingCount &&
            stabilityValue >= 0.4f)
        {
            return "Developing";
        }

        if (decreasingCount > growingCount)
            return "Unstable";

        return "Balanced";
    }

    private string FormatRate(float ratePerSecond)
    {
        if (Mathf.Abs(ratePerSecond) < 0.00005f)
            return "0.000/s";

        string sign = ratePerSecond >= 0f ? "+" : "";

        return $"{sign}{ratePerSecond:0.###}/s";
    }

    private string GetStatusLabel(StatTrendState state)
    {
        switch (state)
        {
            case StatTrendState.Growing:
                return "Growing";

            case StatTrendState.Decreasing:
                return "Decreasing";

            case StatTrendState.Critical:
                return "Critical";

            default:
                return "Stable";
        }
    }
}
