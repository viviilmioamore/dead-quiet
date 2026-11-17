using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class PlayerUI : MonoBehaviour
{
    [Header("Player References")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private PlayerController playerController;
    [SerializeField] private PlayerWeapons playerWeapons;

    [Header("UI Bar RectTransforms")]
    [SerializeField] private RectTransform healthBarFill;
    [SerializeField] private RectTransform staminaBarFill;

    [Header("Weapon / Ammo Overlay")]
    [Tooltip("Text showing current weapon and ammo (next to health/stamina bars)")]
    [SerializeField] private Text weaponStatusText;

    [Header("Hit Feedback Flash")]
    [SerializeField] private Image damageFlashImage;
    [SerializeField] private float flashDuration = 0.2f;
    [SerializeField] private float maxFlashAlpha = 0.45f;

    private float healthBarMaxWidth = 200f;
    private float staminaBarMaxWidth = 200f;
    private Coroutine flashCoroutine;

    private void Start()
    {
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
        if (playerWeapons == null) playerWeapons = FindFirstObjectByType<PlayerWeapons>();

        if (playerHealth != null)
        {
            playerHealth.OnDamaged += HandlePlayerDamaged;
        }

        if (healthBarFill != null)
        {
            healthBarMaxWidth = healthBarFill.sizeDelta.x;
        }
        if (staminaBarFill != null)
        {
            staminaBarMaxWidth = staminaBarFill.sizeDelta.x;
        }

        if (damageFlashImage != null)
        {
            damageFlashImage.color = new Color(1f, 0f, 0f, 0f);
            damageFlashImage.raycastTarget = false;
        }
    }

    private void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDamaged -= HandlePlayerDamaged;
        }
    }

    private void Update()
    {
        UpdateBars();
        UpdateWeaponStatus();
    }

    private void UpdateBars()
    {
        if (playerHealth != null && healthBarFill != null)
        {
            float healthPercent = Mathf.Clamp01(playerHealth.CurrentHealth / playerHealth.MaxHealth);
            healthBarFill.sizeDelta = new Vector2(healthBarMaxWidth * healthPercent, healthBarFill.sizeDelta.y);
        }

        if (playerController != null && staminaBarFill != null)
        {
            float maxStamina = playerController.Config != null ? playerController.Config.MaxStamina : 100f;
            float staminaPercent = Mathf.Clamp01(playerController.CurrentStamina / maxStamina);
            staminaBarFill.sizeDelta = new Vector2(staminaBarMaxWidth * staminaPercent, staminaBarFill.sizeDelta.y);
        }
    }

    private void UpdateWeaponStatus()
    {
        if (weaponStatusText == null) return;

        if (playerWeapons != null)
        {
            weaponStatusText.text = playerWeapons.WeaponStatusText;
        }
        else
        {
            weaponStatusText.text = "";
        }
    }

    private void HandlePlayerDamaged(float damage, float currentHealth)
    {
        if (damageFlashImage == null) return;

        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
        }
        flashCoroutine = StartCoroutine(DamageFlashRoutine());
    }

    private IEnumerator DamageFlashRoutine()
    {
        float elapsed = 0f;
        while (elapsed < flashDuration)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(maxFlashAlpha, 0f, elapsed / flashDuration);
            damageFlashImage.color = new Color(1f, 0f, 0f, alpha);
            yield return null;
        }
        damageFlashImage.color = new Color(1f, 0f, 0f, 0f);
        flashCoroutine = null;
    }
}
