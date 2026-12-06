using UnityEngine;

public enum LightFlickerPattern
{
    Stable = 0,
    ChaoticFlicker = 1,
    DyingLamp = 2,
    Dead = 3,
    EmergencyRedPulse = 4,
    SparkingBurnout = 5
}

// Tunable lighting pattern and lamp audio settings for LightFlicker (ScriptableObject, no hard-coded values).
[CreateAssetMenu(fileName = "LightFlickerData", menuName = "DeadQuiet/Atmosphere/Light Flicker Data")]
public class LightFlickerData : ScriptableObject
{
    [Header("Pattern")]
    public LightFlickerPattern pattern = LightFlickerPattern.Stable;
    public Color lightColor = new Color(0.82f, 0.96f, 0.88f, 1f);
    public float minIntensity = 0.05f;
    public float maxIntensity = 0.55f;
    public float outerRadius = 7f;
    public float innerRadius = 0.5f;
    public bool shadowsEnabled = true;
    [Range(0f, 1f)] public float shadowIntensity = 0.8f;

    [Header("Timing & Glitch")]
    [Tooltip("Flicker noise speed or emergency pulse speed (Hz)")]
    public float frequency = 6f;
    [Range(0f, 1f)] public float glitchChance = 0.25f;
    public float minStableDuration = 2.0f;
    public float maxStableDuration = 6.0f;
    public float minOutageDuration = 1.2f;
    public float maxOutageDuration = 4.0f;

    [Header("Sparks (SparkingBurnout)")]
    public string sparkVfxId = "trap_electric_sparks";
    public float sparkCooldown = 1.8f;

    [Header("Lamp Audio (Optional clips; procedural fallback used if null)")]
    public AudioClip humClip;
    public AudioClip crackleClip;
    [Range(0f, 1f)] public float humVolume = 0.14f;
    [Range(0f, 1f)] public float crackleVolume = 0.28f;
    public float audioMaxDistance = 9f;
    public float humBaseFrequency = 110f;

    [Header("Budget & Culling")]
    public int priority = 1;
    public float cullDistance = 24f;
}
