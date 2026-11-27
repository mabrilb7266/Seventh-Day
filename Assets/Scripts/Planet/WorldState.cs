using System;
using System.Collections.Generic;
using UnityEngine;

public enum StatTrendState
{
    Stable,
    Growing,
    Decreasing,
    Critical
}

public enum WorldStatCategory
{
    Divine,
    Atmosphere,
    Biosphere,
    Civilization,
    Industry
}

[Serializable]
public class WorldStatEntry
{
    public string id;
    public float currentValue;
    public float initialValue;
    public float minValue = 0f;
    public float maxValue = 1f;
    public float productionPerSecond = 0f;
    public float consumptionPerSecond = 0f;

    public WorldStatEntry(
        string id,
        float initialValue,
        float minValue = 0f,
        float maxValue = 1f,
        float productionPerSecond = 0f,
        float consumptionPerSecond = 0f)
    {
        this.id = id;
        this.minValue = minValue;
        this.maxValue = Mathf.Max(this.minValue, maxValue);
        this.initialValue = Mathf.Clamp(initialValue, this.minValue, this.maxValue);
        this.currentValue = this.initialValue;
        this.productionPerSecond = productionPerSecond;
        this.consumptionPerSecond = consumptionPerSecond;
    }

    public float NetRatePerSecond => productionPerSecond - consumptionPerSecond;

    public float ClampValue(float value)
    {
        return Mathf.Clamp(value, minValue, maxValue);
    }

    public StatTrendState GetTrendState(float criticalThreshold = 0.15f, float deadzone = 0.0005f)
    {
        if (currentValue <= criticalThreshold)
            return StatTrendState.Critical;

        float net = NetRatePerSecond;
        if (net > deadzone)
            return StatTrendState.Growing;
        if (net < -deadzone)
            return StatTrendState.Decreasing;

        return StatTrendState.Stable;
    }
}

[Serializable]
public class WorldEraState
{
    public string id = "formation";
    public string name = "Formation";
    public float progress = 0f;
}

[Serializable]
public class WorldStats
{
    public const string Water = "water";
    public const string Oxygen = "oxygen";
    public const string Carbon = "carbon";
    public const string Biomass = "biomass";
    public const string Stability = "stability";

    public List<WorldStatEntry> entries = new List<WorldStatEntry>();

    public void InitializeDefaultStats()
    {
        entries = new List<WorldStatEntry>
        {
            new WorldStatEntry(Water, 0.45f),
            new WorldStatEntry(Oxygen, 0.20f),
            new WorldStatEntry(Carbon, 0.30f),
            new WorldStatEntry(Biomass, 0.05f),
            new WorldStatEntry(Stability, 0.70f)
        };
    }

    public void EnsureDefaultsAndSanitize()
    {
        if (entries == null)
            entries = new List<WorldStatEntry>();

        EnsureStat(Water, 0.45f);
        EnsureStat(Oxygen, 0.20f);
        EnsureStat(Carbon, 0.30f);
        EnsureStat(Biomass, 0.05f);
        EnsureStat(Stability, 0.70f);

        foreach (var entry in entries)
        {
            if (entry == null) continue;
            entry.maxValue = Mathf.Max(entry.minValue, entry.maxValue);
            entry.initialValue = entry.ClampValue(entry.initialValue);
            entry.currentValue = entry.ClampValue(entry.currentValue);
        }
    }

    private void EnsureStat(string statId, float defaultInitial)
    {
        if (GetStat(statId) != null) return;
        entries.Add(new WorldStatEntry(statId, defaultInitial));
    }

    public WorldStatEntry GetStat(string statId)
    {
        if (string.IsNullOrEmpty(statId) || entries == null) return null;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i] != null && entries[i].id == statId)
                return entries[i];
        }
        return null;
    }

    public float GetValueOrDefault(string statId, float fallback = 0f)
    {
        WorldStatEntry stat = GetStat(statId);
        return stat != null ? stat.currentValue : fallback;
    }
}

[Serializable]
public class WorldState
{
    public string worldId = "";
    public string worldName = "First World";
    public int worldSeed = 0;
    public bool isUnlocked = false;
    public bool isCreated = false;
    public double creationTime = 0.0;
    public int difficultyLevel = 1;

    public WorldEraState currentEra = new WorldEraState
    {
        id = "formation",
        name = "Formation",
        progress = 0f
    };

    public WorldStats stats = new WorldStats();

    public void EnsureValidStructure()
    {
        if (currentEra == null)
        {
            currentEra = new WorldEraState
            {
                id = "formation",
                name = "Formation",
                progress = 0f
            };
        }
        else
        {
            if (string.IsNullOrWhiteSpace(currentEra.id))
                currentEra.id = "formation";
            if (string.IsNullOrWhiteSpace(currentEra.name))
                currentEra.name = "Formation";
            currentEra.progress = Mathf.Clamp01(currentEra.progress);
        }

        if (stats == null)
            stats = new WorldStats();

        stats.EnsureDefaultsAndSanitize();
    }
}