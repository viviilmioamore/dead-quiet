using UnityEngine;

public enum AmbientSoundKind
{
    DrippingWater = 0,
    VentilationHum = 1,
    DistantKnocks = 2,
    MetalCreak = 3,
    WindOutside = 4
}

// Per-zone background audio parameters (ScriptableObject).
[CreateAssetMenu(fileName = "AmbientZoneData", menuName = "DeadQuiet/Atmosphere/Ambient Zone Data")]
public class AmbientZoneData : ScriptableObject
{
    public string zoneName = "Zone";
    public AmbientSoundKind soundKind = AmbientSoundKind.VentilationHum;
    [Tooltip("Optional AudioClip; if null, a lightweight procedural ambient clip is synthesized")]
    public AudioClip clip;
    [Range(0f, 1f)] public float volume = 0.22f;
    public float radius = 10f;
    public bool looping = true;
    public float oneShotIntervalMin = 4.0f;
    public float oneShotIntervalMax = 11.0f;
    [Range(0f, 0.3f)] public float pitchVariation = 0.08f;

    [Header("AudioManager Event IDs (optional; empty = silent/fallback)")]
    public string loopEventId = "";
    public string[] randomOneShotEventIds;
}
