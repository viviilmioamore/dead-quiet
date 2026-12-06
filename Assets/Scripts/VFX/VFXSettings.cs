using System.Collections.Generic;
using UnityEngine;

public enum VFXQuality
{
    Low = 0,
    Medium = 1,
    High = 2
}

// Global VFX limits, quality presets, screen feedback and SoundWave color settings (GDD 6.3 Basic layer).
// Stored in Assets/Resources/VFX/VFXSettings.asset so VFXManager loads it automatically in every scene.
[CreateAssetMenu(fileName = "VFXSettings", menuName = "DeadQuiet/VFX Settings")]
public class VFXSettings : ScriptableObject
{
    [Header("Quality Presets")]
    public VFXQuality defaultQuality = VFXQuality.High;
    [Range(0.1f, 1f)] public float lowParticleMultiplier = 0.35f;
    [Range(0.1f, 1f)] public float mediumParticleMultiplier = 0.65f;
    [Range(0.1f, 1f)] public float highParticleMultiplier = 1.0f;

    [Header("Limits")]
    [Tooltip("Maximum active particles across pooled bursts")]
    public int maxParticles = 400;
    [Tooltip("Maximum blood puddle decals kept in the scene (oldest recycled first)")]
    public int maxBloodDecals = 40;
    [Tooltip("Maximum zombie corpses kept in the scene (oldest fade out first)")]
    public int maxCorpses = 20;
    [Tooltip("Seconds it takes for an evicted corpse to fade out")]
    public float corpseFadeDuration = 2.0f;
    [Tooltip("Default pool prewarm count per effect")]
    public int poolInitialSize = 4;

    [Header("Sorting")]
    public string effectsSortingLayer = "Effects";
    public int decalSortingOrder = 1;
    public int corpseSortingOrder = 2;
    public int vfxSortingOrder = 15;

    [Header("Player Damage & Low HP Feedback")]
    public float damageFlashDuration = 0.25f;
    [Range(0f, 1f)] public float damageFlashAlpha = 0.48f;
    public float damageShakeStrength = 0.16f;
    public float damageShakeDuration = 0.14f;
    [Range(0.05f, 0.5f)] public float lowHealthThreshold = 0.25f;
    public float lowHealthPulseSpeed = 3.5f;
    [Range(0f, 1f)] public float lowHealthMinAlpha = 0.14f;
    [Range(0f, 1f)] public float lowHealthMaxAlpha = 0.40f;

    [Header("Player Death Sequence (UI overlay, no post-processing)")]
    [Range(0.05f, 1f)] public float deathSlowMoScale = 0.3f;
    public float deathSlowMoDuration = 1.0f;
    public float deathFadeDuration = 0.65f;
    [Range(0f, 1f)] public float deathFlashAlpha = 0.62f;
    [Range(0f, 1f)] public float deathDesaturateAlpha = 0.45f;
    [Range(0f, 1f)] public float deathHeartbeatVolume = 0.65f;

    [Header("SoundWave Color by Radius (GDD 3.2)")]
    public float soundQuietMaxRadius = 5f;
    public float soundLoudMinRadius = 15f;
    public Color soundQuietColor = new Color(1.0f, 0.92f, 0.28f, 0.72f);
    public Color soundMediumColor = new Color(1.0f, 0.55f, 0.15f, 0.78f);
    public Color soundLoudColor = new Color(1.0f, 0.18f, 0.14f, 0.85f);

    [Header("Surface Hit Mapping")]
    public string[] metalTags = { "Metal" };
    public string[] woodTags = { "Wood" };
    public string[] stoneTags = { "Stone", "Concrete" };
    public string defaultHitVfxId = "hit_stone";
    public string metalHitVfxId = "hit_metal";
    public string woodHitVfxId = "hit_wood";
    public string bloodHitVfxId = "hit_blood";

    [Header("Registered VFXData Assets")]
    public List<VFXData> effects = new List<VFXData>();

    public float GetParticleMultiplier(VFXQuality quality)
    {
        return quality switch
        {
            VFXQuality.Low => lowParticleMultiplier,
            VFXQuality.Medium => mediumParticleMultiplier,
            _ => highParticleMultiplier
        };
    }

    public Color GetSoundWaveColor(float radius)
    {
        if (radius <= soundQuietMaxRadius) return soundQuietColor;
        if (radius >= soundLoudMinRadius) return soundLoudColor;
        float t = Mathf.InverseLerp(soundQuietMaxRadius, soundLoudMinRadius, radius);
        if (t < 0.5f) return Color.Lerp(soundQuietColor, soundMediumColor, t * 2f);
        return Color.Lerp(soundMediumColor, soundLoudColor, (t - 0.5f) * 2f);
    }

    public string ResolveSurfaceHitVfx(Collider2D col)
    {
        if (col == null) return defaultHitVfxId;
        string tag = col.tag;
        if (MatchesAny(tag, metalTags)) return metalHitVfxId;
        if (MatchesAny(tag, woodTags)) return woodHitVfxId;
        if (MatchesAny(tag, stoneTags)) return defaultHitVfxId;

        string n = col.gameObject.name.ToLowerInvariant();
        if (n.Contains("wood") || n.Contains("crate") || n.Contains("shelf") || n.Contains("desk") || n.Contains("pallet") || n.Contains("counter") || n.Contains("door"))
            return woodHitVfxId;
        if (n.Contains("car") || n.Contains("van") || n.Contains("metal") || n.Contains("lift") || n.Contains("rack") || n.Contains("cabinet") || n.Contains("pump") || n.Contains("barrel"))
            return metalHitVfxId;
        return defaultHitVfxId;
    }

    static bool MatchesAny(string value, string[] list)
    {
        if (string.IsNullOrEmpty(value) || list == null) return false;
        for (int i = 0; i < list.Length; i++)
            if (list[i] == value) return true;
        return false;
    }
}
