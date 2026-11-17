using UnityEngine;

[CreateAssetMenu(fileName = "SoundConfig", menuName = "DeadQuiet/SoundConfig")]
public class SoundConfig : ScriptableObject
{
    [Header("Noise Radii (meters / Unity units)")]
    [Tooltip("Crouch noise radius (0m = completely silent)")]
    [SerializeField] private float crouchRadius = 0f;

    [Tooltip("Normal walk noise radius (2m)")]
    [SerializeField] private float walkRadius = 2f;

    [Tooltip("Sprint noise radius (6m)")]
    [SerializeField] private float sprintRadius = 6f;

    [Tooltip("Melee strike noise radius (2.5m)")]
    [SerializeField] private float meleeRadius = 2.5f;

    [Tooltip("Stepping on broken glass / puddle noise radius (8m)")]
    [SerializeField] private float glassOrPuddleRadius = 8f;

    [Tooltip("Suppressed pistol shot noise radius (7m)")]
    [SerializeField] private float pistolSuppressedRadius = 7f;

    [Tooltip("Unsuppressed pistol shot noise radius (18m)")]
    [SerializeField] private float pistolUnsuppressedRadius = 18f;

    [Tooltip("Shotgun blast noise radius (35m)")]
    [SerializeField] private float shotgunRadius = 35f;

    [Header("Footstep Intervals (seconds)")]
    [Tooltip("Time between footstep sounds while walking")]
    [SerializeField] private float walkFootstepInterval = 0.5f;

    [Tooltip("Time between footstep sounds while sprinting")]
    [SerializeField] private float sprintFootstepInterval = 0.35f;

    [Header("SoundWave Visuals")]
    [Tooltip("Expansion speed of the sound wave ring (units per second)")]
    [SerializeField] private float ringExpansionSpeed = 25f;

    [Tooltip("Fade out time after reaching full radius (seconds)")]
    [SerializeField] private float ringFadeTime = 0.35f;

    [Tooltip("Line thickness of the sound wave ring")]
    [SerializeField] private float ringLineWidth = 0.15f;

    public float CrouchRadius => crouchRadius;
    public float WalkRadius => walkRadius;
    public float SprintRadius => sprintRadius;
    public float MeleeRadius => meleeRadius;
    public float GlassOrPuddleRadius => glassOrPuddleRadius;
    public float PistolSuppressedRadius => pistolSuppressedRadius;
    public float PistolUnsuppressedRadius => pistolUnsuppressedRadius;
    public float ShotgunRadius => shotgunRadius;

    public float WalkFootstepInterval => walkFootstepInterval;
    public float SprintFootstepInterval => sprintFootstepInterval;

    public float RingExpansionSpeed => ringExpansionSpeed;
    public float RingFadeTime => ringFadeTime;
    public float RingLineWidth => ringLineWidth;
}
