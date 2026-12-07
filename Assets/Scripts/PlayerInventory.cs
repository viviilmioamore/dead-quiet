using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Backpack with limited slots + simple on-screen UI (IMGUI, temporary) + bandage use.
// Supports stackable items (ammo, crafting materials) and non-stackable items.
// Put this on the Player object.
public class PlayerInventory : MonoBehaviour
{
    public static PlayerInventory Instance { get; private set; }

    /// <summary>Raised when the player picks an item up in a raid (loot containers, test item). Used by the city map.</summary>
    public static event System.Action<ItemData> ItemLooted;
    public static void RaiseLooted(ItemData item) => ItemLooted?.Invoke(item);

    /// <summary>Raised whenever items are added to or removed from this backpack.</summary>
    public event System.Action Changed;

    [Header("Settings")]
    public InventoryConfig config;

    [Header("Testing")]
    public ItemData testItem; // right click the component header > "Add Test Item" in Play mode

    // ---- Stack-based storage ----
    // Each entry is one inventory slot: either a single non-stackable item, or a stack.
    public class InventorySlot
    {
        public ItemData item;
        public int count; // 1 for non-stackable; 1..maxStack for stackable
        public InventorySlot(ItemData item, int count = 1) { this.item = item; this.count = count; }
    }

    readonly List<InventorySlot> slots = new List<InventorySlot>();
    PlayerHealth health;
    bool showInventory;
    string message = "";
    float messageUntil;
    bool isUsing;
    float useProgress;
    float useDuration = 1f;
    GUIStyle centeredStyle;
    GUIStyle smallStyle;

    /// <summary>Read-only access to inventory slots (for LootContainer UI etc.)</summary>
    public IReadOnlyList<InventorySlot> Slots => slots;

    public int UsedSlots
    {
        get
        {
            int sum = 0;
            foreach (var s in slots)
                if (s.item != null) sum += Mathf.Max(1, s.item.slotsTaken);
            return sum;
        }
    }

    void Awake()
    {
        Instance = this;
        health = GetComponent<PlayerHealth>();
        if (config == null) Debug.LogError("PlayerInventory: assign an InventoryConfig asset!");
        if (health == null) Debug.LogWarning("PlayerInventory: no Health component on the player.");
    }

    void Start()
    {
        // Items picked as Loadout in the van go into the backpack at raid start.
        PlayerStash.DeliverLoadout(this);
        var hud = InventoryIconHUD.Ensure();
        Changed += () => { if (showInventory && hud != null) hud.RebuildBackpack(this); };
    }

    void Update()
    {
        if (KeyInput.InventoryPressed())
        {
            showInventory = !showInventory;
            InventoryIconHUD.Ensure().SetBackpackVisible(showInventory, this);
        }
        if (KeyInput.UseConsumablePressed() && !isUsing) TryUseConsumable();
    }

    public bool CanAdd(ItemData item)
    {
        if (item == null || config == null) return false;
        // If the item is stackable, check if an existing stack has room
        if (item.stackable)
        {
            foreach (var s in slots)
            {
                if (s.item == item && s.count < item.maxStack) return true;
            }
        }
        // Otherwise we need a free slot
        return UsedSlots + Mathf.Max(1, item.slotsTaken) <= config.slotCount;
    }

    // silent = true: no on-screen message (a container shows one summary message instead)
    public bool TryAdd(ItemData item, bool silent = false)
    {
        if (item == null || config == null) return false;

        // Try to stack into an existing slot first
        if (item.stackable)
        {
            foreach (var s in slots)
            {
                if (s.item == item && s.count < item.maxStack)
                {
                    s.count++;
                    Changed?.Invoke();
                    AudioManager.Instance.Play(item.category == ItemCategory.KeyPart ? "pickup_key_part" : "pickup_item");
                    if (!silent) Notify("Picked up: " + item.displayName);
                    return true;
                }
            }
        }

        // Need a new slot
        if (UsedSlots + Mathf.Max(1, item.slotsTaken) > config.slotCount)
        {
            AudioManager.Instance.Play("inventory_full");
            if (!silent) Notify("Backpack is full!");
            return false;
        }
        slots.Add(new InventorySlot(item, 1));
        Changed?.Invoke();
        AudioManager.Instance.Play(item.category == ItemCategory.KeyPart ? "pickup_key_part" : "pickup_item");
        if (!silent) Notify("Picked up: " + item.displayName);
        return true;
    }

