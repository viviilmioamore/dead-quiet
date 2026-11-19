using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Backpack with limited slots + simple on-screen UI (IMGUI, temporary) + bandage use.
// Supports stackable items (ammo, crafting materials) and non-stackable items.
// Put this on the Player object.
public class PlayerInventory : MonoBehaviour
{
    public static PlayerInventory Instance { get; private set; }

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
            foreach (var s in slots) sum += s.item.slotsTaken;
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

    void Update()
    {
        if (KeyInput.InventoryPressed()) showInventory = !showInventory;
        if (KeyInput.UseConsumablePressed() && !isUsing) TryUseConsumable();
    }

    public bool CanAdd(ItemData item)
    {
        // If the item is stackable, check if an existing stack has room
        if (item.stackable)
        {
            foreach (var s in slots)
            {
                if (s.item == item && s.count < item.maxStack) return true;
            }
        }
        // Otherwise we need a free slot
        return UsedSlots + item.slotsTaken <= config.slotCount;
    }

    // silent = true: no on-screen message (a container shows one summary message instead)
    public bool TryAdd(ItemData item, bool silent = false)
    {
        // Try to stack into an existing slot first
        if (item.stackable)
        {
            foreach (var s in slots)
            {
                if (s.item == item && s.count < item.maxStack)
                {
                    s.count++;
                    if (!silent) Notify("Picked up: " + item.displayName);
                    return true;
                }
            }
        }

        // Need a new slot
        if (UsedSlots + item.slotsTaken > config.slotCount)
        {
            if (!silent) Notify("Backpack is full!");
            return false;
        }
        slots.Add(new InventorySlot(item, 1));
        if (!silent) Notify("Picked up: " + item.displayName);
        return true;
    }

    /// <summary>Remove one copy of the given item from inventory. Returns true if removed.</summary>
    public bool RemoveOne(ItemData item)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].item == item)
            {
                slots[i].count--;
                if (slots[i].count <= 0) slots.RemoveAt(i);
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
        if (testItem != null) TryAdd(testItem);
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
            centeredStyle.fontSize = 14;
            centeredStyle.normal.textColor = Color.white;
        }
        if (smallStyle == null)
        {
            smallStyle = new GUIStyle(GUI.skin.label);
            smallStyle.alignment = TextAnchor.LowerRight;
            smallStyle.fontSize = 12;
            smallStyle.fontStyle = FontStyle.Bold;
            smallStyle.normal.textColor = Color.white;
        }
        if (config == null) return;

        if (showInventory) DrawInventory();

        if (isUsing)
        {
            Rect bar = new Rect(Screen.width / 2f - 100f, Screen.height - 230f, 200f, 18f);
            DrawProgressBar(bar, useProgress / useDuration);
            GUI.Label(new Rect(bar.x, bar.y - 24f, bar.width, 22f), "Using...", centeredStyle);
        }

        if (Time.time < messageUntil)
        {
            GUI.Label(new Rect(Screen.width / 2f - 200f, Screen.height - 60f, 400f, 30f), message, centeredStyle);
        }
    }

    void DrawInventory()
    {
        const float cell = 70f;
        const float gap = 6f;
        float width = config.slotCount * (cell + gap) - gap;
        float x0 = (Screen.width - width) / 2f;
        float y0 = Screen.height - 160f;

        GUI.Box(new Rect(x0 - 12f, y0 - 34f, width + 24f, cell + 46f), "Backpack " + UsedSlots + "/" + config.slotCount + "    [H] use bandage");

        // empty slots
        for (int i = 0; i < config.slotCount; i++)
        {
            FillRect(new Rect(x0 + i * (cell + gap), y0, cell, cell), new Color(0.15f, 0.15f, 0.15f, 0.9f));
        }

        // filled slots (each slot is one InventorySlot)
        int slotIdx = 0;
        foreach (var s in slots)
        {
            for (int k = 0; k < s.item.slotsTaken && slotIdx < config.slotCount; k++, slotIdx++)
            {
                Rect r = new Rect(x0 + slotIdx * (cell + gap), y0, cell, cell);
                FillRect(r, s.item.color);
                if (k == 0) GUI.Label(r, s.item.displayName, centeredStyle);
            }
            // Show stack count in the bottom-right corner
            if (s.item.stackable && s.count > 1 && slotIdx > 0)
            {
                Rect last = new Rect(x0 + (slotIdx - 1) * (cell + gap), y0, cell, cell);
                GUI.Label(new Rect(last.x, last.y, last.width - 4f, last.height - 2f), "x" + s.count, smallStyle);
            }
        }
    }
}
