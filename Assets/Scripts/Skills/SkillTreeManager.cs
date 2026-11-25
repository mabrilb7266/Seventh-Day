using System;
using System.Collections.Generic;
using UnityEngine;

public class SkillTreeManager : MonoBehaviour
{
    public enum SkillEffectType
    {
        CondensationAttraction,
        StarterCorePassive,
        UnlockFirstWorld
    }

    [Serializable]
    public class SkillNode
    {
        public string id;
        public string title;
        [TextArea(2, 3)]
        public string description;
        public string prerequisiteSkillId; // Vacío si es raíz
        public int maxLevel = 3;
        public double baseCost = 5;
        public double costMultiplier = 1.6;
        public SkillEffectType effectType;
        public double effectValuePerLevel = 0.25;
    }

    [Header("Referencias")]
    [SerializeField] private ResourceManager resourceManager;
    [SerializeField] private MainMenuController mainMenuController;
    [SerializeField] private ParticleCondensationMinigame condensationMinigame;
    [SerializeField] private GameObject firstWorldObject; // Opcional: se activa al desbloquear el primer mundo

    [Header("Nodos del árbol inicial")]
    [SerializeField]
    private List<SkillNode> skills = new List<SkillNode>
    {
        new SkillNode
        {
            id = "attractor_primordial",
            title = "Atractor Primigenio",
            description = "Amplía ligeramente el alcance y la fuerza al atraer motas.",
            prerequisiteSkillId = "",
            maxLevel = 3,
            baseCost = 3,
            costMultiplier = 1.5,
            effectType = SkillEffectType.CondensationAttraction,
            effectValuePerLevel = 0.25
        },
        new SkillNode
        {
            id = "nucleo_incandescente",
            title = "Núcleo Incandescente",
            description = "Forja un primer núcleo que condensa Esencia suavemente por segundo.",
            prerequisiteSkillId = "attractor_primordial",
            maxLevel = 5,
            baseCost = 8,
            costMultiplier = 1.65,
            effectType = SkillEffectType.StarterCorePassive,
            effectValuePerLevel = 0.2
        },
        new SkillNode
        {
            id = "semilla_planetaria",
            title = "Semilla Planetaria",
            description = "Prepara la materia para dar forma al primer cuerpo/mundo.",
            prerequisiteSkillId = "nucleo_incandescente",
            maxLevel = 1,
            baseCost = 20,
            costMultiplier = 1.0,
            effectType = SkillEffectType.UnlockFirstWorld,
            effectValuePerLevel = 1.0
        }
    };

    public event Action OnSkillTreeUpdated;

    public IReadOnlyList<SkillNode> Skills => skills;

    private double appliedPassiveFromSkills = 0.0;

    private void OnEnable()
    {
        if (mainMenuController != null)
            mainMenuController.OnGameplayStarted += HandleGameplayStarted;

        if (resourceManager != null)
            resourceManager.OnResourcesChanged += HandleResourcesChanged;
    }

    private void OnDisable()
    {
        if (mainMenuController != null)
            mainMenuController.OnGameplayStarted -= HandleGameplayStarted;

        if (resourceManager != null)
            resourceManager.OnResourcesChanged -= HandleResourcesChanged;
    }

    private void HandleGameplayStarted(GameSaveData saveData)
    {
        ReapplyAllSavedSkills();
        OnSkillTreeUpdated?.Invoke();
    }

    private void HandleResourcesChanged(double points, double perSecond)
    {
        OnSkillTreeUpdated?.Invoke();
    }

    public int GetLevel(string skillId)
    {
        if (resourceManager == null) return 0;
        return resourceManager.GetSkillLevel(skillId);
    }

    public double GetCost(SkillNode node)
    {
        if (node == null) return 0;
        int currentLevel = GetLevel(node.id);
        return Math.Ceiling(node.baseCost * Math.Pow(node.costMultiplier, currentLevel));
    }

    public bool IsUnlockedPrerequisite(SkillNode node)
    {
        if (node == null || string.IsNullOrEmpty(node.prerequisiteSkillId))
            return true;

        return GetLevel(node.prerequisiteSkillId) > 0;
    }

    public bool CanBuySkill(string skillId)
    {
        SkillNode node = FindSkill(skillId);
        if (node == null || resourceManager == null) return false;

        int level = GetLevel(node.id);
        if (level >= node.maxLevel) return false;
        if (!IsUnlockedPrerequisite(node)) return false;

        return resourceManager.BeliefPoints >= GetCost(node);
    }

    public bool TryBuySkill(string skillId)
    {
        SkillNode node = FindSkill(skillId);
        if (node == null || resourceManager == null) return false;
        if (!CanBuySkill(skillId)) return false;

        double cost = GetCost(node);
        if (!resourceManager.TrySpendPoints(cost)) return false;

        int newLevel = GetLevel(node.id) + 1;
        resourceManager.SetSkillLevel(node.id, newLevel);

        ApplySingleSkillEffect(node, newLevel, isInitialLoad: false);
        resourceManager.SaveProgress();

        OnSkillTreeUpdated?.Invoke();
        return true;
    }

    private void ReapplyAllSavedSkills()
    {
        // Limpiar pasiva previa de skills antes de reaplicar
        if (resourceManager != null && appliedPassiveFromSkills > 0.0)
        {
            resourceManager.AddPassiveRate(-appliedPassiveFromSkills);
            appliedPassiveFromSkills = 0.0;
        }

        if (firstWorldObject != null)
            firstWorldObject.SetActive(false);

        foreach (var node in skills)
        {
            int level = GetLevel(node.id);
            if (level > 0)
            {
                ApplySingleSkillEffect(node, level, isInitialLoad: true);
            }
        }
    }

    private void ApplySingleSkillEffect(SkillNode node, int level, bool isInitialLoad)
    {
        switch (node.effectType)
        {
            case SkillEffectType.CondensationAttraction:
                if (condensationMinigame != null)
                {
                    condensationMinigame.SetAttractionBonus((float)(level * node.effectValuePerLevel));
                }
                break;

            case SkillEffectType.StarterCorePassive:
                if (resourceManager != null)
                {
                    // Si es carga inicial o mejora de nivel, sumamos solo la diferencia del nuevo nivel
                    double targetTotal = level * node.effectValuePerLevel;
                    double delta = isInitialLoad ? targetTotal : node.effectValuePerLevel;
                    if (delta > 0.0)
                    {
                        resourceManager.AddPassiveRate(delta);
                        appliedPassiveFromSkills += delta;
                    }
                }
                break;

            case SkillEffectType.UnlockFirstWorld:
                if (firstWorldObject != null)
                    firstWorldObject.SetActive(true);
                break;
        }
    }

    private SkillNode FindSkill(string skillId)
    {
        foreach (var s in skills)
        {
            if (s.id == skillId) return s;
        }
        return null;
    }
}