using System;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    [Header("Paneles UI")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject optionsPanel;
    [SerializeField] private GameObject gameplayHudPanel;

    [Header("Botones Menú Principal")]
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button optionsButton;

    [Header("Controles Opciones")]
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private Toggle fullscreenToggle;
    [SerializeField] private Button deleteSaveButton;
    [SerializeField] private Button backFromOptionsButton;

    [Header("Secuencia Inicial y Big Bang")]
    [SerializeField] private IntroSequence introSequence;
    [SerializeField] private BigBangController bigBangController;

    [Header("Visuales de Gameplay / Espacio")]
    [SerializeField] private GameObject[] gameplayVisualRoots;

    public GameSaveData CurrentSave { get; private set; }
    public event Action<GameSaveData> OnGameplayStarted;

    private void Awake()
    {
        CurrentSave = SaveSystem.Load();
        ApplyOptions(CurrentSave);
    }

    private void OnEnable()
    {
        if (bigBangController != null)
            bigBangController.OnBigBangFinished += HandleBigBangFinished;
    }

    private void OnDisable()
    {
        if (bigBangController != null)
            bigBangController.OnBigBangFinished -= HandleBigBangFinished;
    }

    private void Start()
    {
        ShowMainMenu();
        BindEvents();
    }

    private void BindEvents()
    {
        if (newGameButton != null)
            newGameButton.onClick.AddListener(StartNewGame);

        if (continueButton != null)
            continueButton.onClick.AddListener(ContinueGame);

        if (optionsButton != null)
            optionsButton.onClick.AddListener(OpenOptions);

        if (backFromOptionsButton != null)
            backFromOptionsButton.onClick.AddListener(CloseOptions);

        if (volumeSlider != null)
        {
            volumeSlider.SetValueWithoutNotify(CurrentSave.masterVolume);
            volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
        }

        if (fullscreenToggle != null)
        {
            fullscreenToggle.SetIsOnWithoutNotify(CurrentSave.fullscreen);
            fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);
        }

        if (deleteSaveButton != null)
            deleteSaveButton.onClick.AddListener(DeleteSavedGame);
    }

    private void SetGameplayVisualsActive(bool active)
    {
        if (gameplayVisualRoots == null) return;
        for (int i = 0; i < gameplayVisualRoots.Length; i++)
        {
            if (gameplayVisualRoots[i] != null)
                gameplayVisualRoots[i].SetActive(active);
        }
    }

    public void ShowMainMenu()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (optionsPanel != null) optionsPanel.SetActive(false);
        if (gameplayHudPanel != null) gameplayHudPanel.SetActive(false);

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
            continueButton.interactable = SaveSystem.HasSave();
    }

    public void StartNewGame()
    {
        float savedVolume = CurrentSave != null ? CurrentSave.masterVolume : 1f;
        bool savedFullscreen = CurrentSave != null ? CurrentSave.fullscreen : true;

        SaveSystem.DeleteSave();

        CurrentSave = new GameSaveData
        {
            bigBangCompleted = false,
            beliefPoints = 0.0,
            currentEra = 1,
            worldsCreated = 0,
            masterVolume = savedVolume,
            fullscreen = savedFullscreen
        };

        SaveSystem.Save(CurrentSave);
        ApplyOptions(CurrentSave);

        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (optionsPanel != null) optionsPanel.SetActive(false);
        if (gameplayHudPanel != null) gameplayHudPanel.SetActive(false);

        SetGameplayVisualsActive(false);

        if (bigBangController != null)
            bigBangController.PrepareIntroForNewGame();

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

    public void ContinueGame()
    {
        if (!SaveSystem.HasSave()) return;

        CurrentSave = SaveSystem.Load();
        ApplyOptions(CurrentSave);

        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (optionsPanel != null) optionsPanel.SetActive(false);

        if (introSequence != null)
            introSequence.StopAndHideIntro();

        if (bigBangController != null)
            bigBangController.HideAllIntroElements();

        EnterGameplay();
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
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (optionsPanel != null) optionsPanel.SetActive(true);
    }

    public void CloseOptions()
    {
        if (optionsPanel != null) optionsPanel.SetActive(false);
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        SaveSystem.Save(CurrentSave);
        RefreshContinueButton();
    }

    private void OnVolumeChanged(float value)
    {
        if (CurrentSave == null) return;
        CurrentSave.masterVolume = value;
        AudioListener.volume = value;
    }

    private void OnFullscreenChanged(bool isFullscreen)
    {
        if (CurrentSave == null) return;
        CurrentSave.fullscreen = isFullscreen;
        Screen.fullScreen = isFullscreen;
    }

    private void DeleteSavedGame()
    {
        SaveSystem.DeleteSave();

        if (CurrentSave != null)
        {
            CurrentSave.bigBangCompleted = false;
            CurrentSave.beliefPoints = 0.0;
            CurrentSave.currentEra = 1;
            CurrentSave.worldsCreated = 0;
        }

        RefreshContinueButton();
        Debug.Log("Partida guardada eliminada.");
    }

    private void ApplyOptions(GameSaveData data)
    {
        if (data == null) return;
        AudioListener.volume = data.masterVolume;
        Screen.fullScreen = data.fullscreen;
    }
}