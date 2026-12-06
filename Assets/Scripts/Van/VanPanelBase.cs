using UnityEngine;

// Shared logic for van IMGUI panels opened from an Interactable: open on E, close on Esc or when walking away.
[RequireComponent(typeof(Interactable))]
public abstract class VanPanelBase : MonoBehaviour
{
    public VanSystemData data;

    protected Interactable interactable;
    protected bool open;
    GUIStyle style;

    /// <summary>True: pressing E again closes the panel.</summary>
    protected virtual bool ToggleOnInteract => true;

    protected virtual void Awake()
    {
        if (data != null) VanRepairState.Data = data;
    }

    protected virtual void OnEnable()
    {
        interactable = GetComponent<Interactable>();
        interactable.Interacted += OnInteracted;
    }

    protected virtual void OnDisable()
    {
        if (interactable != null) interactable.Interacted -= OnInteracted;
        Close();
    }

    void OnInteracted(Interactable _)
    {
        if (!open) { open = true; OnOpened(); }
        else if (ToggleOnInteract) Close();
    }

    protected void Close()
    {
        if (!open) return;
        open = false;
        OnClosed();
    }

    protected virtual void OnOpened() { }
    protected virtual void OnClosed() { }
    protected virtual void Tick() { }

    void Update()
    {
        if (!open) return;
        float maxDist = (interactable.config != null ? interactable.config.interactRange : 1.3f)
                        + (data != null ? data.closeExtraDistance : 0.6f);
        if (KeyInput.CancelPressed() || interactable.DistanceToPlayer() > maxDist) { Close(); return; }
        Tick();
    }

    // ---------- drawing helpers ----------

    protected void Text(Rect r, string text, Color color, int size = 15, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft)
    {
        if (style == null) style = new GUIStyle(GUI.skin.label);
        int scaled = Mathf.Max(UIStyleHelper.CaptionFontSize, Mathf.RoundToInt(size * 1.45f * UIStyleHelper.Scale));
        style.fontSize = scaled;
        style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        style.alignment = anchor;
        style.normal.textColor = color;
        style.wordWrap = false;
        GUI.Label(r, text, style);
    }

    protected void Bar(Rect r, float percent)
    {
        PlayerInventory.FillRect(r, data.barBackground);
        float t = Mathf.Clamp01(percent / 100f);
        PlayerInventory.FillRect(new Rect(r.x + 2f, r.y + 2f, (r.width - 4f) * t, r.height - 4f),
            percent >= 99.99f ? data.barDone : data.barFill);
    }
}
