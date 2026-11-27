using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class GameSaveData
{
    public WorldState firstWorld;
    public List<SkillLevelEntry> skillLevels = new List<SkillLevelEntry>();
    public bool bigBangCompleted = false;
    public double beliefPoints = 0.0;
    public int currentEra = 1;
    public int worldsCreated = 0;

    // Opciones básicas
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
    private static string SavePath => Path.Combine(Application.persistentDataPath, "savegame.json");

    public static bool HasSave()
    {
        return File.Exists(SavePath);
    }

    public static void Save(GameSaveData data)
    {
        if (data == null) return;

        string json = JsonUtility.ToJson(data, true);
        File.WriteAllText(SavePath, json);
    }

    public static GameSaveData Load()
    {
        if (!HasSave())
            return new GameSaveData();

        try
        {
            string json = File.ReadAllText(SavePath);
            GameSaveData data = JsonUtility.FromJson<GameSaveData>(json);
            return data ?? new GameSaveData();
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"Error al cargar partida, se crea una nueva: {ex.Message}");
            return new GameSaveData();
        }
    }

    public static void DeleteSave()
    {
        if (HasSave())
        {
            File.Delete(SavePath);
        }
    }
}