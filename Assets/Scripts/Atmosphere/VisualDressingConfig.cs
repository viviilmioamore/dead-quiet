using UnityEngine;

// Central ScriptableObject for visual dressing parameters: ambient shadow readability,
// interactive object warm highlight/glow, edge grime tint, and floor tile PPU.
[CreateAssetMenu(fileName = "VisualDressingConfig", menuName = "DeadQuiet/Atmosphere/Visual Dressing Config")]
public class VisualDressingConfig : ScriptableObject
{
    [Header("Global Ambient Readability")]
    [Range(0.05f, 0.20f)] public float minAmbientIntensity = 0.10f;
    public Color ambientColor = new Color(0.62f, 0.70f, 0.84f, 1f);

    [Header("Interactive Highlight (Loot, Doors, Notes)")]
    public Color interactiveTint = new Color(1.0f, 0.96f, 0.86f, 1f);
    public Color interactiveHaloColor = new Color(1.0f, 0.80f, 0.40f, 0.22f);
    public float interactiveHaloScale = 1.45f;

    [Header("Floor & Wall Base Grime")]
    public float tilemapSpritePpu = 288f;
    public Color edgeGrimeTint = new Color(0.28f, 0.26f, 0.24f, 0.42f);

    [Header("Floor Zone Tints")]
    public Color asphaltBaseTint = new Color(0.76f, 0.78f, 0.82f, 1f);
    public Color canopyBaseTint = new Color(0.86f, 0.87f, 0.88f, 1f);
    public Color shopFloorTint = new Color(0.92f, 0.94f, 0.92f, 1f);
    public Color storeroomFloorTint = new Color(0.84f, 0.82f, 0.78f, 1f);
    public Color garageFloorTint = new Color(0.74f, 0.75f, 0.78f, 1f);
    public Color pitGrateTint = new Color(0.55f, 0.57f, 0.60f, 1f);
}
