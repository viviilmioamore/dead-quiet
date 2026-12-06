using UnityEngine;

// Parameters of one trap type (GDD 5.4). Every trap makes noise through SoundSystem.Emit.
// Create via: Right click in Project > Create > DeadQuiet > Trap Data
[CreateAssetMenu(menuName = "DeadQuiet/Trap Data", fileName = "TrapData_New")]
public class TrapData : ScriptableObject
{
    [Header("Effect")]
    public string displayName = "Trap";
    [Tooltip("SoundWave radius in meters when the trap fires")]
    public float noiseRadius = 8f;
    [Tooltip("Damage to the player when the trap fires (0 = none)")]
    public float damage = 0f;
    [Tooltip("On-screen message when the trap fires")]
    public string firedMessage = "";
    [Tooltip("True: the wave starts under the player. False: at the trap")]
    public bool emitAtPlayer = true;

    [Header("Triggering")]
    [Tooltip("Crouched movement does not trigger it")]
    public bool crouchSafe = false;
    [Tooltip("Fires only once (tripwire with cans)")]
    public bool triggerOnce = false;
    [Tooltip("Keeps firing while the player moves inside (broken glass)")]
    public bool repeatWhileMoving = false;
    public float repeatInterval = 0.6f;
    [Tooltip("Non-repeating traps fire again after the player left and this time passed")]
    public float rearmDelay = 1.5f;

    [Header("Disarm")]
    public bool canBeDisarmed = false;
    [Tooltip("Item needed to disarm (wire cutters). Empty = no item needed")]
    public ItemData disarmItem;
    public bool consumeDisarmItem = true;
    [Tooltip("Seconds of holding E")]
    public float disarmHoldTime = 2f;
    [Tooltip("Max distance from the trap zone to disarm it")]
    public float disarmRange = 1.6f;

    [Header("Placeholder look")]
    public Color idleColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
    public Color firedColor = new Color(0.9f, 0.3f, 0.2f, 0.6f);
    public Color disarmedColor = new Color(0.3f, 0.6f, 0.3f, 0.4f);

    [Header("Falling Shelf / Scaffolding")]
    [Tooltip("On-screen interaction prompt when near the shelf/scaffolding")]
    public string pushPrompt = "[E] Push Shelf";
    [Tooltip("Damage dealt to zombies under the falling shelf")]
    public float zombieDamage = 150f;
    [Tooltip("Distance the shelf falls in its fall direction (meters)")]
    public float fallDistance = 2.0f;
    [Tooltip("Fall animation duration (seconds)")]
    public float fallDuration = 0.22f;
    [Tooltip("Min SoundWave radius that counts as a gunshot / blast near the shelf")]
    public float gunshotMinSoundRadius = 7f;
    [Tooltip("Max distance from a gunshot origin to knock the shelf down")]
    public float gunshotTriggerDistance = 4.5f;
    [Tooltip("Extra width/height padding of the crush zone")]
    public Vector2 crushZoneSize = new Vector2(5.5f, 2.2f);

    [Header("Flickering Lamp")]
    [Tooltip("Seconds the lamp stays steady on")]
    public float lampOnDuration = 3.5f;
    [Tooltip("Seconds the lamp stays dark")]
    public float lampOffDuration = 2.5f;
    [Tooltip("Seconds of rapid flicker before switching state")]
    public float lampFlickerDuration = 0.6f;
    [Tooltip("Light intensity when on")]
    public float lampOnIntensity = 0.75f;
    [Tooltip("Light intensity when off")]
    public float lampOffIntensity = 0.0f;
    [Tooltip("Outer light radius in meters")]
    public float lampOuterRadius = 7.5f;
    [Tooltip("Light color")]
    public Color lampColor = new Color(0.75f, 0.90f, 1.0f, 1f);

    [Header("Slip (Oil Puddle)")]
    [Tooltip("Slide speed when slipping on oil (0 = no slide)")]
    public float slipSpeed = 0f;
    [Tooltip("Duration of the slip slide in seconds (0 = disabled)")]
    public float slipDuration = 0f;

