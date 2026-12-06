using TMPro;
using UnityEngine;

/// <summary>
/// Central UI design system (ScriptableObject, stored at Assets/Resources/UI/UITheme.asset).
/// Holds the post-apocalyptic graphite/rust/amber palette, typography, spacing, animation timings,
/// and 9-slice metallic UI sprite references.
/// </summary>
[CreateAssetMenu(menuName = "DeadQuiet/UI Theme", fileName = "UITheme")]
public class UITheme : ScriptableObject
{
    [Header("Typography Roles (1080p, min 28px)")]
    public TMP_FontAsset primaryFont;
    public Font legacyFallbackFont;
    public int headingFontSize = 56;
    public int subheadingFontSize = 42;
    public int bodyFontSize = 34;
    public int labelFontSize = 30;
    public int smallFontSize = 28;
    public int buttonFontSize = 38;
    public int hudNumberFontSize = 44;
    [HideInInspector] public int titleFontSize = 56;
    [HideInInspector] public int headerFontSize = 42;
    [HideInInspector] public int captionFontSize = 28;
    [Range(0f, 0.4f)] public float tmpOutlineWidth = 0.22f;
    public Color tmpOutlineColor = new Color(0.04f, 0.05f, 0.06f, 0.95f);

    public int GetFontSize(UITextRole role)
    {
        switch (role)
        {
            case UITextRole.Heading: return Mathf.Max(28, headingFontSize);
            case UITextRole.Subheading: return Mathf.Max(28, subheadingFontSize);
            case UITextRole.Body: return Mathf.Max(28, bodyFontSize);
            case UITextRole.Label: return Mathf.Max(28, labelFontSize);
            case UITextRole.Small: return Mathf.Max(28, smallFontSize);
            case UITextRole.Button: return Mathf.Max(28, buttonFontSize);
            case UITextRole.HudNumber: return Mathf.Max(28, hudNumberFontSize);
            default: return Mathf.Max(28, bodyFontSize);
        }
    }

    [Header("Core Palette")]
    [Tooltip("Graphite panel #14181C, alpha 0.92")]
    public Color panelColor = new Color(0.078f, 0.094f, 0.110f, 0.92f);
    public Color panelSecondaryColor = new Color(0.114f, 0.137f, 0.161f, 0.96f);
    public Color slotColor = new Color(0.145f, 0.173f, 0.200f, 0.96f);
    public Color borderColor = new Color(0.32f, 0.36f, 0.38f, 0.90f);
    public Color dimOverlayColor = new Color(0.03f, 0.04f, 0.05f, 0.78f);

    [Tooltip("Rust-orange accent #C8641E")]
    public Color accentRust = new Color(0.784f, 0.392f, 0.118f, 1f);
    [Tooltip("Amber highlight #F2B33D")]
    public Color highlightAmber = new Color(0.949f, 0.702f, 0.239f, 1f);
    [Tooltip("Grey-green secondary #7F8F86")]
    public Color secondarySage = new Color(0.498f, 0.561f, 0.525f, 1f);
    [Tooltip("Danger red #B3342B")]
    public Color dangerRed = new Color(0.702f, 0.204f, 0.169f, 1f);
    [Tooltip("Light text #E8E2D0")]
    public Color textLight = new Color(0.910f, 0.886f, 0.816f, 1f);
    public Color textMuted = new Color(0.58f, 0.62f, 0.59f, 1f);
    public Color successGreen = new Color(0.42f, 0.76f, 0.44f, 1f);

    [Header("Button States")]
    public Color buttonNormal = new Color(0.18f, 0.21f, 0.24f, 0.98f);
    public Color buttonHover = new Color(0.784f, 0.392f, 0.118f, 0.98f);
    public Color buttonPressed = new Color(0.949f, 0.702f, 0.239f, 1f);
    public Color buttonDisabled = new Color(0.16f, 0.18f, 0.20f, 0.55f);

    [Header("Item Category Slot Borders (no glow/pulse)")]
    public Color categoryWeaponBorder = new Color(0.702f, 0.204f, 0.169f, 1f);
    public Color categoryAmmoBorder = new Color(0.784f, 0.392f, 0.118f, 1f);
    public Color categoryMedicalBorder = new Color(0.310f, 0.651f, 0.420f, 1f);
    public Color categoryResourceBorder = new Color(0.498f, 0.561f, 0.525f, 1f);
    public Color categoryKeyPartBorder = new Color(0.949f, 0.702f, 0.239f, 1f);
    public Color categoryConsumableBorder = new Color(0.878f, 0.624f, 0.243f, 1f);
    public Color categoryToolBorder = new Color(0.427f, 0.553f, 0.651f, 1f);
    public Sprite fallbackItemIcon;

    [Header("Tooltip & Daily Icon Sizes")]
    public float tooltipDelay = 0.15f;
    public float dailyIconSize = 132f;
    public float dailySpecialIconSize = 152f;

    public Color GetCategoryBorderColor(ItemData item)
    {
        if (item == null) return borderColor;
        if (item.category == ItemCategory.Weapon) return categoryWeaponBorder;
        if (item.category == ItemCategory.Ammo) return categoryAmmoBorder;
        if (item.category == ItemCategory.Medical) return categoryMedicalBorder;
        if (item.category == ItemCategory.KeyPart) return categoryKeyPartBorder;
        if (item.isConsumable) return categoryConsumableBorder;
        if (item.category == ItemCategory.CraftingMaterial) return categoryResourceBorder;
        return categoryToolBorder;
    }

    [Header("9-Slice Sprites (Assets/Art/Map/UI)")]
    public Sprite buttonPlateSprite;
    public Sprite closeButtonSprite;
    public Sprite gaugeFrameSprite;
    public Sprite stickyNoteSprite;
    public Sprite woodPlateSprite;

    [Header("Layout & Spacing (1920x1080 reference)")]
    public float panelPadding = 32f;
    public float elementSpacing = 16f;
    public float buttonHeight = 90f;
    public float buttonMinWidth = 320f;
    public float inventorySlotSize = 120f;
    public float inventoryIconSize = 96f;
    public float hudIconSize = 80f;
    public float tooltipMinWidth = 520f;
    public float borderThickness = 2f;

    [Header("UI Animations")]
    public float panelFadeDuration = 0.2f;
    public float panelSlideOffset = 18f;
    public float buttonPressScale = 0.96f;
    public float buttonHoverScale = 1.03f;
    public float buttonScaleSpeed = 16f;
    public float barSmoothSpeed = 8f;
    [Range(0.1f, 0.5f)] public float lowHpThreshold = 0.30f;
    public float lowHpPulseSpeed = 4.5f;
    [Range(0f, 1f)] public float lowHpBorderMaxAlpha = 0.65f;

    [Header("UI Audio Stubs")]
    [Range(0f, 1f)] public float hoverSoundVolume = 0.18f;
    [Range(0f, 1f)] public float clickSoundVolume = 0.28f;

    static UITheme cached;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { cached = null; }

    public static UITheme Current
    {
        get
        {
            if (cached == null) cached = Resources.Load<UITheme>("UI/UITheme");
            return cached;
        }
    }
}
