using UnityEngine;

/// <summary>
/// Ends the level and displays the victory screen when the player enters the final exit
/// trigger. Unlike FloorTransition, it does not activate another floor.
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
        // Configure the Collider2D as a trigger during component setup.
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