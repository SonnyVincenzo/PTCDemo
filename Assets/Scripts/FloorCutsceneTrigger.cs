using UnityEngine;

/// <summary>
/// Starts a dialogue cutscene when the player enters a trigger.
/// 
/// Good uses:
/// - boss intro when entering floor 4
/// - story interruption when entering a special room
/// - character dialogue before a fight
/// 
/// The cutscene can be set to play only once per run,
/// so it will not replay after the player dies and restarts the floor.
/// </summary>
public class FloorCutsceneTrigger : MonoBehaviour
{
    [Header("Cutscene Identity")]
    [Tooltip("Unique ID for this cutscene. Example: Floor4BossIntro")]
    [SerializeField] private string cutsceneId = "Floor4BossIntro";

    [Tooltip("If true, this cutscene only plays once during the current run.")]
    [SerializeField] private bool playOnlyOncePerRun = true;

    [Header("Cutscene To Play")]
    [Tooltip("The existing DialogueCutscene controller in your scene.")]
    [SerializeField] private DialogueCutscene dialogueCutscene;

    [Header("Trigger Rules")]
    [Tooltip("If true, the trigger disables itself after successfully starting the cutscene.")]
    [SerializeField] private bool disableAfterTriggering = true;

    bool hasTriggeredThisScene = false;

    void Reset()
    {
        // Automatically make this object's Collider2D a trigger.
        Collider2D col = GetComponent<Collider2D>();

        if (col != null)
            col.isTrigger = true;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        // Prevent double-triggering in the same scene load.
        if (hasTriggeredThisScene)
            return;

        // Only the player should activate this.
        PlayerController player = other.GetComponentInParent<PlayerController>();

        if (player == null)
            return;

        if (dialogueCutscene == null)
        {
            Debug.LogWarning("FloorCutsceneTrigger: No DialogueCutscene assigned.");
            return;
        }

        // If this cutscene already played during this run,
        // do not play it again after death/restart.
        if (playOnlyOncePerRun && RunCutsceneState.HasPlayedCutscene(cutsceneId))
        {
            if (disableAfterTriggering)
                gameObject.SetActive(false);

            return;
        }

        hasTriggeredThisScene = true;

        if (playOnlyOncePerRun)
            RunCutsceneState.MarkCutscenePlayed(cutsceneId);

        dialogueCutscene.BeginCutscene();

        if (disableAfterTriggering)
            gameObject.SetActive(false);
    }
}