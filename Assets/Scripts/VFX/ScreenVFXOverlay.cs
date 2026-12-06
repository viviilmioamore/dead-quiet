using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Full-screen UI-only VFX overlay (NO post-processing):
// - Red edge vignette flash + small camera shake on player damage
// - Pulsing red vignette when HP < 25%
// - Player death sequence: slow-mo (~0.3 for 1s), red flash, vignette, desaturation UI tint, heartbeat audio, fade to black
// - Compact F8 VFX quality switcher (Low / Medium / High)
public class ScreenVFXOverlay : MonoBehaviour
{
    static ScreenVFXOverlay instance;
    public static ScreenVFXOverlay Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("ScreenVFXOverlay");
                instance = go.AddComponent<ScreenVFXOverlay>();
            }
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { instance = null; }

    Canvas canvas;
    RawImage vignetteImage;
    Image flashImage;
    Image desatImage;
    Image fadeBlackImage;
    Texture2D vignetteTex;
    AudioSource audioSource;
    AudioClip heartbeatClip;

    PlayerHealth playerHealth;
    float damageFlashTimer;
    bool deathSequencePlaying;

    VFXSettings Settings => VFXManager.Instance != null ? VFXManager.Instance.Settings : null;

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        BuildCanvas();
        BuildHeartbeatAudio();
    }

    void OnDestroy()
    {
        if (vignetteTex != null) Destroy(vignetteTex);
        if (heartbeatClip != null) Destroy(heartbeatClip);
        if (playerHealth != null) playerHealth.OnDamaged -= HandlePlayerDamaged;
        if (instance == this) instance = null;
    }

    void Start()
    {
        BindPlayerHealth();
    }

    void BindPlayerHealth()
    {
        if (playerHealth != null) return;
        playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.OnDamaged += HandlePlayerDamaged;
        }
    }

    void BuildCanvas()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        // Radial vignette texture (transparent center, opaque edges)
        const int sz = 128;
        vignetteTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        vignetteTex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float nx = (x / (float)(sz - 1)) * 2f - 1f;
                float ny = (y / (float)(sz - 1)) * 2f - 1f;
                float d = Mathf.Sqrt(nx * nx + ny * ny);
                float a = Mathf.SmoothStep(0.45f, 1.35f, d);
                px[y * sz + x] = new Color(0.85f, 0.05f, 0.05f, a);
            }
        }
        vignetteTex.SetPixels(px);
        vignetteTex.Apply();

        // Desaturation / cold gray wash layer (UI-only, no post-processing)
        desatImage = CreateFullImage("DesatWash", new Color(0.32f, 0.34f, 0.36f, 0f));

        // Red edge vignette
        var vigGo = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage));
        vigGo.transform.SetParent(transform, false);
        Stretch(vigGo.GetComponent<RectTransform>());
        vignetteImage = vigGo.GetComponent<RawImage>();
        vignetteImage.texture = vignetteTex;
        vignetteImage.color = new Color(1f, 1f, 1f, 0f);
        vignetteImage.raycastTarget = false;

        // Damage / death red flash
        flashImage = CreateFullImage("RedFlash", new Color(0.85f, 0.05f, 0.05f, 0f));

        // Fade to black
        fadeBlackImage = CreateFullImage("FadeBlack", new Color(0f, 0f, 0f, 0f));
    }

    Image CreateFullImage(string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        Stretch(go.GetComponent<RectTransform>());
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    void BuildHeartbeatAudio()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        int sr = 22050;
        float dur = 0.55f;
        int samples = Mathf.CeilToInt(sr * dur);
        float[] pcm = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sr;
            // Double thump ("lub-dub")
            float b1 = Mathf.Exp(-Mathf.Pow((t - 0.08f) / 0.045f, 2f)) * Mathf.Sin(2f * Mathf.PI * 58f * t);
            float b2 = Mathf.Exp(-Mathf.Pow((t - 0.26f) / 0.055f, 2f)) * Mathf.Sin(2f * Mathf.PI * 48f * t) * 0.75f;
            pcm[i] = Mathf.Clamp((b1 + b2) * 0.9f, -1f, 1f);
        }
        heartbeatClip = AudioClip.Create("Heartbeat", samples, 1, sr, false);
        heartbeatClip.SetData(pcm, 0);
    }

    void HandlePlayerDamaged(float damage, float currentHealth)
    {
        if (deathSequencePlaying) return;
        VFXSettings s = Settings;
        damageFlashTimer = s != null ? s.damageFlashDuration : 0.25f;

        float shakeStr = s != null ? s.damageShakeStrength : 0.16f;
        float shakeDur = s != null ? s.damageShakeDuration : 0.14f;
        CameraFollow.Shake(shakeStr, shakeDur);
    }

    void Update()
    {
        if (playerHealth == null) BindPlayerHealth();

        // F8 cycles VFX quality (Low -> Medium -> High)
        if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame && VFXManager.Instance != null)
        {
            VFXManager.Instance.CycleQuality();
        }

        if (deathSequencePlaying) return;

        VFXSettings s = Settings;
        float flashDur = s != null ? s.damageFlashDuration : 0.25f;
        float flashMax = s != null ? s.damageFlashAlpha : 0.48f;

        float flashAlpha = 0f;
        if (damageFlashTimer > 0f)
        {
            damageFlashTimer = Mathf.Max(0f, damageFlashTimer - Time.unscaledDeltaTime);
            flashAlpha = Mathf.Lerp(0f, flashMax, damageFlashTimer / Mathf.Max(0.01f, flashDur));
        }

        float lowHpAlpha = 0f;
        if (playerHealth != null && playerHealth.CurrentHealth > 0f)
        {
            float hpRatio = playerHealth.CurrentHealth / Mathf.Max(1f, playerHealth.MaxHealth);
            float thresh = s != null ? s.lowHealthThreshold : 0.25f;
            if (hpRatio < thresh)
            {
                float spd = s != null ? s.lowHealthPulseSpeed : 3.5f;
                float minA = s != null ? s.lowHealthMinAlpha : 0.14f;
                float maxA = s != null ? s.lowHealthMaxAlpha : 0.40f;
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * spd * Mathf.PI);
                lowHpAlpha = Mathf.Lerp(minA, maxA, pulse);
            }
        }

        if (vignetteImage != null)
            vignetteImage.color = new Color(1f, 1f, 1f, Mathf.Max(lowHpAlpha, flashAlpha));
        if (flashImage != null)
            flashImage.color = new Color(0.85f, 0.05f, 0.05f, flashAlpha * 0.35f);
    }

    public void PlayDeathSequence(Action onComplete)
    {
        if (deathSequencePlaying) return;
        deathSequencePlaying = true;
        StartCoroutine(DeathRoutine(onComplete));
    }

    IEnumerator DeathRoutine(Action onComplete)
    {
        VFXSettings s = Settings;
        float slowScale = s != null ? s.deathSlowMoScale : 0.3f;
        float slowDur = s != null ? s.deathSlowMoDuration : 1.0f;
        float fadeDur = s != null ? s.deathFadeDuration : 0.65f;
        float flashMax = s != null ? s.deathFlashAlpha : 0.62f;
        float desatMax = s != null ? s.deathDesaturateAlpha : 0.45f;
        float hbVol = s != null ? s.deathHeartbeatVolume : 0.65f;

        PlayerController.InputLocked = true;
        Time.timeScale = slowScale;
        CameraFollow.Shake(0.32f, 0.3f);

        if (audioSource != null && heartbeatClip != null)
            audioSource.PlayOneShot(heartbeatClip, hbVol);

        float t = 0f;
        bool secondBeatPlayed = false;
        while (t < slowDur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.05f, slowDur));

            if (!secondBeatPlayed && t >= slowDur * 0.55f)
            {
                secondBeatPlayed = true;
                if (audioSource != null && heartbeatClip != null)
                    audioSource.PlayOneShot(heartbeatClip, hbVol * 0.85f);
            }

            if (flashImage != null)
                flashImage.color = new Color(0.85f, 0.05f, 0.05f, Mathf.Lerp(flashMax, 0.12f, k));
            if (vignetteImage != null)
                vignetteImage.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.5f, 0.9f, k));
            if (desatImage != null)
                desatImage.color = new Color(0.28f, 0.30f, 0.32f, Mathf.Lerp(0f, desatMax, k));

            yield return null;
        }

        // Fade to black
        float ft = 0f;
        while (ft < fadeDur)
        {
            ft += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(ft / Mathf.Max(0.05f, fadeDur));
            if (fadeBlackImage != null)
                fadeBlackImage.color = new Color(0f, 0f, 0f, k);
            yield return null;
        }

        Time.timeScale = 1f;
        onComplete?.Invoke();
    }

    public void PlayQuickFade(float fadeOutSec, float fadeInSec, Action onBlack)
    {
        if (deathSequencePlaying) return;
        StartCoroutine(QuickFadeRoutine(fadeOutSec, fadeInSec, onBlack));
    }

    IEnumerator QuickFadeRoutine(float fadeOutSec, float fadeInSec, Action onBlack)
    {
        PlayerController.InputLocked = true;
        float outDur = Mathf.Max(0.05f, fadeOutSec);
        float inDur = Mathf.Max(0.05f, fadeInSec);

        float t = 0f;
        while (t < outDur)
        {
            t += Time.unscaledDeltaTime;
            if (fadeBlackImage != null)
                fadeBlackImage.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t / outDur));
            yield return null;
        }
        if (fadeBlackImage != null) fadeBlackImage.color = Color.black;

        onBlack?.Invoke();

        t = 0f;
        while (t < inDur)
        {
            t += Time.unscaledDeltaTime;
            if (fadeBlackImage != null)
                fadeBlackImage.color = new Color(0f, 0f, 0f, 1f - Mathf.Clamp01(t / inDur));
            yield return null;
        }
        if (fadeBlackImage != null) fadeBlackImage.color = new Color(0f, 0f, 0f, 0f);
        PlayerController.InputLocked = false;
    }

    void OnGUI()
    {
        if (VFXManager.Instance == null) return;
        string label = "VFX [F8]: " + VFXManager.Instance.Quality;
        if (GUI.Button(new Rect(Screen.width - 140f, Screen.height - 34f, 130f, 26f), label))
        {
            VFXManager.Instance.CycleQuality();
        }
    }
}
