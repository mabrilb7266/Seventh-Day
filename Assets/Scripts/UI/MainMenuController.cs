using System;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    [Header("Menu Panels")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject optionsPanel;
    [SerializeField] private GameObject gameplayHudPanel;

    [Header("Main Menu Buttons")]
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button optionsButton;

    [Header("Save Slot UI")]
    [SerializeField] private SaveSlotPanelController saveSlotPanel;

    [Header("Options Controls")]
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private Toggle fullscreenToggle;
    [SerializeField] private Button deleteSaveButton;
    [SerializeField] private Button backFromOptionsButton;

    [Header("Intro Sequence")]
    [SerializeField] private IntroSequence introSequence;
    [SerializeField] private BigBangController bigBangController;

    [Header("Gameplay Visual Roots")]
    [SerializeField] private GameObject[] gameplayVisualRoots;

    public GameSaveData CurrentSave { get; private set; }

    public event Action<GameSaveData> OnGameplayStarted;

    private void Awake()
    {
        SaveSystem.MigrateLegacySaveIfNeeded();

        CurrentSave = new GameSaveData();

        ApplyOptions(CurrentSave);
    }

    private void OnEnable()
    {
        if (bigBangController != null)
        {
            bigBangController.OnBigBangFinished +=
                HandleBigBangFinished;
        }

        if (saveSlotPanel != null)
        {
            saveSlotPanel.OnLoadSlotSelected +=
                HandleLoadSlotSelected;

            saveSlotPanel.OnNewGameSlotSelected +=
                HandleNewGameSlotSelected;

            saveSlotPanel.OnCancelled +=
                HandleSaveSlotPanelCancelled;
        }
    }

    private void OnDisable()
    {
        if (bigBangController != null)
        {
            bigBangController.OnBigBangFinished -=
                HandleBigBangFinished;
        }

        if (saveSlotPanel != null)
        {
            saveSlotPanel.OnLoadSlotSelected -=
                HandleLoadSlotSelected;

            saveSlotPanel.OnNewGameSlotSelected -=
                HandleNewGameSlotSelected;

            saveSlotPanel.OnCancelled -=
                HandleSaveSlotPanelCancelled;
        }
    }

    private void Start()
    {
        ShowMainMenu();
        BindEvents();
    }

    private void BindEvents()
    {
        if (newGameButton != null)
        {
            newGameButton.onClick.AddListener(
                OpenNewGameSlotSelection
            );
        }

        if (continueButton != null)
        {
            continueButton.onClick.AddListener(
                OpenLoadGameSlotSelection
            );
        }

        if (optionsButton != null)
            optionsButton.onClick.AddListener(OpenOptions);

        if (backFromOptionsButton != null)
        {
            backFromOptionsButton.onClick.AddListener(
                CloseOptions
            );
        }

        if (volumeSlider != null)
        {
            volumeSlider.SetValueWithoutNotify(
                CurrentSave.masterVolume
            );

            volumeSlider.onValueChanged.AddListener(
                OnVolumeChanged
            );
        }

        if (fullscreenToggle != null)
        {
            fullscreenToggle.SetIsOnWithoutNotify(
                CurrentSave.fullscreen
            );

            fullscreenToggle.onValueChanged.AddListener(
                OnFullscreenChanged
            );
        }

        if (deleteSaveButton != null)
        {
            deleteSaveButton.onClick.AddListener(
                OpenDeleteSaveSelection
            );
        }
    }

    private void OnDestroy()
    {
        if (newGameButton != null)
        {
            newGameButton.onClick.RemoveListener(
                OpenNewGameSlotSelection
            );
        }

        if (continueButton != null)
        {
            continueButton.onClick.RemoveListener(
                OpenLoadGameSlotSelection
            );
        }

        if (optionsButton != null)
            optionsButton.onClick.RemoveListener(OpenOptions);

        if (backFromOptionsButton != null)
        {
            backFromOptionsButton.onClick.RemoveListener(
                CloseOptions
            );
        }

        if (volumeSlider != null)
        {
            volumeSlider.onValueChanged.RemoveListener(
                OnVolumeChanged
            );
        }

        if (fullscreenToggle != null)
        {
            fullscreenToggle.onValueChanged.RemoveListener(
                OnFullscreenChanged
            );
        }

        if (deleteSaveButton != null)
        {
            deleteSaveButton.onClick.RemoveListener(
                OpenDeleteSaveSelection
            );
        }
    }

    private void SetGameplayVisualsActive(bool active)
    {
        if (gameplayVisualRoots == null)
            return;

        for (int i = 0; i < gameplayVisualRoots.Length; i++)
        {
            if (gameplayVisualRoots[i] != null)
                gameplayVisualRoots[i].SetActive(active);
        }
    }

    public void ShowMainMenu()
    {
        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(true);

        if (optionsPanel != null)
            optionsPanel.SetActive(false);

        if (gameplayHudPanel != null)
            gameplayHudPanel.SetActive(false);

        if (saveSlotPanel != null)
            saveSlotPanel.Close();

        SetGameplayVisualsActive(false);

        if (introSequence != null)
            introSequence.StopAndHideIntro();

        if (bigBangController != null)
            bigBangController.HideAllIntroElements();

        RefreshContinueButton();
    }

    private void RefreshContinueButton()
    {
        if (continueButton != null)
        {
            continueButton.interactable =
                SaveSystem.HasAnySave();
        }
    }

    private void OpenNewGameSlotSelection()
    {
        if (saveSlotPanel == null)
        {
            Debug.LogError(
                "SaveSlotPanelController is not assigned."
            );

            return;
        }

        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(false);

        saveSlotPanel.OpenNewGamePanel();
    }

    private void OpenLoadGameSlotSelection()
    {
        if (saveSlotPanel == null)
        {
            Debug.LogError(
                "SaveSlotPanelController is not assigned."
            );

            return;
        }

        if (!SaveSystem.HasAnySave())
            return;

        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(false);

        saveSlotPanel.OpenLoadPanel();
    }

    private void OpenDeleteSaveSelection()
    {
        if (saveSlotPanel == null)
            return;

        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(false);

        saveSlotPanel.OpenDeletePanel();
    }

    private void HandleSaveSlotPanelCancelled()
    {
        ShowMainMenu();
    }

    private void HandleLoadSlotSelected(int slotIndex)
    {
        if (!SaveSystem.HasSave(slotIndex))
            return;

        SaveSystem.SetActiveSlot(slotIndex);

        CurrentSave = SaveSystem.Load(slotIndex);

        ApplyOptions(CurrentSave);

        if (saveSlotPanel != null)
            saveSlotPanel.Close();

        if (introSequence != null)
            introSequence.StopAndHideIntro();

        if (bigBangController != null)
            bigBangController.HideAllIntroElements();

        EnterGameplay();
    }

    private void HandleNewGameSlotSelected(int slotIndex)
    {
        if (SaveSystem.HasSave(slotIndex))
            return;

        SaveSystem.SetActiveSlot(slotIndex);

        float savedVolume =
            CurrentSave != null
                ? CurrentSave.masterVolume
                : 1f;

        bool savedFullscreen =
            CurrentSave != null
                ? CurrentSave.fullscreen
                : true;

        CurrentSave = new GameSaveData
        {
            bigBangCompleted = false,
            beliefPoints = 0.0,
            currentEra = 1,
            worldsCreated = 0,
            masterVolume = savedVolume,
            fullscreen = savedFullscreen
        };

        SaveSystem.Save(
            CurrentSave,
            slotIndex
        );

        ApplyOptions(CurrentSave);

        if (saveSlotPanel != null)
            saveSlotPanel.Close();

        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(false);

        if (optionsPanel != null)
            optionsPanel.SetActive(false);

        if (gameplayHudPanel != null)
            gameplayHudPanel.SetActive(false);

        SetGameplayVisualsActive(false);

        if (bigBangController != null)
        {
            bigBangController.PrepareIntroForNewGame();
        }

        if (introSequence != null)
        {
            introSequence.PlayIntro();
        }
        else if (bigBangController != null)
        {
            bigBangController.StartBigBang();
        }
        else
        {
            EnterGameplay();
        }
    }

    private void HandleBigBangFinished()
    {
        if (CurrentSave != null)
        {
            CurrentSave.bigBangCompleted = true;
            SaveSystem.Save(CurrentSave);
        }

        EnterGameplay();
    }

    public void EnterGameplay()
    {
        if (gameplayHudPanel != null)
            gameplayHudPanel.SetActive(true);

        SetGameplayVisualsActive(true);

        OnGameplayStarted?.Invoke(CurrentSave);
    }

    public void OpenOptions()
    {
        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(false);

        if (optionsPanel != null)
            optionsPanel.SetActive(true);
    }

    public void CloseOptions()
    {
        if (optionsPanel != null)
            optionsPanel.SetActive(false);

        if (mainMenuPanel != null)
            mainMenuPanel.SetActive(true);

        SaveSystem.Save(CurrentSave);
        RefreshContinueButton();
    }

    private void OnVolumeChanged(float value)
    {
        if (CurrentSave == null)
            return;

        CurrentSave.masterVolume = value;
        AudioListener.volume = value;
    }

    private void OnFullscreenChanged(bool isFullscreen)
    {
        if (CurrentSave == null)
            return;

        CurrentSave.fullscreen = isFullscreen;
        Screen.fullScreen = isFullscreen;
    }
    private void ApplyOptions(GameSaveData data)
    {
        if (data == null)
            return;

        AudioListener.volume = data.masterVolume;
        Screen.fullScreen = data.fullscreen;
    }
}