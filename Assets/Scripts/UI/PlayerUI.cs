using System.Collections;
using TMPro;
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
    [Tooltip("TMP text showing current weapon and ammo (next to health/stamina bars)")]
    [SerializeField] private TMP_Text weaponStatusTmp;
    [Tooltip("Legacy Text fallback if TMP is not assigned")]
    [SerializeField] private Text weaponStatusText;

    [Header("Hit Feedback Flash")]
    [SerializeField] private Image damageFlashImage;
    [SerializeField] private float flashDuration = 0.2f;
    [SerializeField] private float maxFlashAlpha = 0.45f;

    private float healthBarMaxWidth = 200f;
    private float staminaBarMaxWidth = 200f;
    private float displayedHealthPct = 1f;
    private float displayedStaminaPct = 1f;
    private Coroutine flashCoroutine;

    // Runtime theme overlays (low-HP pulsing red border + noise indicator)
    private Canvas hudOverlayCanvas;
    private Image[] lowHpBorderEdges;
    private TextMeshProUGUI noiseStatusTmp;

    private void Start()
    {
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
        if (playerWeapons == null) playerWeapons = FindFirstObjectByType<PlayerWeapons>();

        if (playerHealth != null)
        {
            playerHealth.OnDamaged += HandlePlayerDamaged;
            displayedHealthPct = Mathf.Clamp01(playerHealth.CurrentHealth / Mathf.Max(1f, playerHealth.MaxHealth));
        }

        if (healthBarFill != null) healthBarMaxWidth = healthBarFill.sizeDelta.x;
        if (staminaBarFill != null) staminaBarMaxWidth = staminaBarFill.sizeDelta.x;

        ApplyThemeToExistingHud();
        BuildThemeOverlays();

        if (damageFlashImage != null)
        {
            damageFlashImage.color = new Color(0.7f, 0.2f, 0.17f, 0f);
            damageFlashImage.raycastTarget = false;
        }
    }

    private void OnDestroy()
    {
        if (playerHealth != null) playerHealth.OnDamaged -= HandlePlayerDamaged;
        if (hudOverlayCanvas != null) Destroy(hudOverlayCanvas.gameObject);
    }

    private void ApplyThemeToExistingHud()
    {
        UITheme t = UITheme.Current;
        if (t == null) return;

        if (healthBarFill != null)
        {
            var img = healthBarFill.GetComponent<Image>();
            if (img != null) img.color = t.dangerRed;
        }
        if (staminaBarFill != null)
        {
            var img = staminaBarFill.GetComponent<Image>();
            if (img != null) img.color = t.highlightAmber;
        }
        if (weaponStatusTmp != null)
        {
            if (t.primaryFont != null) weaponStatusTmp.font = t.primaryFont;
            weaponStatusTmp.color = t.textLight;
            weaponStatusTmp.fontSize = Mathf.Max(t.captionFontSize, weaponStatusTmp.fontSize);
        }
        if (weaponStatusText != null)
        {
            if (t.legacyFallbackFont != null) weaponStatusText.font = t.legacyFallbackFont;
            weaponStatusText.color = t.textLight;
        }
    }

    private void BuildThemeOverlays()
    {
        UITheme t = UITheme.Current;
        if (t == null) return;

        hudOverlayCanvas = UIKit.CreateAdaptiveCanvas("HudThemeOverlay", 40);

        // 1. Low-HP pulsing red border (4 edges, non-blocking)
        lowHpBorderEdges = new Image[4];
        float thickness = 18f;
        Vector2[] mins = { new Vector2(0, 1), new Vector2(0, 0), new Vector2(0, 0), new Vector2(1, 0) };
        Vector2[] maxs = { new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        Vector2[] offMins = { new Vector2(0, -thickness), new Vector2(0, 0), new Vector2(0, 0), new Vector2(-thickness, 0) };
        Vector2[] offMaxs = { new Vector2(0, 0), new Vector2(0, thickness), new Vector2(thickness, 0), new Vector2(0, 0) };

        for (int i = 0; i < 4; i++)
        {
            var edge = UIKit.NewRect("LowHpEdge_" + i, hudOverlayCanvas.transform);
            edge.anchorMin = mins[i];
            edge.anchorMax = maxs[i];
            edge.offsetMin = offMins[i];
            edge.offsetMax = offMaxs[i];
            var img = UIKit.AddPanel(edge, new Color(t.dangerRed.r, t.dangerRed.g, t.dangerRed.b, 0f));
            img.raycastTarget = false;
            lowHpBorderEdges[i] = img;
        }

        // 2. Noise & stance badge (top-right, non-blocking)
        if (!SoundSystem.Silenced && playerController != null)
        {
            var badge = UIKit.NewRect("NoiseBadge", hudOverlayCanvas.transform);
            badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(1f, 1f);
            badge.anchoredPosition = new Vector2(-24f, -20f);
            badge.sizeDelta = new Vector2(270f, 52f);
            var bg = UIKit.AddPanel(badge, t.panelColor, t.woodPlateSprite);
            bg.raycastTarget = false;
            UIKit.AddBorder(badge.gameObject, t);
            noiseStatusTmp = UIKit.AddText("NoiseText", badge, "SILENT  0m", t.captionFontSize, t.secondarySage, TextAlignmentOptions.Center, true, t);
            UIKit.Stretch(noiseStatusTmp.rectTransform, 6f);
        }
    }

    private void Update()
    {
        UpdateBars();
        UpdateWeaponStatus();
        UpdateNoiseAndLowHpBorder();
    }

    private void UpdateBars()
    {
        float smooth = UITheme.Current != null ? UITheme.Current.barSmoothSpeed : 8f;
        float k = Mathf.Clamp01(smooth * Time.unscaledDeltaTime);

        if (playerHealth != null && healthBarFill != null)
        {
            float targetPct = Mathf.Clamp01(playerHealth.CurrentHealth / Mathf.Max(1f, playerHealth.MaxHealth));
            displayedHealthPct = Mathf.Lerp(displayedHealthPct, targetPct, k);
            healthBarFill.sizeDelta = new Vector2(healthBarMaxWidth * displayedHealthPct, healthBarFill.sizeDelta.y);
        }

        if (playerController != null && staminaBarFill != null)
        {
            float maxStamina = playerController.Config != null ? playerController.Config.MaxStamina : 100f;
            float targetPct = Mathf.Clamp01(playerController.CurrentStamina / Mathf.Max(1f, maxStamina));
            displayedStaminaPct = Mathf.Lerp(displayedStaminaPct, targetPct, k);
            staminaBarFill.sizeDelta = new Vector2(staminaBarMaxWidth * displayedStaminaPct, staminaBarFill.sizeDelta.y);
        }
    }

    private void UpdateWeaponStatus()
    {
        string txt = playerWeapons != null ? playerWeapons.WeaponStatusText : "";
        if (weaponStatusTmp != null) weaponStatusTmp.text = txt;
        if (weaponStatusText != null) weaponStatusText.text = txt;
    }

    private void UpdateNoiseAndLowHpBorder()
    {
        UITheme t = UITheme.Current;
        if (t == null) return;

        // Low-HP pulsing red frame
        if (lowHpBorderEdges != null && playerHealth != null)
        {
            float pct = playerHealth.CurrentHealth / Mathf.Max(1f, playerHealth.MaxHealth);
            float alpha = 0f;
            if (pct > 0f && pct <= t.lowHpThreshold)
            {
                float urgency = 1f - (pct / Mathf.Max(0.01f, t.lowHpThreshold));
                float pulse = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * t.lowHpPulseSpeed));
                alpha = t.lowHpBorderMaxAlpha * pulse * Mathf.Lerp(0.45f, 1f, urgency);
            }
            Color c = new Color(t.dangerRed.r, t.dangerRed.g, t.dangerRed.b, alpha);
            for (int i = 0; i < lowHpBorderEdges.Length; i++)
                if (lowHpBorderEdges[i] != null) lowHpBorderEdges[i].color = c;
        }

        // Noise indicator
        if (noiseStatusTmp != null && playerController != null)
        {
            var rb = playerController.GetComponent<Rigidbody2D>();
            bool moving = rb != null && rb.linearVelocity.sqrMagnitude > 0.04f;
            if (!moving || playerController.CurrentMode == PlayerController.MovementMode.Crouch)
            {
                noiseStatusTmp.text = playerController.CurrentMode == PlayerController.MovementMode.Crouch ? "CROUCH  0m" : "QUIET  0m";
                noiseStatusTmp.color = t.secondarySage;
            }
            else if (playerController.CurrentMode == PlayerController.MovementMode.Sprint)
            {
                float r = playerController.SoundConfig != null ? playerController.SoundConfig.SprintRadius : 6f;
                noiseStatusTmp.text = $"SPRINT  {r:0}m";
                noiseStatusTmp.color = t.dangerRed;
            }
            else
            {
                float r = playerController.SoundConfig != null ? playerController.SoundConfig.WalkRadius : 2f;
                noiseStatusTmp.text = $"WALK  {r:0}m";
                noiseStatusTmp.color = t.highlightAmber;
            }
        }
    }

    private void HandlePlayerDamaged(float damage, float currentHealth)
    {
        if (damageFlashImage == null) return;
        if (flashCoroutine != null) StopCoroutine(flashCoroutine);
        flashCoroutine = StartCoroutine(DamageFlashRoutine());
    }

    private IEnumerator DamageFlashRoutine()
    {
        Color red = UITheme.Current != null ? UITheme.Current.dangerRed : Color.red;
        float elapsed = 0f;
        while (elapsed < flashDuration)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(maxFlashAlpha, 0f, elapsed / flashDuration);
            damageFlashImage.color = new Color(red.r, red.g, red.b, alpha);
            yield return null;
        }
        damageFlashImage.color = new Color(red.r, red.g, red.b, 0f);
        flashCoroutine = null;
    }
}
