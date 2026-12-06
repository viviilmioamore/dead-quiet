using System;
using System.Collections.Generic;
using UnityEngine;

// City map manager (static, like PlayerStash / VanRepairState).
// Keeps the list of completed buildings (saved in PlayerPrefs, survives game restarts), the current
// visibility level, the chosen target and the state of the current raid.
// A building is completed when its main goal was picked up in the raid AND the player extracted alive.
public static class MapState
{
    const string VisitedKey = "DeadQuiet.Map.Visited";
    const string SeenLevelKey = "DeadQuiet.Map.SeenLevel";
    const string RoofRevealedKey = "DeadQuiet.Map.RoofRevealed";
    const string GameCompletedKey = "DeadQuiet.GameCompleted";
    const string DeathsKey = "DeadQuiet.Stats.Deaths";

    /// <summary>Set by the map screen in the van scene.</summary>
    public static MapVisibilityData Data;

    /// <summary>Building chosen on the map for the next raid (fuel already paid).</summary>
    public static BuildingData Selected;
    public static int SelectedPaid;

    /// <summary>Building of the raid that is running now.</summary>
    public static BuildingData ActiveRaid;
    public static bool GoalPicked;

    /// <summary>Set when a raid ended with a completed building (the van map reacts once).</summary>
    public static bool ReturnedFromRaid;
    public static string LastCompletedName = "";

    public static event Action Changed;

    static readonly List<string> visited = new List<string>();
    static readonly List<string> roofRevealed = new List<string>();
    static readonly List<string> pendingRoofReveals = new List<string>();
    static bool loaded;
    static bool fuelGranted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetRuntimeData()
    {
        visited.Clear();
        roofRevealed.Clear();
        pendingRoofReveals.Clear();
        loaded = false;
        fuelGranted = false;
        Data = null;
        Selected = null;
        SelectedPaid = 0;
        ActiveRaid = null;
        GoalPicked = false;
        ReturnedFromRaid = false;
        LastCompletedName = "";
        WokeUpFromDeath = false;
        Changed = null;
        PlayerInventory.ItemLooted -= OnLooted;
        PlayerInventory.ItemLooted += OnLooted;
    }

    // ---------- persistence ----------

