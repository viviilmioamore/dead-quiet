using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Shared uGUI + TMP builder, procedural hover/click sound stub, button press/hover animation,
/// and panel fade+slide animation driven by UITheme.
/// </summary>
public static class UIKit
{
    static AudioSource uiAudio;
    static AudioClip hoverClip;
    static AudioClip clickClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic()
    {
        uiAudio = null;
        hoverClip = null;
        clickClip = null;
    }

    public static void EnsureEventSystem()
    {
        var existing = Object.FindFirstObjectByType<EventSystem>();
        if (existing != null)
        {
            if (existing.GetComponent<InputSystemUIInputModule>() == null)
            {
                var legacy = existing.GetComponent<StandaloneInputModule>();
                if (legacy != null) Object.Destroy(legacy);
                var mod = existing.gameObject.AddComponent<InputSystemUIInputModule>();
                mod.AssignDefaultActions();
            }
            return;
        }
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        Object.DontDestroyOnLoad(es);
        es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    public static Canvas CreateAdaptiveCanvas(string name, int sortingOrder)
    {
        EnsureEventSystem();
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UIScaleApplier));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        go.GetComponent<UIScaleApplier>().Apply();
        return canvas;
    }

    public static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static void Stretch(RectTransform rt, float pad = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(pad, pad);
        rt.offsetMax = new Vector2(-pad, -pad);
    }

    public static Image AddPanel(RectTransform rt, Color color, Sprite slicedSprite = null)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        if (slicedSprite != null)
        {
            img.sprite = slicedSprite;
            img.type = Image.Type.Sliced;
        }
        return img;
    }

    public static Outline AddBorder(GameObject go, UITheme theme, Color? overrideColor = null)
    {
        var o = go.AddComponent<Outline>();
        o.effectColor = overrideColor ?? (theme != null ? theme.borderColor : new Color(0.32f, 0.36f, 0.38f, 0.9f));
        float t = theme != null ? theme.borderThickness : 2f;
        o.effectDistance = new Vector2(t, -t);
        return o;
    }

    public static TextMeshProUGUI AddText(
        string name,
        Transform parent,
        string content,
        UITextRole role,
        Color color,
        TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft,
        bool bold = false,
        UITheme theme = null)
    {
        theme ??= UITheme.Current;
        var rt = NewRect(name, parent);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = content;
        tmp.color = color;
        tmp.alignment = align;
        tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        var themed = rt.gameObject.AddComponent<ThemedText>();
        themed.role = role;
        themed.Apply();
        return tmp;
    }

    public static TextMeshProUGUI AddText(
        string name,
        Transform parent,
        string content,
        int fontSize,
        Color color,
        TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft,
        bool bold = false,
        UITheme theme = null)
    {
        UITextRole role = fontSize >= 50 ? UITextRole.Heading
            : (fontSize >= 40 ? UITextRole.Subheading
            : (fontSize >= 32 ? UITextRole.Body
            : (fontSize >= 29 ? UITextRole.Label : UITextRole.Small)));
        return AddText(name, parent, content, role, color, align, bold, theme);
    }

    public static Button AddButton(
        string name,
        Transform parent,
        string label,
        System.Action onClick,
        UITheme theme = null,
        bool accent = false,
        float height = 90f)
    {
        theme ??= UITheme.Current;
        float h = Mathf.Max(height, theme != null ? theme.buttonHeight : 90f);
        var rt = NewRect(name, parent);
        rt.sizeDelta = new Vector2(theme != null ? theme.buttonMinWidth : 320f, h);

        Color normal = accent
            ? (theme != null ? theme.accentRust : new Color(0.78f, 0.39f, 0.12f, 1f))
            : (theme != null ? theme.buttonNormal : new Color(0.18f, 0.21f, 0.24f, 0.98f));

        Sprite plate = theme != null ? theme.buttonPlateSprite : null;
        var img = AddPanel(rt, normal, plate);
        AddBorder(rt.gameObject, theme, accent && theme != null ? theme.highlightAmber : (Color?)null);

        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.ColorTint;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = theme != null ? theme.highlightAmber : new Color(0.95f, 0.70f, 0.24f, 1f);
        cb.pressedColor = theme != null ? theme.accentRust : new Color(0.78f, 0.39f, 0.12f, 1f);
        cb.selectedColor = cb.highlightedColor;
        cb.disabledColor = theme != null ? theme.buttonDisabled : new Color(0.2f, 0.2f, 0.2f, 0.55f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;

        if (onClick != null) btn.onClick.AddListener(() => { PlayClick(); onClick(); });

        var fx = rt.gameObject.AddComponent<UIButtonFX>();
        fx.theme = theme;

        Color tc = theme != null ? theme.textLight : Color.white;
        var txt = AddText("Label", rt, label, UITextRole.Button, tc, TextAlignmentOptions.Center, true, theme);
        Stretch(txt.rectTransform, 10f);

        return btn;
    }

    public static UIPanelAnimator AttachPanelAnimator(GameObject panelGo, UITheme theme = null)
    {
        var cg = panelGo.GetComponent<CanvasGroup>();
        if (cg == null) cg = panelGo.AddComponent<CanvasGroup>();
        var anim = panelGo.GetComponent<UIPanelAnimator>();
        if (anim == null) anim = panelGo.AddComponent<UIPanelAnimator>();
        anim.theme = theme ?? UITheme.Current;
        return anim;
    }

    // ---------------- procedural UI sound stubs ----------------

    static void EnsureAudio()
    {
        if (uiAudio != null) return;
        var go = new GameObject("UIAudioStub");
        Object.DontDestroyOnLoad(go);
        uiAudio = go.AddComponent<AudioSource>();
        uiAudio.playOnAwake = false;
        uiAudio.spatialBlend = 0f;
        hoverClip = GenerateToneClip("UI_Hover", 520f, 0.035f);
        clickClip = GenerateToneClip("UI_Click", 310f, 0.055f);
    }

    static AudioClip GenerateToneClip(string clipName, float freq, float seconds)
    {
        int sr = 22050;
        int len = Mathf.Max(64, Mathf.RoundToInt(sr * seconds));
        float[] data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / sr;
            float env = 1f - (float)i / len;
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * env * 0.45f;
        }
        var clip = AudioClip.Create(clipName, len, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    public static void PlayHover()
    {
        EnsureAudio();
        float vol = (UITheme.Current != null ? UITheme.Current.hoverSoundVolume : 0.18f) * UISettingsStore.SfxVolume;
        if (uiAudio != null && hoverClip != null && vol > 0.001f) uiAudio.PlayOneShot(hoverClip, vol);
    }

    public static void PlayClick()
    {
        EnsureAudio();
        float vol = (UITheme.Current != null ? UITheme.Current.clickSoundVolume : 0.28f) * UISettingsStore.SfxVolume;
        if (uiAudio != null && clickClip != null && vol > 0.001f) uiAudio.PlayOneShot(clickClip, vol);
    }
}

/// <summary>Persistent audio/quality/UI-scale preferences backed by PlayerPrefs.</summary>
public static class UISettingsStore
{
    const string MasterKey = "DeadQuiet.Audio.Master";
    const string MusicKey = "DeadQuiet.Audio.Music";
    const string SfxKey = "DeadQuiet.Audio.SFX";
    const string UiKey = "DeadQuiet.Audio.UI";
    const string AmbienceKey = "DeadQuiet.Audio.Ambience";
    const string MuteKey = "DeadQuiet.Audio.Muted";
    const string ScaleKey = "DeadQuiet.UI.Scale";

    public static bool IsMuted
    {
        get => PlayerPrefs.GetInt(MuteKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(MuteKey, value ? 1 : 0);
            PlayerPrefs.Save();
            NotifyAudioManager();
        }
    }

    public static float MasterVolume
    {
        get => PlayerPrefs.GetFloat(MasterKey, 1f);
        set
        {
            float v = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MasterKey, v);
            PlayerPrefs.Save();
            NotifyAudioManager();
        }
    }

    public static float MusicVolume
    {
        get => PlayerPrefs.GetFloat(MusicKey, 0.8f);
        set
        {
            PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            NotifyAudioManager();
        }
    }

    public static float SfxVolume
    {
        get => PlayerPrefs.GetFloat(SfxKey, 1f);
        set
        {
            PlayerPrefs.SetFloat(SfxKey, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            NotifyAudioManager();
        }
    }

    public static float UiVolume
    {
        get => PlayerPrefs.GetFloat(UiKey, 1f);
        set
        {
            PlayerPrefs.SetFloat(UiKey, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            NotifyAudioManager();
        }
    }

    public static float AmbienceVolume
    {
        get => PlayerPrefs.GetFloat(AmbienceKey, 0.85f);
        set
        {
            PlayerPrefs.SetFloat(AmbienceKey, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            NotifyAudioManager();
        }
    }

    public static float UiScale
    {
        get => PlayerPrefs.GetFloat(ScaleKey, UIStyleHelper.Settings != null ? UIStyleHelper.Settings.uiScale : 1f);
        set
        {
            float v = Mathf.Clamp(value, 0.8f, 1.4f);
            PlayerPrefs.SetFloat(ScaleKey, v);
            if (UIStyleHelper.Settings != null) UIStyleHelper.Settings.uiScale = v;
            PlayerPrefs.Save();
        }
    }

    static void NotifyAudioManager()
    {
        AudioListener.volume = IsMuted ? 0f : MasterVolume;
        var mgr = Object.FindFirstObjectByType<AudioManager>();
        if (mgr != null) mgr.ApplyAllMixerVolumes();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ApplySavedOnLoad()
    {
        NotifyAudioManager();
        if (UIStyleHelper.Settings != null)
            UIStyleHelper.Settings.uiScale = UiScale;
    }
}

/// <summary>Hover highlight + press scale (0.96) + hover sound stub for any uGUI Button.</summary>
public class UIButtonFX : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public UITheme theme;
    bool hovered;
    bool pressed;
    Button btn;

    void Awake() => btn = GetComponent<Button>();

    void OnDisable()
    {
        hovered = false;
        pressed = false;
        transform.localScale = Vector3.one;
    }

    public void OnPointerEnter(PointerEventData _)
    {
        if (btn != null && !btn.interactable) return;
        hovered = true;
        UIKit.PlayHover();
    }

    public void OnPointerExit(PointerEventData _) { hovered = false; pressed = false; }

    public void OnPointerDown(PointerEventData _)
    {
        if (btn != null && !btn.interactable) return;
        pressed = true;
    }

    public void OnPointerUp(PointerEventData _) { pressed = false; }

    void Update()
    {
        UITheme t = theme != null ? theme : UITheme.Current;
        float pressS = t != null ? t.buttonPressScale : 0.96f;
        float hoverS = t != null ? t.buttonHoverScale : 1.03f;
        float spd = t != null ? t.buttonScaleSpeed : 16f;
        float target = pressed ? pressS : (hovered ? hoverS : 1f);
        transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * target, Mathf.Clamp01(spd * Time.unscaledDeltaTime));
    }
}

/// <summary>Smooth 0.2s fade + slight slide-in animation when a panel opens (unscaled time).</summary>
public class UIPanelAnimator : MonoBehaviour
{
    public UITheme theme;
    CanvasGroup cg;
    RectTransform rt;
    Vector2 restPos;
    bool restCaptured;
    float elapsed;
    bool playing;

    void Awake()
    {
        cg = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
        rt = GetComponent<RectTransform>();
    }

    public void PlayOpen()
    {
        if (rt == null) rt = GetComponent<RectTransform>();
        if (cg == null) cg = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
        if (!restCaptured && rt != null) { restPos = rt.anchoredPosition; restCaptured = true; }

        UITheme t = theme != null ? theme : UITheme.Current;
        float slide = t != null ? t.panelSlideOffset : 18f;
        elapsed = 0f;
        playing = true;
        cg.alpha = 0f;
        if (rt != null) rt.anchoredPosition = restPos - new Vector2(0f, slide);
    }

    void Update()
    {
        if (!playing) return;
        UITheme t = theme != null ? theme : UITheme.Current;
        float dur = Mathf.Max(0.05f, t != null ? t.panelFadeDuration : 0.2f);
        float slide = t != null ? t.panelSlideOffset : 18f;
        elapsed += Time.unscaledDeltaTime;
        float p = Mathf.Clamp01(elapsed / dur);
        float ease = 1f - Mathf.Pow(1f - p, 3f);
        if (cg != null) cg.alpha = ease;
        if (rt != null) rt.anchoredPosition = Vector2.Lerp(restPos - new Vector2(0f, slide), restPos, ease);
        if (p >= 1f) playing = false;
    }
}
