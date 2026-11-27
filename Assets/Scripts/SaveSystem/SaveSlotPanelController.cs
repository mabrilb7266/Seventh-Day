using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SaveSlotPanelController : MonoBehaviour
{
    public enum SlotPanelMode
    {
        Load,
        NewGame,
        Delete
    }

    [Serializable]
    public class SlotButtonBinding
    {
        public Button button;
        public TMP_Text label;
    }

    [Header("Main Slot Panel")]
    [SerializeField] private GameObject slotPanel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private SlotButtonBinding[] slotButtons;
    [SerializeField] private Button backButton;

    [Header("Delete Confirmation")]
    [SerializeField] private GameObject confirmDeletePanel;
    [SerializeField] private TMP_Text confirmMessageText;
    [SerializeField] private Button cancelDeleteButton;
    [SerializeField] private Button confirmDeleteButton;

    public event Action<int> OnLoadSlotSelected;
    public event Action<int> OnNewGameSlotSelected;
    public event Action<int> OnDeleteSlotSelected;
    public event Action OnCancelled;

    private SlotPanelMode currentMode;
    private int pendingDeleteSlot = -1;

    private void Awake()
    {
        if (slotPanel == null)
            slotPanel = gameObject;

        BindButtons();

        SetPanelVisible(false);
        SetConfirmDeleteVisible(false);
    }

    private void BindButtons()
    {
        if (slotButtons != null)
        {
            for (int i = 0; i < slotButtons.Length; i++)
            {
                if (slotButtons[i] == null)
                    continue;

                if (slotButtons[i].button == null)
                    continue;

                int slotIndex = i;

                slotButtons[i].button.onClick.AddListener(
                    delegate
                    {
                        HandleSlotClicked(slotIndex);
                    }
                );
            }
        }

        if (backButton != null)
            backButton.onClick.AddListener(Cancel);

        if (cancelDeleteButton != null)
            cancelDeleteButton.onClick.AddListener(CancelDelete);

        if (confirmDeleteButton != null)
            confirmDeleteButton.onClick.AddListener(ConfirmDelete);
    }

    public void OpenLoadPanel()
    {
        Open(SlotPanelMode.Load);
    }

    public void OpenNewGamePanel()
    {
        Open(SlotPanelMode.NewGame);
    }

    public void OpenDeletePanel()
    {
        Open(SlotPanelMode.Delete);
    }

    public void Open(SlotPanelMode mode)
    {
        currentMode = mode;
        pendingDeleteSlot = -1;

        SetPanelVisible(true);
        SetConfirmDeleteVisible(false);

        RefreshTitle();
        RefreshSlotButtons();
    }

    public void Close()
    {
        pendingDeleteSlot = -1;

        SetConfirmDeleteVisible(false);
        SetPanelVisible(false);
    }

    private void RefreshTitle()
    {
        if (titleText == null)
            return;

        switch (currentMode)
        {
            case SlotPanelMode.Load:
                titleText.text = "Load Game";
                break;

            case SlotPanelMode.NewGame:
                titleText.text = "Select a Slot for New Game";
                break;

            case SlotPanelMode.Delete:
                titleText.text = "Delete Save";
                break;
        }
    }

    private void RefreshSlotButtons()
    {
        if (slotButtons == null)
            return;

        for (int i = 0; i < slotButtons.Length; i++)
        {
            if (slotButtons[i] == null)
                continue;

            if (slotButtons[i].button == null)
                continue;

            bool validSlot = SaveSystem.IsValidSlot(i);
            bool occupied = validSlot && SaveSystem.HasSave(i);

            if (slotButtons[i].label != null)
                slotButtons[i].label.text = SaveSystem.GetSlotLabel(i);

            bool interactable = false;

            switch (currentMode)
            {
                case SlotPanelMode.Load:
                    interactable = occupied;
                    break;

                case SlotPanelMode.NewGame:
                    interactable = true;
                    break;

                case SlotPanelMode.Delete:
                    interactable = occupied;
                    break;
            }

            slotButtons[i].button.interactable = interactable;
        }
    }

    private void HandleSlotClicked(int slotIndex)
    {
        if (!SaveSystem.IsValidSlot(slotIndex))
            return;

        bool occupied = SaveSystem.HasSave(slotIndex);

        switch (currentMode)
        {
            case SlotPanelMode.Load:
                if (occupied)
                    OnLoadSlotSelected?.Invoke(slotIndex);
                break;

            case SlotPanelMode.NewGame:
                if (!occupied)
                {
                    OnNewGameSlotSelected?.Invoke(slotIndex);
                }
                else
                {
                    ShowDeleteConfirmation(slotIndex);
                }
                break;

            case SlotPanelMode.Delete:
                if (occupied)
                    ShowDeleteConfirmation(slotIndex);
                break;
        }
    }

    private void ShowDeleteConfirmation(int slotIndex)
    {
        if (!SaveSystem.IsValidSlot(slotIndex))
            return;

        pendingDeleteSlot = slotIndex;

        if (confirmMessageText != null)
        {
            confirmMessageText.text =
                "Delete Slot " +
                (slotIndex + 1) +
                "?\n\nThis action cannot be undone.";
        }

        SetConfirmDeleteVisible(true);
    }

    private void CancelDelete()
    {
        pendingDeleteSlot = -1;
        SetConfirmDeleteVisible(false);
        RefreshSlotButtons();
    }

    private void ConfirmDelete()
    {
        if (!SaveSystem.IsValidSlot(pendingDeleteSlot))
            return;

        int deletedSlot = pendingDeleteSlot;

        SaveSystem.DeleteSave(deletedSlot);

        pendingDeleteSlot = -1;

        SetConfirmDeleteVisible(false);
        RefreshSlotButtons();

        OnDeleteSlotSelected?.Invoke(deletedSlot);
    }

    private void Cancel()
    {
        Close();
        OnCancelled?.Invoke();
    }

    private void SetPanelVisible(bool visible)
    {
        if (slotPanel != null)
            slotPanel.SetActive(visible);
    }

    private void SetConfirmDeleteVisible(bool visible)
    {
        if (confirmDeletePanel != null)
            confirmDeletePanel.SetActive(visible);
    }
}