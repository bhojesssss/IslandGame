using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Main menu buttons: play, load, settings, how to play, quit.</summary>
public class MainMenuUI : MonoBehaviour
{
    [SerializeField] string gameScene = "Island";
    [SerializeField] Button loadButton;
    [SerializeField] SettingsPanel settingsPanel;
    [SerializeField] GameObject howToPlayPanel;
    [SerializeField] GameObject firstSelected;
    [SerializeField] GameObject howToPlayFirstSelected;

    void Start()
    {
        Time.timeScale = 1f;
        if (howToPlayPanel != null) howToPlayPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.gameObject.SetActive(false);
        loadButton.interactable = SaveSystem.HasSave;
        Select(SaveSystem.HasSave ? loadButton.gameObject : firstSelected);
    }

    void Update()
    {
        if (!GameInput.PausePressed) return; // Esc closes whichever window is open
        if (settingsPanel.IsOpen) settingsPanel.Close();
        else if (howToPlayPanel.activeSelf) OnCloseHowToPlayClicked();
    }

    public void OnPlayClicked() => SceneManager.LoadScene(gameScene);

    public void OnLoadClicked()
    {
        SaveSystem.LoadRequested = true;
        SceneManager.LoadScene(gameScene);
    }

    public void OnSettingsClicked() => settingsPanel.Open();

    public void OnHowToPlayClicked()
    {
        howToPlayPanel.SetActive(true);
        Select(howToPlayFirstSelected);
    }

    public void OnCloseHowToPlayClicked()
    {
        howToPlayPanel.SetActive(false);
        Select(firstSelected);
    }

    public void OnQuitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    static void Select(GameObject target)
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(target);
    }
}
