using System;
using UnityEngine;

[Serializable]
public class WorldSimulationConfig
{
    [Header("Water (0..1)")]
    public float waterBaseProduction = 0.010f;
    public float waterBiomassConsumption = 0.008f;

    [Header("Oxygen (0..1)")]
    public float oxygenBaseProduction = 0.006f;
    public float oxygenBiomassProduction = 0.006f;
    public float oxygenPopulationConsumption = 0.003f; // 0 en Fase 2

    [Header("Carbon (0..1)")]
    public float carbonBaseProduction = 0.004f;
    public float carbonBiomassConsumption = 0.004f;
    public float carbonTechnologyConsumption = 0f; // 0 en Fase 2

    [Header("Biomass (0..1)")]
    public float biomassGrowthRate = 0.025f;
    public float biomassBaseConsumption = 0.002f;

    [Header("Stability (0..1)")]
    public float stabilityBaseProduction = 0f;
    public float stabilityDecayRate = 0.001f;
    public float stabilityCarbonPollutionFactor = 0f; // Preparado para fases futuras
    public float stabilityDisasterPressure = 0f; // Preparado para fases futuras
    public float stabilityBonuses = 0f; // Preparado para fases futuras

    [Header("Thresholds & Persistence")]
    [Range(0.01f, 0.5f)] public float criticalThreshold = 0.15f;
    [Range(0.0001f, 0.01f)] public float trendDeadzone = 0.0005f;
    [Min(1f)] public float autoSaveIntervalSeconds = 15f;
    [Range(0.001f, 0.25f)] public float significantStatDeltaForSave = 0.02f;
}