using UnityEngine;

/// <summary>
/// ScriptableObject storing all tunable values for player weapons.
/// Edit this asset in Inspector to balance the game without touching code.
/// </summary>
[CreateAssetMenu(fileName = "WeaponConfig", menuName = "DeadQuiet/WeaponConfig")]
public class WeaponConfig : ScriptableObject
{
    [Header("--- Hunting Knife (Melee) ---")]
    [Tooltip("Damage dealt per knife hit to a zombie from the front")]
    [SerializeField] private float knifeDamage = 50f;

    [Tooltip("Instant-kill damage multiplier when striking from behind (undetected stealth kill)")]
    [SerializeField] private float knifeBackstabMultiplier = 10f;

    [Tooltip("Maximum strike range from player center (meters)")]
    [SerializeField] private float knifeRange = 1.3f;

    [Tooltip("Arc width of the knife sweep (degrees). Hits zombies in this cone in front of player")]
    [SerializeField] private float knifeArcDegrees = 60f;

    [Tooltip("Noise radius emitted on a knife attack (GDD: 2.5m)")]
    [SerializeField] private float knifeNoiseRadius = 2.5f;

    [Tooltip("Minimum seconds between knife attacks")]
    [SerializeField] private float knifeAttackCooldown = 0.45f;

    [Tooltip("Angle behind zombie (degrees from their back) that counts as a backstab")]
    [SerializeField] private float backstabAngle = 60f;

    [Header("--- 9mm Pistol (Ranged) ---")]
    [Tooltip("Damage dealt per pistol bullet")]
    [SerializeField] private float pistolDamage = 80f;

    [Tooltip("Maximum effective range of pistol raycast (meters)")]
    [SerializeField] private float pistolRange = 25f;

    [Tooltip("Noise radius when firing WITHOUT suppressor (GDD: 18m)")]
    [SerializeField] private float pistolNoiseRadiusUnsuppressed = 18f;

    [Tooltip("Noise radius when firing WITH suppressor (GDD: 7m)")]
    [SerializeField] private float pistolNoiseRadiusSuppressed = 7f;

    [Tooltip("Minimum seconds between pistol shots (fire rate)")]
    [SerializeField] private float pistolFireRate = 0.3f;

    [Tooltip("Maximum bullets in one magazine")]
    [SerializeField] private int pistolMagazineSize = 12;

    [Tooltip("Total reserve ammo the player starts with")]
    [SerializeField] private int pistolStartingReserveAmmo = 24;

    [Tooltip("Time in seconds to reload the pistol")]
    [SerializeField] private float pistolReloadTime = 1.8f;

    [Tooltip("Maximum number of shots a suppressor lasts before breaking")]
    [SerializeField] private int suppressorDurability = 10;

    // ---- Public accessors ----
    public float KnifeDamage           => knifeDamage;
    public float KnifeBackstabMultiplier => knifeBackstabMultiplier;
    public float KnifeRange            => knifeRange;
    public float KnifeArcDegrees       => knifeArcDegrees;
    public float KnifeNoiseRadius      => knifeNoiseRadius;
    public float KnifeAttackCooldown   => knifeAttackCooldown;
    public float BackstabAngle         => backstabAngle;

    public float PistolDamage                  => pistolDamage;
    public float PistolRange                   => pistolRange;
    public float PistolNoiseRadiusUnsuppressed => pistolNoiseRadiusUnsuppressed;
    public float PistolNoiseRadiusSuppressed   => pistolNoiseRadiusSuppressed;
    public float PistolFireRate                => pistolFireRate;
    public int   PistolMagazineSize            => pistolMagazineSize;
    public int   PistolStartingReserveAmmo     => pistolStartingReserveAmmo;
    public float PistolReloadTime              => pistolReloadTime;
    public int   SuppressorDurability          => suppressorDurability;
}
