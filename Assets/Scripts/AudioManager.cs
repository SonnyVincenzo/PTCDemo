using UnityEngine;

/// <summary>
/// Persistent music and sound-effect controller. Stores volume settings in PlayerPrefs and
/// maintains playback across scene changes. Place a single instance in the main menu; missing
/// AudioSources are created at runtime.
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
        // Enforce a single persistent instance across scenes.
        if (I != null && I != this)
        {
            Destroy(gameObject);
            return;
        }

        I = this;
        DontDestroyOnLoad(gameObject);

        EnsureAudioSources();

        // Load saved volume settings, falling back to Inspector defaults.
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
    /// Creates any missing AudioSources.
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
    /// Starts a looping track. Playback continues without restarting if the same track is
    /// already playing, unless forceRestart is set.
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
    /// Plays a non-spatial sound effect. The shared AudioSource already applies sfxVolume, so
    /// PlayOneShot uses unity gain to avoid applying volume twice.
    /// </summary>
    public void PlaySfx(AudioClip clip)
    {
        if (clip == null || sfxSource == null)
            return;

        sfxSource.PlayOneShot(clip, 1f);
    }

    /// <summary>
    /// Plays a sound through the shared non-spatial SFX AudioSource. The world position is
    /// retained in the interface for compatibility but does not affect playback.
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