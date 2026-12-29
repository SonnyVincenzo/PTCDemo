using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Runtime Tilemap diagnostic. Reports the selected cell's tile asset, collider type, sprite
/// and physics-shape vertices when clicked in Play Mode.
/// </summary>
public class TilemapColliderTruthProbe : MonoBehaviour
{
    [Header("References")]

    [Tooltip("The Tilemap we want to inspect. If left empty, the script tries to use the Tilemap on this GameObject.")]
    [SerializeField] private Tilemap tilemap;

    [Tooltip("Camera used to convert mouse position into world position. If left empty, Camera.main is used.")]
    [SerializeField] private Camera cameraToUse;

    [Header("Input")]

    [Tooltip("Click in Play Mode to inspect the tile under the mouse.")]
    [SerializeField] private bool inspectOnLeftClick = true;

    // Reuse the vertex buffer to reduce allocations during physics-shape inspection.
    private readonly List<Vector2> physicsShapePoints = new List<Vector2>();

    private void Reset()
    {
        // Resolve the Tilemap reference during component setup.
        tilemap = GetComponent<Tilemap>();
    }

    private void Awake()
    {
        // Resolve the Tilemap reference if unassigned.
        if (tilemap == null)
        {
            tilemap = GetComponent<Tilemap>();
        }

        // Use the main camera if no camera was manually assigned.
        if (cameraToUse == null)
        {
            cameraToUse = Camera.main;
        }
    }

    private void Update()
    {
        if (!inspectOnLeftClick)
        {
            return;
        }

        if (!Input.GetMouseButtonDown(0))
        {
            return;
        }

        InspectTileUnderMouse();
    }

    /// <summary>
    /// Converts the mouse position to a Tilemap cell and prints information
    /// about the tile painted there.
    /// </summary>
    private void InspectTileUnderMouse()
    {
        if (tilemap == null)
        {
            Debug.LogError("TilemapColliderTruthProbe: No Tilemap assigned.");
            return;
        }

        if (cameraToUse == null)
        {
            Debug.LogError("TilemapColliderTruthProbe: No Camera assigned and no Camera.main found.");
            return;
        }

        // Convert mouse screen position to world position.
        Vector3 mouseWorldPosition = cameraToUse.ScreenToWorldPoint(Input.mousePosition);

        // Project the position onto the 2D plane.
        mouseWorldPosition.z = 0f;

        // Convert the world position into a Tilemap cell position.
        Vector3Int cellPosition = tilemap.WorldToCell(mouseWorldPosition);

        // Get the tile asset painted in this cell.
        TileBase paintedTile = tilemap.GetTile(cellPosition);

        if (paintedTile == null)
        {
            Debug.Log($"Clicked cell {cellPosition}, but there is no tile painted there.");
            return;
        }

        // Read the runtime collider type for the selected cell.
        Tile.ColliderType runtimeColliderType = tilemap.GetColliderType(cellPosition);

        // Read the sprite assigned to the selected cell.
        Sprite runtimeSprite = tilemap.GetSprite(cellPosition);

        Debug.Log(
            $"Clicked cell: {cellPosition}\n" +
            $"Painted Tile asset: {paintedTile.name}\n" +
            $"Runtime Collider Type: {runtimeColliderType}\n" +
            $"Runtime Sprite: {(runtimeSprite != null ? runtimeSprite.name : "NULL")}"
        );

        if (runtimeSprite == null)
        {
            Debug.LogWarning("This painted tile has no runtime sprite. A Sprite collider cannot work without a sprite.");
            return;
        }

        // Check the sprite's physics shape.
        int physicsShapeCount = runtimeSprite.GetPhysicsShapeCount();

        Debug.Log($"Sprite '{runtimeSprite.name}' physics shape count: {physicsShapeCount}");

        if (physicsShapeCount <= 0)
        {
            Debug.LogWarning(
                "This sprite has ZERO physics shapes. " +
                "If the Tile collider type is Sprite, Unity may fall back to a box/grid-like shape."
            );

            return;
        }

        // Log all physics-shape vertices for geometry inspection.
        for (int shapeIndex = 0; shapeIndex < physicsShapeCount; shapeIndex++)
        {
            physicsShapePoints.Clear();
            runtimeSprite.GetPhysicsShape(shapeIndex, physicsShapePoints);

            string pointLog = "";

            for (int pointIndex = 0; pointIndex < physicsShapePoints.Count; pointIndex++)
            {
                pointLog += physicsShapePoints[pointIndex].ToString("F3");

                if (pointIndex < physicsShapePoints.Count - 1)
                {
                    pointLog += ", ";
                }
            }

            Debug.Log(
                $"Physics Shape {shapeIndex} has {physicsShapePoints.Count} points:\n" +
                pointLog
            );
        }
    }
}