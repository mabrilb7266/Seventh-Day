using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "SkillTreeCatalog", menuName = "Seventh Day/Skill Tree Catalog")]
public class SkillTreeCatalogSO : ScriptableObject
{
    [Serializable]
    public class TabDefinition
    {
        public string tabId = "cosmos";
        public string label = "Cosmos";
        [Tooltip("Deja vacio si esta disponible desde el inicio")]
        public string unlockIfSkillId = "";
        public int requiredSkillLevel = 1;
    }

    [Serializable]
    public class SkillDefinition
    {
        public string id;
        [Tooltip("Ej: cosmos, world, void...")]
        public string tabId = "cosmos";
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
        [Tooltip("Opcional: id del tab que desbloquea al comprar esta skill (ej: world)")]
        public string unlocksTabId = "";

        [Header("Space Visual Impact")]
        public string visualGroupId;
        public int visualObjectsPerLevel = 2;
        [Tooltip("Bonus por nivel para el spawn de motas (ej: 0.15 = +15% o +0.15 segun como lo uses en el minijuego)")]
        public float moteSpawnBonusPerLevel = 0f;
        [Tooltip("0 = no sobreescribe. Pon 2 o 1 para exigir ese numero de motas al tener nivel >= 1")]
        public int overrideRequiredMotes = 0;

        [Tooltip("Opcional: reduce motas necesarias por nivel (ej: 1 baja de 3 a 2)")]
        public int motesRequiredReductionPerLevel = 0;
    }

    [Header("Tabs")]
    public List<TabDefinition> tabs = new List<TabDefinition>
    {
        new TabDefinition { tabId = "cosmos", label = "Cosmos", unlockIfSkillId = "", requiredSkillLevel = 1 },
        new TabDefinition { tabId = "world", label = "World", unlockIfSkillId = "world_seed", requiredSkillLevel = 1 }
    };

    [Header("Skills")]
    public List<SkillDefinition> skills = new List<SkillDefinition>();
}