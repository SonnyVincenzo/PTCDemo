using UnityEngine;

/// <summary>
/// Controls the screens located inside the pause overlay.
///
/// GameManager remains responsible for:
/// - Pausing and resuming gameplay.
/// - Changing Time.timeScale.
/// - Pausing the music.
/// - Showing and hiding the complete PauseUI object.
///
/// This script only switches between:
/// - The normal pause buttons.
/// - The pause-menu volume settings.
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    [Header("Pause Screens")]

    [Tooltip(
        "Contains the PAUSED title and the Resume, Options, and Main Menu buttons."
    )]
    [SerializeField] private GameObject pauseMainPanel;

    [Tooltip(
        "Contains the music slider, SFX slider, percentage text, and Back button."
    )]
    [SerializeField] private GameObject pauseOptionsPanel;


    /// <summary>
    /// Called whenever GameManager activates the full PauseUI object.
    ///
    /// This ensures the pause menu always opens on its main screen,
    /// even if it was previously closed while viewing Options.
    /// </summary>
    private void OnEnable()
    {
        ShowMainPauseScreen();
    }


    /// <summary>
    /// Shows the normal pause-menu buttons and hides the options screen.
    /// </summary>
    public void ShowMainPauseScreen()
    {
        if (pauseMainPanel != null)
            pauseMainPanel.SetActive(true);

        if (pauseOptionsPanel != null)
            pauseOptionsPanel.SetActive(false);
    }


    /// <summary>
    /// Hides the normal pause-menu buttons and shows the volume controls.
    /// </summary>
    public void ShowOptionsScreen()
    {
        if (pauseMainPanel != null)
            pauseMainPanel.SetActive(false);

        if (pauseOptionsPanel != null)
            pauseOptionsPanel.SetActive(true);
    }
}