using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Temporary debug script for checking what a Tilemap is ACTUALLY using
/// for a specific painted tile at runtime.
///
/// Attach this to the Tilemap GameObject that has the Tilemap Collider 2D,
/// for example Walls_F01 or PropsCollision_F01.
///
/// In Play Mode, click a tile in the Scene/Game view.
/// The Console will print:
/// - the painted Tile asset name
/// - the Tilemap's runtime collider type for that cell
/// - the sprite used by that painted tile
/// - how many physics shapes that sprite has
/// - the points of those physics shapes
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

    // Reused list so we do not create garbage every time we inspect a sprite physics shape.
    private readonly List<Vector2> physicsShapePoints = new List<Vector2>();

    private void Reset()
    {
        // Auto-fill the Tilemap reference when you add the component.
        tilemap = GetComponent<Tilemap>();
    }

    private void Awake()
    {
        // Safety fallback in case you forgot to drag the Tilemap into the field.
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

        // Tilemaps are 2D, so we do not care about the mouse Z position.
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

        // This is the IMPORTANT part:
        // This tells us what collider type the Tilemap actually sees for this painted cell.
        Tile.ColliderType runtimeColliderType = tilemap.GetColliderType(cellPosition);

        // This tells us what sprite the Tilemap is actually using for this painted cell.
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

        // Print all physics shape points so we can see whether it is a rectangle or a real custom shape.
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