using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Put this script on your window Tilemap GameObject,
/// for example "Windows_F01".
///
/// This script lets bullets visually crack window tiles by replacing
/// the normal window tile with a cracked window tile.
///
/// Important:
/// This does NOT decide whether bullets pass through windows.
/// Bullet blocking is still controlled by your bullet hit masks/layers.
/// </summary>
public class CrackableWindowTilemap : MonoBehaviour
{
    [Header("Tilemap Reference")]

    [Tooltip("The Tilemap containing the window tiles. If left empty, this script tries to find one on the same GameObject.")]
    [SerializeField] private Tilemap tilemap;

    [Header("Window Tiles")]

    [Tooltip("The normal uncracked window tile currently painted on the Tilemap.")]
    [SerializeField] private TileBase normalWindowTile;

    [Tooltip("The cracked window tile that should replace the normal tile when shot.")]
    [SerializeField] private TileBase crackedWindowTile;

    [Header("Hit Detection")]

    [Tooltip("Small offset used because bullet hit points can land exactly between tile cells.")]
    [SerializeField] private float sampleDistance = 0.05f;

    private void Awake()
    {
        // Auto-fill the Tilemap reference if the script is placed
        // directly on the same GameObject as the Tilemap.
        if (tilemap == null)
        {
            tilemap = GetComponent<Tilemap>();
        }
    }

    /// <summary>
    /// Tries to crack the window tile at the bullet impact position.
    /// </summary>
    /// <param name="worldHitPoint">
    /// The world position where the bullet hit.
    /// </param>
    /// <param name="bulletDirection">
    /// The direction the bullet was travelling.
    /// Used to sample slightly inside the tile.
    /// </param>
    /// <returns>
    /// True if a tile was cracked. False if no valid normal window tile was found.
    /// </returns>
    public bool TryCrackAtWorldPoint(Vector2 worldHitPoint, Vector2 bulletDirection)
    {
        if (tilemap == null)
        {
            Debug.LogWarning("CrackableWindowTilemap is missing a Tilemap reference.", this);
            return false;
        }

        if (normalWindowTile == null)
        {
            Debug.LogWarning("CrackableWindowTilemap is missing the normal window tile.", this);
            return false;
        }

        if (crackedWindowTile == null)
        {
            Debug.LogWarning("CrackableWindowTilemap is missing the cracked window tile.", this);
            return false;
        }

        Vector2 direction = bulletDirection.sqrMagnitude > 0.001f
            ? bulletDirection.normalized
            : Vector2.zero;

        Vector3Int cell = FindBestHitCell(worldHitPoint, direction);

        if (!tilemap.HasTile(cell))
        {
            return false;
        }

        TileBase currentTile = tilemap.GetTile(cell);

        // Only replace the normal window tile.
        // This prevents random nearby tiles from being changed.
        if (currentTile != normalWindowTile)
        {
            return false;
        }

        tilemap.SetTile(cell, crackedWindowTile);
        tilemap.RefreshTile(cell);

        return true;
    }

    /// <summary>
    /// Finds the tile cell most likely hit by the bullet.
    /// Bullet collision points often land right on tile borders,
    /// so we test a few nearby positions.
    /// </summary>
    private Vector3Int FindBestHitCell(Vector2 worldHitPoint, Vector2 bulletDirection)
    {
        Vector2[] samplePoints =
        {
            worldHitPoint + bulletDirection * sampleDistance,
            worldHitPoint,
            worldHitPoint - bulletDirection * sampleDistance
        };

        foreach (Vector2 samplePoint in samplePoints)
        {
            Vector3Int cell = tilemap.WorldToCell(samplePoint);

            if (tilemap.HasTile(cell))
            {
                return cell;
            }
        }

        return tilemap.WorldToCell(worldHitPoint);
    }
}