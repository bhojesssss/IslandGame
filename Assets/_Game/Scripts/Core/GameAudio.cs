using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Every sound effect in the game. The clips are listed in GameAudio.Sounds.</summary>
public enum Sfx
{
    Footstep, SwordSwing, SwordHit, ArrowShoot, ArrowHit,
    PlayerHurt, PlayerDeath, EnemyAttack, EnemyHurt, EnemyDeath,
    Coin, PotionPickup, PotionDrink, Crystal, ChestOpen, Dig, Break,
    RuneOn, RuneFail, PuzzleSolved, GateOpen, PortalOn, Upgrade,
    UiClick, UiOpen, Paper, Error
}

/// <summary>
/// Plays the music, the ambience and all sound effects. It creates itself before the first scene loads and
/// stays alive across scenes, picking the music for each scene. The clips are WAV files in Resources/Audio,
/// synthesized by Tools/AudioGen/generate_audio.py.
/// Gameplay code calls GameAudio.Play(Sfx.Coin) or GameAudio.Play(Sfx.EnemyDeath, position) for sounds in the
/// world, which get quieter the further they are from the camera.
/// </summary>
public class GameAudio : MonoBehaviour
{
    /// <summary>The mix: how loud each layer is when its slider in the settings is at 100%.</summary>
    const float MusicMix = 0.5f, AmbienceMix = 0.55f, SfxMix = 0.85f;

    static float MusicVolume => MusicMix * GameSettings.Music;
    static float AmbienceVolume => AmbienceMix * GameSettings.Sfx;
    static float SfxVolume => SfxMix * GameSettings.Sfx;

    /// <summary>Clips (one is picked at random), volume, random pitch range and the shortest gap between two plays.</summary>
    readonly struct Sound
    {
        public readonly string[] Clips;
        public readonly float Volume, PitchJitter, MinGap;

        public Sound(float volume, float pitchJitter, float minGap, params string[] clips)
        {
            Clips = clips;
            Volume = volume;
            PitchJitter = pitchJitter;
            MinGap = minGap;
        }
    }

    // Volumes balance the clips' loudness (RMS measured after generation): hits and hurts about -18 dB,
    // frequent small sounds (swings, coins, clicks) about -22 dB, big moments (crystal, puzzle) about -19 dB.
    static readonly Dictionary<Sfx, Sound> Sounds = new()
    {
        [Sfx.Footstep] = new(0.36f, 0.1f, 0.12f, "sfx_footstep_1", "sfx_footstep_2", "sfx_footstep_3"),
        [Sfx.SwordSwing] = new(0.55f, 0.08f, 0.05f, "sfx_sword_swing_1", "sfx_sword_swing_2", "sfx_sword_swing_3"),
        [Sfx.SwordHit] = new(0.4f, 0.08f, 0.05f, "sfx_sword_hit_1", "sfx_sword_hit_2"),
        [Sfx.ArrowShoot] = new(0.8f, 0.05f, 0.05f, "sfx_arrow_shoot"),
        [Sfx.ArrowHit] = new(0.5f, 0.1f, 0.04f, "sfx_arrow_hit"),
        [Sfx.PlayerHurt] = new(0.45f, 0.06f, 0.1f, "sfx_player_hurt"),
        [Sfx.PlayerDeath] = new(0.6f, 0f, 0.5f, "sfx_player_death"),
        [Sfx.EnemyAttack] = new(0.4f, 0.07f, 0.08f, "sfx_enemy_attack_1", "sfx_enemy_attack_2"),
        [Sfx.EnemyHurt] = new(0.6f, 0.08f, 0.05f, "sfx_enemy_hurt_1", "sfx_enemy_hurt_2"),
        [Sfx.EnemyDeath] = new(0.75f, 0.05f, 0.05f, "sfx_enemy_death"),
        [Sfx.Coin] = new(0.2f, 0.06f, 0.04f, "sfx_coin"),
        [Sfx.PotionPickup] = new(0.35f, 0.04f, 0.05f, "sfx_potion_pickup"),
        [Sfx.PotionDrink] = new(0.65f, 0.03f, 0.2f, "sfx_potion_drink"),
        [Sfx.Crystal] = new(1f, 0f, 0.3f, "sfx_crystal"),
        [Sfx.ChestOpen] = new(0.85f, 0.04f, 0.2f, "sfx_chest_open"),
        [Sfx.Dig] = new(0.7f, 0.05f, 0.2f, "sfx_dig"),
        [Sfx.Break] = new(0.9f, 0.1f, 0.05f, "sfx_break"),
        [Sfx.RuneOn] = new(0.8f, 0f, 0.05f, "sfx_rune_on"),
        [Sfx.RuneFail] = new(0.35f, 0f, 0.2f, "sfx_rune_fail"),
        [Sfx.PuzzleSolved] = new(0.95f, 0f, 0.5f, "sfx_puzzle_solved"),
        [Sfx.GateOpen] = new(0.8f, 0f, 0.5f, "sfx_gate_open"),
        [Sfx.PortalOn] = new(1f, 0f, 0.5f, "sfx_portal_on"),
        [Sfx.Upgrade] = new(0.6f, 0f, 0.1f, "sfx_upgrade"),
        [Sfx.UiClick] = new(0.9f, 0.05f, 0.03f, "sfx_ui_click"),
        [Sfx.UiOpen] = new(0.3f, 0.03f, 0.05f, "sfx_ui_open"),
        [Sfx.Paper] = new(0.6f, 0.05f, 0.2f, "sfx_paper"),
        [Sfx.Error] = new(0.15f, 0f, 0.15f, "sfx_error"),
    };

