using System.Collections.Generic;
using UnityEngine;

// Visual configuration for the paper-sheets-on-table city map screen.
// All tunable positions, angles, timings, colors, and sprite references live here.
// Create via: Right click in Project > Create > DeadQuiet > Map Visual Config
[CreateAssetMenu(menuName = "DeadQuiet/Map Visual Config", fileName = "MapVisualConfig")]
public class MapVisualConfig : ScriptableObject
{
    [Header("Board & Sheets")]
    public Sprite boardSprite;
    public List<MapSheetData> sheets = new List<MapSheetData>();

    [Header("Icons & Markers")]
    public Sprite defaultBuildingIcon;
    public Sprite vanMarkerSprite;
    public Sprite questionMarkSprite;
    public Sprite pinRedSprite;
    public Sprite pinYellowSprite;
    public Sprite pinBlueSprite;
    public Sprite stampDoneSprite;
    public Sprite lockSprite;
    public Sprite skull1Sprite;
    public Sprite skull2Sprite;
    public Sprite skull3Sprite;
    public Sprite fuelIconSprite;
    public Sprite markCircleSprite;
    public Sprite tapeStripSprite;

    [Header("UI Frames & Plates")]
    public Sprite cardBackgroundSprite;
    public Sprite buttonPlateSprite;
    public Sprite closeButtonSprite;
    public Sprite gaugeFrameSprite;
    public Sprite topBarPlateSprite;

    [Header("Layout (1920x1080 reference)")]
    [Range(0.20f, 0.36f), Tooltip("Right column share reserved for the selected building card (~28%)")]
    public float rightColumnWidthShare = 0.28f;
    public float topBarHeight = 88f;
    public float boardPadding = 18f;
    [Tooltip("Van marker normalized position (0..1) on Sheet A (level 0)")]
    public Vector2 vanSheetPosition = new Vector2(0.27f, 0.32f);
    [Tooltip("Minimum 64 px at 1080p")]
    public float buildingIconSize = 74f;
    public float vanIconSize = 68f;
    public float pinSize = 56f;
    public float skullHeight = 26f;
    public float stampSize = 46f;
    public float lockSize = 48f;
    public float fuelCardIconSize = 36f;

    [Header("Hover & Selection")]
    public float hoverScale = 1.1f;
    public float hoverSmoothSpeed = 14f;
    public float availablePulseSpeed = 2.4f;
    public float availablePulseAmplitude = 0.045f;
    public Color hoverHighlightTint = new Color(1f, 0.96f, 0.84f, 1f);
    public Color visitedIconTint = new Color(0.62f, 0.60f, 0.56f, 0.86f);
    public Color lockedIconTint = new Color(0.55f, 0.55f, 0.55f, 0.90f);

    [Header("Unrevealed Sheet Silhouette")]
    public Color lockedSheetColor = new Color(0.08f, 0.07f, 0.06f, 0.62f);
    public Color lockedQuestionColor = new Color(0.92f, 0.85f, 0.68f, 0.88f);
    public float lockedPulseSpeed = 2.0f;
    [Range(0.2f, 1f)] public float lockedPulseMinAlpha = 0.48f;
    [Range(0.2f, 1f)] public float lockedPulseMaxAlpha = 0.88f;

    [Header("Reveal Animation (1.2 - 1.8 s total, skippable by click)")]
    public float revealStartDelay = 0.12f;
    public float sheetDropDuration = 0.55f;
    public float sheetDropStartScale = 1.25f;
    public float sheetDropOvershootScale = 0.96f;
    public float sheetDropAngleOffset = 9f;
    public float tapeAppearDuration = 0.22f;
    public float screenShakeDuration = 0.22f;
    public float screenShakeMagnitude = 8f;
    public float iconPopInterval = 0.15f;
    public float iconPopDuration = 0.20f;
    public Color tapeColor = new Color(0.88f, 0.81f, 0.64f, 0.82f);
    public Color sheetShadowColor = new Color(0f, 0f, 0f, 0.42f);
    public Vector2 sheetShadowOffset = new Vector2(10f, -12f);

    [Header("Audio")]
    [Tooltip("Optional paper rustle clip; if empty, a procedural rustle sound is generated at runtime")]
    public AudioClip paperRustleClip;
    [Range(0f, 1f)] public float paperRustleVolume = 0.45f;

    [Header("Route Thread")]
    public Color routeThreadColor = new Color(0.82f, 0.16f, 0.14f, 0.96f);
    public Color routeThreadShadowColor = new Color(0.05f, 0.02f, 0.02f, 0.45f);
    public float routeThreadThickness = 5f;
    public float routeThreadSag = 36f;
    public float routeThreadDrawDuration = 0.42f;
    [Range(8, 48)] public int routeThreadSegments = 24;

    [Header("Atmosphere (UI only, no post-processing)")]
    public Color lampOverlayColor = new Color(1.0f, 0.84f, 0.54f, 0.07f);
    public float lampFlickerSpeed = 3.1f;
    public float lampFlickerAmplitude = 0.032f;
    [Range(0, 40)] public int dustMoteCount = 18;
    public Color dustMoteColor = new Color(1.0f, 0.93f, 0.78f, 0.26f);
    public float dustMoteSpeed = 14f;

    [Header("Typography (Part 12 rules: body >= 28, caption >= 24)")]
    public int titleFontSize = 36;
    public int bodyFontSize = 28;
    public int captionFontSize = 24;
    [Range(0f, 0.4f)] public float tmpOutlineWidth = 0.2f;
    public Color tmpOutlineColor = new Color(0.06f, 0.04f, 0.03f, 0.92f);

    [Header("Colors")]
    public Color lightTextColor = new Color(0.95f, 0.90f, 0.80f, 1f);
    public Color darkInkColor = new Color(0.16f, 0.12f, 0.08f, 1f);
    public Color mutedInkColor = new Color(0.32f, 0.26f, 0.20f, 1f);
    public Color accentColor = new Color(1.0f, 0.78f, 0.34f, 1f);
    public Color warnColor = new Color(0.78f, 0.18f, 0.14f, 1f);
    public Color buttonNormalTint = Color.white;
    public Color buttonHoverTint = new Color(1.0f, 0.94f, 0.82f, 1f);
    public Color buttonDisabledTint = new Color(0.55f, 0.52f, 0.48f, 0.75f);
    public Color gaugeFillLow = new Color(0.84f, 0.28f, 0.20f, 1f);
    public Color gaugeFillMid = new Color(0.92f, 0.70f, 0.22f, 1f);
    public Color gaugeFillHigh = new Color(0.36f, 0.76f, 0.34f, 1f);

    public Sprite GetSkullSprite(int dangerLevel)
    {
        if (dangerLevel >= 3) return skull3Sprite;
        if (dangerLevel == 2) return skull2Sprite;
        return skull1Sprite;
    }

    public static int ResolveDangerLevel(BuildingData b)
    {
        if (b == null) return 1;
        if (b.dangerLevel >= 1 && b.dangerLevel <= 3) return b.dangerLevel;
        string d = (b.difficulty ?? "").ToLowerInvariant();
        if (d.Contains("высок") || d.Contains("финал") || d.Contains("high") || d.Contains("final")) return 3;
        if (d.Contains("средн") || d.Contains("med")) return 2;
        return 1;
    }
}
