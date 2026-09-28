using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Connects menu Sliders to the persistent AudioManager.
///
/// This script can be reused in:
/// - The main menu options panel.
/// - The gameplay pause menu.
/// - Any future settings screen.
///
/// Both sliders should use a range of 0 to 1.
/// Their values are loaded from AudioManager when this object becomes active.
/// </summary>
public class VolumeSettingsUI : MonoBehaviour
{
    [Header("Sliders")]
    [Tooltip("Slider that controls music volume. Set Min Value to 0 and Max Value to 1.")]
    [SerializeField] private Slider musicSlider;

    [Tooltip("Slider that controls sound-effect volume. Set Min Value to 0 and Max Value to 1.")]
    [SerializeField] private Slider sfxSlider;

    [Header("Optional Percentage Text")]
    [Tooltip("Optional TMP text that displays the music value as a percentage.")]
    [SerializeField] private TMP_Text musicValueText;

    [Tooltip("Optional TMP text that displays the SFX value as a percentage.")]
    [SerializeField] private TMP_Text sfxValueText;

    // Prevents duplicate listener registration if this menu is enabled repeatedly.
    private bool listenersRegistered;

    private void Awake()
    {
        ConfigureSliderRanges();
        RegisterListeners();
    }

    private void OnEnable()
    {
        // Refresh every time the menu opens.
        // This keeps the pause menu and main menu synchronized.
        LoadCurrentValues();
    }

    private void OnDestroy()
    {
        RemoveListeners();
    }

    /// <summary>
    /// Forces both sliders to use the 0-to-1 range expected by AudioManager.
    /// </summary>
    private void ConfigureSliderRanges()
    {
        if (musicSlider != null)
        {
            musicSlider.minValue = 0f;
            musicSlider.maxValue = 1f;
            musicSlider.wholeNumbers = false;
        }

        if (sfxSlider != null)
        {
            sfxSlider.minValue = 0f;
            sfxSlider.maxValue = 1f;
            sfxSlider.wholeNumbers = false;
        }
    }

    /// <summary>
    /// Adds the runtime callbacks once.
    /// This avoids needing to manually configure Slider On Value Changed events.
    /// </summary>
    private void RegisterListeners()
    {
        if (listenersRegistered)
            return;

        if (musicSlider != null)
            musicSlider.onValueChanged.AddListener(HandleMusicSliderChanged);

        if (sfxSlider != null)
            sfxSlider.onValueChanged.AddListener(HandleSfxSliderChanged);

        listenersRegistered = true;
    }

    /// <summary>
    /// Removes callbacks when this component is destroyed.
    /// </summary>
    private void RemoveListeners()
    {
        if (!listenersRegistered)
            return;

        if (musicSlider != null)
            musicSlider.onValueChanged.RemoveListener(HandleMusicSliderChanged);

        if (sfxSlider != null)
            sfxSlider.onValueChanged.RemoveListener(HandleSfxSliderChanged);

        listenersRegistered = false;
    }

    /// <summary>
    /// Reads the saved values from AudioManager and places them into the sliders.
    /// SetValueWithoutNotify prevents loading the menu from saving the same values again.
    /// </summary>
    private void LoadCurrentValues()
    {
        if (AudioManager.I == null)
        {
            Debug.LogWarning(
                "VolumeSettingsUI: No AudioManager exists. " +
                "Make sure the AudioManager is present in the MainMenu scene.",
                this
            );

            UpdatePercentageText();
            return;
        }

        if (musicSlider != null)
            musicSlider.SetValueWithoutNotify(AudioManager.I.MusicVolume);

        if (sfxSlider != null)
            sfxSlider.SetValueWithoutNotify(AudioManager.I.SfxVolume);

        UpdatePercentageText();
    }

    /// <summary>
    /// Called automatically when the player moves the music Slider.
    /// </summary>
    private void HandleMusicSliderChanged(float value)
    {
        AudioManager.I?.SetMusicVolume(value);
        UpdateMusicPercentageText(value);
    }

    /// <summary>
    /// Called automatically when the player moves the SFX Slider.
    /// </summary>
    private void HandleSfxSliderChanged(float value)
    {
        AudioManager.I?.SetSfxVolume(value);
        UpdateSfxPercentageText(value);
    }

    /// <summary>
    /// Refreshes both optional percentage labels.
    /// </summary>
    private void UpdatePercentageText()
    {
        float musicValue = musicSlider != null ? musicSlider.value : 0f;
        float sfxValue = sfxSlider != null ? sfxSlider.value : 0f;

        UpdateMusicPercentageText(musicValue);
        UpdateSfxPercentageText(sfxValue);
    }

    private void UpdateMusicPercentageText(float value)
    {
        if (musicValueText == null)
            return;

        musicValueText.text = $"{Mathf.RoundToInt(Mathf.Clamp01(value) * 100f)}%";
    }

    private void UpdateSfxPercentageText(float value)
    {
        if (sfxValueText == null)
            return;

        sfxValueText.text = $"{Mathf.RoundToInt(Mathf.Clamp01(value) * 100f)}%";
    }
}
