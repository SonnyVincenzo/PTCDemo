using UnityEngine;

/// <summary>
/// Global audio controller for the game.
///
/// Responsibilities:
/// - Keeps one persistent music AudioSource.
/// - Keeps one persistent SFX AudioSource.
/// - Stores music and SFX volume settings with PlayerPrefs.
/// - Allows UI sliders to change the volume at runtime.
/// - Prevents music from restarting unnecessarily after scene reloads.
///
/// Recommended setup:
/// 1. Put this script on a GameObject named "AudioManager".
/// 2. Place that object in the MainMenu scene.
/// 3. Assign two AudioSources, or leave them empty and this script will create them.
/// 4. Do not place a second AudioManager in gameplay scenes unless necessary.
/// </summary>
public class AudioManager : MonoBehaviour
{
    /// <summary>
    /// Global AudioManager instance.
    /// Other scripts can use AudioManager.I to play sounds or change volume.
    /// </summary>
    public static AudioManager I { get; private set; }

    [Header("Audio Sources")]
    [Tooltip("AudioSource used only for looping music.")]
    [SerializeField] private AudioSource musicSource;

    [Tooltip("AudioSource used for normal one-shot sound effects.")]
    [SerializeField] private AudioSource sfxSource;

    [Header("Default Volume")]
    [Tooltip("Music volume used the first time the game is launched.")]
    [Range(0f, 1f)]
    [SerializeField] private float defaultMusicVolume = 0.75f;

    [Tooltip("SFX volume used the first time the game is launched.")]
    [Range(0f, 1f)]
    [SerializeField] private float defaultSfxVolume = 0.85f;

    [Header("PlayerPrefs Keys")]
    [Tooltip("Saved-data key used for the music volume.")]
    [SerializeField] private string musicVolumeKey = "MusicVolume";

    [Tooltip("Saved-data key used for the SFX volume.")]
    [SerializeField] private string sfxVolumeKey = "SfxVolume";

    private float musicVolume;
    private float sfxVolume;

    /// <summary>
    /// Current saved music volume from 0 to 1.
    /// </summary>
    public float MusicVolume => musicVolume;

    /// <summary>
    /// Current saved SFX volume from 0 to 1.
    /// </summary>
    public float SfxVolume => sfxVolume;

    private void Awake()
    {
        // Only one persistent AudioManager should exist.
        // If another scene contains a duplicate, destroy the duplicate instead.
        if (I != null && I != this)
        {
            Destroy(gameObject);
            return;
        }

        I = this;
        DontDestroyOnLoad(gameObject);

        EnsureAudioSources();

        // Load the player's previous settings.
        // If no saved value exists, use the Inspector defaults.
        musicVolume = Mathf.Clamp01(
            PlayerPrefs.GetFloat(musicVolumeKey, defaultMusicVolume)
        );

        sfxVolume = Mathf.Clamp01(
            PlayerPrefs.GetFloat(sfxVolumeKey, defaultSfxVolume)
        );

        ApplyVolumes();
    }

    private void OnDestroy()
    {
        if (I == this)
            I = null;
    }

    /// <summary>
    /// Automatically creates missing AudioSources.
    /// This makes the AudioManager harder to misconfigure in the Inspector.
    /// </summary>
    private void EnsureAudioSources()
    {
        if (musicSource == null)
        {
            GameObject musicObject = new GameObject("Music Source");
            musicObject.transform.SetParent(transform, false);
            musicSource = musicObject.AddComponent<AudioSource>();
        }

        if (sfxSource == null)
        {
            GameObject sfxObject = new GameObject("SFX Source");
            sfxObject.transform.SetParent(transform, false);
            sfxSource = sfxObject.AddComponent<AudioSource>();
        }

        // Music settings.
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.spatialBlend = 0f;

        // SFX settings.
        sfxSource.loop = false;
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;
    }

    /// <summary>
    /// Starts a looping music track.
    ///
    /// If the same track is already playing, it does not restart unless
    /// forceRestart is true. This is useful when gameplay scenes reload after death.
    /// </summary>
    public void PlayMusic(AudioClip clip, bool forceRestart = false)
    {
        if (clip == null || musicSource == null)
            return;

        bool sameTrackAlreadyPlaying =
            musicSource.clip == clip &&
            musicSource.isPlaying;

        if (!forceRestart && sameTrackAlreadyPlaying)
            return;

        musicSource.clip = clip;
        musicSource.loop = true;
        musicSource.volume = musicVolume;
        musicSource.Play();
    }

    /// <summary>
    /// Stops the currently playing music and clears its clip reference.
    /// </summary>
    public void StopMusic()
    {
        if (musicSource == null)
            return;

        musicSource.Stop();
        musicSource.clip = null;
    }

    /// <summary>
    /// Pauses or resumes music.
    /// This is used by the pause menu.
    /// </summary>
    public void SetMusicPaused(bool paused)
    {
        if (musicSource == null)
            return;

        if (paused)
            musicSource.Pause();
        else
            musicSource.UnPause();
    }

    /// <summary>
    /// Plays a normal non-positional sound effect.
    ///
    /// Important:
    /// The AudioSource already has sfxVolume applied to it, so PlayOneShot uses
    /// a volume scale of 1. Using sfxVolume in both places would square the value.
    /// Example: 0.5 x 0.5 would accidentally become 0.25 volume.
    /// </summary>
    public void PlaySfx(AudioClip clip)
    {
        if (clip == null || sfxSource == null)
            return;

        sfxSource.PlayOneShot(clip, 1f);
    }

    /// <summary>
    /// Plays a sound requested from a world position.
    ///
    /// The game currently uses fully 2D audio, so the supplied position does not
    /// change the sound. Keeping this method preserves compatibility with all
    /// existing weapon, player, pickup, and boss scripts.
    ///
    /// This version reuses the shared SFX AudioSource instead of creating and
    /// destroying a temporary GameObject for every gunshot or impact.
    /// </summary>
    public void PlaySfxAtPosition(AudioClip clip, Vector3 position)
    {
        // The position is intentionally unused while spatialBlend remains 0.
        PlaySfx(clip);
    }

    /// <summary>
    /// Called by a music volume Slider.
    /// Expected input range: 0 to 1.
    /// </summary>
    public void SetMusicVolume(float value)
    {
        musicVolume = Mathf.Clamp01(value);

        PlayerPrefs.SetFloat(musicVolumeKey, musicVolume);
        PlayerPrefs.Save();

        ApplyVolumes();
    }

    /// <summary>
    /// Called by an SFX volume Slider.
    /// Expected input range: 0 to 1.
    /// </summary>
    public void SetSfxVolume(float value)
    {
        sfxVolume = Mathf.Clamp01(value);

        PlayerPrefs.SetFloat(sfxVolumeKey, sfxVolume);
        PlayerPrefs.Save();

        ApplyVolumes();
    }

    /// <summary>
    /// Applies the current stored values to the persistent AudioSources.
    /// </summary>
    private void ApplyVolumes()
    {
        if (musicSource != null)
            musicSource.volume = musicVolume;

        if (sfxSource != null)
            sfxSource.volume = sfxVolume;
    }
}