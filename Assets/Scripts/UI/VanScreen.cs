using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Van screen controller (uGUI). The static layout (zones, panels, buttons) lives in the Van scene;
// the lists (stash, loadout, parts, recipes) are filled here from PlayerStash + the config assets.
public class VanScreen : MonoBehaviour
{
    [Header("Config assets")]
    public VanConfig config;
    public InventoryConfig inventoryConfig;
    public Font font;

    [Header("Driver seat")]
    public RectTransform readinessFill;
    public Text readinessText;
    public Text finalUnlockedLabel;
    public RectTransform partsContainer;

    [Header("Workbench")]
    public Button workbenchButton;
    public GameObject craftPanel;
    public RectTransform recipeContainer;
    public Button craftCloseButton;

    [Header("Cargo")]
    public RectTransform stashContainer;
    public RectTransform loadoutContainer;
    public Text loadoutHeader;
    public Text hintText;
    public Button startRaidButton;

    void Awake()
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Time.timeScale = 1f;
    }

    void Start()
    {
        if (config == null || inventoryConfig == null)
        {
            Debug.LogError("VanScreen: assign VanConfig and InventoryConfig.");
            return;
        }

        StyleButton(workbenchButton);
        StyleButton(startRaidButton);
        StyleButton(craftCloseButton);

        workbenchButton.onClick.AddListener(() => { craftPanel.SetActive(true); Refresh(); });
        craftCloseButton.onClick.AddListener(() => { craftPanel.SetActive(false); });
        startRaidButton.onClick.AddListener(RaidFlow.LoadRaid);

        craftPanel.SetActive(false);
        finalUnlockedLabel.text = config.finalUnlockedText;
        PlayerStash.Changed += Refresh;
        Refresh();
    }

    void OnDestroy()
    {
        PlayerStash.Changed -= Refresh;
    }

    // ---------------- refresh ----------------

    void Refresh()
    {
        RefreshDriverSeat();
        RefreshCargo();
        if (craftPanel.activeSelf) RefreshRecipes();
    }

    void RefreshDriverSeat()
    {
        float percent = PlayerStash.Readiness();
        readinessFill.anchorMax = new Vector2(Mathf.Clamp01(percent / 100f), 1f);
        readinessText.text = "READINESS  " + Mathf.RoundToInt(percent) + "%";
        finalUnlockedLabel.gameObject.SetActive(percent >= config.finalReadinessPercent);

        Clear(partsContainer);
        foreach (KeyPartData part in config.keyParts)
        {
            if (part == null) continue;
            bool installed = PlayerStash.IsInstalled(part);
            bool inStash = part.item != null && PlayerStash.CountOf(part.item) > 0;

            RectTransform row = NewRow(partsContainer, config.rowHeight);
            AddLabel(row, part.displayName + "  +" + Mathf.RoundToInt(part.readinessPercent) + "%", config.bodyFontSize, config.textPrimary, -1f, TextAnchor.MiddleLeft);
            AddLabel(row, installed ? "INSTALLED" : (inStash ? "IN STASH" : "NOT INSTALLED"), config.smallFontSize,
                installed ? config.accent : config.textDim, 150f, TextAnchor.MiddleRight);

            KeyPartData captured = part;
            Button install = AddButton(row, "Install", 100f, () => { PlayerStash.InstallPart(captured); Refresh(); });
            install.interactable = !installed && inStash;
        }
    }

    void RefreshCargo()
    {
        int limit = inventoryConfig.slotCount;
        loadoutHeader.text = "LOADOUT  " + PlayerStash.LoadoutSlotsUsed() + "/" + limit + " slots";

        Clear(stashContainer);
        if (PlayerStash.Entries.Count == 0) AddEmptyNote(stashContainer, "(stash is empty)");
        foreach (PlayerStash.Entry e in PlayerStash.Entries)
        {
            ItemData item = e.item;
            AddClickRow(stashContainer, item.displayName, "x" + e.count, () =>
            {
                if (!PlayerStash.MoveToLoadout(item, limit)) hintText.text = "Loadout is full (" + limit + " backpack slots).";
                else hintText.text = "";
                Refresh();
            });
        }

        Clear(loadoutContainer);
        if (PlayerStash.Loadout.Count == 0) AddEmptyNote(loadoutContainer, "(nothing selected)");
        foreach (PlayerStash.Entry e in PlayerStash.Loadout)
        {
            ItemData item = e.item;
            AddClickRow(loadoutContainer, item.displayName, "x" + e.count, () =>
            {
                PlayerStash.MoveFromLoadout(item);
                hintText.text = "";
                Refresh();
            });
        }
    }

    void RefreshRecipes()
    {
        Clear(recipeContainer);
        foreach (Recipe recipe in config.recipes)
        {
            if (recipe == null) continue;
            bool can = PlayerStash.CanCraft(recipe);

            string needs = "";
            foreach (Recipe.Ingredient input in recipe.inputs)
            {
                if (input.item == null) continue;
                if (needs.Length > 0) needs += ",  ";
                needs += input.item.displayName + " " + PlayerStash.CountOf(input.item) + "/" + input.count;
            }

            RectTransform row = NewRow(recipeContainer, config.rowHeight + 14f);
            string outText = recipe.output != null ? recipe.output.displayName + " x" + recipe.outputCount : "?";
            AddLabel(row, outText, config.bodyFontSize, config.textPrimary, 220f, TextAnchor.MiddleLeft);
            AddLabel(row, needs, config.smallFontSize, config.textDim, -1f, TextAnchor.MiddleLeft);
            AddLabel(row, can ? "Available" : "Not enough", config.smallFontSize, can ? config.accent : config.textDim, 130f, TextAnchor.MiddleRight);

            Recipe captured = recipe;
            Button craft = AddButton(row, "Craft", 110f, () => { PlayerStash.Craft(captured); Refresh(); });
            craft.interactable = can;
        }
    }

    // ---------------- UI building blocks ----------------

    static void Clear(RectTransform container)
    {
        for (int i = container.childCount - 1; i >= 0; i--)
        {
            GameObject child = container.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
    }

    RectTransform NewRow(RectTransform parent, float height)
    {
        var go = new GameObject("Row", typeof(RectTransform), typeof(Image), typeof(LayoutElement), typeof(HorizontalLayoutGroup));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = config.rowColor;
        go.GetComponent<LayoutElement>().preferredHeight = height;

        var h = go.GetComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset((int)config.margin, (int)config.margin, 4, 4);
        h.spacing = config.margin;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        return (RectTransform)go.transform;
    }

    Text AddLabel(RectTransform row, string text, int size, Color color, float width, TextAnchor anchor)
    {
        var go = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
        go.transform.SetParent(row, false);

        var t = go.GetComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = anchor;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;

        var le = go.GetComponent<LayoutElement>();
        if (width > 0f) le.preferredWidth = width;
        else le.flexibleWidth = 1f;
        return t;
    }

    Button AddButton(RectTransform row, string label, float width, Action onClick)
    {
        var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(row, false);
        go.GetComponent<LayoutElement>().preferredWidth = width;

        var b = go.GetComponent<Button>();
        b.targetGraphic = go.GetComponent<Image>();
        b.onClick.AddListener(() => onClick());
        StyleButton(b);

        var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
        textGo.transform.SetParent(go.transform, false);
        var rt = (RectTransform)textGo.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        var t = textGo.GetComponent<Text>();
        t.font = font;
        t.text = label;
        t.fontSize = config.smallFontSize;
        t.color = config.textOnAccent;
        t.alignment = TextAnchor.MiddleCenter;
        t.raycastTarget = false;
        return b;
    }

    // A whole row that is a button (used for Stash / Loadout lists): hover highlights it.
    void AddClickRow(RectTransform parent, string name, string count, Action onClick)
    {
        RectTransform row = NewRow(parent, config.rowHeight);
        var b = row.gameObject.AddComponent<Button>();
        b.targetGraphic = row.GetComponent<Image>();
        row.GetComponent<Image>().color = Color.white;
        ColorBlock cb = b.colors;
        cb.normalColor = config.rowColor;
        cb.highlightedColor = config.rowHover;
        cb.pressedColor = config.accentPressed;
        cb.selectedColor = config.rowColor;
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        b.colors = cb;
        b.onClick.AddListener(() => onClick());

        AddLabel(row, name, config.bodyFontSize, config.textPrimary, -1f, TextAnchor.MiddleLeft);
        AddLabel(row, count, config.bodyFontSize, config.accent, 70f, TextAnchor.MiddleRight);
    }

    void AddEmptyNote(RectTransform parent, string text)
    {
        RectTransform row = NewRow(parent, config.rowHeight);
        row.GetComponent<Image>().color = Color.clear;
        AddLabel(row, text, config.smallFontSize, config.textDim, -1f, TextAnchor.MiddleLeft);
    }

    // Accent button with hover/pressed/disabled colors from the config (used for static and dynamic buttons).
    void StyleButton(Button b)
    {
        if (b == null) return;
        b.transition = Selectable.Transition.ColorTint;
        var img = b.GetComponent<Image>();
        if (img != null) img.color = Color.white;

        ColorBlock cb = b.colors;
        cb.normalColor = config.accent;
        cb.highlightedColor = config.accentHover;
        cb.pressedColor = config.accentPressed;
        cb.selectedColor = config.accent;
        cb.disabledColor = config.disabled;
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        b.colors = cb;
    }
}
