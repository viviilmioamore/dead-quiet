using UnityEngine;

// Specialized enemy archetype parameters (e.g. Large Zombie in AutoService pit).
// Inherits ZombieConfig so it works directly with the existing ZombieController & ZombieHealth AI.
[CreateAssetMenu(fileName = "EnemyData_New", menuName = "DeadQuiet/Enemy Data")]
public class EnemyData : ZombieConfig
{
    [Header("Enemy Variant Visuals")]
    [Tooltip("Visual scale multiplier applied to the zombie prefab")]
    [SerializeField] private float visualScale = 1.35f;

    [Tooltip("Tint applied to the zombie body sprite")]
    [SerializeField] private Color tintColor = new Color(0.85f, 0.48f, 0.42f, 1f);

    [Header("Scaffolding Runner (Perched Ambush)")]
    [Tooltip("Starts perched on elevated scaffolding; on first Alert jumps down and creates landing noise")]
    [SerializeField] private bool startsPerchedOnScaffolding = false;
    [Tooltip("Duration of jump-down animation in seconds")]
    [SerializeField] private float jumpDownDuration = 0.28f;
    [Tooltip("SoundWave radius emitted when landing after jumping off scaffolding")]
    [SerializeField] private float jumpDownNoiseRadius = 10f;
    [Tooltip("Forward jump offset in meters when dropping off scaffolding")]
    [SerializeField] private float jumpDownDistance = 1.6f;

    [Header("Armored Guard Flashlight")]
    [Tooltip("If true, guard carries a night flashlight whose beam catches the player")]
    [SerializeField] private bool hasFlashlight = false;
    [Tooltip("Flashlight detection and light range in meters")]
    [SerializeField] private float flashlightRange = 11f;
    [Tooltip("Flashlight cone outer angle in degrees")]
    [Range(15f, 120f)]
    [SerializeField] private float flashlightAngle = 46f;
    [Tooltip("Flashlight Light2D color")]
    [SerializeField] private Color flashlightColor = new Color(1.0f, 0.93f, 0.72f, 1f);
    [Tooltip("Flashlight Light2D intensity")]
    [SerializeField] private float flashlightIntensity = 1.35f;

    [Header("SWAT Helmet & Frontal Armor")]
    [Tooltip("Damage multiplier for frontal hits (1 = no armor; 0.55 = absorbs 45% frontal damage; backstabs bypass armor)")]
    [Range(0.1f, 1f)]
    [SerializeField] private float frontalArmorDamageMultiplier = 1f;

    public float VisualScale => visualScale;
    public Color TintColor => tintColor;
    public bool StartsPerchedOnScaffolding => startsPerchedOnScaffolding;
    public float JumpDownDuration => jumpDownDuration;
    public float JumpDownNoiseRadius => jumpDownNoiseRadius;
    public float JumpDownDistance => jumpDownDistance;
    public bool HasFlashlight => hasFlashlight;
    public float FlashlightRange => flashlightRange;
    public float FlashlightAngle => flashlightAngle;
    public Color FlashlightColor => flashlightColor;
    public float FlashlightIntensity => flashlightIntensity;
    public float FrontalArmorDamageMultiplier => frontalArmorDamageMultiplier;
}
