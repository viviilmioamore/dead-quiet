using System;
using System.Collections.Generic;
using UnityEngine;

// Walkable van interior settings: zone sizes, placeholder props, lamp light, colors, interaction.
// Create via: Right click in Project > Create > DeadQuiet > Van Interior Config
[CreateAssetMenu(menuName = "DeadQuiet/Van Interior Config", fileName = "VanInteriorConfig")]
public class VanInteriorConfig : ScriptableObject
{
    public enum PropKind { Plain, Storage, Exit, RepairStand, RepairBoard, DriverSeat }

    [Serializable]
    public class ZoneDef
    {
        public string name;
        public float width;
        public Color floorColor;
    }

    [Serializable]
    public class PropDef
    {
        public string label;
        public int zone;               // index into zones
        public Vector2 position;       // relative to the zone center (Exit: only X is used, it sits in the bottom wall)
        public Vector2 size;
        public Color color;
        public PropKind kind;
    }

    [Serializable]
    public class LampDef
    {
        public int zone;
        public Vector2 position;       // relative to the zone center
    }

    [Header("Layout (units)")]
    public float vanHeight = 9f;
    public float wallThickness = 0.5f;
    public float partitionThickness = 0.3f;
    public float doorwayHeight = 3f;       // opening in the walls between zones
    public float doorwayCenterY = -1.5f;

    public List<ZoneDef> zones = new List<ZoneDef>
    {
        new ZoneDef { name = "Cabin",           width = 6f,  floorColor = new Color(0.30f, 0.26f, 0.22f) },
        new ZoneDef { name = "Workshop", width = 12f, floorColor = new Color(0.34f, 0.29f, 0.24f) },
        new ZoneDef { name = "Cargo Bay",      width = 14f, floorColor = new Color(0.28f, 0.25f, 0.22f) },
    };

    public List<PropDef> props = new List<PropDef>
    {
        // Cabin
        new PropDef { label = "Driver Seat (Map)", zone = 0, position = new Vector2(-0.5f, 0.8f),  size = new Vector2(1.8f, 1.8f), color = new Color(0.30f, 0.34f, 0.40f), kind = PropKind.DriverSeat },
        // Workshop
        new PropDef { label = "Repair Stand",      zone = 1, position = new Vector2(-2.6f, 2.6f),  size = new Vector2(3.4f, 2.2f), color = new Color(0.45f, 0.33f, 0.20f) },
        new PropDef { label = "Workbench",            zone = 1, position = new Vector2(3.4f, 3.5f),   size = new Vector2(3.6f, 1.2f), color = new Color(0.50f, 0.38f, 0.22f) },
        new PropDef { label = "Bunk & Stove",     zone = 1, position = new Vector2(-4.1f, -2.6f), size = new Vector2(2.2f, 3.6f), color = new Color(0.38f, 0.30f, 0.28f) },
        new PropDef { label = "Repair Board",      zone = 1, position = new Vector2(1.0f, 4.15f),  size = new Vector2(2.2f, 0.4f), color = new Color(0.55f, 0.50f, 0.36f) },
        // Cargo / storage
        new PropDef { label = "Storage Racks",           zone = 2, position = new Vector2(-3.5f, 3.6f),  size = new Vector2(5.5f, 1.3f), color = new Color(0.42f, 0.34f, 0.24f), kind = PropKind.Storage },
        new PropDef { label = "Safe Chest",        zone = 2, position = new Vector2(3.2f, 3.5f),   size = new Vector2(1.6f, 1.6f), color = new Color(0.25f, 0.30f, 0.28f) },
        new PropDef { label = "Weapon Rack",   zone = 2, position = new Vector2(6.2f, 0.5f),   size = new Vector2(0.9f, 3.0f), color = new Color(0.30f, 0.27f, 0.25f) },
        new PropDef { label = "Fuel Canisters",           zone = 2, position = new Vector2(5.4f, -3.4f),  size = new Vector2(2.0f, 1.2f), color = new Color(0.55f, 0.20f, 0.14f) },
        // Exit (back door in the bottom wall)
        new PropDef { label = "Rear Door",       zone = 2, position = new Vector2(-3.0f, 0f),    size = new Vector2(2.6f, 0.5f), color = new Color(0.50f, 0.36f, 0.16f), kind = PropKind.Exit },
    };

    public List<LampDef> lamps = new List<LampDef>
    {
        new LampDef { zone = 0, position = new Vector2(0f, 0f) },
        new LampDef { zone = 1, position = new Vector2(-3f, 0f) },
        new LampDef { zone = 1, position = new Vector2(3f, 0f) },
        new LampDef { zone = 2, position = new Vector2(-3.5f, 0f) },
        new LampDef { zone = 2, position = new Vector2(3.5f, 0f) },
    };

    [Header("Dashboard gauge (cabin)")]
    public int dashboardZone = 0;
    public Vector2 dashboardPosition = new Vector2(0f, 4.1f);   // relative to the zone center

    [Header("Player")]
    public int spawnZone = 2;
    public Vector2 spawnPosition = new Vector2(-3f, -2.2f);
    public float playerRadius = 0.35f;
    public float cameraSize = 6.5f;
    public float cameraMinZoom = 4f;
    public float cameraMaxZoom = 14f;