    /// <summary>Remove one copy of the given item from inventory. Returns true if removed.</summary>
    public bool RemoveOne(ItemData item)
    {
        if (item == null) return false;
        // Remove from the last matching stack first so partial stacks free their slot immediately.
        for (int i = slots.Count - 1; i >= 0; i--)
        {
            if (slots[i].item == item)
            {
                slots[i].count--;
                if (slots[i].count <= 0) slots.RemoveAt(i);
                Changed?.Invoke();
                return true;
            }
        }
        return false;
    }

    /// <summary>Count how many copies of a given item are in the inventory.</summary>
    public int CountItem(ItemData item)
    {
        int total = 0;
        foreach (var s in slots)
            if (s.item == item) total += s.count;
        return total;
    }

    /// <summary>True if the backpack holds any heavy cargo item (e.g. 2x2 key part).</summary>
    public bool HasHeavyItem(int minSlots = 4)
    {
        foreach (var s in slots)
            if (s.item != null && s.item.slotsTaken >= minSlots) return true;
        return false;
    }

    public void Notify(string text)
    {
        message = text;
        messageUntil = Time.time + (config != null ? config.messageTime : 2f);
    }

    void TryUseConsumable()
    {
        InventorySlot slot = slots.Find(s => s.item.isConsumable);
        if (slot == null)
        {
            Notify("No bandages");
            return;
        }
        if (health != null && health.CurrentHealth >= health.MaxHealth)
        {
            Notify("Health is full"); // do not waste the bandage
            return;
        }
        StartCoroutine(UseRoutine(slot));
    }

    IEnumerator UseRoutine(InventorySlot slot)
    {
        isUsing = true;
        useProgress = 0f;
        useDuration = Mathf.Max(0.1f, slot.item.useTime);

        while (useProgress < useDuration)
        {
            useProgress += Time.deltaTime;
            yield return null;
        }

        if (health != null) health.Heal(slot.item.healAmount);
        RemoveOne(slot.item);
        isUsing = false;
        Notify("Used: " + slot.item.displayName + " (+" + slot.item.healAmount + " HP)");
    }

    [ContextMenu("Add Test Item")]
    void AddTestItem()
    {
        if (testItem != null) { if (TryAdd(testItem)) RaiseLooted(testItem); }
        else Debug.LogWarning("Assign a Test Item first.");
    }

    // ---------- Simple UI (temporary, we will replace it with a real Canvas UI later) ----------

    public static void FillRect(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    public static void DrawProgressBar(Rect r, float t)
    {
        FillRect(r, new Color(0f, 0f, 0f, 0.7f));
        FillRect(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(t), r.height - 4), new Color(0.3f, 0.8f, 0.3f, 1f));
    }

    void OnGUI()
    {
        if (centeredStyle == null)
        {
            centeredStyle = new GUIStyle(GUI.skin.label);
            centeredStyle.alignment = TextAnchor.MiddleCenter;
            centeredStyle.wordWrap = true;
            centeredStyle.normal.textColor = Color.white;
        }
        if (smallStyle == null)
        {
            smallStyle = new GUIStyle(GUI.skin.label);
            smallStyle.alignment = TextAnchor.LowerRight;
            smallStyle.fontStyle = FontStyle.Bold;
            smallStyle.normal.textColor = Color.white;
        }
        centeredStyle.fontSize = UIStyleHelper.CaptionFontSize;
        smallStyle.fontSize = Mathf.Max(14, Mathf.RoundToInt(UIStyleHelper.CaptionFontSize * 0.88f));
        if (config == null) return;

        float s = UIStyleHelper.Scale;

        if (isUsing)
        {
            float bw = 280f * s;
            float bh = 22f * s;
            Rect bar = new Rect((Screen.width - bw) * 0.5f, Screen.height - 270f * s, bw, bh);
            DrawProgressBar(bar, useProgress / useDuration);
            GUI.Box(new Rect(bar.x, bar.y - 36f * s, bw, 32f * s), "Using...", UIStyleHelper.PromptStyle);
        }

        if (Time.time < messageUntil)
        {
            float mw = Mathf.Min(Screen.width - 40f, 680f * s);
            float mh = Mathf.Max(42f * s, UIStyleHelper.PromptStyle.CalcHeight(new GUIContent(message), mw) + 8f);
            GUI.Box(new Rect((Screen.width - mw) * 0.5f, Screen.height - mh - 24f * s, mw, mh), message, UIStyleHelper.PromptStyle);
        }
    }

