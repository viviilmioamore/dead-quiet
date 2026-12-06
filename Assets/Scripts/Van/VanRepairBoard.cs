using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Repair Board (uGUI + TMP + ThemedText). Adaptive 1920x1080 Canvas (85% x 88% panel, ScrollRect).
/// All typography, colors, padding (>=32), and spacing (>=16) come from UITheme.
/// </summary>
public class VanRepairBoard : VanPanelBase
{
    GameObject canvasGo;
    RectTransform content;
    Image totalFill;
    TextMeshProUGUI totalLabel;
    UIPanelAnimator panelAnim;

    protected override void OnOpened()
    {
        if (data == null || data.systems.Count == 0) { Close(); return; }
        if (canvasGo == null) BuildCanvas();
        canvasGo.SetActive(true);
        if (panelAnim != null) panelAnim.PlayOpen();
        PlayerController.InputLocked = true;
        VanRepairState.Changed += Refresh;
        Refresh();
    }

    protected override void OnClosed()
    {
        VanRepairState.Changed -= Refresh;
        PlayerController.InputLocked = false;
        if (canvasGo != null) canvasGo.SetActive(false);
    }

    void OnDestroy()
    {
        if (canvasGo != null) Destroy(canvasGo);
    }

    void BuildCanvas()
    {
        UITheme t = UITheme.Current;
        var canvas = UIKit.CreateAdaptiveCanvas("RepairBoardCanvas", 100);
        canvasGo = canvas.gameObject;

        var dim = UIKit.NewRect("Dim", canvas.transform);
        UIKit.Stretch(dim);
        UIKit.AddPanel(dim, t != null ? t.dimOverlayColor : new Color(0f, 0f, 0f, 0.78f));

        // 85% width x 88% height centered panel
        var panel = UIKit.NewRect("Panel", canvas.transform);
        panel.anchorMin = new Vector2(0.075f, 0.06f);
        panel.anchorMax = new Vector2(0.925f, 0.94f);
        panel.offsetMin = Vector2.zero;
        panel.offsetMax = Vector2.zero;
        UIKit.AddPanel(panel, t != null ? t.panelColor : data.panelColor);
        UIKit.AddBorder(panel.gameObject, t, t != null ? t.accentRust : (Color?)null);
        panelAnim = UIKit.AttachPanelAnimator(panel.gameObject, t);

        int pad = Mathf.RoundToInt(t != null ? t.panelPadding : 32f);
        float gap = t != null ? t.elementSpacing : 16f;

        // Header
        var header = UIKit.NewRect("Header", panel);
        header.anchorMin = new Vector2(0f, 1f);
        header.anchorMax = new Vector2(1f, 1f);
        header.pivot = new Vector2(0.5f, 1f);
        header.anchoredPosition = Vector2.zero;
        header.sizeDelta = new Vector2(0f, 96f);

        var title = UIKit.AddText("Title", header, "REPAIR BOARD", UITextRole.Heading, t != null ? t.highlightAmber : data.accentColor, TextAlignmentOptions.MidlineLeft, true, t);
        title.rectTransform.anchorMin = Vector2.zero;
        title.rectTransform.anchorMax = Vector2.one;
        title.rectTransform.offsetMin = new Vector2(pad, 0f);
        title.rectTransform.offsetMax = new Vector2(-110f, 0f);

        var closeBtn = UIKit.AddButton("CloseButton", header, "X", Close, t, true, 72f);
        var closeRt = (RectTransform)closeBtn.transform;
        closeRt.anchorMin = closeRt.anchorMax = closeRt.pivot = new Vector2(1f, 0.5f);
        closeRt.anchoredPosition = new Vector2(-pad, 0f);
        closeRt.sizeDelta = new Vector2(72f, 72f);

        // Total readiness row
        var total = UIKit.NewRect("TotalRow", panel);
        total.anchorMin = new Vector2(0f, 1f);
        total.anchorMax = new Vector2(1f, 1f);
        total.pivot = new Vector2(0.5f, 1f);
        total.anchoredPosition = new Vector2(0f, -96f);
        total.sizeDelta = new Vector2(0f, 68f);

        totalLabel = UIKit.AddText("TotalLabel", total, "", UITextRole.Subheading, t != null ? t.textLight : data.textColor, TextAlignmentOptions.MidlineLeft, true, t);
        totalLabel.rectTransform.anchorMin = Vector2.zero;
        totalLabel.rectTransform.anchorMax = new Vector2(0.45f, 1f);
        totalLabel.rectTransform.offsetMin = new Vector2(pad, 0f);
        totalLabel.rectTransform.offsetMax = Vector2.zero;

        var bar = NewBar("TotalBar", total, t, out totalFill);
        bar.anchorMin = new Vector2(0.46f, 0.5f);
        bar.anchorMax = new Vector2(1f, 0.5f);
        bar.offsetMin = new Vector2(0f, -16f);
        bar.offsetMax = new Vector2(-pad, 16f);

        // ScrollRect for systems
        var scrollRt = UIKit.NewRect("Scroll", panel);
        scrollRt.anchorMin = Vector2.zero;
        scrollRt.anchorMax = Vector2.one;
        scrollRt.offsetMin = new Vector2(pad, pad);
        scrollRt.offsetMax = new Vector2(-pad, -(96f + 68f + gap));
        var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();

        var viewport = UIKit.NewRect("Viewport", scrollRt);
        UIKit.Stretch(viewport);
        UIKit.AddPanel(viewport, new Color(0f, 0f, 0f, 0.001f));
        viewport.gameObject.AddComponent<RectMask2D>();

        content = UIKit.NewRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = gap;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 45f;
    }

