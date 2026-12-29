using UnityEngine;

/// <summary>
/// Defines a player spawn location on a floor. FloorManager resolves the destination by
/// matching spawnId.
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