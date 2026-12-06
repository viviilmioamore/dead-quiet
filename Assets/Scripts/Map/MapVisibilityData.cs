using System;
using System.Collections.Generic;
using UnityEngine;

// City map settings (GDD 5.2): visibility level table, districts (fog areas), rules, fuel item and UI look.
// Create via: Right click in Project > Create > DeadQuiet > Map Visibility Data
[CreateAssetMenu(menuName = "DeadQuiet/Map Visibility Data", fileName = "MapVisibilityData")]
public class MapVisibilityData : ScriptableObject
{
    [Serializable]
    public class LevelDef
    {
        public string label = "Level";
        [Tooltip("Buildings completed needed to reach this level (ignored for the final level)")]
        public int minVisited;
        [Tooltip("Final level: needs 100% van, all key parts and enough canisters")]
        public bool requiresFullVan;
        [Tooltip("Buildings that become visible at this level (added to the previous levels)")]
        public List<BuildingData> newBuildings = new List<BuildingData>();
    }

    [Serializable]
    public class DistrictDef
    {
        public string name = "District";
        [Tooltip("Area on the map, 0..1 (x, y from bottom-left; width, height)")]
        public Rect area = new Rect(0f, 0f, 0.5f, 0.5f);
        [Tooltip("Fog disappears from this district at this visibility level")]
        public int revealLevel;
    }

    [Header("Levels 0-4 (GDD 5.2 table)")]
    public List<LevelDef> levels = new List<LevelDef>();

    [Header("Map content")]
    public List<BuildingData> buildings = new List<BuildingData>();
    public List<DistrictDef> districts = new List<DistrictDef>();
    [Tooltip("Where the van is parked (0..1); the nearest building can be reached on foot for free")]
    public Vector2 vanMapPosition = new Vector2(0.24f, 0.12f);
    public List<float> streetX = new List<float> { 0.2f, 0.45f, 0.7f, 0.9f };
    public List<float> streetY = new List<float> { 0.25f, 0.5f, 0.8f };

    [Header("Rules")]
    [Tooltip("Max level while the final level conditions are not met")]
    public int maxLevelWithoutFinal = 2;
    [Tooltip("Index of the Electrics system in VanSystemData")]
    public int electricsSystemIndex = 0;
    public int electricsBonusLevels = 1;
    public float finalRequiredPercent = 100f;
    public int finalRequiredCanisters = 1;
    [Tooltip("Highway keycard required in inventory or stash to unlock the final checkpoint")]
    public ItemData finalRequiredKeycard;
    [Tooltip("The back door works only after a building was chosen on the map")]
    public bool requireSelectionToExit = true;

    [Header("Fuel")]
    public ItemData fuelItem;
    [Tooltip("Canisters put into the stash once per play session so the map can be tested")]
    public int startingCanisters = 2;

    [Header("Engine Upgrade (fuel discount)")]
    [Tooltip("Index of the Engine system in VanSystemData")]
    public int engineSystemIndex = 1;
    [Range(0f, 0.9f), Tooltip("Fuel cost discount fraction for distant buildings after Engine key part is installed (e.g. 0.5 = 50% off)")]
    public float engineFuelDiscount = 0.5f;
    [Tooltip("Minimum base fuel cost to count as a distant building eligible for discount")]
    public int engineDiscountMinCost = 2;

    [Header("Animation")]
    public float fogRevealDelay = 0.4f;
    public float fogRevealSeconds = 2.5f;
    public float noiseInterval = 0.07f;

    [Header("UI sizes (reference 1920x1080)")]
    public int headerFontSize = 36;
    public int bodyFontSize = 26;
    public int smallFontSize = 20;
    public float headerHeight = 70f;
    public float statusHeight = 52f;
    public float iconSize = 64f;
    [Range(0.3f, 0.8f)] public float mapWidthShare = 0.64f;
    [Range(0f, 1f)] public float fogAlpha = 0.86f;

    [Header("UI colors")]
    public Color dimColor = new Color(0f, 0f, 0f, 0.78f);
    public Color panelColor = new Color(0.10f, 0.08f, 0.07f, 0.97f);
    public Color paperColor = new Color(0.82f, 0.74f, 0.58f, 1f);
    public Color paperEdgeColor = new Color(0.35f, 0.27f, 0.18f, 1f);
    public Color inkColor = new Color(0.20f, 0.14f, 0.09f, 1f);
    public Color streetColor = new Color(0.45f, 0.37f, 0.27f, 0.7f);
    public Color fogTint = new Color(0.58f, 0.60f, 0.62f, 1f);
    public Color iconColor = new Color(0.75f, 0.22f, 0.15f, 1f);
    public Color iconVisitedColor = new Color(0.30f, 0.55f, 0.25f, 1f);
    public Color iconSelectedColor = new Color(0.12f, 0.12f, 0.12f, 1f);
    public Color textColor = new Color(0.92f, 0.85f, 0.72f, 1f);
    public Color dimTextColor = new Color(0.62f, 0.55f, 0.46f, 1f);
    public Color accentColor = new Color(1f, 0.70f, 0.25f, 1f);
    public Color warnColor = new Color(0.95f, 0.45f, 0.30f, 1f);
    public Color buttonDisabledColor = new Color(0.35f, 0.30f, 0.26f, 1f);

    // ---------- helpers ----------

    /// <summary>Index of the final level (requiresFullVan), or -1 if there is none.</summary>
    public int FinalLevelIndex
    {
        get
        {
            for (int i = levels.Count - 1; i >= 0; i--) if (levels[i].requiresFullVan) return i;
            return -1;
        }
    }

    /// <summary>True if the building is shown on the map at the given visibility level.</summary>
    public bool IsVisibleAt(BuildingData b, int level)
    {
        if (b == null) return false;
        bool listed = false;
        for (int i = 0; i < levels.Count; i++)
        {
            if (!levels[i].newBuildings.Contains(b)) continue;
            listed = true;
            if (i <= level) return true;
        }
        return !listed && b.unlockVisibilityLevel <= level;
    }

    public DistrictDef FindDistrict(string districtName)
    {
        foreach (var d in districts) if (d.name == districtName) return d;
        return null;
    }
}
