using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Unified uGUI + TMP note reader panel with UITheme styling, fade+slide animation, and Esc/E close.
/// </summary>
public class NoteReaderUI : MonoBehaviour
{
    static NoteReaderUI instance;
    public static NoteReaderUI Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<NoteReaderUI>();
                if (instance == null)
                {
                    var go = new GameObject("NoteReaderUI");
                    instance = go.AddComponent<NoteReaderUI>();
                }
            }
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { instance = null; }

    NoteData currentNote;
    float openedTime;
    Canvas canvas;
    TextMeshProUGUI titleTmp;
    TextMeshProUGUI bodyTmp;
    UIPanelAnimator panelAnim;

    public bool IsOpen => currentNote != null;

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
    }

    void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
        if (instance == this) instance = null;
    }

    public void Open(NoteData note)
    {
        if (note == null) return;
        currentNote = note;
        openedTime = Time.unscaledTime;
        PlayerController.InputLocked = true;

        if (canvas == null) BuildCanvas();
        titleTmp.text = note.title;
        bodyTmp.text = note.body;
        canvas.gameObject.SetActive(true);
        if (panelAnim != null) panelAnim.PlayOpen();
    }

    public void Close()
    {
        if (currentNote == null) return;
        currentNote = null;
        PlayerController.InputLocked = false;
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    void Update()
    {
        if (currentNote == null) return;
        if (Time.unscaledTime - openedTime < 0.15f) return;

        if (KeyInput.CancelPressed() || KeyInput.InteractPressed())
            Close();
    }

    void BuildCanvas()
    {
        UITheme t = UITheme.Current;
        canvas = UIKit.CreateAdaptiveCanvas("NoteReaderCanvas", 150);

        var dim = UIKit.NewRect("Dim", canvas.transform);
        UIKit.Stretch(dim);
        UIKit.AddPanel(dim, t != null ? t.dimOverlayColor : new Color(0f, 0f, 0f, 0.72f));

        var panel = UIKit.NewRect("Panel", canvas.transform);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(1140f, 600f);
        UIKit.AddPanel(panel, t != null ? t.panelColor : new Color(0.08f, 0.09f, 0.11f, 0.94f));
        UIKit.AddBorder(panel.gameObject, t, t != null ? t.accentRust : (Color?)null);

        var vlg = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(40, 40, 36, 32);
        vlg.spacing = 20f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        titleTmp = UIKit.AddText("Title", panel, "", UITextRole.Subheading, t != null ? t.highlightAmber : Color.yellow, TextAlignmentOptions.MidlineLeft, true, t);
        titleTmp.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;

        bodyTmp = UIKit.AddText("Body", panel, "", UITextRole.Body, t != null ? t.textLight : Color.white, TextAlignmentOptions.TopLeft, false, t);
        bodyTmp.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

        var hint = UIKit.AddText("Hint", panel, "[E / Esc] Close", UITextRole.Small, t != null ? t.secondarySage : Color.gray, TextAlignmentOptions.MidlineRight, false, t);
        hint.gameObject.AddComponent<LayoutElement>().preferredHeight = 42f;

        panelAnim = UIKit.AttachPanelAnimator(panel.gameObject, t);
    }
}
