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
    public event Action OnDied;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => config != null ? config.MaxHealth : 100f;

    private void Awake()
    {
        currentHealth = MaxHealth;

        // After dying in a previous raid the player wakes up in the van with reduced HP.
        if (PlayerStash.PendingRespawnHealth >= 0f)
        {
            currentHealth = Mathf.Clamp(PlayerStash.PendingRespawnHealth, 1f, MaxHealth);
            PlayerStash.PendingRespawnHealth = -1f;
        }
    }

    public void TakeDamage(float damage)
    {
        if (currentHealth <= 0f) return;

        int armorIdx = config != null ? config.ArmorSystemIndex : 2;
        if (VanRepairState.IsKeyPartInstalled(armorIdx))
        {
            float mult = config != null ? config.ArmorEscapeDamageMultiplier : 0.70f;
            damage *= mult;
        }

        currentHealth = Mathf.Max(0f, currentHealth - damage);

#if UNITY_EDITOR
        Debug.Log($"Player hit: -{damage:F0} HP, now {currentHealth:F0}");
#endif
        AudioManager.Instance.Play("player_hurt", transform.position);
        OnDamaged?.Invoke(damage, currentHealth);

        if (currentHealth > 0f && currentHealth <= MaxHealth * 0.30f && !heartbeatHandle.IsValid)
            heartbeatHandle = AudioManager.Instance.PlayLoop("heartbeat_low_hp");

        if (currentHealth <= 0f)
        {
            Die();
        }
    }
    AudioHandle heartbeatHandle = AudioHandle.Invalid;
    public void Heal(float amount)
    {
        currentHealth = Mathf.Min(MaxHealth, currentHealth + amount);
        if (currentHealth > MaxHealth * 0.30f && heartbeatHandle.IsValid)
        {
            AudioManager.Instance.Stop(heartbeatHandle, 0.5f);
            heartbeatHandle = AudioHandle.Invalid;
        }
    }
    private bool isDead;

    private void Die()
    {
        if (isDead) return;
        if (BlockpostController.TryHandleCheckpointDeath(this)) return;
        isDead = true;
        if (heartbeatHandle.IsValid) { AudioManager.Instance.Stop(heartbeatHandle, 0.2f); heartbeatHandle = AudioHandle.Invalid; }
        AudioManager.Instance.Play("player_death", transform.position);
        AudioManager.Instance.Play("game_over_sting");
        OnDied?.Invoke();

        // Death: the raid backpack is lost (never deposited), the stash is untouched.
        PlayerStash.ClearLoadout();
        PlayerStash.PendingRespawnHealth = config != null ? config.RespawnHealth : 20f;
        MapState.OnDied();
        ScreenVFXOverlay.Instance.PlayDeathSequence(() => RaidEndScreen.ShowDeath());
    }
}
