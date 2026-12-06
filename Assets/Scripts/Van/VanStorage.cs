using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Storage racks inside the van (uGUI + TMP + ThemedText). Adaptive 85% x 88% panel with dual ScrollRects,
/// large clickable item rows, Unload All button (>=90px x 320px), and large Body tooltip (>=520px).
/// </summary>
[RequireComponent(typeof(Interactable))]
public class VanStorage : MonoBehaviour
{
    public VanStorageConfig config;

    Interactable interactable;
    bool open;
    string message = "";

    readonly List<KeyValuePair<ItemData, int>> cachedBackpack = new List<KeyValuePair<ItemData, int>>();
    readonly List<KeyValuePair<ItemData, int>> cachedStorage = new List<KeyValuePair<ItemData, int>>();
    int cachedBackpackUsed;
    int cachedBackpackCapacity;
    int cachedStashUsed;

    GameObject canvasGo;
    RectTransform bpContent;
    RectTransform stashContent;
    TextMeshProUGUI bpHeaderTmp;
    TextMeshProUGUI stashHeaderTmp;
    TextMeshProUGUI messageTmp;
    RectTransform tooltipRt;
    TextMeshProUGUI tooltipTmp;
    UIPanelAnimator panelAnim;

    void OnEnable()
    {
        interactable = GetComponent<Interactable>();
        interactable.Interacted += OnInteracted;
    }

    void OnDisable()
    {
        if (interactable != null) interactable.Interacted -= OnInteracted;
        Close();
    }

    void OnDestroy()
    {
        if (canvasGo != null) Destroy(canvasGo);
    }

    void OnInteracted(Interactable _)
    {
        if (open) Close();
        else Open();
    }

    void Open()
    {
        if (config == null) return;
        open = true;
        message = "";
        PlayerController.InputLocked = true;
        if (canvasGo == null) BuildCanvas();
        canvasGo.SetActive(true);
        if (panelAnim != null) panelAnim.PlayOpen();
        RefreshUI();
    }

    void Close()
    {
        if (!open) return;
        open = false;
        PlayerController.InputLocked = false;
        if (canvasGo != null) canvasGo.SetActive(false);
        HideTooltip();
    }

    void Update()
    {
        if (!open) return;
        float maxDist = (interactable.config != null ? interactable.config.interactRange : 1.3f)
                        + (config != null ? config.closeExtraDistance : 0.6f);
        if (KeyInput.CancelPressed() || interactable.DistanceToPlayer() > maxDist) Close();
    }

