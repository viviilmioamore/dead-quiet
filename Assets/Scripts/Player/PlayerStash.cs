// PlayerStash.cs
// Persistent runtime data that survives scene loads (static, lives for the whole play session):
// the Stash, the Loadout (picked in the van for the next raid) and the installed van key parts.
// Extraction: backpack items are moved into the stash. Death: stash is never touched.

using System.Collections.Generic;
using UnityEngine;

public static class PlayerStash
{
    public class Entry
    {
        public ItemData item;
        public int count;
    }

    static readonly List<Entry> entries = new List<Entry>();
    static readonly List<Entry> loadout = new List<Entry>();
    static readonly List<KeyPartData> installedParts = new List<KeyPartData>();

    /// <summary>Raised whenever stash or loadout contents change.</summary>
    public static event System.Action Changed;

    /// <summary>HP the player wakes up with in the next raid after dying (-1 = none, start with full HP).</summary>
    public static float PendingRespawnHealth = -1f;

    public static IReadOnlyList<Entry> Entries => entries;
    public static IReadOnlyList<Entry> Loadout => loadout;
    public static IReadOnlyList<KeyPartData> InstalledParts => installedParts;

    // Fresh data at the start of every play session (also when domain reload is disabled in the editor).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetRuntimeData()
    {
        entries.Clear();
        loadout.Clear();
        installedParts.Clear();
        PendingRespawnHealth = -1f;
        Changed = null;
    }

    // ---------- generic list helpers ----------

    static int CountIn(List<Entry> list, ItemData item)
    {
        foreach (var e in list)
            if (e.item == item) return e.count;
        return 0;
    }

    static void AddTo(List<Entry> list, ItemData item, int count)
    {
        if (item == null || count <= 0) return;
        foreach (var e in list)
        {
            if (e.item == item) { e.count += count; return; }
        }
        list.Add(new Entry { item = item, count = count });
    }

