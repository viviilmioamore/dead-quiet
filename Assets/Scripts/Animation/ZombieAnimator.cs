using UnityEngine;

/// <summary>
/// Read-only animation driver for Zombies.
/// Reads movement velocity and ZombieController.CurrentState (Idle/Patrol/Suspicious/Alert/Search),
/// syncs walk playback speed to prevent sliding, triggers Attack/Hit/Die, and holds final frame on death.
/// </summary>
public class ZombieAnimator : MonoBehaviour
{
    [Header("Configuration")]
    public AnimationSettings settings;

    [Header("References")]
    public Animator animator;
    public SpriteRenderer visualRenderer;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int WalkSpeedMultHash = Animator.StringToHash("WalkSpeedMult");
    private static readonly int AIStateHash = Animator.StringToHash("AIState");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int HitHash = Animator.StringToHash("Hit");
    private static readonly int DieHash = Animator.StringToHash("Die");

    private Rigidbody2D rb;
    private ZombieController controller;
    private ZombieHealth health;
    private bool isDead;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        controller = GetComponent<ZombieController>();
        health = GetComponent<ZombieHealth>();

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (visualRenderer == null && animator != null) visualRenderer = animator.GetComponent<SpriteRenderer>();

        ApplyVisualScale();
    }

    private void Start()
    {
        // Copy EnemyData tint to the visual renderer if applicable
        if (visualRenderer != null && controller != null && controller.Config is EnemyData ed)
        {
            visualRenderer.color = ed.TintColor;
        }
    }

    private void OnEnable()
    {
        if (controller != null) controller.OnAttacked += OnAttacked;
        if (health != null)
        {
            health.OnDamaged += OnDamaged;
            health.OnDied += OnDied;
        }
    }

    private void OnDisable()
    {
        if (controller != null) controller.OnAttacked -= OnAttacked;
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

        float refSpeed = settings != null ? Mathf.Max(0.1f, settings.zombieWalkReferenceSpeed) : 2.0f;
        float minMult = settings != null ? settings.minWalkAnimSpeed : 0.5f;
        float maxMult = settings != null ? settings.maxWalkAnimSpeed : 2.2f;
        float walkMult = effectiveSpeed > 0f ? Mathf.Clamp(effectiveSpeed / refSpeed, minMult, maxMult) : 1f;

        int aiState = controller != null ? (int)controller.CurrentState : 0;

        animator.SetFloat(SpeedHash, effectiveSpeed);
        animator.SetFloat(WalkSpeedMultHash, walkMult);
        animator.SetInteger(AIStateHash, aiState);
    }

    private void OnAttacked()
    {
        if (animator != null && !isDead) animator.SetTrigger(AttackHash);
    }

    private void OnDamaged()
    {
        if (animator != null && !isDead) animator.SetTrigger(HitHash);
    }

    private void OnDied()
    {
        isDead = true;
        if (animator != null)
        {
            animator.SetFloat(SpeedHash, 0f);
            animator.SetTrigger(DieHash);
            // Without a dedicated death clip, freeze the animator on the current frame while ZombieCorpse plays fall
            if (!animator.HasState(0, Animator.StringToHash("Death")))
            {
                animator.speed = 0f;
            }
        }
    }
}
