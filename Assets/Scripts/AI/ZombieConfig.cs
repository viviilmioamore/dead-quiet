using UnityEngine;

[CreateAssetMenu(fileName = "ZombieConfig", menuName = "DeadQuiet/ZombieConfig")]
public class ZombieConfig : ScriptableObject
{
    [Header("Movement Speeds (m/s)")]
    [Tooltip("Movement speed while patrolling or investigating (m/s)")]
    [SerializeField] private float moveSpeedPatrol = 1.8f;

    [Tooltip("Movement speed while chasing the player (m/s)")]
    [SerializeField] private float moveSpeedChase = 4.2f;

    [Header("Vision")]
    [Tooltip("Vision field of view cone angle in degrees (90 degrees)")]
    [Range(10f, 180f)]
    [SerializeField] private float visionConeAngle = 90f;

    [Tooltip("Maximum sight range in meters (8 units)")]
    [SerializeField] private float visionRange = 8f;

    [Header("Hearing & Sounds")]
    [Tooltip("Noise radius threshold: >= this triggers Alert, < this triggers Suspicious (12 units)")]
    [SerializeField] private float loudSoundThreshold = 12f;

    [Tooltip("Sound wave radius emitted when zombie screams in Alert (5 units)")]
    [SerializeField] private float screamRadius = 5f;

    [Header("Behavior Timers")]
    [Tooltip("Duration in seconds the zombie searches at the last known position (6 seconds)")]
    [SerializeField] private float searchDuration = 6f;

    [Tooltip("Pause time in seconds at each patrol waypoint (1 second)")]
    [SerializeField] private float waypointPauseTime = 1f;

    [Tooltip("Wait time in seconds upon reaching the sound position before searching (2 seconds)")]
    [SerializeField] private float suspiciousWaitTime = 2f;

    [Tooltip("Time in seconds player must be out of sight before Alert drops to Search (1 second)")]
    [SerializeField] private float lostSightTimeout = 1f;

    [Header("Health")]
    [Tooltip("Maximum zombie hit points")]
    [SerializeField] private float maxHealth = 100f;

    [Header("Combat")]
    [Tooltip("Damage dealt per attack (20 HP)")]
    [SerializeField] private float attackDamage = 20f;

    [Tooltip("Maximum distance to deal attack damage (0.8 units)")]
    [SerializeField] private float attackRange = 0.8f;

    [Tooltip("Cooldown between attacks in seconds (1 second)")]
    [SerializeField] private float attackCooldown = 1f;

    [Header("Footstep Noise (0 = silent)")]
    [Tooltip("SoundWave radius emitted per heavy footstep while moving (0 = silent)")]
    [SerializeField] private float footstepNoiseRadius = 0f;

    [Tooltip("Seconds between heavy footsteps while moving")]
    [SerializeField] private float footstepInterval = 0.85f;

    public float MoveSpeedPatrol => moveSpeedPatrol;
    public float MoveSpeedChase => moveSpeedChase;
    public float VisionConeAngle => visionConeAngle;
    public float VisionRange => visionRange;
    public float LoudSoundThreshold => loudSoundThreshold;
    public float ScreamRadius => screamRadius;
    public float SearchDuration => searchDuration;
    public float WaypointPauseTime => waypointPauseTime;
    public float SuspiciousWaitTime => suspiciousWaitTime;
    public float LostSightTimeout => lostSightTimeout;
    public float MaxHealth => maxHealth;
    public float AttackDamage => attackDamage;
    public float AttackRange => attackRange;
    public float AttackCooldown => attackCooldown;
    public float FootstepNoiseRadius => footstepNoiseRadius;
    public float FootstepInterval => footstepInterval;
}
