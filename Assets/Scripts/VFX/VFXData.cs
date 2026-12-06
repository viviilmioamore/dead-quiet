using UnityEngine;

public enum VFXKind
{
    ParticleBurst = 0,
    MuzzleFlash = 1,
    BulletTracer = 2,
    ShellCasing = 3,
    ArrowTrail = 4,
    MeleeArc = 5,
    BloodDecal = 6,
    DebrisCloud = 7,
    Explosion = 8,
    SmokePuff = 9
}

// Single VFX definition (GDD 6.3 Basic layer).
// All tunable values (duration, scale, color, Light 2D, audio, camera shake) live in this ScriptableObject.
[CreateAssetMenu(fileName = "VFXData_New", menuName = "DeadQuiet/VFX Data")]
public class VFXData : ScriptableObject
{
    [Header("Identity")]
    public string id = "vfx_default";
    [Tooltip("Optional custom prefab. If empty, VFXManager spawns a pooled procedural effect based on Kind.")]
    public GameObject prefab;
    public VFXKind kind = VFXKind.ParticleBurst;

    [Header("Timing & Transform")]
    public float duration = 0.45f;
    public float scale = 1f;

    [Header("Visuals")]
    public Color color = Color.white;
    public Color secondaryColor = new Color(0.8f, 0.8f, 0.8f, 0.8f);
    public int particleCount = 12;
    public float particleSpeedMin = 1.5f;
    public float particleSpeedMax = 4.5f;
    public float particleSizeMin = 0.08f;
    public float particleSizeMax = 0.18f;
    [Range(1f, 360f)] public float spreadAngle = 360f;
    public float gravity = 0f;
    [Tooltip("True = square/shard look; False = soft circle look")]
    public bool useShardShape = false;

    [Header("Light 2D Flash")]
    public bool useLight = false;
    public float lightIntensity = 1.2f;
    public float lightRadius = 4.5f;
    public float lightDuration = 0.05f;
    public Color lightColor = new Color(1f, 0.85f, 0.45f, 1f);

    [Header("Audio")]
    public AudioClip soundClip;
    [Range(0f, 1f)] public float soundVolume = 0.45f;
    [Tooltip("Procedural synth pitch (Hz) used when soundClip is empty; 0 = silent")]
    public float synthFrequency = 0f;
    public float synthDuration = 0.12f;
    [Range(0f, 1f)] public float synthNoiseMix = 0.5f;

    [Header("Camera Shake")]
    public float cameraShakeStrength = 0f;
    public float cameraShakeDuration = 0.12f;
}
