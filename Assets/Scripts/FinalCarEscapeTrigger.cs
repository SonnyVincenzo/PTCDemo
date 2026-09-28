using UnityEngine;

/// <summary>
/// Put this script on the final car / exit trigger.
/// 
/// This is NOT a normal FloorTransition.
/// It ends the level/game and opens the final victory screen.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class FinalCarEscapeTrigger : MonoBehaviour
{
    [Header("Rules")]
    [Tooltip("If true, the player must kill all enemies on the current floor before leaving.")]
    [SerializeField] private bool requireCurrentFloorCleared = true;

    [Tooltip("Printed in the console if the player tries to escape before clearing the floor.")]
    [SerializeField] private string blockedMessage = "Clear the floor first.";

    [Header("Progress Arrow")]
    [Tooltip("If true, the floor-cleared arrow is allowed to point to this final exit.")]
    [SerializeField] private bool isProgressExit = true;

    /// <summary>
    /// Public read-only access for the floor-clear arrow system.
    /// </summary>
    public bool IsProgressExit => isProgressExit;

    // Prevents the ending from triggering multiple times.
    private bool hasTriggered;

    void Reset()
    {
        // When you add this script, Unity will automatically turn the collider into a trigger.
        Collider2D col = GetComponent<Collider2D>();

        if (col != null)
            col.isTrigger = true;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (hasTriggered)
            return;

        // Only the player should activate the ending.
        PlayerController player = other.GetComponentInParent<PlayerController>();

        if (player == null)
            return;

        // Optional rule: do not allow the player to escape while enemies are alive.
        if (requireCurrentFloorCleared && GameManager.I != null && !GameManager.I.CurrentFloorCleared)
        {
            Debug.Log(blockedMessage);
            return;
        }

        hasTriggered = true;

        // Stop player movement/attacking immediately before opening the ending UI.
        player.ForceStopForCutscene();

        if (GameManager.I != null)
        {
            GameManager.I.OnGameCompleted();
        }
        else
        {
            Debug.LogWarning("FinalCarEscapeTrigger: No GameManager found in the scene.");
        }
    }
}