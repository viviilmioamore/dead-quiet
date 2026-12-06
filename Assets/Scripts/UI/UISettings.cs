using UnityEngine;

// Central UI readability & scaling settings (stored in Resources/UI/UISettings.asset).
[CreateAssetMenu(fileName = "UISettings", menuName = "DeadQuiet/UI Settings")]
public class UISettings : ScriptableObject
{
    [Header("Global UI Scale (0.8 - 1.4)")]
    [Range(0.8f, 1.4f)] public float uiScale = 1.0f;

    [Header("Canvas Scaler Reference")]
    public Vector2 referenceResolution = new Vector2(1920f, 1080f);
    [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;

    [Header("Minimum Font Sizes at 1080p")]
    public int bodyFontSize = 28;
    public int captionFontSize = 24;
    public int titleFontSize = 42;

    [Header("Minimum HUD & Inventory Sizes at 1080p")]
    public float hudIconSize = 64f;
    public float inventorySlotSize = 96f;

    [Header("Readability & Contrast")]
    [Range(0f, 0.5f)] public float tmpOutlineWidth = 0.2f;
    public Color textBackingColor = new Color(0.06f, 0.06f, 0.08f, 0.84f);
    public Color promptTextColor = new Color(1.0f, 0.95f, 0.80f, 1f);
}