    static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        visited.Clear();
        roofRevealed.Clear();
        string saved = PlayerPrefs.GetString(VisitedKey, "");
        foreach (string id in saved.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            if (!visited.Contains(id)) visited.Add(id);
        string savedRoof = PlayerPrefs.GetString(RoofRevealedKey, "");
        foreach (string id in savedRoof.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            if (!roofRevealed.Contains(id)) roofRevealed.Add(id);
    }

    static void Save()
    {
        PlayerPrefs.SetString(VisitedKey, string.Join(";", visited));
        PlayerPrefs.SetString(RoofRevealedKey, string.Join(";", roofRevealed));
        PlayerPrefs.Save();
    }

    /// <summary>Visibility level the player has already seen on the map (used for the reveal animation).</summary>
    public static int SeenLevel
    {
        get => PlayerPrefs.GetInt(SeenLevelKey, 0);
        set { PlayerPrefs.SetInt(SeenLevelKey, value); PlayerPrefs.Save(); }
    }

    public static bool IsGameCompleted => PlayerPrefs.GetInt(GameCompletedKey, 0) == 1;
    public static int DeathCount => PlayerPrefs.GetInt(DeathsKey, 0);

    public static void MarkGameCompleted()
    {
        EnsureLoaded();
        if (!visited.Contains("blockpost")) visited.Add("blockpost");
        ActiveRaid = null;
        Selected = null;
        SelectedPaid = 0;
        GoalPicked = false;
        ReturnedFromRaid = false;
        PlayerPrefs.SetInt(GameCompletedKey, 1);
        Save();
        Changed?.Invoke();
    }

    public static void ResetProgress()
    {
        visited.Clear();
        roofRevealed.Clear();
        pendingRoofReveals.Clear();
        loaded = true;
        ActiveRaid = null;
        Selected = null;
        SelectedPaid = 0;
        GoalPicked = false;
        ReturnedFromRaid = false;
        PlayerPrefs.DeleteKey(VisitedKey);
        PlayerPrefs.DeleteKey(SeenLevelKey);
        PlayerPrefs.DeleteKey(RoofRevealedKey);
        PlayerPrefs.DeleteKey(GameCompletedKey);
        PlayerPrefs.DeleteKey(DeathsKey);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // ---------- visited buildings ----------

    public static int VisitedCount { get { EnsureLoaded(); return visited.Count; } }

    public static bool IsVisited(BuildingData b)
    {
        EnsureLoaded();
        return b != null && visited.Contains(b.id);
    }

    // ---------- visibility level ----------

    public static bool ElectricsInstalled()
    {
        if (Data == null || VanRepairState.Data == null) return false;
        int s = Data.electricsSystemIndex;
        if (s < 0 || s >= VanRepairState.Data.systems.Count) return false;
        return VanRepairState.IsKeyPartInstalled(s) || VanRepairState.SystemPercent(s) >= 99.99f;
    }

    public static bool EngineInstalled()
    {
        if (Data == null || VanRepairState.Data == null) return false;
        int s = Data.engineSystemIndex;
        if (s < 0 || s >= VanRepairState.Data.systems.Count) return false;
        return VanRepairState.IsKeyPartInstalled(s) || VanRepairState.SystemPercent(s) >= 99.99f;
    }

    public static bool AllKeyPartsInstalled()
    {
        var vd = VanRepairState.Data;
        if (vd == null) return false;
        int keys = 0;
        for (int s = 0; s < vd.systems.Count; s++)
        {
            var reqs = vd.systems[s].requirements;
            for (int r = 0; r < reqs.Count; r++)
            {
                if (!reqs[r].isKey || reqs[r].item == null) continue;
                keys++;
                if (VanRepairState.Remaining(s, r) > 0) return false;
            }
        }
        return keys > 0;
    }

    public static bool HasFinalKeycard()
    {
        if (Data == null || Data.finalRequiredKeycard == null) return true;
        if (PlayerStash.CountOf(Data.finalRequiredKeycard) > 0) return true;
        return PlayerInventory.Instance != null && PlayerInventory.Instance.CountItem(Data.finalRequiredKeycard) > 0;
    }

    public static bool FinalConditionsMet()
    {
        if (Data == null || Data.FinalLevelIndex < 0 || VanRepairState.Data == null) return false;
        return VanRepairState.TotalPercent() >= Data.finalRequiredPercent - 0.01f
               && AllKeyPartsInstalled()
               && HasFinalKeycard()
               && FuelCount >= Data.finalRequiredCanisters;
    }

    public static int CurrentLevel()
    {
        if (Data == null || Data.levels.Count == 0) return 0;
        if (FinalConditionsMet()) return Data.FinalLevelIndex;

        int n = VisitedCount;
        int baseLevel = 0;
        for (int i = 0; i < Data.levels.Count; i++)
            if (!Data.levels[i].requiresFullVan && n >= Data.levels[i].minVisited) baseLevel = i;

        int bonus = ElectricsInstalled() ? Data.electricsBonusLevels : 0;
        return Mathf.Min(baseLevel + bonus, Data.maxLevelWithoutFinal);
    }

    public static bool IsRevealedByRoof(BuildingData b)
    {
        EnsureLoaded();
        return b != null && !string.IsNullOrEmpty(b.id) && roofRevealed.Contains(b.id);
    }

    public static void MarkPendingRoofReveal(IEnumerable<string> buildingIds)
    {
        if (buildingIds == null) return;
        foreach (string id in buildingIds)
        {
            if (!string.IsNullOrEmpty(id) && !pendingRoofReveals.Contains(id))
                pendingRoofReveals.Add(id);
        }
    }

    public static bool IsVisible(BuildingData b) => Data != null && (Data.IsVisibleAt(b, CurrentLevel()) || IsRevealedByRoof(b));

    // ---------- fuel ----------

    public static int FuelCount => Data != null && Data.fuelItem != null ? PlayerStash.CountOf(Data.fuelItem) : 0;

    /// <summary>Canisters available for planning: the stash plus what the current choice already paid.</summary>
    public static int PlanningFuel => FuelCount + SelectedPaid;

    /// <summary>Puts the starting canisters into the stash once per play session.</summary>
    public static void EnsureStartingFuel()
    {
        if (fuelGranted || Data == null || Data.fuelItem == null) return;
        fuelGranted = true;
        if (Data.startingCanisters > 0) PlayerStash.Add(Data.fuelItem, Data.startingCanisters);
    }

    public static BuildingData NearestBuilding()
    {
        if (Data == null) return null;
        int level = CurrentLevel();
        BuildingData best = null;
        float bestDist = float.MaxValue;
        foreach (var b in Data.buildings)
        {
            if (b == null || !Data.IsVisibleAt(b, level)) continue;
            float d = Vector2.Distance(b.mapPosition, Data.vanMapPosition);
            if (d < bestDist) { bestDist = d; best = b; }
        }
        return best;
    }

    /// <summary>No fuel at all: the nearest building can be reached on foot for free.</summary>
    public static bool IsFreeWalk(BuildingData b) => b != null && PlanningFuel == 0 && b == NearestBuilding();

    public static bool IsEngineDiscountApplied(BuildingData b)
    {
        if (b == null || Data == null || IsFreeWalk(b)) return false;
        return EngineInstalled() && b.fuelCost >= Data.engineDiscountMinCost && Data.engineFuelDiscount > 0f;
    }

    public static int CostFor(BuildingData b)
    {
        if (b == null) return 0;
        if (IsFreeWalk(b)) return 0;
        int baseCost = Mathf.Max(0, b.fuelCost);
        if (IsEngineDiscountApplied(b))
        {
            int discounted = Mathf.FloorToInt(baseCost * (1f - Data.engineFuelDiscount) + 0.001f);
            return Mathf.Max(1, discounted);
        }
        return baseCost;
    }

    public static bool CanTravel(BuildingData b, out string reason)
    {
        reason = "";
        if (b == null) { reason = "Select a location."; return false; }
        if (!IsVisible(b)) { reason = "District unexplored."; return false; }
        if (Selected == b) { reason = "Route locked in. Head to the rear door."; return false; }
        int cost = CostFor(b);
        if (cost > PlanningFuel)
        {
            BuildingData near = NearestBuilding();
            reason = "Not enough fuel: need " + cost + ", in stash " + PlanningFuel + ".";
            if (PlanningFuel == 0 && near != null) reason += " On foot you can only reach: " + near.displayName + ".";
            return false;
        }
        return true;
    }

    /// <summary>Chooses the building: refunds the previous choice, pays the fuel for the new one.</summary>
    public static bool Select(BuildingData b)
    {
        if (!CanTravel(b, out _)) return false;
        int cost = CostFor(b);

        if (Selected != null && SelectedPaid > 0 && Data.fuelItem != null) PlayerStash.Add(Data.fuelItem, SelectedPaid);
        Selected = null;
        SelectedPaid = 0;

        if (cost > 0 && Data.fuelItem != null) PlayerStash.Remove(Data.fuelItem, cost);
        Selected = b;
        SelectedPaid = cost;
        Changed?.Invoke();
        return true;
    }

    // ---------- raid flow ----------

    /// <summary>Called when the player leaves the van. Returns the raid scene name.</summary>
    public static string BeginRaid()
    {
        ActiveRaid = Selected;
        GoalPicked = false;
        pendingRoofReveals.Clear();
        string scene = ActiveRaid != null ? ActiveRaid.raidSceneName : "";
        Selected = null;
        SelectedPaid = 0;
        return scene;
    }

    static void OnLooted(ItemData item)
    {
        if (ActiveRaid == null || GoalPicked || item == null || item != ActiveRaid.mainGoal) return;
        GoalPicked = true;
        if (PlayerInventory.Instance != null) PlayerInventory.Instance.Notify("Main objective secured: " + item.displayName);
    }

    /// <summary>Player extracted alive. Counts the building if the main goal was picked up.</summary>
    public static void OnExtracted()
    {
        EnsureLoaded();
        bool changed = false;
        if (ActiveRaid != null && GoalPicked && !visited.Contains(ActiveRaid.id))
        {
            visited.Add(ActiveRaid.id);
            changed = true;
            ReturnedFromRaid = true;
            LastCompletedName = ActiveRaid.displayName;
            Debug.Log("[Map] Building completed: " + ActiveRaid.displayName);
        }

        if (pendingRoofReveals.Count > 0)
        {
            int added = 0;
            foreach (string id in pendingRoofReveals)
            {
                if (!string.IsNullOrEmpty(id) && !roofRevealed.Contains(id))
                {
                    roofRevealed.Add(id);
                    added++;
                }
            }
            pendingRoofReveals.Clear();
            if (added > 0)
            {
                changed = true;
                Debug.Log("[Map] Roof scouting revealed " + added + " building(s) on map.");
            }
        }

        if (changed) Save();
        ActiveRaid = null;
        GoalPicked = false;
        Changed?.Invoke();
    }

    /// <summary>Player died: the building is not counted.</summary>
    public static void OnDied()
    {
        PlayerPrefs.SetInt(DeathsKey, DeathCount + 1);
        PlayerPrefs.Save();
        ActiveRaid = null;
        GoalPicked = false;
        pendingRoofReveals.Clear();
        WokeUpFromDeath = true;
    }

    /// <summary>Set after a death in a raid; the van scene puts the player on the bed once.</summary>
    public static bool WokeUpFromDeath;

    /// <summary>For scenes started directly (not through the van): forget a previously picked goal.</summary>
    public static void ResetRaidGoal() { GoalPicked = false; pendingRoofReveals.Clear(); }
}