    [Header("Car Lift Trap")]
    [Tooltip("Distance at which a moving zombie bumps the lift lever and drops the car")]
    public float leverZombieTriggerRadius = 0.75f;

    [Header("Explosive Canister & Fire Zone")]
    [Tooltip("Instant blast radius on detonation (meters)")]
    public float explosionRadius = 3.0f;
    [Tooltip("Instant blast damage to player")]
    public float explosionDamagePlayer = 35f;
    [Tooltip("Instant blast damage to zombies")]
    public float explosionDamageZombie = 120f;
    [Tooltip("How long the fire zone burns (seconds)")]
    public float fireDuration = 7.0f;
    [Tooltip("Radius of the burning fire zone (meters)")]
    public float fireRadius = 2.6f;
    [Tooltip("Seconds between fire damage ticks")]
    public float fireTickInterval = 0.5f;
    [Tooltip("Fire damage per tick to player")]
    public float fireDamagePerTickPlayer = 8f;
    [Tooltip("Fire damage per tick to zombies")]
    public float fireDamagePerTickZombie = 20f;
    [Tooltip("Visual color of the burning fire zone")]
    public Color fireColor = new Color(1f, 0.42f, 0.08f, 0.65f);

    [Header("Locked Door")]
    [Tooltip("Key item that unlocks the door quickly without consuming a lockpick")]
    public ItemData keyItem;
    [Tooltip("Seconds to hold E when unlocking with the key")]
    public float keyUnlockTime = 0.5f;
    [Tooltip("Whether the key is consumed on unlock")]
    public bool consumeKey = false;
    [Tooltip("True for electronic locks that open or become pickable when floor power is cut")]
    public bool isElectricLock = false;
    [Tooltip("Allow forcing/breaking the door open without key or lockpick (creates loud noise)")]
    public bool allowForceBreak = false;
    [Tooltip("Hold time to force-break the door barehanded / with crowbar")]
    public float forceBreakHoldTime = 2.4f;
    [Tooltip("SoundWave radius when forcing the door without lockpick")]
    public float forceBreakNoiseRadius = 14f;
    [Tooltip("Optional tool (e.g. crowbar/repair kit) that speeds up noisy break-in")]
    public ItemData crowbarItem;
    public float crowbarBreakHoldTime = 1.4f;
    public float crowbarBreakNoiseRadius = 8f;

    [Header("Slamming Corridor Door")]
    [Tooltip("Delay in seconds before the corridor door slams shut behind the player")]
    public float slamDelay = 0.35f;

    [Header("Floor Hole (Slab Breach)")]
    [Tooltip("Seconds between ambient falling-dust VFX puffs at the hole edge")]
    public float holeDustInterval = 3.2f;

    [Header("Swinging Crane Load")]
    [Tooltip("Half-amplitude of crane load swing in meters")]
    public float swingAmplitude = 4.5f;
    [Tooltip("Full back-and-forth swing cycle in seconds")]
    public float swingPeriod = 4.4f;
    [Tooltip("Radius of the swinging load hitbox in meters")]
    public float swingHitRadius = 1.35f;
    [Tooltip("Cooldown between damage hits to the same target (seconds)")]
    public float swingHitCooldown = 1.1f;
    [Tooltip("Pause duration at each end of the bridge crane rail cycle (seconds)")]
    public float cranePauseSeconds = 1.6f;
    [Tooltip("SoundWave radius when dropping a container via the dispatch lever")]
    public float craneDropNoiseRadius = 25f;
    [Tooltip("Crush radius of the dropped container (meters)")]
    public float craneDropCrushRadius = 3.6f;

    [Header("Railcar Hazard")]
    [Tooltip("Speed of the rolling freight railcar (m/s)")]
    public float railcarSpeed = 14f;
    [Tooltip("Warning delay in seconds before the railcar rolls through")]
    public float railcarWarningDelay = 2.2f;
    [Tooltip("Trigger distance from player to start the railcar event")]
    public float railcarTriggerRadius = 11f;

    [Header("VFX")]
    [Tooltip("Optional VFXData id played via VFXManager when this trap triggers")]
    public string vfxId = "";
}
