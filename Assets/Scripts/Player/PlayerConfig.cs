using UnityEngine;

[CreateAssetMenu(fileName = "PlayerConfig", menuName = "DeadQuiet/PlayerConfig")]
public class PlayerConfig : ScriptableObject
{
    [Header("Movement Speeds (m/s)")]
    [Tooltip("Movement speed while crouching (Ctrl)")]
    [SerializeField] private float crouchSpeed = 2.0f;

    [Tooltip("Normal movement speed (WASD)")]
    [SerializeField] private float walkSpeed = 4.0f;

    [Tooltip("Movement speed while sprinting (Shift)")]
    [SerializeField] private float sprintSpeed = 7.0f;

    [Header("Stamina System")]
    [Tooltip("Maximum stamina capacity")]
    [SerializeField] private float maxStamina = 100f;

    [Tooltip("Stamina drained per second while sprinting")]
    [SerializeField] private float staminaDrainRate = 25f;

    [Tooltip("Stamina recovered per second when not sprinting")]
    [SerializeField] private float staminaRegenRate = 15f;

    [Header("Health")]
    [Tooltip("Maximum player health capacity")]
    [SerializeField] private float maxHealth = 100f;

    public float CrouchSpeed => crouchSpeed;
    public float WalkSpeed => walkSpeed;
    public float SprintSpeed => sprintSpeed;
    public float MaxStamina => maxStamina;
    public float StaminaDrainRate => staminaDrainRate;
    public float StaminaRegenRate => staminaRegenRate;
    public float MaxHealth => maxHealth;
}