    void BuildCanvas()
    {
        UITheme t = UITheme.Current;
        var canvas = UIKit.CreateAdaptiveCanvas("VanStorageCanvas", 105);
        canvasGo = canvas.gameObject;

        var dim = UIKit.NewRect("Dim", canvas.transform);
        UIKit.Stretch(dim);
        UIKit.AddPanel(dim, t != null ? t.dimOverlayColor : new Color(0f, 0f, 0f, 0.78f));

        var panel = UIKit.NewRect("Panel", canvas.transform);
        panel.anchorMin = new Vector2(0.075f, 0.06f);
        panel.anchorMax = new Vector2(0.925f, 0.94f);
        panel.offsetMin = Vector2.zero;
        panel.offsetMax = Vector2.zero;
        UIKit.AddPanel(panel, t != null ? t.panelColor : config.panelColor);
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

        var title = UIKit.AddText("Title", header, "STORAGE RACKS", UITextRole.Heading, t != null ? t.highlightAmber : config.accentColor, TextAlignmentOptions.MidlineLeft, true, t);
        title.rectTransform.anchorMin = Vector2.zero;
        title.rectTransform.anchorMax = Vector2.one;
        title.rectTransform.offsetMin = new Vector2(pad, 0f);
        title.rectTransform.offsetMax = new Vector2(-110f, 0f);

        var closeBtn = UIKit.AddButton("CloseBtn", header, "X", Close, t, true, 72f);
        var closeRt = (RectTransform)closeBtn.transform;
        closeRt.anchorMin = closeRt.anchorMax = closeRt.pivot = new Vector2(1f, 0.5f);
        closeRt.anchoredPosition = new Vector2(-pad, 0f);
        closeRt.sizeDelta = new Vector2(72f, 72f);

        // Two equal columns (Backpack left, Stash right)
        float bodyTop = 96f + gap;
        float bodyBottom = 136f;

        BuildColumn("BackpackCol", panel, new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(pad, bodyBottom), new Vector2(-gap * 0.5f, -bodyTop), t, out bpHeaderTmp, out bpContent);
        BuildColumn("StashCol", panel, new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(gap * 0.5f, bodyBottom), new Vector2(-pad, -bodyTop), t, out stashHeaderTmp, out stashContent);

        // Bottom bar: Unload All button (>= 90px x 320px) + status message
        var unloadBtn = UIKit.AddButton("UnloadAllBtn", panel, "Unload All", OnUnloadAll, t, true, 90f);
        var uRt = (RectTransform)unloadBtn.transform;
        uRt.anchorMin = uRt.anchorMax = uRt.pivot = new Vector2(0f, 0f);
        uRt.anchoredPosition = new Vector2(pad, pad * 0.7f);
        uRt.sizeDelta = new Vector2(340f, 90f);

        messageTmp = UIKit.AddText("StatusMsg", panel, "", UITextRole.Body, t != null ? t.highlightAmber : Color.yellow, TextAlignmentOptions.MidlineLeft, true, t);
        messageTmp.rectTransform.anchorMin = new Vector2(0f, 0f);
        messageTmp.rectTransform.anchorMax = new Vector2(1f, 0f);
        messageTmp.rectTransform.offsetMin = new Vector2(pad + 360f, pad * 0.7f);
        messageTmp.rectTransform.offsetMax = new Vector2(-pad, pad * 0.7f + 90f);

        // Tooltip (width >= 520px, Body font 34px)
        tooltipRt = UIKit.NewRect("Tooltip", canvas.transform);
        tooltipRt.anchorMin = tooltipRt.anchorMax = new Vector2(0.5f, 0f);
        tooltipRt.pivot = new Vector2(0.5f, 0f);
        tooltipRt.anchoredPosition = new Vector2(0f, 24f);
        tooltipRt.sizeDelta = new Vector2(t != null ? Mathf.Max(520f, t.tooltipMinWidth) : 540f, 110f);
        UIKit.AddPanel(tooltipRt, t != null ? t.panelColor : new Color(0.08f, 0.09f, 0.11f, 0.96f));
        UIKit.AddBorder(tooltipRt.gameObject, t, t != null ? t.highlightAmber : (Color?)null);
        tooltipTmp = UIKit.AddText("TooltipText", tooltipRt, "", UITextRole.Body, t != null ? t.textLight : Color.white, TextAlignmentOptions.Center, false, t);
        UIKit.Stretch(tooltipTmp.rectTransform, 14f);
        tooltipRt.gameObject.SetActive(false);
    }

    static void BuildColumn(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, UITheme t, out TextMeshProUGUI headerTmp, out RectTransform content)
    {
        var box = UIKit.NewRect(name, parent);
        box.anchorMin = aMin;
        box.anchorMax = aMax;
        box.offsetMin = oMin;
        box.offsetMax = oMax;
        UIKit.AddPanel(box, t != null ? t.panelSecondaryColor : new Color(0.11f, 0.14f, 0.16f, 0.96f));
        UIKit.AddBorder(box.gameObject, t);

        headerTmp = UIKit.AddText("Header", box, "", UITextRole.Label, t != null ? t.highlightAmber : Color.yellow, TextAlignmentOptions.MidlineLeft, true, t);
        headerTmp.rectTransform.anchorMin = new Vector2(0f, 1f);
        headerTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
        headerTmp.rectTransform.pivot = new Vector2(0.5f, 1f);
        headerTmp.rectTransform.offsetMin = new Vector2(18f, -54f);
        headerTmp.rectTransform.offsetMax = new Vector2(-18f, -4f);

        var scrollRt = UIKit.NewRect("Scroll", box);
        scrollRt.anchorMin = Vector2.zero;
        scrollRt.anchorMax = Vector2.one;
        scrollRt.offsetMin = new Vector2(14f, 14f);
        scrollRt.offsetMax = new Vector2(-14f, -58f);
        var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();

        var vp = UIKit.NewRect("Viewport", scrollRt);
        UIKit.Stretch(vp);
        UIKit.AddPanel(vp, new Color(0f, 0f, 0f, 0.001f));
        vp.gameObject.AddComponent<RectMask2D>();

        content = UIKit.NewRect("Content", vp);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        var vlg = content.gameObject.AddComponent<GridLayoutGroup>();
        float slotSz = t != null ? Mathf.Max(120f, t.inventorySlotSize) : 120f;
        vlg.cellSize = new Vector2(slotSz, slotSz);
        vlg.spacing = new Vector2(14f, 14f);
        vlg.padding = new RectOffset(8, 8, 8, 8);
        vlg.constraint = GridLayoutGroup.Constraint.Flexible;
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = vp;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 45f;
    }

