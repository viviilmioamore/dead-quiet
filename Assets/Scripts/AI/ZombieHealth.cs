using UnityEngine;

/// <summary>
/// Hit points for a zombie. Destroyed when health reaches zero.
/// </summary>
public class ZombieHealth : MonoBehaviour
{
    [Header("Configuration")]
    [SerializeField] private ZombieConfig config;

    [Header("Runtime")]
    [SerializeField] private float currentHealth;

    public float CurrentHealth => currentHealth;
    public float MaxHealth
    {
        get
        {
            float baseHp = config != null ? config.MaxHealth : 100f;
            var diff = RaidSiteController.ActiveDifficulty;
            return diff != null ? baseHp * diff.enemyHealthMultiplier : baseHp;
        }
    }
    public bool IsDead => currentHealth <= 0f;

    public event System.Action OnDamaged;
    public event System.Action OnDied;

    private void Awake()
    {
        if (config == null)
        {
            var controller = GetComponent<ZombieController>();
            if (controller != null)
            {
                config = controller.Config;
            }
        }

        currentHealth = MaxHealth;
    }

    private void Start()
    {
        // Re-sync max health after RaidSiteController.Awake sets ActiveDifficulty
        if (!IsDead && currentHealth < MaxHealth)
        {
            currentHealth = MaxHealth;
        }
    }

    /// <summary>
    /// Apply damage. Returns true if this hit killed the zombie.
    /// </summary>
    public bool TakeDamage(float damage) => TakeDamage(damage, false);

    public bool TakeDamage(float damage, bool isBackstab)
    {
        if (IsDead) return false;

        if (!isBackstab && config is EnemyData ed && ed.FrontalArmorDamageMultiplier < 0.99f)
        {
            damage *= ed.FrontalArmorDamageMultiplier;
            VFXManager.Instance.Play("hit_metal", transform.position, Quaternion.identity);
        }

        currentHealth = Mathf.Max(0f, currentHealth - damage);
#if UNITY_EDITOR
        Debug.Log($"{name} took {damage:F0} damage, HP={currentHealth:F0}");
#endif

        if (currentHealth <= 0f)
        {
            Die();
            return true;
        }

        OnDamaged?.Invoke();
        AudioManager.Instance.Play("zombie_hit", transform.position);
        return false;
    }

    private void Die()
    {
        AudioManager.Instance.Play("zombie_death", transform.position);
        AudioManager.Instance.Play("zombie_body_fall", transform.position);
        OnDied?.Invoke();
        var hear = GetComponent<IHearSound>();
        if (hear != null)
        {
            SoundSystem.UnregisterListener(hear);
        }

        // Disable gameplay components so the corpse cannot move, block, or attack
        var controller = GetComponent<ZombieController>();
        if (controller != null)
        {
            controller.HideIndicator();
            controller.DisableFlashlight();
            controller.enabled = false;
        }
        var mover = GetComponent<ZombieMover>();
        if (mover != null)
        {
            mover.Stop();
            mover.enabled = false;
        }
        var rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }
        foreach (var col in GetComponentsInChildren<Collider2D>())
            if (col != null) col.enabled = false;

        // Blood decal + low-poly gib shards + corpse fall animation with corpse limit
        VFXManager.Instance.SpawnBloodDecal(transform.position);
        VFXManager.Instance.Play("zombie_death_gibs", transform.position, Quaternion.identity);

        var corpse = gameObject.AddComponent<ZombieCorpse>();
        VFXManager.Instance.RegisterCorpse(corpse);
    }
}
