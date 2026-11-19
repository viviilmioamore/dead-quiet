using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerHealth : MonoBehaviour
{
    [Header("Configuration")]
    [SerializeField] private PlayerConfig config;

    [Header("Runtime State")]
    [SerializeField] private float currentHealth;

    public event Action<float, float> OnDamaged; // (damage, currentHealth)

    public float CurrentHealth => currentHealth;
    public float MaxHealth => config != null ? config.MaxHealth : 100f;

    private void Awake()
    {
        currentHealth = MaxHealth;
    }

    public void TakeDamage(float damage)
    {
        if (currentHealth <= 0f) return;

        currentHealth = Mathf.Max(0f, currentHealth - damage);

        Debug.Log($"Zombie hit player: -{damage:F0} HP, now {currentHealth:F0}");
        OnDamaged?.Invoke(damage, currentHealth);

        if (currentHealth <= 0f)
        {
            Die();
        }
    }
    public void Heal(float amount)
    {
    currentHealth = Mathf.Min(MaxHealth, currentHealth + amount);
    }
    private void Die()
    {
        // ========================================================
        // TEMPORARY: Reload scene on player death.
        // Full death & penalty rules will be implemented in later milestones (see GDD 3.4).
        // ========================================================
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
