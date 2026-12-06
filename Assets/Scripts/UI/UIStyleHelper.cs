using UnityEngine;

// Shared readability and scaling helper for all IMGUI HUD, prompts, notes, inventory, and van panels.
// Reads all values from Resources/UI/UISettings.asset (no hard-coded magic numbers).
public static class UIStyleHelper
{
    static UISettings cached;
    static Texture2D backingTex;
    static GUIStyle promptStyle;
    static GUIStyle bodyStyle;
    static GUIStyle titleStyle;
    static GUIStyle buttonStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic()
    {
        cached = null;
        backingTex = null;
        promptStyle = null;
        bodyStyle = null;
        titleStyle = null;
        buttonStyle = null;
    }

    public static UISettings Settings
    {
        get
        {
            if (cached == null) cached = Resources.Load<UISettings>("UI/UISettings");
            return cached;
        }
    }

    /// <summary>Resolution & user-preference UI scale factor (1.0 at 1080p with uiScale=1.0).</summary>
    public static float Scale
    {
        get
        {
            float refH = Settings != null ? Mathf.Max(480f, Settings.referenceResolution.y) : 1080f;
            float user = Settings != null ? Mathf.Clamp(Settings.uiScale, 0.8f, 1.4f) : 1f;
            return Mathf.Clamp((Screen.height / refH) * user, 0.45f, 2.2f);
        }
    }

    public static int BodyFontSize => Mathf.Max(22, Mathf.RoundToInt((UITheme.Current != null ? UITheme.Current.bodyFontSize : 34) * Scale));
    public static int CaptionFontSize => Mathf.Max(18, Mathf.RoundToInt((UITheme.Current != null ? UITheme.Current.smallFontSize : 28) * Scale));
    public static int TitleFontSize => Mathf.Max(28, Mathf.RoundToInt((UITheme.Current != null ? UITheme.Current.headingFontSize : 56) * Scale));
    public static float SlotSize => Mathf.Max(80f, (UITheme.Current != null ? UITheme.Current.inventorySlotSize : 120f) * Scale);
    public static float HudIconSize => Mathf.Max(56f, (UITheme.Current != null ? UITheme.Current.hudIconSize : 80f) * Scale);

    static Texture2D GetBackingTexture()
    {
        if (backingTex != null) return backingTex;
        backingTex = new Texture2D(1, 1);
        Color c = UITheme.Current != null
            ? UITheme.Current.panelColor
            : (Settings != null ? Settings.textBackingColor : new Color(0.078f, 0.094f, 0.110f, 0.92f));
        backingTex.SetPixel(0, 0, c);
        backingTex.Apply();
        return backingTex;
    }

    static Font ThemeFont => UITheme.Current != null ? UITheme.Current.legacyFallbackFont : null;

    public static GUIStyle PromptStyle
    {
        get
        {
            if (promptStyle == null)
            {
                promptStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                    padding = new RectOffset(14, 14, 8, 8)
                };
                promptStyle.normal.background = GetBackingTexture();
                promptStyle.normal.textColor = UITheme.Current != null
                    ? UITheme.Current.highlightAmber
                    : (Settings != null ? Settings.promptTextColor : new Color(0.95f, 0.70f, 0.24f, 1f));
            }
            if (ThemeFont != null) promptStyle.font = ThemeFont;
            promptStyle.fontSize = CaptionFontSize;
            return promptStyle;
        }
    }

    public static GUIStyle BodyStyle
    {
        get
        {
            if (bodyStyle == null)
            {
                bodyStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.UpperLeft,
                    wordWrap = true
                };
                bodyStyle.normal.textColor = UITheme.Current != null
                    ? UITheme.Current.textLight
                    : new Color(0.91f, 0.89f, 0.82f, 1f);
            }
            if (ThemeFont != null) bodyStyle.font = ThemeFont;
            bodyStyle.fontSize = BodyFontSize;
            return bodyStyle;
        }
    }

    public static GUIStyle TitleStyle
    {
        get
        {
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold
                };
                titleStyle.normal.textColor = UITheme.Current != null
                    ? UITheme.Current.highlightAmber
                    : new Color(0.95f, 0.70f, 0.24f, 1f);
            }
            if (ThemeFont != null) titleStyle.font = ThemeFont;
            titleStyle.fontSize = TitleFontSize;
            return titleStyle;
        }
    }

    public static GUIStyle ButtonStyle
    {
        get
        {
            if (buttonStyle == null)
            {
                buttonStyle = new GUIStyle(GUI.skin.button)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold
                };
                buttonStyle.normal.background = GetBackingTexture();
                buttonStyle.normal.textColor = UITheme.Current != null ? UITheme.Current.textLight : Color.white;
                buttonStyle.hover.textColor = UITheme.Current != null ? UITheme.Current.highlightAmber : Color.yellow;
            }
            if (ThemeFont != null) buttonStyle.font = ThemeFont;
            buttonStyle.fontSize = BodyFontSize;
            return buttonStyle;
        }
    }

    /// <summary>Draws a readable dark-backed world prompt above worldPos, clamped inside the screen.</summary>
    public static void DrawWorldPrompt(Vector3 worldPos, string text, float yOffsetAt1080 = 56f)
    {
        if (string.IsNullOrEmpty(text) || Camera.main == null) return;
        Vector3 sp = Camera.main.WorldToScreenPoint(worldPos);
        if (sp.z < 0f) return;

        GUIStyle st = PromptStyle;
        GUIContent content = new GUIContent(text);
        Vector2 size = st.CalcSize(content);
        float maxW = Mathf.Min(Screen.width - 32f, Mathf.Max(size.x + 12f, 180f * Scale));
        float h = st.CalcHeight(content, maxW) + 4f;

        float x = Mathf.Clamp(sp.x - maxW * 0.5f, 12f, Screen.width - maxW - 12f);
        float y = Mathf.Clamp(Screen.height - sp.y - yOffsetAt1080 * Scale - h * 0.5f, 12f, Screen.height - h - 12f);
        GUI.Box(new Rect(x, y, maxW, h), content, st);
    }
}
