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

    [Tooltip("HP the player wakes up with after dying in a raid (GDD 3.4)")]
    [SerializeField] private float respawnHealth = 20f;

    [Header("Heavy Cargo (2x2 Key Parts)")]
    [Tooltip("Speed multiplier while carrying a heavy 2x2 item (e.g. Car Battery)")]
    [Range(0.2f, 1f)]
    [SerializeField] private float heavyCarrySpeedMultiplier = 0.65f;

    [Tooltip("Disable sprinting while carrying a heavy item")]
    [SerializeField] private bool disableSprintWhenHeavy = true;

    [Tooltip("Minimum slotsTaken for an item to count as heavy cargo")]
    [SerializeField] private int heavyItemMinSlots = 4;

    [Header("Van Body & Armor Bonus (GDD 5.1.1)")]
    [Tooltip("Index of the Body & Armor system in VanSystemData")]
    [SerializeField] private int armorSystemIndex = 2;
    [Tooltip("Damage multiplier during raids/escape after Body & Armor key part is installed (e.g. 0.70 = 30% less damage)")]
    [Range(0.2f, 1f)]
    [SerializeField] private float armorEscapeDamageMultiplier = 0.70f;

    public float RespawnHealth => respawnHealth;
    public float CrouchSpeed => crouchSpeed;
    public float WalkSpeed => walkSpeed;
    public float SprintSpeed => sprintSpeed;
    public float MaxStamina => maxStamina;
    public float StaminaDrainRate => staminaDrainRate;
    public float StaminaRegenRate => staminaRegenRate;
    public float MaxHealth => maxHealth;
    public float HeavyCarrySpeedMultiplier => heavyCarrySpeedMultiplier;
    public bool DisableSprintWhenHeavy => disableSprintWhenHeavy;
    public int HeavyItemMinSlots => heavyItemMinSlots;
    public int ArmorSystemIndex => armorSystemIndex;
    public float ArmorEscapeDamageMultiplier => armorEscapeDamageMultiplier;
}
