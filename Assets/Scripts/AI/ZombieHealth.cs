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
    public float MaxHealth => config != null ? config.MaxHealth : 100f;
    public bool IsDead => currentHealth <= 0f;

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

    /// <summary>
    /// Apply damage. Returns true if this hit killed the zombie.
    /// </summary>
    public bool TakeDamage(float damage)
    {
        if (IsDead) return false;

        currentHealth = Mathf.Max(0f, currentHealth - damage);
        Debug.Log($"{name} took {damage:F0} damage, HP={currentHealth:F0}");

        if (currentHealth <= 0f)
        {
            Die();
            return true;
        }

        return false;
    }

    private void Die()
    {
        var hear = GetComponent<IHearSound>();
        if (hear != null)
        {
            SoundSystem.UnregisterListener(hear);
        }
        Destroy(gameObject);
    }
}
