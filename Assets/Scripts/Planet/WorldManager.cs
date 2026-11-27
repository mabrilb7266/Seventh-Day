using System;
using System.Collections.Generic;
using UnityEngine;

public class WorldManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MainMenuController mainMenuController;
    [SerializeField] private SkillTreeManager skillTreeManager;
    [SerializeField] private ResourceManager resourceManager;

    [Header("World Seed Condition")]
    [SerializeField] private string worldSeedSkillId = "world_seed";
    [SerializeField] private int requiredWorldSeedLevel = 1;

    [Header("First World Defaults")]
    [SerializeField] private string defaultWorldName = "First World";
    [SerializeField] private int defaultDifficultyLevel = 1;

    [Header("Simulation Configuration")]
    [SerializeField] private WorldSimulationConfig simulationConfig = new WorldSimulationConfig();

    public bool IsSimulating => isActiveInGameplay && HasActiveWorld;
    public bool HasActiveWorld => activeWorld != null && activeWorld.isCreated && activeWorld.isUnlocked;
    public WorldState ActiveWorld => activeWorld;
    public WorldStats Stats => activeWorld != null ? activeWorld.stats : null;
    public WorldSimulationConfig Config => simulationConfig;

    public event Action<WorldState> OnWorldCreated;
    public event Action<WorldState> OnWorldSimulated;

    private WorldState activeWorld;
    private bool isEvaluating;
    private bool isActiveInGameplay;
    private float autoSaveTimer;
    private float accumulatedSignificantChange;
    private bool hasUnsavedWorldChanges;

    private void Awake()
    {
        ResolveReferences();
        if (simulationConfig == null)
            simulationConfig = new WorldSimulationConfig();
    }

    private void OnEnable()
    {
        ResolveReferences();

        if (mainMenuController != null)
            mainMenuController.OnGameplayStarted += HandleGameplayStarted;

        if (skillTreeManager != null)
            skillTreeManager.OnSkillTreeUpdated += HandleSkillTreeUpdated;
    }

    private void OnDisable()
    {
        if (mainMenuController != null)
            mainMenuController.OnGameplayStarted -= HandleGameplayStarted;

        if (skillTreeManager != null)
            skillTreeManager.OnSkillTreeUpdated -= HandleSkillTreeUpdated;

        FlushSaveIfDirty();
    }

    private void OnApplicationQuit()
    {
        FlushSaveIfDirty();
    }

    private void Update()
    {
        if (!isActiveInGameplay || !HasActiveWorld || activeWorld.stats == null || activeWorld.stats.entries == null)
            return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (simulationConfig == null)
            simulationConfig = new WorldSimulationConfig();

        RecalculateRates();

        List<WorldStatEntry> entries = activeWorld.stats.entries;
        for (int i = 0; i < entries.Count; i++)
        {
            WorldStatEntry stat = entries[i];
            if (stat == null) continue;

            float netRate = stat.NetRatePerSecond;
            if (Mathf.Approximately(netRate, 0f)) continue;

            float prev = stat.currentValue;
            float next = stat.ClampValue(prev + netRate * dt);
            if (!Mathf.Approximately(prev, next))
            {
                stat.currentValue = next;
                float delta = Mathf.Abs(next - prev);
                accumulatedSignificantChange += delta;
                hasUnsavedWorldChanges = true;
                WorldEvents.PublishWorldStatsChanged(activeWorld.worldId, stat.id, prev, next);
            }
        }

        OnWorldSimulated?.Invoke(activeWorld);

        if (accumulatedSignificantChange >= simulationConfig.significantStatDeltaForSave)
        {
            accumulatedSignificantChange = 0f;
            SaveWorldToExistingSave();
        }

        autoSaveTimer += dt;
        if (autoSaveTimer >= Mathf.Max(1f, simulationConfig.autoSaveIntervalSeconds))
        {
            autoSaveTimer = 0f;
            if (hasUnsavedWorldChanges)
                SaveWorldToExistingSave();
        }
    }

    public void RecalculateRates()
    {
        if (!HasActiveWorld || activeWorld.stats == null)
            return;

        if (simulationConfig == null)
            simulationConfig = new WorldSimulationConfig();

        WorldStatEntry water =
            activeWorld.stats.GetStat(WorldStats.Water);

        WorldStatEntry oxygen =
            activeWorld.stats.GetStat(WorldStats.Oxygen);

        WorldStatEntry carbon =
            activeWorld.stats.GetStat(WorldStats.Carbon);

        WorldStatEntry biomass =
            activeWorld.stats.GetStat(WorldStats.Biomass);

        WorldStatEntry stability =
            activeWorld.stats.GetStat(WorldStats.Stability);

        /*
- World Seed only creates the world.
- It does not generate or consume resources.
         *
- The simulation begins after the player buys
- the first skill from the World tree.
         */
        if (!HasPurchasedWorldSkill())
        {
            ClearAllRates(water, oxygen, carbon, biomass, stability);
            return;
        }

        float waterValue =
            water != null ? water.currentValue : 0f;

        float oxygenValue =
            oxygen != null ? oxygen.currentValue : 0f;

        float carbonValue =
            carbon != null ? carbon.currentValue : 0f;

        float biomassValue =
            biomass != null ? biomass.currentValue : 0f;

        float stabilityValue =
            stability != null ? stability.currentValue : 0f;

        if (water != null)
        {
            water.productionPerSecond =
                Mathf.Max(
                    0f,
                    simulationConfig.waterBaseProduction
                );

            water.consumptionPerSecond =
                Mathf.Max(
                    0f,
                    biomassValue *
                    simulationConfig.waterBiomassConsumption
                );
        }

        if (oxygen != null)
        {
            oxygen.productionPerSecond =
                Mathf.Max(
                    0f,
                    simulationConfig.oxygenBaseProduction +
                    biomassValue *
                    simulationConfig.oxygenBiomassProduction
                );

            oxygen.consumptionPerSecond =
                Mathf.Max(
                    0f,
                    biomassValue *
                    simulationConfig.oxygenPopulationConsumption
                );
        }

        if (carbon != null)
        {
            carbon.productionPerSecond =
                Mathf.Max(
                    0f,
                    simulationConfig.carbonBaseProduction
                );

            carbon.consumptionPerSecond =
                Mathf.Max(
                    0f,
                    biomassValue *
                    simulationConfig.carbonBiomassConsumption +
                    simulationConfig.carbonTechnologyConsumption
                );
        }

        if (biomass != null)
        {
            float growth =
                waterValue *
                oxygenValue *
                carbonValue *
                stabilityValue *
                simulationConfig.biomassGrowthRate;

            biomass.productionPerSecond =
                Mathf.Max(0f, growth);

            biomass.consumptionPerSecond =
                Mathf.Max(
                    0f,
                    simulationConfig.biomassBaseConsumption
                );
        }

        if (stability != null)
        {
            float stabilityProduction =
                Mathf.Max(
                    0f,
                    simulationConfig.stabilityBaseProduction +
                    simulationConfig.stabilityBonuses
                );

            float stabilityConsumption =
                Mathf.Max(
                    0f,
                    simulationConfig.stabilityDecayRate +
                    simulationConfig.stabilityCarbonPollutionFactor +
                    simulationConfig.stabilityDisasterPressure
                );

            stability.productionPerSecond =
                stabilityProduction;

            stability.consumptionPerSecond =
                stabilityConsumption;
        }
    }

    public void SaveWorldToExistingSave()
    {
        GameSaveData saveData = GetCurrentSave();
        if (saveData == null || !HasActiveWorld) return;

        activeWorld.EnsureValidStructure();
        saveData.firstWorld = activeWorld;
        hasUnsavedWorldChanges = false;
        autoSaveTimer = 0f;

        if (resourceManager != null)
            resourceManager.SaveProgress();
        else
            SaveSystem.Save(saveData);
    }

    private void FlushSaveIfDirty()
    {
        if (hasUnsavedWorldChanges && HasActiveWorld)
            SaveWorldToExistingSave();
    }

    private void ResolveReferences()
    {
        if (mainMenuController == null)
            mainMenuController = FindFirstObjectByType<MainMenuController>();

        if (skillTreeManager == null)
            skillTreeManager = FindFirstObjectByType<SkillTreeManager>();

        if (resourceManager == null)
            resourceManager = FindFirstObjectByType<ResourceManager>();
    }

    private void HandleGameplayStarted(GameSaveData saveData)
    {
        isActiveInGameplay = true;
        activeWorld = null;
        autoSaveTimer = 0f;
        accumulatedSignificantChange = 0f;
        hasUnsavedWorldChanges = false;

        if (saveData != null && saveData.firstWorld != null && saveData.firstWorld.isCreated)
        {
            activeWorld = saveData.firstWorld;
            activeWorld.isUnlocked = true;
            activeWorld.EnsureValidStructure();
            OnWorldCreated?.Invoke(activeWorld);
            WorldEvents.PublishWorldCreated(activeWorld);
        }

        EvaluateWorldCreationIfNeeded(saveIfCreated: true);
        if (HasActiveWorld)
            RecalculateRates();
    }

    private void HandleSkillTreeUpdated()
    {
        EvaluateWorldCreationIfNeeded(saveIfCreated: true);
        if (HasActiveWorld)
        {
            RecalculateRates();
            SaveWorldToExistingSave();
        }
    }

    public void EvaluateWorldCreationIfNeeded(bool saveIfCreated)
    {
        if (!isActiveInGameplay || isEvaluating) return;
        isEvaluating = true;

        try
        {
            ResolveReferences();
            GameSaveData saveData = GetCurrentSave();
            if (saveData == null) return;

            if (saveData.firstWorld != null && saveData.firstWorld.isCreated)
            {
                activeWorld = saveData.firstWorld;
                activeWorld.isUnlocked = true;
                activeWorld.EnsureValidStructure();
                return;
            }

            int reqLevel = Mathf.Max(1, requiredWorldSeedLevel);
            int currentLevel = skillTreeManager != null
                ? skillTreeManager.GetLevel(worldSeedSkillId)
                : (resourceManager != null ? resourceManager.GetSkillLevel(worldSeedSkillId) : 0);

            if (currentLevel < reqLevel) return;

            WorldStats stats = new WorldStats();
            stats.InitializeDefaultStats();

            WorldState created = new WorldState
            {
                worldId = "world_01",
                worldName = string.IsNullOrWhiteSpace(defaultWorldName) ? "First World" : defaultWorldName.Trim(),
                worldSeed = GenerateSeed(saveData),
                isUnlocked = true,
                isCreated = true,
                creationTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                difficultyLevel = Mathf.Max(1, defaultDifficultyLevel),
                currentEra = new WorldEraState
                {
                    id = "formation",
                    name = "Formation",
                    progress = 0f
                },
                stats = stats
            };

            created.EnsureValidStructure();
            saveData.firstWorld = created;
            saveData.worldsCreated = Mathf.Max(saveData.worldsCreated + 1, 1);
            activeWorld = created;
            hasUnsavedWorldChanges = false;

            if (saveIfCreated)
            {
                if (resourceManager != null)
                    resourceManager.SaveProgress();
                else
                    SaveSystem.Save(saveData);
            }

            OnWorldCreated?.Invoke(activeWorld);
            WorldEvents.PublishWorldCreated(activeWorld);
        }
        finally
        {
            isEvaluating = false;
        }
    }

    private int GenerateSeed(GameSaveData saveData)
    {
        unchecked
        {
            int hash = 17;
            hash = hash * 31 + (saveData.bigBangCompleted ? 1 : 0);
            hash = hash * 31 + saveData.currentEra;
            hash = hash * 31 + (saveData.skillLevels != null ? saveData.skillLevels.Count : 0);
            hash = hash * 31 + Mathf.RoundToInt((float)(saveData.beliefPoints % 100000.0));
            return Math.Abs(hash);
        }
    }

    private GameSaveData GetCurrentSave()
    {
        return mainMenuController != null ? mainMenuController.CurrentSave : null;
    }

    private bool HasPurchasedWorldSkill()
    {
        if (skillTreeManager == null)
            return false;

        IReadOnlyList<SkillTreeManager.SkillNodeData> skills =
            skillTreeManager.Skills;

        if (skills == null)
            return false;

        foreach (SkillTreeManager.SkillNodeData skill in skills)
        {
            if (skill == null)
                continue;

            if (string.IsNullOrWhiteSpace(skill.treeId))
                continue;

            if (!skill.treeId.Equals(
                    "world",
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (skillTreeManager.GetLevel(skill.id) > 0)
                return true;
        }

        return false;
    }

    private void ClearAllRates(
        WorldStatEntry water,
        WorldStatEntry oxygen,
        WorldStatEntry carbon,
        WorldStatEntry biomass,
        WorldStatEntry stability)
    {
        ClearRate(water);
        ClearRate(oxygen);
        ClearRate(carbon);
        ClearRate(biomass);
        ClearRate(stability);
    }

    private void ClearRate(WorldStatEntry stat)
    {
        if (stat == null)
            return;

        stat.productionPerSecond = 0f;
        stat.consumptionPerSecond = 0f;
    }
}