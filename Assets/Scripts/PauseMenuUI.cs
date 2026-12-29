using UnityEngine;

/// <summary>
/// Switches between the pause menu and its volume settings. GameManager controls gameplay
/// suspension, music playback and visibility of the overall pause overlay.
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
    /// Reset to the main pause panel whenever the overlay is enabled.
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