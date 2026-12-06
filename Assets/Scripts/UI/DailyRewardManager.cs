using System;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Local calendar-day daily reward manager backed by PlayerPrefs.
/// - Claimable once per local calendar day.
/// - Skipping 1 day preserves streak; skipping 2+ days resets to Day 1.
/// - Wraps back to Day 1 after Day 7.
/// - Anti-clock-rollback guard blocks claiming if device clock moves earlier than last seen time.
/// - Deposits into Van Stash first, then Backpack; fails cleanly with "Storage full" if neither fits.
/// </summary>
public static class DailyRewardManager
{
    const string LastClaimDateKey = "DeadQuiet.Daily.LastClaimDate";
    const string NextDayIndexKey = "DeadQuiet.Daily.NextDayIndex";
    const string LastSeenTicksKey = "DeadQuiet.Daily.LastSeenTicks";
    const string DevOffsetDaysKey = "DeadQuiet.Daily.DevOffsetDays";

    public static event Action Changed;

    static bool initialized;
    static bool clockTampered;
    static string lastClaimDateStr = "";
    static int nextDayIndex;
    static long lastSeenTicks;
    static int devOffsetDays;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic()
    {
        initialized = false;
        clockTampered = false;
        lastClaimDateStr = "";
        nextDayIndex = 0;
        lastSeenTicks = 0;
        devOffsetDays = 0;
        Changed = null;
    }

