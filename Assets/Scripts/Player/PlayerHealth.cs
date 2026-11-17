using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerHealth : MonoBehaviour
{
    [Header("Configuration")]
    [SerializeField] private PlayerConfig config;

    [Header("Runtime State")]
    [SerializeField] private float currentHealth;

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

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    private void Die()
    {
        // ========================================================
        // TEMPORARY: Reload scene on player death.
        // Full death & penalty rules will be implemented in later milestones (see GDD 3.4).
        // ========================================================
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void OnGUI()
    {
        // Debug display of player health and stamina in top-left corner
        GUI.color = Color.white;
        GUI.Label(new Rect(10, 10, 300, 25), $"HP: {currentHealth:F0}/{MaxHealth:F0}");
    }
}
