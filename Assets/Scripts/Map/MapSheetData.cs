using UnityEngine;

// Paper district sheet on the city map table (levels 0-4, sheets A-E).
// Create via: Right click in Project > Create > DeadQuiet > Map Sheet Data
[CreateAssetMenu(menuName = "DeadQuiet/Map Sheet Data", fileName = "MapSheet_New")]
public class MapSheetData : ScriptableObject
{
    [Header("Identity")]
    public string sheetId = "A";
    public string title = "District";

    [Header("Visual")]
    public Sprite sprite;
    [Tooltip("Visibility level required to reveal this paper sheet (0-4)")]
    public int visibilityLevel = 0;

    [Header("Table Layout (normalized 0..1 inside the map table area)")]
    public Vector2 position = new Vector2(0.5f, 0.5f);
    [Tooltip("Normalized bounding box (width, height) inside the map table area")]
    public Vector2 size = new Vector2(0.45f, 0.34f);
    [Range(-3f, 3f), Tooltip("Slight natural paper angle on the table (±3 degrees)")]
    public float rotationDegrees = 0f;
    [Range(0.5f, 1.5f)]
    public float scale = 1f;
    [Tooltip("Layer sorting order on the table (higher renders on top)")]
    public int sortingOrder = 0;
}
