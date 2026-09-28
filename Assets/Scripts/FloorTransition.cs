using UnityEngine;

/// <summary>
/// Put this script on an invisible trigger collider.
/// 
/// It sends the player to a specific floor and a specific spawn point.
/// 
/// Example:
/// Stairs on Floor 1:
/// - Target Floor Index: 1
/// - Target Spawn ID: FromFloor01
/// 
/// Stairs on Floor 2 going back down:
/// - Target Floor Index: 0
/// - Target Spawn ID: FromFloor02
/// </summary>
public class FloorTransition : MonoBehaviour
{
    [Header("Target Floor")]
    [SerializeField] private int targetFloorIndex = 1;

    [Tooltip("The spawn ID on the target floor where the player should appear.")]
    [SerializeField] private string targetSpawnId = "Default";

    [Header("Rules")]
    [SerializeField] private bool requireCurrentFloorCleared = true;

    [Header("Progress Arrow")]
    [Tooltip("If true, the floor-cleared arrow is allowed to point to this transition.")]
    [SerializeField] private bool isProgressExit = true;

    [Header("Debug")]
    [SerializeField] private string blockedMessage = "Clear the floor first.";

    /// <summary>
    /// Public read-only access for the floor-clear arrow system.
    /// </summary>
    public bool IsProgressExit => isProgressExit;

    void Reset()
    {
        // Automatically make the collider a trigger when this script is added.
        Collider2D col = GetComponent<Collider2D>();

        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        // Only the player should activate floor transitions.
        PlayerController player = other.GetComponentInParent<PlayerController>();

        if (player == null)
            return;

        if (FloorManager.I == null)
        {
            Debug.LogWarning("FloorTransition: No FloorManager found in the scene.");
            return;
        }

        // Optional rule: prevent leaving until the current floor is cleared.
        if (requireCurrentFloorCleared && GameManager.I != null && !GameManager.I.CurrentFloorCleared)
        {
            Debug.Log(blockedMessage);
            return;
        }

        // Move to the target floor and appear at the target spawn point.
        FloorManager.I.EnterFloor(targetFloorIndex, targetSpawnId);
    }
}