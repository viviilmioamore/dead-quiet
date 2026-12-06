using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 7-day local daily rewards configuration (ScriptableObject, stored at Assets/Resources/UI/DailyRewardData.asset).
/// All tunable values (rewards, icons, special flag, streak rules, UI animation timings) live here.
/// </summary>
[CreateAssetMenu(menuName = "DeadQuiet/Daily Reward Data", fileName = "DailyRewardData")]
public class DailyRewardData : ScriptableObject
{
    [Serializable]
    public class RewardEntry
    {
        public ItemData item;
        public int count = 1;
    }

    [Serializable]
    public class DayReward
    {
        public int dayNumber = 1;
        public string label = "Day 1";
        public Sprite icon;
        public bool isSpecial;
        public List<RewardEntry> rewards = new List<RewardEntry>();
    }

    [Header("7-Day Schedule")]
    public List<DayReward> days = new List<DayReward>();

    [Header("Storage Integration")]
    [Tooltip("Van storage config used to check stash slot capacity before claiming")]
    public VanStorageConfig storageConfig;
    public int fallbackStashCapacity = 24;

    [Header("Streak Rules")]
    [Tooltip("Maximum full calendar days that may be skipped without resetting the streak (1 = skipping 1 day keeps streak, 2+ resets to Day 1)")]
    public int maxSkippedDaysAllowed = 1;

    [Header("UI Animation & Audio Stub")]
    public float todayPulseSpeed = 3.2f;
    public float todayPulseAmplitude = 0.035f;
    public float claimFlyDuration = 0.55f;
    [Range(0f, 1f)] public float claimSoundVolume = 0.35f;

    static DailyRewardData cached;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { cached = null; }

    public static DailyRewardData Current
    {
        get
        {
            if (cached == null) cached = Resources.Load<DailyRewardData>("UI/DailyRewardData");
            return cached;
        }
    }

    public int StashCapacity => storageConfig != null ? storageConfig.capacitySlots : fallbackStashCapacity;
}