    [Header("Lamp light (warm amber, 2D)")]
    public Color lampColor = new Color(1f, 0.62f, 0.22f, 1f);
    public float lampIntensity = 1.35f;
    public float lampOuterRadius = 7.5f;
    public float lampInnerRadius = 0.6f;
    [Range(0f, 1f)] public float lampFalloff = 0.55f;
    [Range(0f, 0.5f)] public float lampFlicker = 0.08f;
    public float lampFlickerSpeed = 1.5f;
    public float lampFixtureSize = 0.35f;

    [Header("Ambient light")]
    public Color ambientColor = new Color(0.55f, 0.38f, 0.26f, 1f);
    public float ambientIntensity = 0.32f;
    public Color cameraBackground = new Color(0.03f, 0.025f, 0.02f, 1f);

    [Header("Overhead light (after Car Battery installed)")]
    public int electricsSystemIndex = 0;
    [Range(0.05f, 1f)] public float unpoweredLampMultiplier = 0.35f;
    public Color poweredLampColor = new Color(1f, 0.88f, 0.65f, 1f);
    public float poweredLampIntensity = 1.85f;
    public float poweredAmbientIntensity = 0.52f;

    [Header("Repair stand install feedback")]
    public Color installedBatteryColor = new Color(0.24f, 0.50f, 0.92f, 1f);
    public Vector2 installedBatteryOffset = new Vector2(-0.85f, 0.35f);
    public Vector2 installedBatterySize = new Vector2(0.75f, 0.52f);
    public int engineSystemIndex = 1;
    public Color installedEngineColor = new Color(0.55f, 0.58f, 0.64f, 1f);
    public Color installedTurboColor = new Color(0.85f, 0.42f, 0.16f, 1f);
    public Vector2 installedEngineOffset = new Vector2(0.75f, 0.25f);
    public Vector2 installedEngineSize = new Vector2(1.05f, 0.72f);
    public float engineIdleVibrationAmplitude = 0.025f;
    public float engineIdleVibrationSpeed = 28f;
    public Color engineRunningLightColor = new Color(1f, 0.68f, 0.20f, 1f);
    [Header("Body & Armor visual upgrade (after Steel Plates & Welder installed)")]
    public int armorSystemIndex = 2;
    public Vector2 installedArmorOffset = new Vector2(0f, -0.45f);
    public Vector2 installedArmorSize = new Vector2(1.1f, 0.75f);
    public Color armorPlateTint = new Color(0.78f, 0.82f, 0.86f, 1f);
    public float weldingDuration = 0.85f;
    public int weldingBurstCount = 4;
    public Sprite windowGrateSprite;
    public Sprite armorPlateSprite;
    public Sprite weldingKitSprite;
    [Header("Suspension visual upgrade (after Spiked Tires & Highway Keycard installed)")]
    public int suspensionSystemIndex = 3;
    public Vector2 installedWheelsOffset = new Vector2(0f, 0.45f);
    public Sprite spikedWheelSprite;
    public Color sparkColor = new Color(1f, 0.82f, 0.22f, 1f);
    public int sparkCount = 20;
    public float sparkSpeed = 3.5f;
    public float sparkLifetime = 0.45f;
    public float installSoundDuration = 0.28f;
    public float installSoundFrequency = 480f;
    [Range(0f, 1f)] public float installSoundVolume = 0.45f;

    [Header("Walls (worn metal and tin)")]
    public Color wallMetalColor = new Color(0.30f, 0.28f, 0.27f);
    public Color partitionColor = new Color(0.34f, 0.31f, 0.28f);
    public List<Color> tinColors = new List<Color>
    {
        new Color(0.52f, 0.49f, 0.43f),
        new Color(0.46f, 0.42f, 0.37f),
        new Color(0.40f, 0.30f, 0.22f),
    };
    public Color seamColor = new Color(0.12f, 0.10f, 0.09f);
    public float tinPanelWidth = 1.9f;

    [Header("Floor decor (rust, oil)")]
    public int decorSeed = 7;
    public int rustPatchCount = 28;
    public int oilPuddleCount = 5;
    public Color rustColor = new Color(0.50f, 0.25f, 0.12f, 0.55f);
    public Color oilColor = new Color(0.04f, 0.04f, 0.05f, 0.75f);
    public float floorSeamSpacing = 2f;

    [Header("Interaction")]
    public float interactRange = 1.3f;
    public Color highlightColor = new Color(1f, 0.78f, 0.30f, 0.55f);
    public float highlightPadding = 0.25f;
    public Color iconBackgroundColor = new Color(1f, 0.78f, 0.30f, 1f);
    public Color iconTextColor = new Color(0.08f, 0.06f, 0.04f, 1f);
    public float iconSize = 0.6f;
    public float iconOffset = 0.55f;

    [Header("Sprites (placeholders)")]
    public Sprite squareSprite;
    public Sprite circleSprite;

    [Header("Sorting orders")]
    public int floorOrder = 0;
    public int decorOrder = 1;
    public int wallOrder = 3;
    public int propOrder = 4;
    public int iconOrder = 30;
}
