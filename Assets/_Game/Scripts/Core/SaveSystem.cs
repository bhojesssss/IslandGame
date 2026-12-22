using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Reads and writes the save file (one slot, JSON). What goes into it is decided by WorldSaver.
/// </summary>
public static class SaveSystem
{
    static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

    public static bool HasSave => File.Exists(FilePath);
    public static DateTime SavedAt => File.GetLastWriteTime(FilePath);

    /// <summary>Set before loading the Island scene to continue from the save instead of starting over.</summary>
    public static bool LoadRequested { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetRequest() => LoadRequested = false;

    /// <summary>Returns false if the file could not be written; the previous save is then still intact.</summary>
    public static bool Write(SaveData data)
    {
        try
        {
            // Write to a second file first, so a crash halfway can't ruin the existing save.
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(data));
            if (HasSave) File.Replace(temp, FilePath, null);
            else File.Move(temp, FilePath);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"Could not save the game: {e.Message}");
            return false;
        }
    }

    /// <summary>Returns null if there is no save or it can't be read.</summary>
    public static SaveData Read()
    {
        try
        {
            return HasSave ? JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)) : null;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Could not read the save file: {e.Message}");
            return null;
        }
    }
}
