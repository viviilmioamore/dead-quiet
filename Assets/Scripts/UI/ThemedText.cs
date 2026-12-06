using TMPro;
using UnityEngine;

public enum UITextRole
{
    Heading = 0,     // 56
    Subheading = 1,  // 42
    Body = 2,        // 34
    Label = 3,       // 30
    Small = 4,       // 28 (strict minimum at 1080p)
    Button = 5,      // 38
    HudNumber = 6    // 44
}

/// <summary>
/// Automatically enforces UITheme font (PixelifySans SDF), exact role font size (>= 28px at 1080p),
/// AutoSize = false, and readable Outline in both Edit mode and Play mode.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(TMP_Text))]
public class ThemedText : MonoBehaviour
{
    public UITextRole role = UITextRole.Body;
    public bool applyOutline = true;
    public bool overrideColor = false;
    public Color customColor = Color.white;

    private TMP_Text tmp;

    private void Awake() => Apply();
    private void OnEnable() => Apply();
    private void Start() => Apply();
    private void OnValidate() => Apply();

    public void SetRole(UITextRole newRole)
    {
        role = newRole;
        Apply();
    }

    public void Apply()
    {
        if (tmp == null) tmp = GetComponent<TMP_Text>();
        if (tmp == null) return;

        UITheme t = UITheme.Current;
        TMP_FontAsset targetFont = t != null && t.primaryFont != null
            ? t.primaryFont
            : TMP_Settings.defaultFontAsset;

        if (targetFont != null && tmp.font != targetFont)
            tmp.font = targetFont;

        int size = t != null ? t.GetFontSize(role) : GetFallbackSize(role);
        tmp.enableAutoSizing = false;
        tmp.fontSize = Mathf.Max(28, size);

        if (overrideColor)
            tmp.color = customColor;

        if (Application.isPlaying && applyOutline && t != null && t.tmpOutlineWidth > 0.001f && tmp.isActiveAndEnabled && tmp.font != null && tmp.font.material != null)
        {
            tmp.outlineWidth = t.tmpOutlineWidth;
            tmp.outlineColor = t.tmpOutlineColor;
        }
    }

    static int GetFallbackSize(UITextRole r)
    {
        switch (r)
        {
            case UITextRole.Heading: return 56;
            case UITextRole.Subheading: return 42;
            case UITextRole.Body: return 34;
            case UITextRole.Label: return 30;
            case UITextRole.Small: return 28;
            case UITextRole.Button: return 38;
            case UITextRole.HudNumber: return 44;
            default: return 34;
        }
    }
}
