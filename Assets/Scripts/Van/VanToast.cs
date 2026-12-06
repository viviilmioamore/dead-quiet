using UnityEngine;

/// <summary>
/// Short status toast at bottom-center using UIStyleHelper / UITheme (PixelifySans, >= 28px at 1080p).
/// </summary>
public class VanToast : MonoBehaviour
{
    static VanToast instance;

    string text = "";
    float until;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { instance = null; }

    public static void Show(string message, float seconds = 3f)
    {
        if (instance == null) instance = new GameObject("VanToast").AddComponent<VanToast>();
        instance.text = message;
        instance.until = Time.unscaledTime + seconds;
    }

    void OnGUI()
    {
        if (Time.unscaledTime > until || string.IsNullOrEmpty(text)) return;
        float s = UIStyleHelper.Scale;
        GUIStyle st = UIStyleHelper.PromptStyle;
        float w = Mathf.Min(920f * s, Screen.width - 48f);
        float h = Mathf.Max(68f * s, st.CalcHeight(new GUIContent(text), w) + 18f * s);
        GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height - h - 42f * s, w, h), text, st);
    }
}
