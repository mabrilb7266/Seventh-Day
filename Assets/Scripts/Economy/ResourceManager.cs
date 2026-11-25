using System;
using System.Collections.Generic;
using UnityEngine;

public class ResourceManager : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private MainMenuController mainMenuController;
    [SerializeField] private SkillTreeManager skillTreeManager;

    [Header("Parámetros base del bucle")]
    [SerializeField] private double baseClickPower = 1.0;
    [SerializeField] private double basePointsPerSecond = 0.0;
    [SerializeField] private float autoSaveInterval = 15f;

    private const double Epsilon = 1e-6;

    public double BeliefPoints { get; private set; }
    public double ClickPower { get; private set; }
    public double PointsPerSecond { get; private set; }
    public int CurrentEra { get; private set; } = 1;

    public event Action<double, double> OnResourcesChanged; // (beliefPoints, pointsPerSecond)
    public event Action<int> OnEraChanged;

    private float autoSaveTimer = 0f;
    private bool isActiveInGameplay = false;

    private void Awake()
    {
        ClickPower = baseClickPower;
        PointsPerSecond = basePointsPerSecond;

        if (skillTreeManager == null)
            skillTreeManager = FindFirstObjectByType<SkillTreeManager>();
    }

    private void OnEnable()
    {
        if (mainMenuController != null)
            mainMenuController.OnGameplayStarted += HandleGameplayStarted;
    }

    private void OnDisable()
    {
        if (mainMenuController != null)
            mainMenuController.OnGameplayStarted -= HandleGameplayStarted;
    }

    private void Update()
    {
        if (!isActiveInGameplay) return;

        if (PointsPerSecond > 0.0)
        {
            BeliefPoints += PointsPerSecond * Time.deltaTime;
            OnResourcesChanged?.Invoke(BeliefPoints, PointsPerSecond);
        }

        if (autoSaveInterval > 0f)
        {
            autoSaveTimer += Time.deltaTime;
            if (autoSaveTimer >= autoSaveInterval)
            {
                autoSaveTimer = 0f;
                SaveProgress();
            }
        }
    }

    private void HandleGameplayStarted(GameSaveData saveData)
    {
        if (saveData != null)
        {
            BeliefPoints = Math.Max(0.0, saveData.beliefPoints);
            CurrentEra = Math.Max(1, saveData.currentEra);
        }
        else
        {
            BeliefPoints = 0.0;
            CurrentEra = 1;
        }

        ClickPower = baseClickPower;
        PointsPerSecond = basePointsPerSecond;
        autoSaveTimer = 0f;
        isActiveInGameplay = true;

        OnResourcesChanged?.Invoke(BeliefPoints, PointsPerSecond);
        OnEraChanged?.Invoke(CurrentEra);

        if (skillTreeManager == null)
            skillTreeManager = FindFirstObjectByType<SkillTreeManager>();

        if (skillTreeManager != null)
        {
            skillTreeManager.ResetPassiveRateTracking();
            skillTreeManager.RecalculateAllEffects();
        }
    }

    public int GetSkillLevel(string skillId)
    {
        if (mainMenuController == null || mainMenuController.CurrentSave == null) return 0;
        if (mainMenuController.CurrentSave.skillLevels == null)
            mainMenuController.CurrentSave.skillLevels = new List<SkillLevelEntry>();

        foreach (var entry in mainMenuController.CurrentSave.skillLevels)
        {
            if (entry.skillId == skillId)
                return entry.level;
        }
        return 0;
    }

    public void SetSkillLevel(string skillId, int newLevel)
    {
        if (mainMenuController == null || mainMenuController.CurrentSave == null) return;
        if (mainMenuController.CurrentSave.skillLevels == null)
            mainMenuController.CurrentSave.skillLevels = new List<SkillLevelEntry>();

        foreach (var entry in mainMenuController.CurrentSave.skillLevels)
        {
            if (entry.skillId == skillId)
            {
                entry.level = newLevel;
                return;
            }
        }

        mainMenuController.CurrentSave.skillLevels.Add(new SkillLevelEntry
        {
            skillId = skillId,
            level = newLevel
        });
    }

    public void AddClickPoints()
    {
        if (!isActiveInGameplay) return;

        BeliefPoints += ClickPower;
        OnResourcesChanged?.Invoke(BeliefPoints, PointsPerSecond);
    }

    public void AddEssence(double amount)
    {
        if (!isActiveInGameplay || amount <= 0.0) return;

        BeliefPoints += amount;
        OnResourcesChanged?.Invoke(BeliefPoints, PointsPerSecond);
    }

    public void AddPassiveRate(double amountPerSecond)
    {
        PointsPerSecond = Math.Max(0.0, PointsPerSecond + amountPerSecond);
        OnResourcesChanged?.Invoke(BeliefPoints, PointsPerSecond);
    }

    public bool TrySpendPoints(double cost)
    {
        if (cost < 0.0 || BeliefPoints + Epsilon < cost) return false;

        BeliefPoints = Math.Max(0.0, BeliefPoints - cost);
        OnResourcesChanged?.Invoke(BeliefPoints, PointsPerSecond);
        return true;
    }

    public void SetEra(int newEra)
    {
        CurrentEra = Math.Max(1, newEra);
        OnEraChanged?.Invoke(CurrentEra);
        SaveProgress();
    }

    public void SaveProgress()
    {
        if (mainMenuController == null || mainMenuController.CurrentSave == null) return;

        mainMenuController.CurrentSave.beliefPoints = BeliefPoints;
        mainMenuController.CurrentSave.currentEra = CurrentEra;
        SaveSystem.Save(mainMenuController.CurrentSave);
    }

    private void OnApplicationQuit()
    {
        if (isActiveInGameplay)
            SaveProgress();
    }

    public static string FormatNumber(double value)
    {
        if (value < 1000.0)
            return Mathf.FloorToInt((float)value).ToString();

        string[] suffixes = { "", "K", "M", "B", "T", "Qa", "Qi" };
        int index = 0;
        double scaled = value;

        while (scaled >= 1000.0 && index < suffixes.Length - 1)
        {
            scaled /= 1000.0;
            index++;
        }

        return $"{scaled:0.##}{suffixes[index]}";
    }
}