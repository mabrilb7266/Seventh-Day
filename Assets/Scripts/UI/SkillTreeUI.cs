using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

public class SkillTreeUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
{
    private class ConnectionLine
    {
        public string parentId;
        public string childId;
        public RectTransform rect;
        public Image image;
    }

    private class NodeHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public SkillTreeUI owner;
        public string skillId;
        public RectTransform nodeRect;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner != null)
                owner.HandleNodeHoverEnter(skillId, nodeRect);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (owner != null)
                owner.HandleNodeHoverExit(skillId);
        }
    }

    [Serializable]
    public class SkillTreeTabConfig
    {
        public string treeId = "cosmos";
        public string tabLabel = "Cosmos";
        public string unlockIfSkillId = "";
        public int requiredSkillLevel = 1;
        public Button tabButton;
    }

    [Header("References")]
    [SerializeField] private SkillTreeManager skillTreeManager;
    [SerializeField] private ResourceManager resourceManager;
    [SerializeField] private GameObject skillTreePanel;
    [SerializeField] private GameObject[] hideWhenOpen;
    [SerializeField] private GameObject[] keepActiveWhenOpen;
    [SerializeField] private Button togglePanelButton;
    [SerializeField] private Button closePanelButton;
    [SerializeField] private RectTransform panViewport;
    [SerializeField] private RectTransform graphRoot;
    [SerializeField] private RectTransform nodesContainer;
    [SerializeField] private RectTransform linesContainer;
    [SerializeField] private Button nodeButtonTemplate;

    [Header("Hover Tooltip")]
    [SerializeField] private GameObject hoverTooltipRoot;
    [SerializeField] private RectTransform hoverTooltipRect;
    [SerializeField] private TextMeshProUGUI hoverTooltipText;
    [SerializeField] private Vector2 tooltipOffset = new Vector2(0f, 70f);
    [SerializeField] private bool followPointerWhileHovering = true;

    [Header("Pause & Unscaled Particles")]
    [SerializeField] private bool pauseGameWhileOpen = true;
    [SerializeField] private bool hideOtherCanvasHudOnOpen = true;
    [SerializeField] private ParticleSystem[] unscaledParticles;

    [Header("Multiple Skill Trees (Tabs)")]
    [SerializeField] private string defaultTreeId = "cosmos";
    [SerializeField] private List<SkillTreeTabConfig> treeTabs = new List<SkillTreeTabConfig>();

    [Header("Node Sizing & Text Fit")]
    [SerializeField] private bool autoResizeButtonToText = true;
    [SerializeField] private Vector2 nodePadding = new Vector2(28f, 16f);
    [SerializeField] private Vector2 minNodeSize = new Vector2(140f, 56f);
    [SerializeField] private float nodeScale = 1f;

    [Header("Pan & Zoom Limits")]
    [SerializeField] private bool enablePan = true;
    [SerializeField] private bool enableZoom = true;
    [SerializeField] private float panSensitivity = 1f;
    [SerializeField] private float zoomSpeed = 0.12f;
    [SerializeField] private float minZoom = 0.5f;
    [SerializeField] private float maxZoom = 2.0f;
    [SerializeField] private float dragThresholdPixels = 10f;
    [SerializeField] private Vector2 panClampMin = new Vector2(-800f, -600f);
    [SerializeField] private Vector2 panClampMax = new Vector2(800f, 600f);

    [Header("Constellation Lines & Visuals")]
    [SerializeField] private Sprite lineSprite;
    [SerializeField] private float lineThickness = 3f;
    [SerializeField] private Color lockedLineColor = new Color(0.35f, 0.42f, 0.55f, 0.45f);
    [SerializeField] private Color unlockedLineColor = new Color(0.55f, 0.85f, 1.0f, 0.9f);
    [SerializeField] private Color maxedLineColor = new Color(1.0f, 0.85f, 0.35f, 1.0f);

    [Header("Optional Detail Box")]
    [SerializeField] private TextMeshProUGUI selectedSkillInfoText;

    private readonly Dictionary<string, RectTransform> nodeRects = new Dictionary<string, RectTransform>();
    private readonly Dictionary<string, Button> nodeButtonsById = new Dictionary<string, Button>();
    private readonly List<Button> spawnedButtons = new List<Button>();
    private readonly List<ConnectionLine> connectionLines = new List<ConnectionLine>();
    private readonly Dictionary<GameObject, bool> hiddenObjectsState = new Dictionary<GameObject, bool>();

    private string activeTreeId;
    private string selectedSkillId;
    private string hoveredSkillId;
    private RectTransform hoveredNodeRect;
    private Sprite fallbackLineSprite;
    private float previousTimeScale = 1f;
    private bool isPausedByPanel = false;
    private float currentZoom = 1f;
    public bool IsPanelOpen
    {
        get
        {
            return skillTreePanel != null &&
                   skillTreePanel.activeSelf;
        }
    }
    private Vector2 currentPan = Vector2.zero;
    private bool isDragging = false;
    private bool dragExceededThreshold = false;
    private Vector2 pointerDownPos;

    private void Awake()
    {
        if (resourceManager == null)
            resourceManager = FindFirstObjectByType<ResourceManager>();

        if (skillTreePanel != null)
            skillTreePanel.SetActive(false);

        if (nodeButtonTemplate != null)
            nodeButtonTemplate.gameObject.SetActive(false);

        HideTooltipImmediate();

        activeTreeId = string.IsNullOrEmpty(defaultTreeId) ? "cosmos" : defaultTreeId;
        ConfigureUnscaledParticles();

        Texture2D tex = new Texture2D(1, 1);
        tex.filterMode = FilterMode.Point;
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        fallbackLineSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
    }

    private void OnEnable()
    {
        if (togglePanelButton != null)
            togglePanelButton.onClick.AddListener(TogglePanel);

        if (closePanelButton != null)
            closePanelButton.onClick.AddListener(ClosePanel);

        if (treeTabs != null)
        {
            foreach (var tab in treeTabs)
            {
                if (tab != null && tab.tabButton != null && !string.IsNullOrEmpty(tab.treeId))
                {
                    string capturedTreeId = tab.treeId;
                    tab.tabButton.onClick.AddListener(() => SelectTree(capturedTreeId));
                }
            }
        }

        if (skillTreeManager != null)
            skillTreeManager.OnSkillTreeUpdated += HandleSkillTreeUpdated;

        RebuildGraph();
        ApplyGraphTransform();
        RefreshUI();
    }

    private void OnDisable()
    {
        if (togglePanelButton != null)
            togglePanelButton.onClick.RemoveListener(TogglePanel);

        if (closePanelButton != null)
            closePanelButton.onClick.RemoveListener(ClosePanel);

        if (treeTabs != null)
        {
            foreach (var tab in treeTabs)
            {
                if (tab != null && tab.tabButton != null)
                    tab.tabButton.onClick.RemoveAllListeners();
            }
        }

        if (skillTreeManager != null)
            skillTreeManager.OnSkillTreeUpdated -= HandleSkillTreeUpdated;

        hoveredSkillId = null;
        hoveredNodeRect = null;
        HideTooltipImmediate();
        RestoreHiddenObjects();
        ResumeGameIfPaused();
    }

    private void Update()
    {
        if (skillTreePanel == null || !skillTreePanel.activeSelf) return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            ClosePanel();
            return;
        }

        if (enableZoom && Mouse.current != null)
        {
            float scrollY = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f)
            {
                float step = Mathf.Sign(scrollY) * zoomSpeed;
                SetZoom(currentZoom + step);
            }
        }

        UpdateHoverTooltipPosition();
    }

    private void ConfigureUnscaledParticles()
    {
        if (unscaledParticles == null) return;
        foreach (var ps in unscaledParticles)
        {
            if (ps == null) continue;
            var main = ps.main;
            main.useUnscaledTime = true;
        }
    }

    public void TogglePanel()
    {
        if (skillTreePanel == null) return;

        bool nextState = !skillTreePanel.activeSelf;
        if (nextState)
            OpenPanel();
        else
            ClosePanel();
    }

    public void OpenPanel()
    {
        if (skillTreePanel == null) return;

        ConfigureUnscaledParticles();
        HideHudForSkillTree();
        skillTreePanel.SetActive(true);

        if (pauseGameWhileOpen && !isPausedByPanel)
        {
            previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            isPausedByPanel = true;
        }

        hoveredSkillId = null;
        hoveredNodeRect = null;
        HideTooltipImmediate();

        EnsureActiveTreeUnlocked();
        RebuildGraph();
        ApplyGraphTransform();
        RefreshUI();
    }

    public void ClosePanel()
    {
        hoveredSkillId = null;
        hoveredNodeRect = null;
        HideTooltipImmediate();

        if (skillTreePanel != null)
            skillTreePanel.SetActive(false);

        RestoreHiddenObjects();
        ResumeGameIfPaused();
    }

    public void SelectTree(string treeId)
    {
        if (string.IsNullOrEmpty(treeId)) return;
        if (!IsTreeUnlocked(treeId)) return;

        hoveredSkillId = null;
        hoveredNodeRect = null;
        HideTooltipImmediate();

        activeTreeId = treeId;
        ResetPanAndZoom();
        RebuildGraph();
        ApplyGraphTransform();
        RefreshUI();
    }

    public void ResetPanAndZoom()
    {
        currentZoom = 1f;
        currentPan = Vector2.zero;
        ApplyGraphTransform();
    }

    public void SetZoom(float newZoom)
    {
        currentZoom = Mathf.Clamp(newZoom, Mathf.Min(minZoom, maxZoom), Mathf.Max(minZoom, maxZoom));
        ApplyGraphTransform();
    }

    private void ApplyGraphTransform()
    {
        Vector3 scaleVec = Vector3.one * currentZoom;

        if (graphRoot != null)
        {
            graphRoot.anchoredPosition = currentPan;
            graphRoot.localScale = scaleVec;
            return;
        }

        if (nodesContainer != null)
        {
            nodesContainer.anchoredPosition = currentPan;
            nodesContainer.localScale = scaleVec;
        }

        if (linesContainer != null)
        {
            linesContainer.anchoredPosition = currentPan;
            linesContainer.localScale = scaleVec;
        }
    }

    private void EnsureActiveTreeUnlocked()
    {
        if (string.IsNullOrEmpty(activeTreeId) || !IsTreeUnlocked(activeTreeId))
            activeTreeId = string.IsNullOrEmpty(defaultTreeId) ? "cosmos" : defaultTreeId;
    }

    public bool IsTreeUnlocked(string treeId)
    {
        if (string.IsNullOrEmpty(treeId)) return false;
        if (skillTreeManager == null) return true;
        if (treeTabs == null) return true;

        foreach (var tab in treeTabs)
        {
            if (tab == null || tab.treeId != treeId) continue;
            if (string.IsNullOrEmpty(tab.unlockIfSkillId)) return true;

            int reqLvl = Mathf.Max(1, tab.requiredSkillLevel);
            return skillTreeManager.GetLevel(tab.unlockIfSkillId) >= reqLvl;
        }

        return true;
    }

    private string GetSkillTreeId(SkillTreeManager.SkillNodeData skill)
    {
        if (skill == null)
            return string.IsNullOrEmpty(defaultTreeId) ? "cosmos" : defaultTreeId;

        if (!string.IsNullOrWhiteSpace(skill.treeId))
            return skill.treeId.Trim().ToLowerInvariant();

        if (!string.IsNullOrEmpty(skill.id))
        {
            string lower = skill.id.ToLowerInvariant();
            if (lower.StartsWith("world_") || lower.StartsWith("planet_"))
                return "world";
        }
        return "cosmos";
    }

    private List<SkillTreeManager.SkillNodeData> GetSkillsForActiveTree()
    {
        var result = new List<SkillTreeManager.SkillNodeData>();
        if (skillTreeManager == null || skillTreeManager.Skills == null) return result;

        string targetTree = string.IsNullOrEmpty(activeTreeId)
            ? (string.IsNullOrEmpty(defaultTreeId) ? "cosmos" : defaultTreeId)
            : activeTreeId;

        foreach (var skill in skillTreeManager.Skills)
        {
            if (skill == null) continue;
            if (GetSkillTreeId(skill) == targetTree)
                result.Add(skill);
        }
        return result;
    }

    private void HandleSkillTreeUpdated()
    {
        RefreshTabsUI();
        RefreshUI();
    }

    private void RefreshTabsUI()
    {
        if (treeTabs == null) return;

        foreach (var tab in treeTabs)
        {
            if (tab == null || tab.tabButton == null || string.IsNullOrEmpty(tab.treeId)) continue;
            bool unlocked = IsTreeUnlocked(tab.treeId);
            tab.tabButton.gameObject.SetActive(unlocked);
            tab.tabButton.interactable = unlocked && tab.treeId != activeTreeId;
        }
    }

    private void HideHudForSkillTree()
    {
        hiddenObjectsState.Clear();

        HashSet<GameObject> keepSet = new HashSet<GameObject>();
        if (skillTreePanel != null) keepSet.Add(skillTreePanel);
        if (keepActiveWhenOpen != null)
        {
            foreach (var go in keepActiveWhenOpen)
            {
                if (go != null) keepSet.Add(go);
            }
        }

        if (hideWhenOpen != null)
        {
            foreach (var go in hideWhenOpen)
            {
                if (go == null || keepSet.Contains(go)) continue;
                if (!hiddenObjectsState.ContainsKey(go))
                {
                    hiddenObjectsState[go] = go.activeSelf;
                    go.SetActive(false);
                }
            }
        }

        if (hideOtherCanvasHudOnOpen && skillTreePanel != null && skillTreePanel.transform.parent != null)
        {
            Transform parent = skillTreePanel.transform.parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform childTr = parent.GetChild(i);
                if (childTr == null) continue;
                GameObject child = childTr.gameObject;
                if (child == null || keepSet.Contains(child)) continue;
                if (transform.IsChildOf(childTr)) continue;

                if (!hiddenObjectsState.ContainsKey(child))
                {
                    hiddenObjectsState[child] = child.activeSelf;
                    child.SetActive(false);
                }
            }
        }
    }

    private void RestoreHiddenObjects()
    {
        foreach (var pair in hiddenObjectsState)
        {
            if (pair.Key != null)
                pair.Key.SetActive(pair.Value);
        }
        hiddenObjectsState.Clear();
    }

    private void ResumeGameIfPaused()
    {
        if (isPausedByPanel)
        {
            Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
            isPausedByPanel = false;
        }
    }

    private void RebuildGraph()
    {
        if (skillTreeManager == null || nodesContainer == null || nodeButtonTemplate == null) return;

        foreach (var btn in spawnedButtons)
        {
            if (btn != null) Destroy(btn.gameObject);
        }
        spawnedButtons.Clear();
        nodeRects.Clear();
        nodeButtonsById.Clear();

        foreach (var line in connectionLines)
        {
            if (line != null && line.rect != null) Destroy(line.rect.gameObject);
        }
        connectionLines.Clear();

        RectTransform lineParent = linesContainer != null ? linesContainer : nodesContainer;

        if (linesContainer != null && nodesContainer != null && linesContainer.parent == nodesContainer.parent)
        {
            int nodesIdx = nodesContainer.GetSiblingIndex();
            if (linesContainer.GetSiblingIndex() > nodesIdx)
                linesContainer.SetSiblingIndex(nodesIdx);
        }

        Sprite activeLineSprite = lineSprite != null ? lineSprite : fallbackLineSprite;
        List<SkillTreeManager.SkillNodeData> treeSkills = GetSkillsForActiveTree();

        foreach (var skill in treeSkills)
        {
            if (skill == null || string.IsNullOrEmpty(skill.id)) continue;

            string capturedId = skill.id;
            Button btn = Instantiate(nodeButtonTemplate, nodesContainer);
            btn.name = $"Node_{skill.id}";
            btn.gameObject.SetActive(true);

            var tmp = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
                tmp.raycastTarget = false;

            RectTransform rt = btn.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.localScale = Vector3.one * Mathf.Max(0.1f, nodeScale);
                rt.anchoredPosition = skill.graphPosition;
                nodeRects[skill.id] = rt;
            }

            NodeHoverRelay hoverRelay = btn.gameObject.GetComponent<NodeHoverRelay>();
            if (hoverRelay == null)
                hoverRelay = btn.gameObject.AddComponent<NodeHoverRelay>();
            hoverRelay.owner = this;
            hoverRelay.skillId = capturedId;
            hoverRelay.nodeRect = rt;

            btn.onClick.AddListener(() => OnNodeClicked(capturedId));
            spawnedButtons.Add(btn);
            nodeButtonsById[skill.id] = btn;
        }

        foreach (var skill in treeSkills)
        {
            if (skill == null || string.IsNullOrEmpty(skill.prerequisiteId)) continue;
            if (!nodeRects.TryGetValue(skill.prerequisiteId, out RectTransform parentRt)) continue;
            if (!nodeRects.TryGetValue(skill.id, out RectTransform childRt)) continue;

            GameObject lineGo = new GameObject($"Line_{skill.prerequisiteId}_to_{skill.id}", typeof(RectTransform), typeof(Image));
            lineGo.transform.SetParent(lineParent, false);
            lineGo.transform.SetAsFirstSibling();

            RectTransform lineRt = lineGo.GetComponent<RectTransform>();
            lineRt.anchorMin = new Vector2(0.5f, 0.5f);
            lineRt.anchorMax = new Vector2(0.5f, 0.5f);
            lineRt.pivot = new Vector2(0.5f, 0.5f);
            lineRt.localScale = Vector3.one;

            Image lineImg = lineGo.GetComponent<Image>();
            lineImg.sprite = activeLineSprite;
            lineImg.raycastTarget = false;

            PositionLine(lineRt, parentRt.anchoredPosition, childRt.anchoredPosition);

            connectionLines.Add(new ConnectionLine
            {
                parentId = skill.prerequisiteId,
                childId = skill.id,
                rect = lineRt,
                image = lineImg
            });
        }

        if (treeSkills.Count > 0 && (string.IsNullOrEmpty(selectedSkillId) || !nodeRects.ContainsKey(selectedSkillId)))
            selectedSkillId = treeSkills[0].id;

        RefreshTabsUI();
    }

    private void ApplyNodeSizeForText(TextMeshProUGUI tmp, RectTransform btnRt, string label)
    {
        if (tmp == null || btnRt == null) return;
        tmp.text = label;

        if (!autoResizeButtonToText) return;

        Vector2 pref = tmp.GetPreferredValues(label);
        float w = Mathf.Max(minNodeSize.x, pref.x + nodePadding.x);
        float h = Mathf.Max(minNodeSize.y, pref.y + nodePadding.y);
        btnRt.sizeDelta = new Vector2(w, h);
    }

    private void PositionLine(RectTransform lineRt, Vector2 startPos, Vector2 endPos)
    {
        Vector2 dir = endPos - startPos;
        float distance = dir.magnitude;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

        lineRt.anchoredPosition = (startPos + endPos) * 0.5f;
        lineRt.sizeDelta = new Vector2(distance, Mathf.Max(1f, lineThickness));
        lineRt.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void OnNodeClicked(string skillId)
    {
        if (isDragging && dragExceededThreshold) return;

        selectedSkillId = skillId;
        if (skillTreeManager != null)
        {
            bool bought = skillTreeManager.TryBuySkill(skillId);
            if (!bought)
            {
                Debug.Log($"[SkillTreeUI] No se pudo comprar '{skillId}'. Puntos actuales: {(resourceManager != null ? resourceManager.BeliefPoints : -1)}");
            }
        }

        RefreshTabsUI();
        RefreshUI();
    }

    private void HandleNodeHoverEnter(string skillId, RectTransform nodeRect)
    {
        hoveredSkillId = skillId;
        hoveredNodeRect = nodeRect;
        RefreshHoverTooltipContent();
        SetTooltipActive(true);
        UpdateHoverTooltipPosition();
    }

    private void HandleNodeHoverExit(string skillId)
    {
        if (hoveredSkillId == skillId)
        {
            hoveredSkillId = null;
            hoveredNodeRect = null;
            HideTooltipImmediate();
        }
    }

    private void SetTooltipActive(bool active)
    {
        if (hoverTooltipRoot != null)
            hoverTooltipRoot.SetActive(active);
        else if (hoverTooltipText != null)
            hoverTooltipText.gameObject.SetActive(active);
    }

    private void HideTooltipImmediate()
    {
        SetTooltipActive(false);
    }

    private void RefreshHoverTooltipContent()
    {
        if (hoverTooltipText == null || skillTreeManager == null || string.IsNullOrEmpty(hoveredSkillId))
            return;

        var node = skillTreeManager.GetSkill(hoveredSkillId);
        if (node == null)
        {
            HideTooltipImmediate();
            return;
        }

        int lvl = skillTreeManager.GetLevel(node.id);
        bool prereqOk = skillTreeManager.IsUnlockedPrerequisite(node);
        bool isMax = lvl >= node.maxLevel;

        string statusText;
        if (!prereqOk)
            statusText = "Locked";
        else if (isMax)
            statusText = "MAX";
        else
            statusText = $"Cost: {ResourceManager.FormatNumber(skillTreeManager.GetCost(node))}";

        string shortDesc = string.IsNullOrWhiteSpace(node.description) ? "" : $"\n{node.description}";
        hoverTooltipText.text = $"<b>{node.title}</b> ({lvl}/{node.maxLevel}) - {statusText}{shortDesc}";
    }

    private void UpdateHoverTooltipPosition()
    {
        if (string.IsNullOrEmpty(hoveredSkillId)) return;

        RectTransform tipRt = hoverTooltipRect != null
            ? hoverTooltipRect
            : (hoverTooltipRoot != null ? hoverTooltipRoot.GetComponent<RectTransform>() : null);

        if (tipRt == null || tipRt.parent == null) return;

        RectTransform parentRt = tipRt.parent as RectTransform;
        if (parentRt == null) return;

        Canvas canvas = tipRt.GetComponentInParent<Canvas>();
        Camera cam = (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            ? null
            : Camera.main;

        Vector2 screenPoint;
        if (followPointerWhileHovering && Mouse.current != null)
        {
            screenPoint = Mouse.current.position.ReadValue() + tooltipOffset;
        }
        else if (hoveredNodeRect != null)
        {
            screenPoint = RectTransformUtility.WorldToScreenPoint(cam, hoveredNodeRect.position) + tooltipOffset;
        }
        else
        {
            return;
        }

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, screenPoint, cam, out Vector2 localPt))
        {
            tipRt.anchoredPosition = localPt;
        }
    }

    public void RefreshUI()
    {
        if (skillTreeManager == null) return;

        List<SkillTreeManager.SkillNodeData> treeSkills = GetSkillsForActiveTree();
        var skillMap = new Dictionary<string, SkillTreeManager.SkillNodeData>();
        foreach (var s in treeSkills)
        {
            if (s != null && !string.IsNullOrEmpty(s.id))
                skillMap[s.id] = s;
        }

        foreach (var pair in nodeButtonsById)
        {
            string id = pair.Key;
            Button btn = pair.Value;
            if (btn == null || !skillMap.TryGetValue(id, out var node)) continue;

            var tmp = btn.GetComponentInChildren<TextMeshProUGUI>();
            RectTransform btnRt = btn.GetComponent<RectTransform>();

            int level = skillTreeManager.GetLevel(node.id);
            bool prereqOk = skillTreeManager.IsUnlockedPrerequisite(node);
            bool isMax = level >= node.maxLevel;

            btn.interactable = prereqOk && !isMax;

            if (tmp != null)
            {
                string label;
                if (!prereqOk)
                    label = $"{node.title}\n(Locked)";
                else if (isMax)
                    label = $"{node.title}\n[MAX] {level}/{node.maxLevel}";
                else
                {
                    double cost = skillTreeManager.GetCost(node);
                    label = $"{node.title}\n{level}/{node.maxLevel} - {ResourceManager.FormatNumber(cost)}";
                }

                ApplyNodeSizeForText(tmp, btnRt, label);
            }
        }

        foreach (var line in connectionLines)
        {
            if (line == null || line.image == null) continue;

            int parentLvl = skillTreeManager.GetLevel(line.parentId);
            int childLvl = skillTreeManager.GetLevel(line.childId);
            SkillTreeManager.SkillNodeData childNode = skillTreeManager.GetSkill(line.childId);

            if (childNode != null && childLvl >= childNode.maxLevel)
                line.image.color = maxedLineColor;
            else if (parentLvl > 0 && childLvl > 0)
                line.image.color = unlockedLineColor;
            else if (parentLvl > 0)
                line.image.color = new Color(unlockedLineColor.r, unlockedLineColor.g, unlockedLineColor.b, 0.55f);
            else
                line.image.color = lockedLineColor;
        }

        RefreshSelectedInfo();
        RefreshHoverTooltipContent();
    }

    private void RefreshSelectedInfo()
    {
        if (selectedSkillInfoText == null || skillTreeManager == null) return;

        if (string.IsNullOrEmpty(selectedSkillId))
        {
            selectedSkillInfoText.text = "";
            return;
        }

        var node = skillTreeManager.GetSkill(selectedSkillId);
        if (node == null)
        {
            selectedSkillInfoText.text = "";
            return;
        }

        int lvl = skillTreeManager.GetLevel(node.id);
        bool prereqOk = skillTreeManager.IsUnlockedPrerequisite(node);
        bool isMax = lvl >= node.maxLevel;

        string statusLine = !prereqOk
            ? "Status: Locked"
            : isMax
                ? "Status: MAX"
                : $"Cost: {ResourceManager.FormatNumber(skillTreeManager.GetCost(node))} Essence";

        selectedSkillInfoText.text = $"<b>{node.title}</b> ({lvl}/{node.maxLevel})\n{node.description}\n{statusLine}";
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!enablePan) return;
        isDragging = true;
        dragExceededThreshold = false;
        pointerDownPos = eventData.position;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!enablePan || !isDragging) return;

        if (Vector2.Distance(eventData.position, pointerDownPos) >= dragThresholdPixels)
            dragExceededThreshold = true;

        Vector2 nextPos = currentPan + eventData.delta * panSensitivity;
        nextPos.x = Mathf.Clamp(nextPos.x, panClampMin.x, panClampMax.x);
        nextPos.y = Mathf.Clamp(nextPos.y, panClampMin.y, panClampMax.y);
        currentPan = nextPos;

        ApplyGraphTransform();
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        isDragging = false;
    }

    public void OnScroll(PointerEventData eventData)
    {
        if (!enableZoom) return;
        float step = Mathf.Sign(eventData.scrollDelta.y) * zoomSpeed;
        if (Mathf.Abs(eventData.scrollDelta.y) > 0.001f)
            SetZoom(currentZoom + step);
    }
}