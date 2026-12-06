using System.Collections.Generic;
using UnityEngine;

// One building (raid location) on the city map. GDD 5.2 / 5.3.
// Create via: Right click in Project > Create > DeadQuiet > Building Data
[CreateAssetMenu(menuName = "DeadQuiet/Building Data", fileName = "Building_New")]
public class BuildingData : ScriptableObject
{
    [Header("Identity")]
    public string id = "building";
    public string displayName = "Building";
    [Tooltip("Text shown on the map, e.g. Low / Medium / High")]
    public string difficulty = "Low";

    [Header("Map")]
    [Tooltip("Name of the district (must match a district in MapVisibilityData)")]
    public string district = "";
    [Tooltip("Icon position on the map, 0..1 (x from left, y from bottom)")]
    public Vector2 mapPosition = new Vector2(0.5f, 0.5f);
    [Tooltip("Building icon sprite shown on the city map")]
    public Sprite icon;
    [Tooltip("Icon position on its paper sheet, normalized 0..1 (x from left, y from bottom)")]
    public Vector2 sheetPosition = new Vector2(0.5f, 0.5f);
    [Range(0, 3), Tooltip("Danger rating in skulls (1-3). 0 = auto-detect from difficulty text.")]
    public int dangerLevel = 0;
    [Tooltip("Visibility level at which this building appears on the map")]
    public int unlockVisibilityLevel = 0;

    [Header("Trip")]
    [Tooltip("Fuel canisters spent on the trip")]
    public int fuelCost = 0;
    [Tooltip("Scene loaded when the raid starts (placeholder: one shared raid scene)")]
    public string raidSceneName = "Prototype";

    [Header("Raid")]
    [Tooltip("Picking this up and returning to the van alive completes the building. Empty = never completes (finale).")]
    public ItemData mainGoal;

    [Header("Intel (1-2 lines)")]
    [TextArea(1, 3)] public string intel = "";

    [Header("Bonus Roof Scouting (GDD 5.2)")]
    [Tooltip("Building IDs revealed early on the city map when the player uses this building's roof viewpoint and extracts alive")]
    public List<string> revealsBuildingIds = new List<string>();
}