    static bool RemoveFrom(List<Entry> list, ItemData item, int count)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].item != item) continue;
            if (list[i].count < count) return false;
            list[i].count -= count;
            if (list[i].count <= 0) list.RemoveAt(i);
            return true;
        }
        return false;
    }

    // ---------- stash ----------

    public static int CountOf(ItemData item) => CountIn(entries, item);

    public static void Add(ItemData item, int count = 1)
    {
        if (item == null || count <= 0) return;
        AddTo(entries, item, count);
        Changed?.Invoke();
    }

    public static bool Remove(ItemData item, int count = 1)
    {
        if (!RemoveFrom(entries, item, count)) return false;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Moves every item from the backpack into the stash atomically. Returns how many items were moved.</summary>
    public static int DepositBackpack(PlayerInventory inventory)
    {
        if (inventory == null) return 0;

        var moved = new List<Entry>();
        foreach (var s in inventory.Slots)
            if (s.item != null && s.count > 0) moved.Add(new Entry { item = s.item, count = s.count });

        int total = 0;
        foreach (var m in moved)
        {
            for (int i = 0; i < m.count; i++)
            {
                if (!inventory.RemoveOne(m.item)) break;
                AddTo(entries, m.item, 1);
                total++;
            }
        }
        if (total > 0) Changed?.Invoke();
        return total;
    }

    // ---------- workbench ----------

    public static bool CanCraft(Recipe recipe)
    {
        if (recipe == null || recipe.output == null) return false;
        foreach (var input in recipe.inputs)
        {
            if (input.item == null || CountOf(input.item) < input.count) return false;
        }
        return true;
    }

    /// <summary>Consumes the recipe inputs from the stash and adds the result to the stash.</summary>
    public static bool Craft(Recipe recipe)
    {
        if (!CanCraft(recipe)) return false;
        foreach (var input in recipe.inputs) Remove(input.item, input.count);
        Add(recipe.output, Mathf.Max(1, recipe.outputCount));
        return true;
    }

    // ---------- loadout ----------

    public static int LoadoutCountOf(ItemData item) => CountIn(loadout, item);

    /// <summary>Backpack slots the loadout would take (same stacking rule as the backpack).</summary>
    public static int LoadoutSlotsUsed()
    {
        int sum = 0;
        foreach (var e in loadout)
        {
            int perSlot = e.item.stackable ? Mathf.Max(1, e.item.maxStack) : 1;
            int stacks = Mathf.CeilToInt(e.count / (float)perSlot);
            sum += stacks * e.item.slotsTaken;
        }
        return sum;
    }

    /// <summary>Moves 1 unit Stash -> Loadout if it still fits into slotLimit backpack slots.</summary>
    public static bool MoveToLoadout(ItemData item, int slotLimit)
    {
        if (CountOf(item) <= 0) return false;
        AddTo(loadout, item, 1);
        if (LoadoutSlotsUsed() > slotLimit)
        {
            RemoveFrom(loadout, item, 1);
            return false;
        }
        RemoveFrom(entries, item, 1);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Moves 1 unit Loadout -> Stash.</summary>
    public static bool MoveFromLoadout(ItemData item)
    {
        if (!RemoveFrom(loadout, item, 1)) return false;
        AddTo(entries, item, 1);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Called when a raid or van scene starts: puts the carried loadout into the backpack and empties it.</summary>
    public static void DeliverLoadout(PlayerInventory inventory)
    {
        if (inventory == null || loadout.Count == 0) return;

        var pending = new List<Entry>(loadout);
        loadout.Clear();
        foreach (var e in pending)
        {
            for (int i = 0; i < e.count; i++)
            {
                // should always fit; if it does not, the item goes back to the stash instead of vanishing
                if (!inventory.TryAdd(e.item, true)) AddTo(entries, e.item, 1);
            }
        }
        Changed?.Invoke();
    }

    /// <summary>Snapshots and removes all backpack items into loadout so they survive a scene transition.</summary>
    public static void SaveBackpackForTransition(PlayerInventory inventory)
    {
        loadout.Clear();
        if (inventory == null) return;

        var carried = new List<Entry>();
        foreach (var s in inventory.Slots)
            if (s.item != null && s.count > 0) carried.Add(new Entry { item = s.item, count = s.count });

        foreach (var c in carried)
        {
            for (int i = 0; i < c.count; i++)
            {
                if (!inventory.RemoveOne(c.item)) break;
                AddTo(loadout, c.item, 1);
            }
        }
        Changed?.Invoke();
    }

    /// <summary>Clears any pending carried loadout (e.g. on player death in a raid).</summary>
    public static void ClearLoadout()
    {
        if (loadout.Count == 0) return;
        loadout.Clear();
        Changed?.Invoke();
    }

    // ---------- van storage (shelves) ----------

    static int SlotsFor(ItemData item, int count)
    {
        if (item == null || count <= 0) return 0;
        int perSlot = item.stackable ? Mathf.Max(1, item.maxStack) : 1;
        return Mathf.CeilToInt(count / (float)perSlot) * Mathf.Max(1, item.slotsTaken);
    }

    /// <summary>Slots used by the stash (same stacking rule as the backpack).</summary>
    public static int StashSlotsUsed()
    {
        int sum = 0;
        foreach (var e in entries) sum += SlotsFor(e.item, e.count);
        return sum;
    }

    /// <summary>True if adding count copies of item still fits within slotLimit storage slots.</summary>
    public static bool CanFitInStash(ItemData item, int count, int slotLimit)
    {
        if (item == null || count <= 0) return false;
        int have = CountOf(item);
        int after = StashSlotsUsed() - SlotsFor(item, have) + SlotsFor(item, have + count);
        return after <= slotLimit;
    }

    /// <summary>Atomically moves 1 unit backpack -> stash: checks space, removes from backpack, then adds to stash.</summary>
    public static bool StoreFromBackpack(PlayerInventory inventory, ItemData item, int slotLimit)
    {
        if (inventory == null || item == null || inventory.CountItem(item) <= 0) return false;
        if (!CanFitInStash(item, 1, slotLimit)) return false;
        if (!inventory.RemoveOne(item)) return false;
        Add(item, 1);
        return true;
    }

    /// <summary>Moves all non-quick-slot, non-weapon items that fit from backpack -> stash.</summary>
    public static void StoreAllFromBackpack(PlayerInventory inventory, int slotLimit, out int movedCount, out int skippedFullCount)
    {
        movedCount = 0;
        skippedFullCount = 0;
        if (inventory == null) return;

        var snapshot = new List<Entry>();
        foreach (var s in inventory.Slots)
        {
            if (s.item == null || s.count <= 0) continue;
            if (s.item.IsQuickSlotOrWeapon) continue;
            snapshot.Add(new Entry { item = s.item, count = s.count });
        }

        foreach (var e in snapshot)
        {
            for (int i = 0; i < e.count; i++)
            {
                if (StoreFromBackpack(inventory, e.item, slotLimit))
                {
                    movedCount++;
                }
                else
                {
                    skippedFullCount += e.count - i;
                    break;
                }
            }
        }
    }

    /// <summary>Atomically moves 1 unit stash -> backpack: checks space, removes from stash, then adds to backpack.</summary>
    public static bool TakeToBackpack(PlayerInventory inventory, ItemData item)
    {
        if (inventory == null || item == null || CountOf(item) <= 0) return false;
        if (!inventory.CanAdd(item)) return false;
        if (!Remove(item, 1)) return false;
        if (!inventory.TryAdd(item, true))
        {
            Add(item, 1);
            return false;
        }
        return true;
    }

    /// <summary>Adds items straight to the loadout (used when leaving the van with carried items).</summary>
    public static void AddToLoadout(ItemData item, int count)
    {
        if (item == null || count <= 0) return;
        AddTo(loadout, item, count);
        Changed?.Invoke();
    }

    // ---------- key parts ----------

    public static bool IsInstalled(KeyPartData part) => installedParts.Contains(part);

    /// <summary>Total van readiness in percent (0-100).</summary>
    public static float Readiness()
    {
        float sum = 0f;
        foreach (var p in installedParts) sum += p.readinessPercent;
        return Mathf.Clamp(sum, 0f, 100f);
    }

    /// <summary>Consumes the part item from the stash and marks the part as installed.</summary>
    public static bool InstallPart(KeyPartData part)
    {
        if (part == null || part.item == null || IsInstalled(part)) return false;
        if (!Remove(part.item, 1)) return false;
        installedParts.Add(part);
        return true;
    }

    /// <summary>True if this part item is already in the stash/loadout/backpack or installed (used to keep loot unique).</summary>
    public static bool OwnsKeyPartItem(ItemData item)
    {
        if (item == null) return false;
        if (CountOf(item) > 0 || LoadoutCountOf(item) > 0) return true;
        if (PlayerInventory.Instance != null && PlayerInventory.Instance.CountItem(item) > 0) return true;
        foreach (var p in installedParts)
            if (p != null && p.item == item) return true;
        return false;
    }
}
