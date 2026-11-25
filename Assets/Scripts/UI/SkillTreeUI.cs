using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SkillTreeUI : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private SkillTreeManager skillTreeManager;
    [SerializeField] private GameObject skillTreePanel;
    [SerializeField] private Button togglePanelButton;
    [SerializeField] private Transform nodesContainer;
    [SerializeField] private Button nodeButtonTemplate; // Un Button con TextMeshProUGUI hijo

    private readonly List<Button> spawnedButtons = new List<Button>();

    private void Awake()
    {
        if (skillTreePanel != null)
            skillTreePanel.SetActive(false);

        if (nodeButtonTemplate != null)
            nodeButtonTemplate.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        if (togglePanelButton != null)
            togglePanelButton.onClick.AddListener(TogglePanel);

        if (skillTreeManager != null)
            skillTreeManager.OnSkillTreeUpdated += RefreshUI;

        RebuildNodes();
        RefreshUI();
    }

    private void OnDisable()
    {
        if (togglePanelButton != null)
            togglePanelButton.onClick.RemoveListener(TogglePanel);

        if (skillTreeManager != null)
            skillTreeManager.OnSkillTreeUpdated -= RefreshUI;
    }

    public void TogglePanel()
    {
        if (skillTreePanel == null) return;
        bool nextState = !skillTreePanel.activeSelf;
        skillTreePanel.SetActive(nextState);
        if (nextState)
            RefreshUI();
    }

    private void RebuildNodes()
    {
        if (skillTreeManager == null || nodesContainer == null || nodeButtonTemplate == null) return;

        foreach (var btn in spawnedButtons)
        {
            if (btn != null) Destroy(btn.gameObject);
        }
        spawnedButtons.Clear();

        foreach (var skill in skillTreeManager.Skills)
        {
            string capturedId = skill.id;
            Button btn = Instantiate(nodeButtonTemplate, nodesContainer);
            btn.gameObject.SetActive(true);
            btn.onClick.AddListener(() => OnNodeClicked(capturedId));
            spawnedButtons.Add(btn);
        }
    }

    private void OnNodeClicked(string skillId)
    {
        if (skillTreeManager != null)
            skillTreeManager.TryBuySkill(skillId);
    }

    public void RefreshUI()
    {
        if (skillTreeManager == null) return;

        var skills = skillTreeManager.Skills;
        for (int i = 0; i < spawnedButtons.Count && i < skills.Count; i++)
        {
            var node = skills[i];
            var btn = spawnedButtons[i];
            var tmp = btn.GetComponentInChildren<TextMeshProUGUI>();

            int level = skillTreeManager.GetLevel(node.id);
            bool prereqOk = skillTreeManager.IsUnlockedPrerequisite(node);
            bool isMax = level >= node.maxLevel;
            bool canBuy = skillTreeManager.CanBuySkill(node.id);

            btn.interactable = canBuy;

            if (tmp != null)
            {
                if (!prereqOk)
                {
                    tmp.text = $"{node.title} (Bloqueado)";
                }
                else if (isMax)
                {
                    tmp.text = $"{node.title} [MAX] ({level}/{node.maxLevel})";
                }
                else
                {
                    double cost = skillTreeManager.GetCost(node);
                    tmp.text = $"{node.title} [{level}/{node.maxLevel}] - {ResourceManager.FormatNumber(cost)} Esencia";
                }
            }
        }
    }
}