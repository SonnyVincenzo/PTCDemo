using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Controls all screens inside the main menu.
///
/// The shared fog background remains active at all times.
/// Only the foreground panels are switched:
/// - Main menu
/// - Options
/// - Credits
/// </summary>
public class MainMenu : MonoBehaviour
{
    [Header("Scene Loading")]

    [Tooltip("The first gameplay scene loaded after pressing Play.")]
    [SerializeField] private string firstLevelSceneName = "Metro_Station_1";


    [Header("Menu Panels")]

    [Tooltip(
        "Contains the title and the Play, Options, Credits, and Quit buttons."
    )]
    [SerializeField] private GameObject menuOverlay;

    [Tooltip(
        "Contains the music slider, SFX slider, and options Back button."
    )]
    [SerializeField] private GameObject optionsPanel;

    [Tooltip(
        "Contains the credits text and credits Back button."
    )]
    [SerializeField] private GameObject creditsPanel;


    private void Start()
    {
        // Always begin on the normal main-menu screen.
        ShowMainMenu();
    }


    /// <summary>
    /// Starts a completely new run and loads the first gameplay scene.
    /// </summary>
    public void PlayGame()
    {
        // Make sure the game is not still paused from a previous scene.
        Time.timeScale = 1f;

        // Reset temporary floor and checkpoint progress.
        FloorManager.ResetRunProgress();

        // Reset score and timer progress.
        ScoreManager.ResetRunScore();

        // Clear the list of cutscenes already played during the last run.
        RunCutsceneState.ResetRun();

        // Ask the gameplay scene to play the opening dialogue.
        RunCutsceneState.RequestIntroCutscene();

        // Load the first gameplay scene.
        SceneManager.LoadScene(firstLevelSceneName, LoadSceneMode.Single);
    }


    /// <summary>
    /// Displays the normal main-menu buttons.
    ///
    /// This is also used by the Back buttons in Options and Credits.
    /// </summary>
    private void ShowMainMenu()
    {
        if (menuOverlay != null)
            menuOverlay.SetActive(true);

        if (optionsPanel != null)
            optionsPanel.SetActive(false);

        if (creditsPanel != null)
            creditsPanel.SetActive(false);
    }


    /// <summary>
    /// Hides the normal menu controls and shows the volume settings.
    ///
    /// The fog background remains visible because it is outside both panels.
    /// </summary>
    public void OpenOptions()
    {
        if (menuOverlay != null)
            menuOverlay.SetActive(false);

        if (creditsPanel != null)
            creditsPanel.SetActive(false);

        if (optionsPanel != null)
            optionsPanel.SetActive(true);
    }


    /// <summary>
    /// Returns from the options screen to the normal menu.
    /// </summary>
    public void CloseOptions()
    {
        ShowMainMenu();
    }


    /// <summary>
    /// Hides the normal menu controls and displays the credits screen.
    /// </summary>
    public void OpenCredits()
    {
        if (menuOverlay != null)
            menuOverlay.SetActive(false);

        if (optionsPanel != null)
            optionsPanel.SetActive(false);

        if (creditsPanel != null)
            creditsPanel.SetActive(true);
    }


    /// <summary>
    /// Returns from the credits screen to the normal menu.
    /// </summary>
    public void CloseCredits()
    {
        ShowMainMenu();
    }


    /// <summary>
    /// Closes the application.
    ///
    /// Inside the Unity Editor, this stops Play Mode instead.
    /// </summary>
    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}