    void DrawInventory()
    {
        float s = UIStyleHelper.Scale;
        UITheme t = UITheme.Current;
        if (t != null && t.legacyFallbackFont != null)
        {
            centeredStyle.font = t.legacyFallbackFont;
            smallStyle.font = t.legacyFallbackFont;
        }
        float gap = 8f * s;
        float maxCell = (Screen.width - 64f - gap * (config.slotCount - 1)) / Mathf.Max(1, config.slotCount);
        float cell = Mathf.Min(UIStyleHelper.SlotSize, maxCell);
        float width = config.slotCount * (cell + gap) - gap;
        float x0 = (Screen.width - width) * 0.5f;
        float headerH = 42f * s;
        float y0 = Screen.height - cell - 86f * s;

        Rect panelRect = new Rect(x0 - 16f * s, y0 - headerH - 8f * s, width + 32f * s, cell + headerH + 24f * s);
        FillRect(panelRect, t != null ? t.panelColor : new Color(0.08f, 0.09f, 0.11f, 0.92f));
        GUI.Label(new Rect(x0 - 8f * s, y0 - headerH - 4f * s, width + 16f * s, headerH),
            "Backpack " + UsedSlots + "/" + config.slotCount + "    [H] Use Bandage", UIStyleHelper.PromptStyle);

        Color slotBg = t != null ? t.slotColor : new Color(0.15f, 0.17f, 0.20f, 0.96f);
        Color hoverBorder = t != null ? t.highlightAmber : new Color(0.95f, 0.70f, 0.24f, 1f);

        // empty slots
        for (int i = 0; i < config.slotCount; i++)
        {
            FillRect(new Rect(x0 + i * (cell + gap), y0, cell, cell), slotBg);
        }

        // filled slots + hover highlight + tooltip
        ItemData hoveredItem = null;
        int slotIdx = 0;
        foreach (var st in slots)
        {
            bool itemHovered = false;
            int startIdx = slotIdx;
            for (int k = 0; k < st.item.slotsTaken && slotIdx < config.slotCount; k++, slotIdx++)
            {
                Rect r = new Rect(x0 + slotIdx * (cell + gap), y0, cell, cell);
                if (r.Contains(Event.current.mousePosition)) itemHovered = true;
                FillRect(r, st.item.color);
                if (k == 0) GUI.Label(r, st.item.displayName, centeredStyle);
            }
            if (itemHovered)
            {
                hoveredItem = st.item;
                int span = Mathf.Max(1, slotIdx - startIdx);
                Rect hr = new Rect(x0 + startIdx * (cell + gap) - 2f, y0 - 2f, span * cell + (span - 1) * gap + 4f, cell + 4f);
                FillRect(new Rect(hr.x, hr.y, hr.width, 3f), hoverBorder);
                FillRect(new Rect(hr.x, hr.yMax - 3f, hr.width, 3f), hoverBorder);
                FillRect(new Rect(hr.x, hr.y, 3f, hr.height), hoverBorder);
                FillRect(new Rect(hr.xMax - 3f, hr.y, 3f, hr.height), hoverBorder);
            }
            if (st.item.stackable && st.count > 1 && slotIdx > 0)
            {
                Rect last = new Rect(x0 + (slotIdx - 1) * (cell + gap), y0, cell, cell);
                GUI.Label(new Rect(last.x, last.y, last.width - 6f * s, last.height - 4f * s), "x" + st.count, smallStyle);
            }
        }

        if (hoveredItem != null) DrawItemTooltip(hoveredItem, Event.current.mousePosition, s);
    }

    public static void DrawItemTooltip(ItemData item, Vector2 mousePos, float s)
    {
        if (item == null) return;
        string sizeTag = item.slotsTaken >= 4 ? "2x2 (Heavy)" : "1x1";
        string desc = item.isConsumable ? $"Restores {item.healAmount:0} HP" : item.category.ToString();
        string text = $"{item.displayName}\n{desc}  •  Size: {sizeTag}";
        GUIStyle st = new GUIStyle(UIStyleHelper.PromptStyle) { fontSize = UIStyleHelper.BodyFontSize };
        float minW = UITheme.Current != null ? UITheme.Current.tooltipMinWidth : 520f;
        float tw = Mathf.Min(Mathf.Max(minW * s, 520f * s), Screen.width - 24f);
        float th = st.CalcHeight(new GUIContent(text), tw) + 20f * s;
        float tx = Mathf.Clamp(mousePos.x + 16f * s, 12f, Screen.width - tw - 12f);
        float ty = Mathf.Clamp(mousePos.y - th - 12f * s, 12f, Screen.height - th - 12f);
        GUI.Box(new Rect(tx, ty, tw, th), text, st);
    }
}