    void RefreshUI()
    {
        cachedBackpack.Clear();
        cachedStorage.Clear();

        PlayerInventory inv = PlayerInventory.Instance;
        if (inv != null)
        {
            cachedBackpackUsed = inv.UsedSlots;
            cachedBackpackCapacity = inv.config != null ? inv.config.slotCount : 6;
            var counts = new Dictionary<ItemData, int>();
            foreach (var sl in inv.Slots)
            {
                if (sl == null || sl.item == null) continue;
                counts.TryGetValue(sl.item, out int n);
                counts[sl.item] = n + Mathf.Max(1, sl.count);
            }
            foreach (var kv in counts) cachedBackpack.Add(kv);
        }
        else { cachedBackpackUsed = 0; cachedBackpackCapacity = 0; }

        cachedStashUsed = 0;
        foreach (var e in PlayerStash.Entries)
        {
            if (e.item != null && e.count > 0)
            {
                cachedStorage.Add(new KeyValuePair<ItemData, int>(e.item, e.count));
                cachedStashUsed += e.item.stackable ? Mathf.CeilToInt((float)e.count / Mathf.Max(1, e.item.maxStack)) : e.item.slotsTaken * e.count;
            }
        }

        if (canvasGo == null) return;
        UITheme t = UITheme.Current;

        bpHeaderTmp.text = $"Backpack  {cachedBackpackUsed}/{cachedBackpackCapacity}  (click to store)";
        stashHeaderTmp.text = $"Stash  {cachedStashUsed}/{config.capacitySlots}  (click to take)";
        messageTmp.text = message;

        Clear(bpContent);
        foreach (var kv in cachedBackpack)
            AddItemRow(bpContent, kv.Key, kv.Value, t, () =>
            {
                if (inv == null) return;
                message = PlayerStash.StoreFromBackpack(inv, kv.Key, config.capacitySlots) ? "" : "Stash full";
                RefreshUI();
            });

        Clear(stashContent);
        foreach (var kv in cachedStorage)
            AddItemRow(stashContent, kv.Key, kv.Value, t, () =>
            {
                if (inv == null) return;
                message = PlayerStash.TakeToBackpack(inv, kv.Key) ? "" : "Backpack full";
                RefreshUI();
            });
    }

    void AddItemRow(RectTransform parent, ItemData item, int count, UITheme t, System.Action onClick)
    {
        float slotSz = t != null ? Mathf.Max(120f, t.inventorySlotSize) : 120f;
        float iconPad = Mathf.Max(8f, (slotSz - (t != null ? t.inventoryIconSize : 96f)) * 0.5f);
        var view = ItemIconView.Create(parent, slotSz, slotSz, iconPad, true, t);
        view.Bind(item, count);

        var btn = view.gameObject.AddComponent<Button>();
        btn.targetGraphic = view.backgroundImage;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = t != null ? t.highlightAmber : Color.yellow;
        cb.pressedColor = t != null ? t.accentRust : Color.gray;
        btn.colors = cb;
        btn.onClick.AddListener(() => { UIKit.PlayClick(); ItemTooltipUI.Hide(); onClick(); });
    }

    void HideTooltip() => ItemTooltipUI.Hide();

    void OnUnloadAll()
    {
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null) return;
        PlayerStash.StoreAllFromBackpack(inv, config.capacitySlots, out int moved, out int skippedFull);
        if (skippedFull > 0 && moved > 0) message = "Unloaded: " + moved + ". Stash full";
        else if (skippedFull > 0) message = "Stash full";
        else if (moved > 0) message = "Unloaded: " + moved;
        else message = "Nothing to unload";
        RefreshUI();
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
