using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class GameSaveData
{
    public WorldState firstWorld;
    public List<SkillLevelEntry> skillLevels =
        new List<SkillLevelEntry>();

    public bool bigBangCompleted = false;
    public double beliefPoints = 0.0;
    public int currentEra = 1;
    public int worldsCreated = 0;

    public float masterVolume = 1f;
    public bool fullscreen = true;
}

[Serializable]
public class SkillLevelEntry
{
    public string skillId;
    public int level;
}

public static class SaveSystem
{
    public const int SlotCount = 3;

    private const string LegacyFileName = "savegame.json";
    private const string SlotFilePrefix = "save_slot_";
    private const string SlotFileExtension = ".json";

    public static int ActiveSlotIndex { get; private set; } = -1;

    private static string SaveDirectory =>
        Application.persistentDataPath;

    private static string LegacySavePath =>
        Path.Combine(
            SaveDirectory,
            LegacyFileName
        );

    private static string GetSlotPath(int slotIndex)
    {
        if (!IsValidSlot(slotIndex))
            return string.Empty;

        return Path.Combine(
            SaveDirectory,
            SlotFilePrefix +
            (slotIndex + 1) +
            SlotFileExtension
        );
    }

    public static bool IsValidSlot(int slotIndex)
    {
        return slotIndex >= 0 && slotIndex < SlotCount;
    }

    public static void SetActiveSlot(int slotIndex)
    {
        if (!IsValidSlot(slotIndex))
        {
            ActiveSlotIndex = -1;
            return;
        }

        ActiveSlotIndex = slotIndex;
    }

    public static bool HasSave(int slotIndex)
    {
        MigrateLegacySaveIfNeeded();

        string path = GetSlotPath(slotIndex);

        return !string.IsNullOrEmpty(path) &&
               File.Exists(path);
    }

    public static bool HasAnySave()
    {
        MigrateLegacySaveIfNeeded();

        for (int i = 0; i < SlotCount; i++)
        {
            if (HasSave(i))
                return true;
        }

        return false;
    }

    public static bool HasEmptySlot()
    {
        MigrateLegacySaveIfNeeded();

        for (int i = 0; i < SlotCount; i++)
        {
            if (!HasSave(i))
                return true;
        }

        return false;
    }

    public static GameSaveData Load(int slotIndex)
    {
        MigrateLegacySaveIfNeeded();

        if (!IsValidSlot(slotIndex))
            return new GameSaveData();

        string path = GetSlotPath(slotIndex);

        if (!File.Exists(path))
            return new GameSaveData();

        try
        {
            string json = File.ReadAllText(path);

            GameSaveData data =
                JsonUtility.FromJson<GameSaveData>(json);

            if (data == null)
                data = new GameSaveData();

            SetActiveSlot(slotIndex);

            return data;
        }
        catch (Exception exception)
        {
            Debug.LogWarning(
                "Could not load save slot " +
                (slotIndex + 1) +
                ": " +
                exception.Message
            );

            return new GameSaveData();
        }
    }

    public static GameSaveData Load()
    {
        MigrateLegacySaveIfNeeded();

        if (IsValidSlot(ActiveSlotIndex))
            return Load(ActiveSlotIndex);

        for (int i = 0; i < SlotCount; i++)
        {
            if (HasSave(i))
                return Load(i);
        }

        return new GameSaveData();
    }

    public static void Save(
        GameSaveData data,
        int slotIndex = -1)
    {
        if (data == null)
            return;

        int targetSlot = slotIndex;

        if (!IsValidSlot(targetSlot))
            targetSlot = ActiveSlotIndex;

        if (!IsValidSlot(targetSlot))
        {
            Debug.LogWarning(
                "No active save slot. Save was not written."
            );

            return;
        }

        string path = GetSlotPath(targetSlot);

        if (string.IsNullOrEmpty(path))
            return;

        try
        {
            string json =
                JsonUtility.ToJson(data, true);

            File.WriteAllText(path, json);
            SetActiveSlot(targetSlot);
        }
        catch (Exception exception)
        {
            Debug.LogError(
                "Could not save slot " +
                (targetSlot + 1) +
                ": " +
                exception.Message
            );
        }
    }

    public static void DeleteSave(int slotIndex)
    {
        if (!IsValidSlot(slotIndex))
            return;

        string path = GetSlotPath(slotIndex);

        if (!string.IsNullOrEmpty(path) &&
            File.Exists(path))
        {
            File.Delete(path);
        }

        if (ActiveSlotIndex == slotIndex)
            ActiveSlotIndex = -1;
    }

    public static void DeleteSave()
    {
        if (IsValidSlot(ActiveSlotIndex))
            DeleteSave(ActiveSlotIndex);
    }

    public static string GetSlotLabel(int slotIndex)
    {
        if (!IsValidSlot(slotIndex))
            return "Invalid Slot";

        if (!HasSave(slotIndex))
            return "Slot " + (slotIndex + 1) + " — Empty";

        GameSaveData data = Load(slotIndex);

        string worldName = "New Universe";
        string eraName = "Era 1";

        if (data != null)
        {
            if (data.firstWorld != null &&
                !string.IsNullOrWhiteSpace(
                    data.firstWorld.worldName))
            {
                worldName = data.firstWorld.worldName;
            }

            if (data.firstWorld != null &&
                data.firstWorld.currentEra != null &&
                !string.IsNullOrWhiteSpace(
                    data.firstWorld.currentEra.name))
            {
                eraName = data.firstWorld.currentEra.name;
            }
            else
            {
                eraName = "Era " + data.currentEra;
            }
        }

        return
            "Slot " +
            (slotIndex + 1) +
            " — " +
            worldName +
            " — " +
            eraName;
    }

    public static void MigrateLegacySaveIfNeeded()
    {
        if (!File.Exists(LegacySavePath))
            return;

        string slotOnePath = GetSlotPath(0);

        if (string.IsNullOrEmpty(slotOnePath))
            return;

        if (File.Exists(slotOnePath))
            return;

        try
        {
            File.Copy(
                LegacySavePath,
                slotOnePath,
                false
            );

            Debug.Log(
                "Legacy save migrated to Slot 1."
            );
        }
        catch (Exception exception)
        {
            Debug.LogWarning(
                "Could not migrate legacy save: " +
                exception.Message
            );
        }
    }
}