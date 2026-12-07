using System;
using System.Collections.Generic;
using UnityEngine;

// Persistent van repair state (static: survives scene loads and raids, reset on a new play session).
// Stores how many units of each requirement are installed and computes readiness percents.
public static class VanRepairState
{
    public static VanSystemData Data;
    public static event Action Changed;
    public static event Action<int, int, ItemData> PartInstalled;

    static readonly Dictionary<int, int> installed = new Dictionary<int, int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetRuntimeData()
    {
        installed.Clear();
        Data = null;
        Changed = null;
        PartInstalled = null;
    }

    static int Key(int s, int r) => s * 1000 + r;

    public static int Installed(int s, int r)
    {
        installed.TryGetValue(Key(s, r), out int n);
        return n;
    }

    public static int Required(int s, int r) => Mathf.Max(0, Data.systems[s].requirements[r].count);
    public static int Remaining(int s, int r) => Mathf.Max(0, Required(s, r) - Installed(s, r));

    /// <summary>Points (percent of the whole van) a system currently gives.</summary>
    public static float SystemPoints(int s)
    {
        if (Data == null) return 0f;
        float sum = 0f;
        for (int r = 0; r < Data.systems[s].requirements.Count; r++)
            sum += Mathf.Min(Installed(s, r), Required(s, r)) * Data.UnitPercent(s, r);
        return Mathf.Min(sum, Data.systems[s].contributionPercent);
    }

    /// <summary>Progress of one system, 0-100.</summary>
    public static float SystemPercent(int s)
    {
        if (Data == null) return 0f;
        float c = Data.systems[s].contributionPercent;
        return c <= 0f ? 0f : Mathf.Clamp(SystemPoints(s) / c * 100f, 0f, 100f);
    }

    /// <summary>Overall van readiness, 0-100.</summary>
    public static float TotalPercent()
    {
        if (Data == null) return 0f;
        float sum = 0f;
        for (int s = 0; s < Data.systems.Count; s++) sum += SystemPoints(s);
        return Mathf.Clamp(sum, 0f, 100f);
    }

    public static int StashCount(ItemData item) => PlayerStash.CountOf(item);

    public static int BackpackCount(ItemData item)
    {
        return PlayerInventory.Instance != null ? PlayerInventory.Instance.CountItem(item) : 0;
    }

    public static int AvailableCount(ItemData item) => StashCount(item) + BackpackCount(item);

    public static bool CanInstall(int s, int r)
    {
        var req = Data.systems[s].requirements[r];
        return req.item != null && Remaining(s, r) > 0 && AvailableCount(req.item) > 0;
    }

    /// <summary>True if every key part requirement of system s is installed.</summary>
    public static bool IsKeyPartInstalled(int s)
    {
        if (Data == null || s < 0 || s >= Data.systems.Count) return false;
        var reqs = Data.systems[s].requirements;
        int keys = 0;
        for (int r = 0; r < reqs.Count; r++)
        {
            if (!reqs[r].isKey || reqs[r].item == null) continue;
            keys++;
            if (Remaining(s, r) > 0) return false;
        }
        return keys > 0;
    }

    /// <summary>Installs one unit; takes it from the stash first, then from the backpack.</summary>
    public static bool InstallOne(int s, int r)
    {
        if (Data == null || !CanInstall(s, r)) return false;
        ItemData item = Data.systems[s].requirements[r].item;

        bool taken = PlayerStash.Remove(item, 1);
        if (!taken && PlayerInventory.Instance != null) taken = PlayerInventory.Instance.RemoveOne(item);
        if (!taken) return false;

        installed[Key(s, r)] = Installed(s, r) + 1;
        AudioManager.Instance.Play("part_install");
        AudioManager.Instance.Play("repair_weld");
        Changed?.Invoke();
        PartInstalled?.Invoke(s, r, item);
        return true;
    }
}
