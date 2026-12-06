using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Unified delayed (0.15s) cursor-following item tooltip with large icon, Subheading name,
/// Body description, size (1x1 / 2x2), and count. Clamped strictly inside 16:9 / 16:10 / 21:9 screen bounds.
/// </summary>
public class ItemTooltipUI : MonoBehaviour
{
    static ItemTooltipUI instance;

    Canvas canvas;
    RectTransform canvasRt;
    RectTransform panelRt;
    Image iconImg;
    TextMeshProUGUI nameTmp;
    TextMeshProUGUI descTmp;
    TextMeshProUGUI metaTmp;

    ItemData pendingItem;
    int pendingCount;
    float hoverStartTime;
    bool visible;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { instance = null; }

    static ItemTooltipUI Ensure()
    {
        if (instance == null)
        {
            var go = new GameObject("ItemTooltipUI");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ItemTooltipUI>();
        }
        return instance;
    }

    public static void RequestShow(ItemData item, int count)
    {
        if (item == null) { Hide(); return; }
        var ui = Ensure();
        if (ui.pendingItem == item && ui.pendingCount == count) return;
        ui.pendingItem = item;
        ui.pendingCount = Mathf.Max(1, count);
        ui.hoverStartTime = Time.unscaledTime;
        if (ui.visible) ui.Populate();
    }

    public static void Hide()
    {
        if (instance == null) return;
        instance.pendingItem = null;
        instance.visible = false;
        if (instance.panelRt != null) instance.panelRt.gameObject.SetActive(false);
    }

    public static void HideIfShowing(ItemData item)
    {
        if (instance != null && instance.pendingItem == item) Hide();
    }

    void Update()
    {
        if (pendingItem == null) return;

        float delay = UITheme.Current != null ? UITheme.Current.tooltipDelay : 0.15f;
        if (!visible && Time.unscaledTime - hoverStartTime >= delay)
        {
            if (canvas == null) BuildUI();
            Populate();
            panelRt.gameObject.SetActive(true);
            visible = true;
        }

        if (visible) UpdatePosition();
    }

    void Populate()
    {
        if (pendingItem == null || panelRt == null) return;
        UITheme t = UITheme.Current;
        Sprite sp = pendingItem.icon != null ? pendingItem.icon : (t != null ? t.fallbackItemIcon : null);
        iconImg.enabled = sp != null;
        iconImg.sprite = sp;

        nameTmp.text = pendingItem.displayName;
        string desc = !string.IsNullOrWhiteSpace(pendingItem.description)
            ? pendingItem.description
            : (pendingItem.isConsumable ? $"Restores {pendingItem.healAmount:0} HP." : $"{pendingItem.category} item.");
        descTmp.text = desc;

        string sizeLabel = pendingItem.slotsTaken >= 4 ? "2x2 (Heavy)" : "1x1";
        metaTmp.text = $"Size: {sizeLabel}   •   Qty: x{pendingCount}";
        LayoutRebuilder.ForceRebuildLayoutImmediate(panelRt);
    }

    void UpdatePosition()
    {
        if (panelRt == null || canvasRt == null || Mouse.current == null) return;
        Vector2 screenPos = Mouse.current.position.ReadValue();
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screenPos, null, out Vector2 local);

        Vector2 size = panelRt.rect.size;
        Rect cr = canvasRt.rect;

        float x = local.x + 26f;
        float y = local.y - 26f;

        if (x + size.x > cr.xMax - 16f) x = local.x - size.x - 26f;
        if (y - size.y < cr.yMin + 16f) y = local.y + size.y + 26f;

        x = Mathf.Clamp(x, cr.xMin + 16f, cr.xMax - size.x - 16f);
        y = Mathf.Clamp(y, cr.yMin + size.y + 16f, cr.yMax - 16f);

        panelRt.anchoredPosition = new Vector2(x, y);
    }

    void BuildUI()
    {
        UITheme t = UITheme.Current;
        canvas = UIKit.CreateAdaptiveCanvas("ItemTooltipCanvas", 320);
        DontDestroyOnLoad(canvas.gameObject);
        canvasRt = (RectTransform)canvas.transform;

        panelRt = UIKit.NewRect("TooltipPanel", canvas.transform);
        panelRt.anchorMin = panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.pivot = new Vector2(0f, 1f);
        float minW = t != null ? Mathf.Max(540f, t.tooltipMinWidth) : 540f;
        panelRt.sizeDelta = new Vector2(minW, 180f);
        var bg = UIKit.AddPanel(panelRt, t != null ? t.panelColor : new Color(0.08f, 0.09f, 0.11f, 0.96f));
        bg.raycastTarget = false;
        UIKit.AddBorder(panelRt.gameObject, t, t != null ? t.highlightAmber : (Color?)null);

        var csf = panelRt.gameObject.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var hlg = panelRt.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(24, 24, 20, 20);
        hlg.spacing = 20f;
        hlg.childAlignment = TextAnchor.UpperLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        var iconBox = UIKit.NewRect("IconBox", panelRt);
        var ile = iconBox.gameObject.AddComponent<LayoutElement>();
        ile.preferredWidth = 104f;
        ile.preferredHeight = 104f;
        UIKit.AddPanel(iconBox, t != null ? t.slotColor : new Color(0.14f, 0.17f, 0.20f, 1f)).raycastTarget = false;
        var iRt = UIKit.NewRect("Icon", iconBox);
        UIKit.Stretch(iRt, 8f);
        iconImg = iRt.gameObject.AddComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        var textCol = UIKit.NewRect("TextCol", panelRt);
        textCol.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        var vlg = textCol.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 8f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        nameTmp = UIKit.AddText("Name", textCol, "", UITextRole.Subheading, t != null ? t.highlightAmber : Color.yellow, TextAlignmentOptions.TopLeft, true, t);
        descTmp = UIKit.AddText("Desc", textCol, "", UITextRole.Body, t != null ? t.textLight : Color.white, TextAlignmentOptions.TopLeft, false, t);
        metaTmp = UIKit.AddText("Meta", textCol, "", UITextRole.Label, t != null ? t.secondarySage : Color.gray, TextAlignmentOptions.TopLeft, false, t);

        panelRt.gameObject.SetActive(false);
    }
}