    public static void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        lastClaimDateStr = PlayerPrefs.GetString(LastClaimDateKey, "");
        nextDayIndex = Mathf.Max(0, PlayerPrefs.GetInt(NextDayIndexKey, 0));
        long.TryParse(PlayerPrefs.GetString(LastSeenTicksKey, "0"), out lastSeenTicks);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        devOffsetDays = PlayerPrefs.GetInt(DevOffsetDaysKey, 0);
#else
        devOffsetDays = 0;
#endif
        EvaluateClockAndStreak();
    }

    public static DateTime EffectiveNow => DateTime.Now.AddDays(devOffsetDays);
    public static DateTime EffectiveToday => EffectiveNow.Date;

    public static bool IsClockTampered
    {
        get { EnsureInitialized(); return clockTampered; }
    }

    /// <summary>0-based index (0..6) of the next reward day to claim.</summary>
    public static int ActiveDayIndex
    {
        get
        {
            EnsureInitialized();
            EvaluateClockAndStreak();
            var data = DailyRewardData.Current;
            int count = data != null && data.days.Count > 0 ? data.days.Count : 7;
            return ((nextDayIndex % count) + count) % count;
        }
    }

    /// <summary>True if today's reward has not been claimed yet and the clock is valid.</summary>
    public static bool CanClaimToday
    {
        get
        {
            EnsureInitialized();
            EvaluateClockAndStreak();
            if (clockTampered) return false;
            var data = DailyRewardData.Current;
            if (data == null || data.days.Count == 0) return false;
            if (string.IsNullOrEmpty(lastClaimDateStr)) return true;
            if (!TryParseDate(lastClaimDateStr, out DateTime lastDate)) return true;
            return EffectiveToday > lastDate;
        }
    }

    /// <summary>Returns how many days in the current 7-day cycle have already been claimed.</summary>
    public static int ClaimedCountInCycle
    {
        get
        {
            EnsureInitialized();
            EvaluateClockAndStreak();
            if (string.IsNullOrEmpty(lastClaimDateStr)) return 0;
            // If we just claimed Day 7 today, show all 7 as claimed until tomorrow wraps to Day 1
            if (!CanClaimToday && ActiveDayIndex == 0) return DailyRewardData.Current != null ? DailyRewardData.Current.days.Count : 7;
            return ActiveDayIndex;
        }
    }

    public static TimeSpan TimeUntilNextReward()
    {
        DateTime now = EffectiveNow;
        DateTime nextMidnight = now.Date.AddDays(1);
        TimeSpan rem = nextMidnight - now;
        return rem.TotalSeconds > 0 ? rem : TimeSpan.Zero;
    }

    static void EvaluateClockAndStreak()
    {
        DateTime now = EffectiveNow;
        long nowTicks = now.Ticks;

        // Allow 5-second tolerance for minor clock jitter; earlier than that flags rollback
        if (lastSeenTicks > 0 && nowTicks < lastSeenTicks - TimeSpan.FromSeconds(5).Ticks)
        {
            clockTampered = true;
            return;
        }

        clockTampered = false;
        if (nowTicks > lastSeenTicks)
        {
            lastSeenTicks = nowTicks;
            PlayerPrefs.SetString(LastSeenTicksKey, lastSeenTicks.ToString(CultureInfo.InvariantCulture));
        }

        if (!string.IsNullOrEmpty(lastClaimDateStr) && TryParseDate(lastClaimDateStr, out DateTime lastDate))
        {
            int daysSinceLastClaim = (EffectiveToday - lastDate).Days;
            int maxSkipped = DailyRewardData.Current != null ? DailyRewardData.Current.maxSkippedDaysAllowed : 1;
            // daysSinceLastClaim == 1 => consecutive day (0 skipped)
            // daysSinceLastClaim == 2 => 1 full day skipped (allowed when maxSkipped == 1)
            // daysSinceLastClaim >= 3 => 2+ full days skipped => reset streak to Day 1
            if (daysSinceLastClaim > maxSkipped + 1)
            {
                nextDayIndex = 0;
                PlayerPrefs.SetInt(NextDayIndexKey, nextDayIndex);
                PlayerPrefs.Save();
            }
        }
    }

    /// <summary>
    /// Claims today's reward into Van Stash (overflow into Backpack).
    /// Fails atomically with "Storage full" if all items do not fit.
    /// </summary>
    public static bool TryClaim(out string message)
    {
        EnsureInitialized();
        EvaluateClockAndStreak();

        var data = DailyRewardData.Current;
        if (data == null || data.days.Count == 0)
        {
            message = "No daily reward data configured.";
            return false;
        }
        if (clockTampered)
        {
            message = "Clock moved backwards. Reward locked.";
            return false;
        }
        if (!CanClaimToday)
        {
            message = "Already claimed today.";
            return false;
        }

        int dayIdx = ActiveDayIndex;
        var day = data.days[dayIdx];
        int stashCap = Mathf.Max(1, data.StashCapacity);
        PlayerInventory inv = PlayerInventory.Instance;

        // Calculate required slots and check combined Stash + Backpack capacity atomically
        int stashFree = Mathf.Max(0, stashCap - ComputeStashSlotsUsed());
        int bpFree = inv != null ? Mathf.Max(0, (inv.config != null ? inv.config.slotCount : 6) - inv.UsedSlots) : 0;

        int neededSlots = 0;
        foreach (var entry in day.rewards)
        {
            if (entry == null || entry.item == null || entry.count <= 0) continue;
            neededSlots += EstimateAddedSlots(entry.item, entry.count);
        }

        if (neededSlots > stashFree + bpFree)
        {
            message = "Storage full";
            return false;
        }

        // Deposit into Van Stash first, overflow into Backpack
        int remainingStashSlots = stashFree;
        foreach (var entry in day.rewards)
        {
            if (entry == null || entry.item == null || entry.count <= 0) continue;
            int toStash = 0;
            int toBackpack = 0;

            for (int i = 0; i < entry.count; i++)
            {
                int unitSlots = entry.item.stackable ? 0 : entry.item.slotsTaken;
                // First unit of a stackable item costs 1 slot if not already stacked
                if (entry.item.stackable)
                {
                    int existing = PlayerStash.CountOf(entry.item) + toStash;
                    bool needsNewSlot = (existing % Mathf.Max(1, entry.item.maxStack)) == 0;
                    unitSlots = needsNewSlot ? 1 : 0;
                }

                if (unitSlots <= remainingStashSlots)
                {
                    toStash++;
                    remainingStashSlots -= unitSlots;
                }
                else
                {
                    toBackpack++;
                }
            }

            if (toStash > 0) PlayerStash.Add(entry.item, toStash);
            if (toBackpack > 0 && inv != null)
            {
                for (int k = 0; k < toBackpack; k++) inv.TryAdd(entry.item);
            }
        }

        lastClaimDateStr = EffectiveToday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        nextDayIndex = (dayIdx + 1) % data.days.Count;
        lastSeenTicks = EffectiveNow.Ticks;

        PlayerPrefs.SetString(LastClaimDateKey, lastClaimDateStr);
        PlayerPrefs.SetInt(NextDayIndexKey, nextDayIndex);
        PlayerPrefs.SetString(LastSeenTicksKey, lastSeenTicks.ToString(CultureInfo.InvariantCulture));
        PlayerPrefs.Save();

        message = $"Claimed Day {day.dayNumber} supplies!";
        Changed?.Invoke();
        return true;
    }

    static int ComputeStashSlotsUsed()
    {
        int used = 0;
        foreach (var e in PlayerStash.Entries)
        {
            if (e.item == null || e.count <= 0) continue;
            used += e.item.stackable
                ? Mathf.CeilToInt((float)e.count / Mathf.Max(1, e.item.maxStack))
                : e.item.slotsTaken * e.count;
        }
        return used;
    }

    static int EstimateAddedSlots(ItemData item, int addCount)
    {
        if (!item.stackable) return item.slotsTaken * addCount;
        int cur = PlayerStash.CountOf(item);
        int maxS = Mathf.Max(1, item.maxStack);
        int before = cur > 0 ? Mathf.CeilToInt((float)cur / maxS) : 0;
        int after = Mathf.CeilToInt((float)(cur + addCount) / maxS);
        return Mathf.Max(0, after - before);
    }

    static bool TryParseDate(string s, out DateTime dt)
    {
        return DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static void DevAdvanceDays(int days)
    {
        EnsureInitialized();
        devOffsetDays += days;
        clockTampered = false;
        PlayerPrefs.SetInt(DevOffsetDaysKey, devOffsetDays);
        if (days > 0)
        {
            lastSeenTicks = EffectiveNow.Ticks;
            PlayerPrefs.SetString(LastSeenTicksKey, lastSeenTicks.ToString(CultureInfo.InvariantCulture));
        }
        PlayerPrefs.Save();
        EvaluateClockAndStreak();
        Changed?.Invoke();
    }

    public static void DevReset()
    {
        lastClaimDateStr = "";
        nextDayIndex = 0;
        devOffsetDays = 0;
        clockTampered = false;
        lastSeenTicks = DateTime.Now.Ticks;
        PlayerPrefs.DeleteKey(LastClaimDateKey);
        PlayerPrefs.DeleteKey(NextDayIndexKey);
        PlayerPrefs.DeleteKey(DevOffsetDaysKey);
        PlayerPrefs.SetString(LastSeenTicksKey, lastSeenTicks.ToString(CultureInfo.InvariantCulture));
        PlayerPrefs.Save();
        initialized = true;
        Changed?.Invoke();
    }
#endif
}
