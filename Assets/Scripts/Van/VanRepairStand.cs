using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Repair Stand (uGUI + TMP + ThemedText). Adaptive 85% x 88% panel with ScrollRect.
/// Pick a system, then HOLD E to install a part from stash or backpack.
/// </summary>
public class VanRepairStand : VanPanelBase
{
    protected override bool ToggleOnInteract => false;

    int selectedSystem;
    int selectedReq = -1;
    float progress;
    bool needRelease;
    string message = "";

    GameObject canvasGo;
    RectTransform systemsContent;
    RectTransform reqsContent;
    TextMeshProUGUI readinessTmp;
    TextMeshProUGUI hintTmp;
    TextMeshProUGUI statusTmp;
    Image progressFill;
    UIPanelAnimator panelAnim;

    protected override void OnOpened()
    {
        if (data == null || data.systems.Count == 0) { Close(); return; }
        progress = 0f;
        needRelease = true;
        message = "";
        if (canvasGo == null) BuildCanvas();
        canvasGo.SetActive(true);
        if (panelAnim != null) panelAnim.PlayOpen();
        PlayerController.InputLocked = true;
        RefreshUI();
    }

    protected override void OnClosed()
    {
        PlayerController.InputLocked = false;
        if (canvasGo != null) canvasGo.SetActive(false);
    }

    void OnDestroy()
    {
        if (canvasGo != null) Destroy(canvasGo);
    }

    int TargetReq()
    {
        if (data == null || selectedSystem >= data.systems.Count) return -1;
        var reqs = data.systems[selectedSystem].requirements;
        if (selectedReq >= 0 && selectedReq < reqs.Count && VanRepairState.CanInstall(selectedSystem, selectedReq))
            return selectedReq;
        for (int r = 0; r < reqs.Count; r++)
            if (VanRepairState.CanInstall(selectedSystem, r)) return r;
        return -1;
    }

    protected override void Tick()
    {
        bool held = KeyInput.InteractHeld();
        if (!held) needRelease = false;

        int target = TargetReq();
        if (held && !needRelease && target >= 0)
        {
            progress += Time.deltaTime;
            if (progress >= data.installHoldTime)
            {
                var req = data.systems[selectedSystem].requirements[target];
                if (VanRepairState.InstallOne(selectedSystem, target))
                    message = "Installed: " + req.item.displayName;
                progress = 0f;
                needRelease = true;
                RefreshUI();
            }
        }
        else progress = 0f;

        if (progressFill != null)
        {
            float pct = Mathf.Clamp01(progress / Mathf.Max(0.01f, data.installHoldTime));
            ((RectTransform)progressFill.transform).anchorMax = new Vector2(pct, 1f);
        }
    }

