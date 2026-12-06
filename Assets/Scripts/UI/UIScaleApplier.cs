using UnityEngine;
using UnityEngine.UI;

// Applies UISettings (ScaleWithScreenSize, 1920x1080, match=0.5, and user uiScale 0.8-1.4) to a CanvasScaler.
[RequireComponent(typeof(CanvasScaler))]
public class UIScaleApplier : MonoBehaviour
{
    public UISettings settingsOverride;

    CanvasScaler scaler;
    float lastScale = -1f;

    void Awake()
    {
        scaler = GetComponent<CanvasScaler>();
        Apply();
    }

    void Update()
    {
        UISettings s = settingsOverride != null ? settingsOverride : UIStyleHelper.Settings;
        if (s != null && Mathf.Abs(s.uiScale - lastScale) > 0.001f)
            Apply();
    }

    public void Apply()
    {
        if (scaler == null) scaler = GetComponent<CanvasScaler>();
        UISettings s = settingsOverride != null ? settingsOverride : UIStyleHelper.Settings;
        if (scaler == null || s == null) return;

        lastScale = Mathf.Clamp(s.uiScale, 0.8f, 1.4f);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = s.matchWidthOrHeight;
        // Dividing referenceResolution by uiScale cleanly scales all Canvas UI by uiScale across 16:9, 16:10, 21:9
        scaler.referenceResolution = s.referenceResolution / lastScale;
    }
}
