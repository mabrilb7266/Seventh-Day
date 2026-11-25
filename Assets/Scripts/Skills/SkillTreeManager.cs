using System;
using System.Collections.Generic;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using static UnityEngine.EventSystems.EventTrigger;

public class SkillTreeManager : MonoBehaviour
{
    [Serializable]
    public class SkillNodeData
    {
        public float moteSpawnBonusPerLevel = 0f;
        public string id;
        public string treeId = "cosmos";
        public string title;
        [TextArea(1, 2)]
        public string description;
        public int maxLevel = 5;
        public double baseCost = 10;
        public double costMultiplier = 1.6;
        public string prerequisiteId;

        [Header("Constellation Graph Position")]
        public Vector2 graphPosition;

        [Header("Per-Level Gameplay Effects")]
        public float trackRadiusBonusPerLevel = 0.05f;
        public float condenseSpeedBonusPerLevel = 0.12f;
        public double passiveEssencePerLevel = 0.25;
        public double essenceRewardBonusPerLevel = 0.5;
        public bool unlocksFirstWorldObject = false;
        public string unlocksTabId = "";

        [Header("Space Visual Impact")]
        public string visualGroupId;
        public int visualObjectsPerLevel = 2;
    }

    [Header("References")]
    [SerializeField] private ResourceManager resourceManager;
    [SerializeField] private MainMenuController mainMenuController;
    [SerializeField] private ParticleCondensationMinigame condensationMinigame;
    [SerializeField] private SpaceVisualSpawner spaceVisualSpawner;
    [SerializeField] private GameObject firstWorldObject;

    [Header("Catalog (Recommended)")]
    [SerializeField] private SkillTreeCatalogSO catalog;

    [Header("Fallback Skill Tree Definitions (If Catalog is None)")]
    [SerializeField]
    private List<SkillNodeData> fallbackSkills = new List<SkillNodeData>
    {
        new SkillNodeData
        {
            id = "starlight_conduit",
            treeId = "cosmos",
            title = "Starlight Conduit",
            description = "Places orbiting stars and widens tracking radius",
            maxLevel = 5,
            baseCost = 5,
            costMultiplier = 1.55,
            prerequisiteId = "",
            graphPosition = new Vector2(-240f, -80f),
            trackRadiusBonusPerLevel = 0.05f,
            visualGroupId = "stars",
            visualObjectsPerLevel = 3
        },
        new SkillNodeData
        {
            id = "stellar_core",
            treeId = "cosmos",
            title = "Stellar Core",
            description = "Ignites radiant cores, speeds up condensation, +Essence/s",
            maxLevel = 5,
            baseCost = 15,
            costMultiplier = 1.65,
            prerequisiteId = "starlight_conduit",
            graphPosition = new Vector2(0f, 60f),
            condenseSpeedBonusPerLevel = 0.12f,
            passiveEssencePerLevel = 0.35,
            visualGroupId = "cores",
            visualObjectsPerLevel = 2
        },
        new SkillNodeData
        {
            id = "world_seed",
            treeId = "cosmos",
            title = "World Seed",
            description = "Shapes the first world and boosts Essence per mote",
            maxLevel = 3,
            baseCost = 35,
            costMultiplier = 1.8,
            prerequisiteId = "stellar_core",
            graphPosition = new Vector2(240f, 160f),
            essenceRewardBonusPerLevel = 0.75,
            unlocksFirstWorldObject = true,
            unlocksTabId = "world",
            visualGroupId = "satellites",
            visualObjectsPerLevel = 2
        }
    };

    private const double Epsilon = 1e-6;
    private readonly List<SkillNodeData> runtimeSkills = new List<SkillNodeData>();

    public IReadOnlyList<SkillNodeData> Skills
    {
        get
        {
            RebuildRuntimeSkillsIfNeeded();
            return runtimeSkills;
        }
    }

    public event Action OnSkillTreeUpdated;

    private double appliedPassiveRate = 0.0;

    private void Awake()
    {
        if (resourceManager == null)
            resourceManager = FindFirstObjectByType<ResourceManager>();

        RebuildRuntimeSkills();
    }

