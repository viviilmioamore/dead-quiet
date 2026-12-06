using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Adaptive uGUI + TMP icon-only Backpack bar (>= 120x120 slots, 96px icons, 2x2 items stretched
/// across 4 cells with Preserve Aspect = true) and Icon Loot Pickup Toast (icon + "+1").
/// </summary>
public class InventoryIconHUD : MonoBehaviour
{
    static InventoryIconHUD instance;

    Canvas canvas;
    GameObject backpackPanel;
    TextMeshProUGUI headerTmp;
    RectTransform slotsRow;

    // Loot pickup toast (icon + "+1")
    RectTransform pickupRoot;
    Image pickupIcon;
    TextMeshProUGUI pickupCountTmp;
    CanvasGroup pickupCg;
    float pickupUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { instance = null; }

    public static InventoryIconHUD Ensure()
    {
        if (instance == null)
        {
            var go = new GameObject("InventoryIconHUD");
            instance = go.AddComponent<InventoryIconHUD>();
        }
        return instance;
    }

    void OnEnable() => PlayerInventory.ItemLooted += OnItemLooted;
    void OnDisable() => PlayerInventory.ItemLooted -= OnItemLooted;

    void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
        if (instance == this) instance = null;
    }

    public void SetBackpackVisible(bool visible, PlayerInventory inv)
    {
        if (canvas == null) BuildCanvas();
        if (backpackPanel != null) backpackPanel.SetActive(visible);
        if (visible && inv != null) RebuildBackpack(inv);
        else ItemTooltipUI.Hide();
    }

    public void RebuildBackpack(PlayerInventory inv)
    {
        if (inv == null || inv.config == null || backpackPanel == null || !backpackPanel.activeSelf) return;
        UITheme t = UITheme.Current;

        int cap = inv.config.slotCount;
        float slotSz = t != null ? Mathf.Max(120f, t.inventorySlotSize) : 120f;
        float iconPad = Mathf.Max(8f, (slotSz - (t != null ? t.inventoryIconSize : 96f)) * 0.5f);
        float gap = 12f;

        headerTmp.text = $"Backpack  {inv.UsedSlots}/{cap}    [H] Use Bandage";

        for (int i = slotsRow.childCount - 1; i >= 0; i--)
        {
            var g = slotsRow.GetChild(i).gameObject;
            g.SetActive(false);
            Destroy(g);
        }

        int slotIdx = 0;
        foreach (var st in inv.Slots)
        {
            if (st == null || st.item == null) continue;
            int span = Mathf.Clamp(st.item.slotsTaken, 1, Mathf.Max(1, cap - slotIdx));
            float w = span * slotSz + (span - 1) * gap;
            var view = ItemIconView.Create(slotsRow, w, slotSz, iconPad, true, t);
            var le = view.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = w;
            le.preferredHeight = slotSz;
            view.Bind(st.item, st.count);
            slotIdx += span;
            if (slotIdx >= cap) break;
        }

        for (int i = slotIdx; i < cap; i++)
        {
            var empty = ItemIconView.Create(slotsRow, slotSz, slotSz, iconPad, false, t);
            var le = empty.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = slotSz;
            le.preferredHeight = slotSz;
            empty.Bind(null, 0);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)backpackPanel.transform);
    }

    void OnItemLooted(ItemData item)
    {
        if (item == null) return;
        if (canvas == null) BuildCanvas();
        UITheme t = UITheme.Current;
        Sprite sp = item.icon != null ? item.icon : (t != null ? t.fallbackItemIcon : null);
        pickupIcon.enabled = sp != null;
        pickupIcon.sprite = sp;
        pickupCountTmp.text = "+1";
        pickupUntil = Time.unscaledTime + 2.4f;
        pickupRoot.gameObject.SetActive(true);
        pickupCg.alpha = 1f;
    }

    void Update()
    {
        if (pickupRoot != null && pickupRoot.gameObject.activeSelf)
        {
            float rem = pickupUntil - Time.unscaledTime;
            if (rem <= 0f) pickupRoot.gameObject.SetActive(false);
            else if (rem < 0.4f) pickupCg.alpha = rem / 0.4f;
        }
    }

    void BuildCanvas()
    {
        UITheme t = UITheme.Current;
        canvas = UIKit.CreateAdaptiveCanvas("InventoryIconHUDCanvas", 80);

        // Backpack panel (bottom-center)
        var panel = UIKit.NewRect("BackpackPanel", canvas.transform);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0f);
        panel.anchoredPosition = new Vector2(0f, 36f);
        UIKit.AddPanel(panel, t != null ? t.panelColor : new Color(0.08f, 0.09f, 0.11f, 0.92f));
        UIKit.AddBorder(panel.gameObject, t, t != null ? t.accentRust : (Color?)null);

        var csf = panel.gameObject.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var vlg = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        int pad = Mathf.RoundToInt(t != null ? t.panelPadding * 0.75f : 24f);
        vlg.padding = new RectOffset(pad, pad, 16, 20);
        vlg.spacing = 14f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;

        headerTmp = UIKit.AddText("Header", panel, "Backpack", UITextRole.Label, t != null ? t.highlightAmber : Color.yellow, TextAlignmentOptions.Center, true, t);
        headerTmp.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

        slotsRow = UIKit.NewRect("SlotsRow", panel);
        var hlg = slotsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        backpackPanel = panel.gameObject;
        backpackPanel.SetActive(false);

        // Loot Pickup Toast (bottom-left above bars, icon + "+1")
        pickupRoot = UIKit.NewRect("LootPickupToast", canvas.transform);
        pickupRoot.anchorMin = pickupRoot.anchorMax = pickupRoot.pivot = new Vector2(0f, 0f);
        pickupRoot.anchoredPosition = new Vector2(28f, 210f);
        pickupRoot.sizeDelta = new Vector2(200f, 96f);
        UIKit.AddPanel(pickupRoot, t != null ? t.panelColor : new Color(0.08f, 0.09f, 0.11f, 0.92f)).raycastTarget = false;
        UIKit.AddBorder(pickupRoot.gameObject, t, t != null ? t.highlightAmber : (Color?)null);
        pickupCg = pickupRoot.gameObject.AddComponent<CanvasGroup>();

        var ph = pickupRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
        ph.padding = new RectOffset(14, 18, 10, 10);
        ph.spacing = 14f;
        ph.childAlignment = TextAnchor.MiddleCenter;
        ph.childControlWidth = true;
        ph.childControlHeight = true;
        ph.childForceExpandWidth = false;

        var piRt = UIKit.NewRect("Icon", pickupRoot);
        var ple = piRt.gameObject.AddComponent<LayoutElement>();
        ple.preferredWidth = 72f;
        ple.preferredHeight = 72f;
        pickupIcon = piRt.gameObject.AddComponent<Image>();
        pickupIcon.preserveAspect = true;
        pickupIcon.raycastTarget = false;

        pickupCountTmp = UIKit.AddText("PlusOne", pickupRoot, "+1", UITextRole.HudNumber, t != null ? t.highlightAmber : Color.yellow, TextAlignmentOptions.MidlineLeft, true, t);
        pickupCountTmp.gameObject.AddComponent<LayoutElement>().preferredWidth = 80f;

        pickupRoot.gameObject.SetActive(false);
    }
}
