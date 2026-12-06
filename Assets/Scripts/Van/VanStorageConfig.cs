using UnityEngine;

// Van storage (shelves) settings: capacity and the panel look.
// Create via: Right click in Project > Create > DeadQuiet > Van Storage Config
[CreateAssetMenu(menuName = "DeadQuiet/Van Storage Config", fileName = "VanStorageConfig")]
public class VanStorageConfig : ScriptableObject
{
    [Header("Capacity")]
    [Tooltip("Storage slots (same slot rules as the backpack: stacks x slotsTaken)")]
    public int capacitySlots = 24;
    public float closeExtraDistance = 0.6f;   // panel closes when the player walks this far past the interact range

    [Header("Panel (pixels)")]
    public float panelWidth = 780f;
    public float panelHeight = 460f;
    public float rowHeight = 34f;
    public float buttonHeight = 32f;
    public float padding = 14f;

    [Header("Colors")]
    public Color panelColor = new Color(0.10f, 0.08f, 0.07f, 0.95f);
    public Color columnColor = new Color(0.17f, 0.14f, 0.12f, 1f);
    public Color rowColor = new Color(0.24f, 0.19f, 0.15f, 1f);
    public Color rowHoverColor = new Color(0.45f, 0.30f, 0.12f, 1f);
    public Color buttonColor = new Color(0.55f, 0.36f, 0.14f, 1f);
    public Color buttonHoverColor = new Color(0.72f, 0.48f, 0.18f, 1f);
    public Color textColor = new Color(0.92f, 0.85f, 0.72f, 1f);
    public Color accentColor = new Color(1f, 0.70f, 0.25f, 1f);
}
