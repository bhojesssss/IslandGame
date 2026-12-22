using UnityEngine;

/// <summary>
/// The player's sound settings (0..1 per slider, plus mute). They are stored in PlayerPrefs, so they are still
/// there the next time the game starts. GameAudio reads them every frame; SettingsPanel changes them.
/// </summary>
public static class GameSettings
{
    const string MasterKey = "volume.master", MusicKey = "volume.music", SfxKey = "volume.sfx", MutedKey = "volume.muted";

    static float master, music, sfx;
    static bool muted;

    static GameSettings() => Load();

    /// <summary>Volume of the whole game.</summary>
    public static float Master
    {
        get => master;
        set => PlayerPrefs.SetFloat(MasterKey, master = Mathf.Clamp01(value));
    }

    public static float Music
    {
        get => music;
        set => PlayerPrefs.SetFloat(MusicKey, music = Mathf.Clamp01(value));
    }

    /// <summary>Sound effects, jingles and the island's ambience.</summary>
    public static float Sfx
    {
        get => sfx;
        set => PlayerPrefs.SetFloat(SfxKey, sfx = Mathf.Clamp01(value));
    }

    /// <summary>Silences everything without changing the sliders.</summary>
    public static bool Muted
    {
        get => muted;
        set
        {
            muted = value;
            PlayerPrefs.SetInt(MutedKey, value ? 1 : 0);
        }
    }

    /// <summary>What the speakers get: the master volume, or nothing while muted.</summary>
    public static float OutputVolume => muted ? 0f : master;

    static void Load()
    {
        master = PlayerPrefs.GetFloat(MasterKey, 1f);
        music = PlayerPrefs.GetFloat(MusicKey, 1f);
        sfx = PlayerPrefs.GetFloat(SfxKey, 1f);
        muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
    }

    /// <summary>Writes the settings to disk. Called when the settings panel closes.</summary>
    public static void Save() => PlayerPrefs.Save();
}
