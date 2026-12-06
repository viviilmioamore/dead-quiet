using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    public enum MovementMode
    {
        Crouch,
        Walk,
        Sprint
    }

    [Header("Configuration")]
    [Tooltip("Tunable gameplay parameters for the player")]
    [SerializeField] private PlayerConfig config;

    [Tooltip("Tunable noise radii and footstep intervals")]
    [SerializeField] private SoundConfig soundConfig;

    [Tooltip("Main camera used for screen-to-world mouse cursor calculation")]
    [SerializeField] private Camera mainCamera;

    [Header("Runtime State")]
    [SerializeField] private MovementMode currentMode = MovementMode.Walk;
    [SerializeField] private float currentStamina;

    private Rigidbody2D rb;
    private PlayerInventory inventory;
    private Vector2 moveInput;
    private Vector2 mouseWorldPos;
    private float footstepTimer = 0f;
    private Vector2 slipVelocity;
    private float slipEndTime;

    /// <summary>When true, movement input is ignored (a UI panel is open).</summary>
    public static bool InputLocked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInputLock() { InputLocked = false; }

    public MovementMode CurrentMode => currentMode;
    public float CurrentStamina => currentStamina;
    public PlayerConfig Config => config;
    public SoundConfig SoundConfig => soundConfig;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        inventory = GetComponent<PlayerInventory>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;

        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (soundConfig != null)
        {
            SoundSystem.Config = soundConfig;
        }

        if (config != null)
        {
            currentStamina = config.MaxStamina;
        }
        else
        {
            currentStamina = 100f;
        }
    }

    private void Update()
    {
        HandleInput();
        if (InputLocked) moveInput = Vector2.zero;
        UpdateStaminaAndMode();
        UpdateMouseAim();
        UpdateFootsteps();
        HandleDebugInput();
    }

    private void FixedUpdate()
    {
        ApplyMovement();
        ApplyRotation();
    }

    private void HandleInput()
    {
        moveInput = Vector2.zero;

        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) moveInput.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) moveInput.y -= 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) moveInput.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) moveInput.x += 1f;
        }

        var gamepad = Gamepad.current;
        if (gamepad != null && moveInput == Vector2.zero)
        {
            moveInput = gamepad.leftStick.ReadValue();
        }

        if (moveInput.sqrMagnitude > 1f)
        {
            moveInput.Normalize();
        }
    }

    private void UpdateStaminaAndMode()
    {
        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;

        bool crouchHeld = false;
        bool sprintHeld = false;

        if (keyboard != null)
        {
            crouchHeld = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed || keyboard.cKey.isPressed;
            sprintHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
        }

        if (gamepad != null)
        {
            if (gamepad.buttonEast.isPressed) crouchHeld = true;
            if (gamepad.leftStickButton.isPressed) sprintHeld = true;
        }

        bool isMoving = moveInput.sqrMagnitude > 0.001f;
        bool carryingHeavy = IsCarryingHeavy();
        if (carryingHeavy && (config == null || config.DisableSprintWhenHeavy))
        {
            sprintHeld = false;
        }

        float maxStamina = config != null ? config.MaxStamina : 100f;
        float drainRate = config != null ? config.StaminaDrainRate : 25f;
        float regenRate = config != null ? config.StaminaRegenRate : 15f;

        if (crouchHeld)
        {
            currentMode = MovementMode.Crouch;
        }
        else if (sprintHeld && isMoving && currentStamina > 0.1f)
        {
            currentMode = MovementMode.Sprint;
        }
        else
        {
            currentMode = MovementMode.Walk;
        }

        if (currentMode == MovementMode.Sprint && isMoving)
        {
            currentStamina = Mathf.Max(0f, currentStamina - drainRate * Time.deltaTime);
            if (currentStamina <= 0f)
            {
                currentMode = MovementMode.Walk;
            }
        }
        else
        {
            currentStamina = Mathf.Min(maxStamina, currentStamina + regenRate * Time.deltaTime);
        }
    }

    private void UpdateMouseAim()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
            if (mainCamera == null) return;
        }

        if (Mouse.current != null)
        {
            Vector2 mouseScreen = Mouse.current.position.ReadValue();
            float planeDistance = Mathf.Abs(mainCamera.transform.position.z - transform.position.z);
            Vector3 worldPos = mainCamera.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, planeDistance));
            mouseWorldPos = new Vector2(worldPos.x, worldPos.y);
        }
    }

    private void ApplyMovement()
    {
        float speed = 4f;
        if (config != null)
        {
            speed = currentMode switch
            {
                MovementMode.Crouch => config.CrouchSpeed,
                MovementMode.Sprint => config.SprintSpeed,
                _ => config.WalkSpeed
            };
        }

        if (IsCarryingHeavy())
        {
            speed *= config != null ? config.HeavyCarrySpeedMultiplier : 0.65f;
        }

        if (Time.time < slipEndTime)
        {
            rb.linearVelocity = slipVelocity;
            return;
        }

        rb.linearVelocity = moveInput * speed;
    }

    public void ApplySlip(Vector2 direction, float slipSpeed, float duration)
    {
        if (duration <= 0f || slipSpeed <= 0f) return;
        Vector2 dir = direction.sqrMagnitude > 0.001f ? direction.normalized : (Vector2)transform.up;
        slipVelocity = dir * slipSpeed;
        slipEndTime = Time.time + duration;
    }

    public bool IsCarryingHeavy()
    {
        if (inventory == null) return false;
        int minSlots = config != null ? config.HeavyItemMinSlots : 4;
        return inventory.HasHeavyItem(minSlots);
    }

    private void ApplyRotation()
    {
        Vector2 lookDir = mouseWorldPos - rb.position;
        if (lookDir.sqrMagnitude > 0.001f)
        {
            // Sprite faces up (+Y) by default, so we subtract 90 degrees
            float targetAngle = Mathf.Atan2(lookDir.y, lookDir.x) * Mathf.Rad2Deg - 90f;
            rb.MoveRotation(targetAngle);
        }
    }

    private void UpdateFootsteps()
    {
        if (soundConfig == null) return;

        bool isMoving = moveInput.sqrMagnitude > 0.001f;

        if (!isMoving || currentMode == MovementMode.Crouch)
        {
            // Crouch or standing still is completely silent
            footstepTimer = 0f;
            return;
        }

        float interval = currentMode == MovementMode.Sprint ? soundConfig.SprintFootstepInterval : soundConfig.WalkFootstepInterval;
        float radius = currentMode == MovementMode.Sprint ? soundConfig.SprintRadius : soundConfig.WalkRadius;

        footstepTimer -= Time.deltaTime;
        if (footstepTimer <= 0f)
        {
            SoundSystem.Emit(transform.position, radius);
            footstepTimer = interval;
        }
    }

    private void HandleDebugInput()
    {
        // ========================================================
        // DEBUG: Temporary sound / scene test keys (remove later)
        // F1 = Suppressed pistol (7m)
        // F2 = Unsuppressed pistol (18m)
        // F3 = Shotgun (35m)
        // F5 = Reload active scene
        // (Keys 1/2/R are reserved for weapons)
        // ========================================================
        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.f5Key.wasPressedThisFrame)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }

            if (soundConfig != null)
            {
                if (keyboard.f1Key.wasPressedThisFrame)
                {
                    SoundSystem.Emit(transform.position, soundConfig.PistolSuppressedRadius);
                }
                else if (keyboard.f2Key.wasPressedThisFrame)
                {
                    SoundSystem.Emit(transform.position, soundConfig.PistolUnsuppressedRadius);
                }
                else if (keyboard.f3Key.wasPressedThisFrame)
                {
                    SoundSystem.Emit(transform.position, soundConfig.ShotgunRadius);
                }
            }
        }
        // ========================================================
        // END DEBUG
        // ========================================================
    }
}
