using UnityEngine;

/// <summary>
/// Marks a specific place where the player can appear when entering a floor.
/// 
/// A floor can have many spawn points:
/// - one for the level start
/// - one near stairs coming from Floor 2
/// - one near an elevator
/// - one near a locked shortcut
/// 
/// The FloorManager finds the correct spawn point by matching the spawnId.
/// </summary>
public class FloorSpawnPoint : MonoBehaviour
{
    [Header("Spawn ID")]
    [SerializeField] private string spawnId = "Default";

    /// <summary>
    /// Public read-only access to this spawn point's ID.
    /// Other scripts can read this, but only the Inspector changes it.
    /// </summary>
    public string SpawnId => spawnId;

    void OnDrawGizmos()
    {
        // Draws a small marker in the Scene view so spawn points are easier to see.
        // This does not appear in the actual game.
        Gizmos.DrawWireSphere(transform.position, 0.25f);
    }
}