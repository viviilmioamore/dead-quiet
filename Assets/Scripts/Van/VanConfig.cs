using System.Collections.Generic;
using UnityEngine;

// Van screen settings: recipes, key parts, readiness goal and the UI palette/sizes.
// Create via: Right click in Project > Create > DeadQuiet > Van Config
[CreateAssetMenu(menuName = "DeadQuiet/Van Config", fileName = "VanConfig")]
public class VanConfig : ScriptableObject
{
    [Header("Content")]
    public List<Recipe> recipes = new List<Recipe>();
    public List<KeyPartData> keyParts = new List<KeyPartData>();

    [Header("Readiness")]
    public float finalReadinessPercent = 100f;
    public string finalUnlockedText = "Final raid unlocked";

    [Header("Palette")]
    public Color background = new Color(0.05f, 0.07f, 0.12f, 1f);   // dark navy
    public Color vanBody = new Color(0.16f, 0.18f, 0.22f, 1f);      // graphite
    public Color zonePanel = new Color(0.09f, 0.11f, 0.16f, 1f);
    public Color rowColor = new Color(0.14f, 0.16f, 0.22f, 1f);
    public Color rowHover = new Color(0.32f, 0.24f, 0.12f, 1f);
    public Color accent = new Color(1f, 0.62f, 0.12f, 1f);          // warm orange
    public Color accentHover = new Color(1f, 0.80f, 0.30f, 1f);     // yellow
    public Color accentPressed = new Color(0.80f, 0.45f, 0.08f, 1f);
    public Color disabled = new Color(0.30f, 0.32f, 0.38f, 1f);
    public Color textPrimary = new Color(0.92f, 0.93f, 0.95f, 1f);
    public Color textDim = new Color(0.55f, 0.58f, 0.65f, 1f);
    public Color textOnAccent = new Color(0.05f, 0.07f, 0.12f, 1f);

    [Header("Fonts / sizes (reference resolution 1920x1080)")]
    public int headerFontSize = 30;
    public int bodyFontSize = 22;
    public int smallFontSize = 18;
    public float rowHeight = 46f;
    public float margin = 16f;
}
