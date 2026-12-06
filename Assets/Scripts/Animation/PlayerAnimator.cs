using UnityEngine;

/// <summary>
/// Read-only animation driver for the Player.
/// Syncs Animator parameters (Speed, WalkSpeedMult, IsCrouching, IsSprinting, Attack, Shoot, Hit, Die)
/// from existing PlayerController, PlayerWeapons, and PlayerHealth without altering gameplay logic.
/// </summary>
public class PlayerAnimator : MonoBehaviour
{
    [Header("Configuration")]
    public AnimationSettings settings;

    [Header("References")]
    public Animator animator;
    public SpriteRenderer visualRenderer;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int WalkSpeedMultHash = Animator.StringToHash("WalkSpeedMult");
    private static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
    private static readonly int IsSprintingHash = Animator.StringToHash("IsSprinting");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int ShootHash = Animator.StringToHash("Shoot");
    private static readonly int HitHash = Animator.StringToHash("Hit");
    private static readonly int DieHash = Animator.StringToHash("Die");

    private Rigidbody2D rb;
    private PlayerController controller;
    private PlayerWeapons weapons;
    private PlayerHealth health;
    private bool isDead;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        controller = GetComponent<PlayerController>();
        weapons = GetComponent<PlayerWeapons>();
        health = GetComponent<PlayerHealth>();

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (visualRenderer == null && animator != null) visualRenderer = animator.GetComponent<SpriteRenderer>();

        ApplyVisualScale();
    }

    private void OnEnable()
    {
        if (weapons != null)
        {
            weapons.KnifeAttacked += OnKnifeAttacked;
            weapons.PistolShot += OnPistolShot;
        }
        if (health != null)
        {
            health.OnDamaged += OnDamaged;
            health.OnDied += OnDied;
        }
    }

    private void OnDisable()
    {
        if (weapons != null)
        {
            weapons.KnifeAttacked -= OnKnifeAttacked;
            weapons.PistolShot -= OnPistolShot;
        }
        if (health != null)
        {
            health.OnDamaged -= OnDamaged;
            health.OnDied -= OnDied;
        }
    }

    private void ApplyVisualScale()
    {
        if (visualRenderer == null || visualRenderer.transform == transform) return;
        // Scale is controlled by CharacterVisualData + PPU; keep Visual at (1, 1, 1) with zero per-clip scaling
        visualRenderer.transform.localScale = Vector3.one;
    }

    private void Update()
    {
        if (animator == null || isDead) return;

        float speed = rb != null ? rb.linearVelocity.magnitude : 0f;
        float threshold = settings != null ? settings.moveSpeedThreshold : 0.12f;
        float effectiveSpeed = speed >= threshold ? speed : 0f;

        bool isCrouching = controller != null && controller.CurrentMode == PlayerController.MovementMode.Crouch;
        bool isSprinting = controller != null && controller.CurrentMode == PlayerController.MovementMode.Sprint;

        float refSpeed = settings != null ? Mathf.Max(0.1f, settings.playerWalkReferenceSpeed) : 4f;
        float minMult = settings != null ? settings.minWalkAnimSpeed : 0.5f;
        float maxMult = settings != null ? settings.maxWalkAnimSpeed : 2.2f;
        float walkMult = effectiveSpeed > 0f ? effectiveSpeed / refSpeed : 1f;

        if (isCrouching && settings != null) walkMult *= settings.crouchAnimSpeedMultiplier;
        else if (isSprinting && settings != null) walkMult *= settings.sprintAnimSpeedMultiplier;

        walkMult = Mathf.Clamp(walkMult, minMult, maxMult);

        animator.SetFloat(SpeedHash, effectiveSpeed);
        animator.SetFloat(WalkSpeedMultHash, walkMult);
        animator.SetBool(IsCrouchingHash, isCrouching);
        animator.SetBool(IsSprintingHash, isSprinting);
    }

    private void OnKnifeAttacked()
    {
        if (animator != null && !isDead) animator.SetTrigger(AttackHash);
    }

    private void OnPistolShot()
    {
        if (animator != null && !isDead) animator.SetTrigger(ShootHash);
    }

    private void OnDamaged(float damage, float currentHp)
    {
        if (animator != null && !isDead && currentHp > 0f) animator.SetTrigger(HitHash);
    }

    private void OnDied()
    {
        isDead = true;
        if (animator != null)
        {
            animator.SetFloat(SpeedHash, 0f);
            animator.SetTrigger(DieHash);
        }
    }
}
