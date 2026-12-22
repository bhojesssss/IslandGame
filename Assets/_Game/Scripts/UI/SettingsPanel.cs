using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Sound settings window: three volume sliders and a mute checkbox. The same panel is used by the main menu and
/// the pause menu. Changes are heard immediately and saved when the panel closes.
/// </summary>
public class SettingsPanel : MonoBehaviour
{
    [SerializeField] Slider masterSlider;
    [SerializeField] Slider musicSlider;
    [SerializeField] Slider sfxSlider;
    [SerializeField] TMP_Text masterValue;
    [SerializeField] TMP_Text musicValue;
    [SerializeField] TMP_Text sfxValue;
    [SerializeField] Toggle muteToggle;
    [Tooltip("Dimmed while the game is muted.")]
    [SerializeField] CanvasGroup sliderGroup;

    GameObject returnTo;

    public bool IsOpen => gameObject.activeSelf;

    void Awake()
    {
        masterSlider.onValueChanged.AddListener(v => { GameSettings.Master = Percent(masterSlider); Changed(); });
        musicSlider.onValueChanged.AddListener(v => { GameSettings.Music = Percent(musicSlider); Changed(); });
        sfxSlider.onValueChanged.AddListener(v => { GameSettings.Sfx = Percent(sfxSlider); Changed(); });
        muteToggle.onValueChanged.AddListener(on => { GameSettings.Muted = on; Changed(); });
    }

    /// <summary>Opens the panel. When it closes, the button it was opened from is selected again.</summary>
    public void Open()
    {
        returnTo = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        gameObject.SetActive(true);

        // Without notify: showing the saved values must not count as the player changing them.
        masterSlider.SetValueWithoutNotify(GameSettings.Master * masterSlider.maxValue);
        musicSlider.SetValueWithoutNotify(GameSettings.Music * musicSlider.maxValue);
        sfxSlider.SetValueWithoutNotify(GameSettings.Sfx * sfxSlider.maxValue);
        muteToggle.SetIsOnWithoutNotify(GameSettings.Muted);
        Refresh();
        Select(masterSlider.gameObject);
    }

    public void Close()
    {
        if (!IsOpen) return;
        gameObject.SetActive(false);
        GameSettings.Save();
        Select(returnTo);
    }

    void Changed()
    {
        Refresh();
        GameAudio.Play(Sfx.UiClick); // lets the player hear the new volume
    }

    void Refresh()
    {
        masterValue.text = $"{GameSettings.Master * 100f:0}%";
        musicValue.text = $"{GameSettings.Music * 100f:0}%";
        sfxValue.text = $"{GameSettings.Sfx * 100f:0}%";
        sliderGroup.alpha = GameSettings.Muted ? 0.45f : 1f;
    }

    static float Percent(Slider slider) => slider.value / slider.maxValue;

    static void Select(GameObject target)
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(target);
    }
}
