using System.Collections;
using UnityEngine;

/// <summary>
/// Starts the gameplay music for the level.
///
/// Put this on a GameObject in your gameplay scene.
/// Assign your song AudioClip in the Inspector.
///
/// This should NOT be placed in the MainMenu scene.
/// </summary>
public class GameplayMusicStarter : MonoBehaviour
{
    [Header("Music")]
    [Tooltip("The song that plays during gameplay.")]
    [SerializeField] private AudioClip gameplayMusic;

    [Tooltip("If true, the music waits until the intro dialogue/cutscene is finished.")]
    [SerializeField] private bool waitUntilCutsceneEnds = true;

    [Tooltip("If true, the song restarts from the beginning when this scene loads.")]
    [SerializeField] private bool forceRestartMusic = false;

    private IEnumerator Start()
    {
        // Wait one frame so DialogueCutscene.Start() has time to begin the intro cutscene.
        yield return null;

        if (waitUntilCutsceneEnds)
        {
            while (DialogueCutscene.IsAnyCutscenePlaying)
            {
                yield return null;
            }
        }

        if (AudioManager.I != null)
        {
            AudioManager.I.PlayMusic(gameplayMusic, forceRestartMusic);
        }
        else
        {
            Debug.LogWarning("GameplayMusicStarter: No AudioManager found in the scene.");
        }
    }
}