    void Refresh()
    {
        if (canvasGo == null || content == null) return;

        float total = VanRepairState.TotalPercent();
        totalLabel.text = "Van Readiness: " + Mathf.RoundToInt(total) + "%";
        SetFill(totalFill, total);

        for (int i = content.childCount - 1; i >= 0; i--)
        {
            GameObject child = content.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }

        for (int s = 0; s < data.systems.Count; s++) BuildSystem(s);
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
    }

    void BuildSystem(int s)
    {
        var sys = data.systems[s];
        UITheme t = UITheme.Current;

        var block = UIKit.NewRect("System_" + sys.displayName, content);
        UIKit.AddPanel(block, t != null ? t.panelSecondaryColor : data.columnColor);
        UIKit.AddBorder(block.gameObject, t);
        var vlg = block.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(24, 24, 20, 20);
        vlg.spacing = 14f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var head = UIKit.NewRect("Head", block);
        var hh = head.gameObject.AddComponent<HorizontalLayoutGroup>();
        hh.spacing = 16f;
        hh.childAlignment = TextAnchor.MiddleLeft;
        hh.childControlWidth = true;
        hh.childControlHeight = true;
        hh.childForceExpandWidth = false;
        hh.childForceExpandHeight = false;

        var nameTmp = UIKit.AddText("Name", head, sys.displayName, UITextRole.Subheading, t != null ? t.highlightAmber : data.textColor, TextAlignmentOptions.MidlineLeft, true, t);
        nameTmp.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        float pct = VanRepairState.SystemPercent(s);
        var pctTmp = UIKit.AddText("Percent", head, Mathf.RoundToInt(pct) + "%", UITextRole.HudNumber, t != null ? t.textLight : data.textColor, TextAlignmentOptions.MidlineRight, true, t);
        pctTmp.gameObject.AddComponent<LayoutElement>().preferredWidth = 140f;

        var bar = NewBar("Bar", block, t, out Image fill);
        bar.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;
        SetFill(fill, pct);

        for (int r = 0; r < sys.requirements.Count; r++)
        {
            var req = sys.requirements[r];
            if (req.item == null) continue;

            bool done = VanRepairState.Remaining(s, r) == 0;
            bool inStash = !done && VanRepairState.StashCount(req.item) > 0;
            Color c = done
                ? (t != null ? t.textMuted : data.dimTextColor)
                : (inStash ? (t != null ? t.successGreen : data.inStockColor) : (t != null ? t.textLight : data.textColor));

            var row = UIKit.NewRect("Req_" + req.item.displayName, block);
            UIKit.AddPanel(row, t != null ? t.slotColor : data.rowColor);
            var rv = row.gameObject.AddComponent<VerticalLayoutGroup>();
            rv.padding = new RectOffset(18, 18, 14, 14);
            rv.spacing = 6f;
            rv.childControlWidth = true;
            rv.childControlHeight = true;
            rv.childForceExpandWidth = true;
            rv.childForceExpandHeight = false;

            var line = UIKit.NewRect("Line", row);
            var lh = line.gameObject.AddComponent<HorizontalLayoutGroup>();
            lh.spacing = 16f;
            lh.childAlignment = TextAnchor.MiddleLeft;
            lh.childControlWidth = true;
            lh.childControlHeight = true;
            lh.childForceExpandWidth = false;
            lh.childForceExpandHeight = false;

            string key = req.isKey ? "  [KEY PART]" : "";
            var itemTmp = UIKit.AddText("Item", line, req.item.displayName + "  " + VanRepairState.Installed(s, r) + "/" + VanRepairState.Required(s, r) + key,
                UITextRole.Body, c, TextAlignmentOptions.MidlineLeft, true, t);
            itemTmp.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var whereTmp = UIKit.AddText("Where", line, "Where: " + req.whereHint,
                UITextRole.Label, t != null ? t.secondarySage : c, TextAlignmentOptions.MidlineRight, false, t);
            whereTmp.gameObject.AddComponent<LayoutElement>().preferredWidth = 560f;

            UIKit.AddText("Purpose", row, req.purpose, UITextRole.Small, t != null ? t.textMuted : data.dimTextColor, TextAlignmentOptions.MidlineLeft, false, t);
        }
    }

    RectTransform NewBar(string name, Transform parent, UITheme t, out Image fill)
    {
        var bg = UIKit.NewRect(name, parent);
        UIKit.AddPanel(bg, new Color(0.04f, 0.05f, 0.06f, 1f));
        var f = UIKit.NewRect("Fill", bg);
        f.anchorMin = Vector2.zero;
        f.anchorMax = Vector2.one;
        f.offsetMin = new Vector2(3f, 3f);
        f.offsetMax = new Vector2(-3f, -3f);
        fill = UIKit.AddPanel(f, t != null ? t.accentRust : data.barFill);
        return bg;
    }

    void SetFill(Image fill, float percent)
    {
        var rt = (RectTransform)fill.transform;
        rt.anchorMax = new Vector2(Mathf.Clamp01(percent / 100f), 1f);
        UITheme t = UITheme.Current;
        fill.color = percent >= 99.99f
            ? (t != null ? t.successGreen : data.barDone)
            : (t != null ? t.accentRust : data.barFill);
    }
}
