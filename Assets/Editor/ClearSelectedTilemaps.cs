using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Editor-only utility for clearing painted tiles from Tilemaps.
/// 
/// This does not delete GameObjects.
/// This does not remove components.
/// This only removes the placed tiles inside the Tilemap.
/// </summary>
public static class ClearSelectedTilemaps
{
    [MenuItem("Tools/Tilemaps/Clear Tilemaps In Selected Objects")]
    private static void ClearTilemapsInSelectedObjects()
    {
        int clearedCount = 0;

        foreach (GameObject selectedObject in Selection.gameObjects)
        {
            if (selectedObject == null)
                continue;

            // Find every Tilemap under the selected object.
            // This works if you select Floor_01, Grid_Floor_01, or individual tilemaps.
            Tilemap[] tilemaps = selectedObject.GetComponentsInChildren<Tilemap>(true);

            foreach (Tilemap tilemap in tilemaps)
            {
                if (tilemap == null)
                    continue;

                // Lets you undo with Ctrl+Z.
                Undo.RegisterCompleteObjectUndo(tilemap, "Clear Tilemap");

                // Removes all painted tiles.
                tilemap.ClearAllTiles();

                // Makes sure Unity saves the cleared tilemap.
                EditorUtility.SetDirty(tilemap);

                clearedCount++;
            }
        }

        Debug.Log($"Cleared {clearedCount} tilemap(s).");
    }
}