    const string Folder = "Audio/";
    const int PoolSize = 16;
    /// <summary>World sounds play at full volume this close to the camera and fade out by FadeEnd.</summary>
    const float FadeStart = 7f, FadeEnd = 16f;

    static GameAudio instance;
    static readonly Dictionary<string, AudioClip> Cache = new();

    readonly Dictionary<Sfx, float> lastPlayed = new();
    AudioSource[] pool;
    int next;
    AudioSource music, ambience, jingle;
    AudioListener fallbackListener;
    float musicLevel = 1f, ambienceLevel = 1f; // fades
    Coroutine musicFade;

    // ---------------------------------------------------------------- setup

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
        Cache.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Create()
    {
        var go = new GameObject("GameAudio");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameAudio>();
    }

    void Awake()
    {
        AudioListener.volume = GameSettings.OutputVolume;
        pool = new AudioSource[PoolSize];
        for (int i = 0; i < PoolSize; i++) pool[i] = NewSource(false);
        music = NewSource(true);
        ambience = NewSource(true);
        jingle = NewSource(false);
        fallbackListener = gameObject.AddComponent<AudioListener>();
        fallbackListener.enabled = false;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this) instance = null;
    }

    AudioSource NewSource(bool loop)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f; // top-down 2D: distance is handled by FadeStart/FadeEnd instead
        return source;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // The main menu camera has no AudioListener: use ours only when the scene has none.
        bool sceneHasListener = false;
        foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            if (listener != fallbackListener && listener.enabled) sceneHasListener = true;
        fallbackListener.enabled = !sceneHasListener;

        jingle.Stop();
        bool menu = scene.name == "MainMenu";
        PlayMusic(menu ? "bgm_menu" : "bgm_island");
        PlayAmbience(menu ? null : "amb_island");

        // Every button clicks, including ones in panels that are still hidden.
        foreach (var button in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            button.onClick.AddListener(() => Play(Sfx.UiClick));
    }

    void Update()
    {
        AudioListener.volume = GameSettings.OutputVolume; // master volume and mute

        // Music sits lower while the game is paused or reading a dialog.
        var gm = GameManager.Instance;
        bool quiet = gm != null && (gm.Current == GameManager.State.Paused || gm.Current == GameManager.State.Dialog);
        music.volume = MusicVolume * musicLevel * (quiet ? 0.45f : 1f);
        ambience.volume = AmbienceVolume * ambienceLevel;
    }

    // ---------------------------------------------------------------- effects

    /// <summary>Plays a sound effect. With a world position it fades out the further it is from the camera.</summary>
    public static void Play(Sfx id, Vector2? worldPosition = null, float pitch = 1f, float volume = 1f)
    {
        if (instance == null || !Sounds.TryGetValue(id, out var sound)) return;
        instance.PlaySound(id, sound, worldPosition, pitch, volume);
    }

    void PlaySound(Sfx id, Sound sound, Vector2? worldPosition, float pitch, float volume)
    {
        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(id, out float last) && now - last < sound.MinGap) return;

        float distanceGain = worldPosition.HasValue ? DistanceGain(worldPosition.Value) : 1f;
        if (distanceGain <= 0.01f) return;

        var clip = Load(sound.Clips[Random.Range(0, sound.Clips.Length)]);
        if (clip == null) return;
        lastPlayed[id] = now;

        var source = pool[next];
        next = (next + 1) % pool.Length;
        source.clip = clip;
        source.volume = sound.Volume * volume * distanceGain * SfxVolume;
        source.pitch = pitch * (1f + Random.Range(-sound.PitchJitter, sound.PitchJitter));
        source.Play();
    }

    static float DistanceGain(Vector2 position)
    {
        var cam = Camera.main;
        if (cam == null) return 1f;
        float distance = Vector2.Distance(cam.transform.position, position);
        return 1f - Mathf.Clamp01((distance - FadeStart) / (FadeEnd - FadeStart));
    }

    static AudioClip Load(string name)
    {
        if (!Cache.TryGetValue(name, out var clip))
        {
            clip = Resources.Load<AudioClip>(Folder + name);
            if (clip == null) Debug.LogWarning($"[GameAudio] Missing clip Resources/{Folder}{name}");
            Cache[name] = clip;
        }
        return clip;
    }

    // ---------------------------------------------------------------- music

    void PlayMusic(string name)
    {
        var clip = Load(name);
        if (music.clip == clip && music.isPlaying)
        {
            FadeMusicTo(1f, 0.5f);
            return;
        }
        music.clip = clip;
        musicLevel = 0f;
        if (clip != null) music.Play();
        FadeMusicTo(1f, 1.5f);
    }

    void PlayAmbience(string name)
    {
        var clip = name != null ? Load(name) : null;
        if (clip == null)
        {
            ambience.Stop();
            return;
        }
        if (ambience.clip != clip || !ambience.isPlaying)
        {
            ambience.clip = clip;
            ambience.Play();
        }
        ambienceLevel = 1f;
    }

    /// <summary>Fades the music out and plays a short jingle (victory, game over).</summary>
    public static void PlayJingle(string name)
    {
        if (instance == null) return;
        var clip = Load(name);
        if (clip == null) return;
        instance.FadeMusicTo(0f, 0.6f);
        instance.jingle.clip = clip;
        instance.jingle.volume = 0.9f * SfxVolume;
        instance.jingle.Play();
    }

    void FadeMusicTo(float target, float seconds)
    {
        if (musicFade != null) StopCoroutine(musicFade);
        musicFade = StartCoroutine(Fade(target, seconds));
    }

    IEnumerator Fade(float target, float seconds)
    {
        float start = musicLevel;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            musicLevel = Mathf.Lerp(start, target, t / seconds);
            yield return null;
        }
        musicLevel = target;
        musicFade = null;
    }
}