    void BuildCanvas()
    {
        UITheme t = UITheme.Current;
        var canvas = UIKit.CreateAdaptiveCanvas("RepairStandCanvas", 105);
        canvasGo = canvas.gameObject;

        var dim = UIKit.NewRect("Dim", canvas.transform);
        UIKit.Stretch(dim);
        UIKit.AddPanel(dim, t != null ? t.dimOverlayColor : new Color(0f, 0f, 0f, 0.78f));

        var panel = UIKit.NewRect("Panel", canvas.transform);
        panel.anchorMin = new Vector2(0.075f, 0.06f);
        panel.anchorMax = new Vector2(0.925f, 0.94f);
        panel.offsetMin = Vector2.zero;
        panel.offsetMax = Vector2.zero;
        UIKit.AddPanel(panel, t != null ? t.panelColor : data.panelColor);
        UIKit.AddBorder(panel.gameObject, t, t != null ? t.accentRust : (Color?)null);
        panelAnim = UIKit.AttachPanelAnimator(panel.gameObject, t);

        float pad = t != null ? t.panelPadding : 32f;
        float gap = t != null ? t.elementSpacing : 16f;

        // Header
        var header = UIKit.NewRect("Header", panel);
        header.anchorMin = new Vector2(0f, 1f);
        header.anchorMax = new Vector2(1f, 1f);
        header.pivot = new Vector2(0.5f, 1f);
        header.sizeDelta = new Vector2(0f, 96f);

        var title = UIKit.AddText("Title", header, "REPAIR STAND", UITextRole.Heading, t != null ? t.highlightAmber : data.accentColor, TextAlignmentOptions.MidlineLeft, true, t);
        title.rectTransform.anchorMin = Vector2.zero;
        title.rectTransform.anchorMax = new Vector2(0.55f, 1f);
        title.rectTransform.offsetMin = new Vector2(pad, 0f);
        title.rectTransform.offsetMax = Vector2.zero;

        readinessTmp = UIKit.AddText("Readiness", header, "Van Readiness: 0%", UITextRole.Subheading, t != null ? t.textLight : data.textColor, TextAlignmentOptions.MidlineRight, true, t);
        readinessTmp.rectTransform.anchorMin = new Vector2(0.55f, 0f);
        readinessTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
        readinessTmp.rectTransform.offsetMin = Vector2.zero;
        readinessTmp.rectTransform.offsetMax = new Vector2(-(pad + 88f), 0f);

        var closeBtn = UIKit.AddButton("CloseButton", header, "X", Close, t, true, 72f);
        var closeRt = (RectTransform)closeBtn.transform;
        closeRt.anchorMin = closeRt.anchorMax = closeRt.pivot = new Vector2(1f, 0.5f);
        closeRt.anchoredPosition = new Vector2(-pad, 0f);
        closeRt.sizeDelta = new Vector2(72f, 72f);

        // Body split: Left 36% systems, Right 64% requirements
        float bodyTop = 96f + gap;
        float bodyBottom = 156f;

        var leftCol = CreateScrollColumn("SystemsCol", panel, new Vector2(0f, 0f), new Vector2(0.36f, 1f), new Vector2(pad, bodyBottom), new Vector2(-gap * 0.5f, -bodyTop), t, out systemsContent);
        var rightCol = CreateScrollColumn("ReqsCol", panel, new Vector2(0.36f, 0f), new Vector2(1f, 1f), new Vector2(gap * 0.5f, bodyBottom), new Vector2(-pad, -bodyTop), t, out reqsContent);

        // Bottom hold-E bar & hint
        var bottom = UIKit.NewRect("Bottom", panel);
        bottom.anchorMin = new Vector2(0f, 0f);
        bottom.anchorMax = new Vector2(1f, 0f);
        bottom.pivot = new Vector2(0.5f, 0f);
        bottom.sizeDelta = new Vector2(0f, bodyBottom - pad * 0.5f);

        var barBg = UIKit.NewRect("ProgressBg", bottom);
        barBg.anchorMin = new Vector2(0f, 1f);
        barBg.anchorMax = new Vector2(1f, 1f);
        barBg.pivot = new Vector2(0.5f, 1f);
        barBg.anchoredPosition = new Vector2(0f, -8f);
        barBg.offsetMin = new Vector2(pad, -36f);
        barBg.offsetMax = new Vector2(-pad, -8f);
        UIKit.AddPanel(barBg, new Color(0.04f, 0.05f, 0.06f, 1f));
        var pf = UIKit.NewRect("Fill", barBg);
        pf.anchorMin = Vector2.zero;
        pf.anchorMax = new Vector2(0f, 1f);
        pf.offsetMin = new Vector2(3f, 3f);
        pf.offsetMax = new Vector2(-3f, -3f);
        progressFill = UIKit.AddPanel(pf, t != null ? t.highlightAmber : Color.yellow);

        hintTmp = UIKit.AddText("Hint", bottom, "", UITextRole.Body, t != null ? t.textLight : Color.white, TextAlignmentOptions.MidlineLeft, true, t);
        hintTmp.rectTransform.anchorMin = new Vector2(0f, 0f);
        hintTmp.rectTransform.anchorMax = new Vector2(0.65f, 0f);
        hintTmp.rectTransform.offsetMin = new Vector2(pad, pad * 0.4f);
        hintTmp.rectTransform.offsetMax = new Vector2(0f, 88f);

        statusTmp = UIKit.AddText("Status", bottom, "", UITextRole.Label, t != null ? t.successGreen : Color.green, TextAlignmentOptions.MidlineRight, true, t);
        statusTmp.rectTransform.anchorMin = new Vector2(0.65f, 0f);
        statusTmp.rectTransform.anchorMax = new Vector2(1f, 0f);
        statusTmp.rectTransform.offsetMin = new Vector2(0f, pad * 0.4f);
        statusTmp.rectTransform.offsetMax = new Vector2(-pad, 88f);
    }