    private void OnEnable()
    {
        if (mainMenuController != null)
            mainMenuController.OnGameplayStarted += HandleGameplayStarted;

        if (resourceManager != null)
            resourceManager.OnResourcesChanged += HandleResourcesChanged;

        RebuildRuntimeSkills();
        RecalculateAllEffects();
        OnSkillTreeUpdated?.Invoke();
    }

    private void OnDisable()
    {
        if (mainMenuController != null)
            mainMenuController.OnGameplayStarted -= HandleGameplayStarted;

        if (resourceManager != null)
            resourceManager.OnResourcesChanged -= HandleResourcesChanged;
    }

    private void RebuildRuntimeSkillsIfNeeded()
    {

        if (runtimeSkills.Count == 0)
            RebuildRuntimeSkills();
    }

    public void RebuildRuntimeSkills()
    {
        
        runtimeSkills.Clear();

        if (catalog != null && catalog.skills != null && catalog.skills.Count > 0)
        {
            foreach (var entry in catalog.skills)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.id)) continue;

                runtimeSkills.Add(new SkillNodeData
                {
                    id = entry.id.Trim(),
                    treeId = string.IsNullOrWhiteSpace(entry.tabId) ? "cosmos" : entry.tabId.Trim().ToLowerInvariant(),
                    title = entry.title,
                    description = entry.description,
                    maxLevel = Mathf.Max(1, entry.maxLevel),
                    baseCost = Math.Max(0.0, entry.baseCost),
                    costMultiplier = Math.Max(1.0, entry.costMultiplier),
                    prerequisiteId = string.IsNullOrWhiteSpace(entry.prerequisiteId) ? "" : entry.prerequisiteId.Trim(),
                    graphPosition = entry.graphPosition,
                    trackRadiusBonusPerLevel = entry.trackRadiusBonusPerLevel,
                    condenseSpeedBonusPerLevel = entry.condenseSpeedBonusPerLevel,
                    passiveEssencePerLevel = entry.passiveEssencePerLevel,
                    moteSpawnBonusPerLevel = entry.moteSpawnBonusPerLevel,
                    essenceRewardBonusPerLevel = entry.essenceRewardBonusPerLevel,
                    unlocksFirstWorldObject = entry.unlocksFirstWorldObject,
                    unlocksTabId = string.IsNullOrWhiteSpace(entry.unlocksTabId) ? "" : entry.unlocksTabId.Trim().ToLowerInvariant(),
                    visualGroupId = entry.visualGroupId,
                    visualObjectsPerLevel = entry.visualObjectsPerLevel
                });
            }
            return;
        }

        if (fallbackSkills != null)
        {
            foreach (var s in fallbackSkills)
            {
                if (s != null && !string.IsNullOrWhiteSpace(s.id))
                    runtimeSkills.Add(s);
            }
        }
    }

    public bool IsTabUnlockedBySkills(string tabId)
    {
        if (string.IsNullOrWhiteSpace(tabId)) return true;
        string normalizedTab = tabId.Trim().ToLowerInvariant();
        if (normalizedTab == "cosmos") return true;

        foreach (var node in Skills)
        {
            if (node == null || string.IsNullOrWhiteSpace(node.unlocksTabId)) continue;
            if (node.unlocksTabId.Trim().ToLowerInvariant() == normalizedTab && GetLevel(node.id) > 0)
                return true;
        }

        return false;
    }

    private void HandleGameplayStarted(GameSaveData saveData)
    {
        appliedPassiveRate = 0.0;
        if (spaceVisualSpawner != null)
            spaceVisualSpawner.ClearAll();

        RebuildRuntimeSkills();
        RecalculateAllEffects();
        OnSkillTreeUpdated?.Invoke();
    }

    private void HandleResourcesChanged(double currentPoints, double passiveRate)
    {
        OnSkillTreeUpdated?.Invoke();
    }

    public int GetLevel(string skillId)
    {
        if (string.IsNullOrEmpty(skillId) || resourceManager == null) return 0;
        return Mathf.Max(0, resourceManager.GetSkillLevel(skillId));
    }

    public SkillNodeData GetSkill(string skillId)
    {
        if (string.IsNullOrEmpty(skillId)) return null;
        var list = Skills;
        foreach (var s in list)
        {
            if (s != null && s.id == skillId)
                return s;
        }
        return null;
    }

    public bool IsUnlockedPrerequisite(SkillNodeData node)
    {
        if (node == null) return false;
        if (string.IsNullOrEmpty(node.prerequisiteId)) return true;
        return GetLevel(node.prerequisiteId) > 0;
    }

    public double GetCost(SkillNodeData node)
    {
        if (node == null) return 0;
        int lvl = GetLevel(node.id);
        return Math.Ceiling(node.baseCost * Math.Pow(node.costMultiplier, lvl));
    }

    public bool CanBuySkill(string skillId)
    {
        SkillNodeData node = GetSkill(skillId);
        if (node == null || resourceManager == null) return false;

        int lvl = GetLevel(skillId);
        if (lvl >= node.maxLevel) return false;
        if (!IsUnlockedPrerequisite(node)) return false;

        double cost = GetCost(node);
        return resourceManager.BeliefPoints + Epsilon >= cost;
    }

    public bool TryBuySkill(string skillId)
    {
        SkillNodeData node = GetSkill(skillId);
        if (node == null || resourceManager == null) return false;

        int lvl = GetLevel(skillId);
        if (lvl >= node.maxLevel) return false;
        if (!IsUnlockedPrerequisite(node)) return false;

        double cost = GetCost(node);
        double spendAmount = Math.Min(cost, resourceManager.BeliefPoints);
        if (resourceManager.BeliefPoints + Epsilon < cost) return false;
        if (!resourceManager.TrySpendPoints(spendAmount)) return false;

        resourceManager.SetSkillLevel(skillId, lvl + 1);
        RecalculateAllEffects();
        resourceManager.SaveProgress();
        OnSkillTreeUpdated?.Invoke();
        return true;
    }
    public void ResetPassiveRateTracking()
    {
        appliedPassiveRate = 0.0;
    }
    public void RecalculateAllEffects()
    {
        float totalRadiusBonus = 0f;
        float totalSpeedBonus = 0f;
        double totalPassiveRate = 0.0;
        double totalRewardBonus = 0.0;
        float totalMoteSpawnBonus = 0f;
        bool shouldUnlockWorld = false;

        var list = Skills;
        foreach (var node in list)
        {
            if (node == null || string.IsNullOrEmpty(node.id)) continue;
            int lvl = GetLevel(node.id);
            if (lvl <= 0) continue;

            totalRadiusBonus += node.trackRadiusBonusPerLevel * lvl;
            totalSpeedBonus += node.condenseSpeedBonusPerLevel * lvl;
            totalPassiveRate += node.passiveEssencePerLevel * lvl;
            totalRewardBonus += node.essenceRewardBonusPerLevel * lvl;
            totalMoteSpawnBonus += node.moteSpawnBonusPerLevel * lvl;

            if (node.unlocksFirstWorldObject)
                shouldUnlockWorld = true;

            if (spaceVisualSpawner != null && !string.IsNullOrEmpty(node.visualGroupId))
            {
                spaceVisualSpawner.SyncGroupCount(node.visualGroupId, lvl * Mathf.Max(0, node.visualObjectsPerLevel));
            }
        }

        if (condensationMinigame != null)
        {
            condensationMinigame.SetAttractionBonus(totalRadiusBonus);
            condensationMinigame.SetCondenseSpeedBonus(totalSpeedBonus);
            condensationMinigame.SetEssenceRewardBonus(totalRewardBonus);
            condensationMinigame.SetMoteSpawnBonus(totalMoteSpawnBonus);
        }

        if (resourceManager != null)
        {
            double deltaRate = totalPassiveRate - appliedPassiveRate;
            if (Math.Abs(deltaRate) > Epsilon)
            {
                resourceManager.AddPassiveRate(deltaRate);
                appliedPassiveRate = totalPassiveRate;
            }
        }

        if (firstWorldObject != null)
        {
            firstWorldObject.SetActive(shouldUnlockWorld);
        }
    }
}