    static RectTransform CreateScrollColumn(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, UITheme t, out RectTransform content)
    {
        var box = UIKit.NewRect(name, parent);
        box.anchorMin = aMin;
        box.anchorMax = aMax;
        box.offsetMin = oMin;
        box.offsetMax = oMax;
        UIKit.AddPanel(box, t != null ? t.panelSecondaryColor : new Color(0.11f, 0.14f, 0.16f, 0.96f));
        UIKit.AddBorder(box.gameObject, t);

        var scroll = box.gameObject.AddComponent<ScrollRect>();
        var vp = UIKit.NewRect("Viewport", box);
        UIKit.Stretch(vp, 12f);
        UIKit.AddPanel(vp, new Color(0f, 0f, 0f, 0.001f));
        vp.gameObject.AddComponent<RectMask2D>();

        content = UIKit.NewRect("Content", vp);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 16f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = vp;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 45f;
        return box;
    }

    void RefreshUI()
    {
        if (canvasGo == null || data == null) return;
        UITheme t = UITheme.Current;

        readinessTmp.text = "Van Readiness: " + Mathf.RoundToInt(VanRepairState.TotalPercent()) + "%";
        Clear(systemsContent);
        Clear(reqsContent);

        for (int s = 0; s < data.systems.Count; s++)
        {
            int idx = s;
            float pct = VanRepairState.SystemPercent(s);
            bool sel = s == selectedSystem;
            var btn = UIKit.AddButton("Sys_" + s, systemsContent, data.systems[s].displayName + "   " + Mathf.RoundToInt(pct) + "%", () =>
            {
                selectedSystem = idx;
                selectedReq = -1;
                progress = 0f;
                RefreshUI();
            }, t, sel, 94f);
            btn.gameObject.AddComponent<LayoutElement>().preferredHeight = 94f;
        }

        var reqs = data.systems[selectedSystem].requirements;
        int target = TargetReq();
        for (int r = 0; r < reqs.Count; r++)
        {
            var req = reqs[r];
            if (req.item == null) continue;
            int rIdx = r;
            int have = VanRepairState.AvailableCount(req.item);
            bool done = VanRepairState.Remaining(selectedSystem, r) == 0;
            bool isTarget = r == target;

            var row = UIKit.NewRect("Req_" + r, reqsContent);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 112f;
            Color bgCol = isTarget
                ? (t != null ? t.accentRust : data.selectedColor)
                : (t != null ? t.slotColor : data.rowColor);
            var img = UIKit.AddPanel(row, bgCol);
            UIKit.AddBorder(row.gameObject, t, isTarget && t != null ? t.highlightAmber : (Color?)null);

            var btn = row.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => { UIKit.PlayClick(); selectedReq = rIdx; progress = 0f; RefreshUI(); });

            var vlg = row.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(20, 20, 14, 14);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var topLine = UIKit.NewRect("Top", row);
            var hlg = topLine.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            Color c = done ? (t != null ? t.textMuted : data.dimTextColor) : (have > 0 ? (t != null ? t.successGreen : data.inStockColor) : (t != null ? t.textLight : data.textColor));
            string tag = req.isKey ? "  [KEY PART]" : "";
            var n = UIKit.AddText("Name", topLine, req.item.displayName + "  " + VanRepairState.Installed(selectedSystem, r) + "/" + VanRepairState.Required(selectedSystem, r) + tag, UITextRole.Body, c, TextAlignmentOptions.MidlineLeft, true, t);
            n.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var st = UIKit.AddText("Stock", topLine, done ? "Done" : "In stock: " + have, UITextRole.Label, c, TextAlignmentOptions.MidlineRight, true, t);
            st.gameObject.AddComponent<LayoutElement>().preferredWidth = 220f;

            UIKit.AddText("Purpose", row, req.purpose, UITextRole.Small, t != null ? t.textLight : data.dimTextColor, TextAlignmentOptions.MidlineLeft, false, t);
        }

        hintTmp.text = target >= 0
            ? "Hold [E] — Install " + reqs[target].item.displayName
            : "No matching parts in stash or backpack";
        statusTmp.text = message;
    }

    static void Clear(RectTransform rt)
    {
        for (int i = rt.childCount - 1; i >= 0; i--)
        {
            var g = rt.GetChild(i).gameObject;
            g.SetActive(false);
            Destroy(g);
        }
    }
}
