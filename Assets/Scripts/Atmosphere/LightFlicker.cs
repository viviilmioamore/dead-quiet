using UnityEngine;
using UnityEngine.Rendering.Universal;

// Drives a Light2D using a LightFlickerData ScriptableObject:
// supports Stable, ChaoticFlicker, DyingLamp, Dead, EmergencyRedPulse, SparkingBurnout,
// spatial hum/crackle audio synced to flicker, spark VFX via VFXManager, and LightBudgetManager culling.
[RequireComponent(typeof(Light2D))]
public class LightFlicker : MonoBehaviour
{
    public LightFlickerData data;
    [Tooltip("Per-lamp phase offset so neighboring lamps do not sync")]
    public float phaseOffset;
    [Tooltip("Optional override color if alpha > 0")]
    public Color colorOverride = new Color(0f, 0f, 0f, 0f);
    [Tooltip("Optional override outer radius if > 0")]
    public float radiusOverride;

    Light2D light2D;
    AudioSource humSource;
    AudioSource crackleSource;

    bool budgetActive = true;
    bool inOutage;
    float stateTimer;
    float nextSparkTime;
    float lastIntensity;

    static AudioClip cachedHumClip;
    static AudioClip cachedCrackleClip;

    public bool IsDeadPattern => data != null && data.pattern == LightFlickerPattern.Dead;

    void Awake()
    {
        light2D = GetComponent<Light2D>();
        if (phaseOffset == 0f)
            phaseOffset = Mathf.Abs(transform.position.x * 1.37f + transform.position.y * 2.91f) % 10f;

        ApplyStaticConfig();
        SetupAudio();
        ResetStateTimer();
    }

    void OnEnable()
    {
        if (Application.isPlaying)
            LightBudgetManager.Instance.Register(this);
    }

    void OnDisable()
    {
        if (Application.isPlaying && LightBudgetManager.Instance != null)
            LightBudgetManager.Instance.Unregister(this);
    }

    public void SetBudgetActive(bool active)
    {
        if (budgetActive == active && light2D != null && light2D.enabled == (active && !IsDeadPattern))
            return;

        budgetActive = active;
        if (light2D != null)
            light2D.enabled = active && !IsDeadPattern;

        if (humSource != null)
        {
            if (active && !IsDeadPattern && !humSource.isPlaying) humSource.Play();
            else if ((!active || IsDeadPattern) && humSource.isPlaying) humSource.Stop();
        }
    }

    void ApplyStaticConfig()
    {
        if (light2D == null || data == null) return;
        light2D.lightType = Light2D.LightType.Point;
        light2D.color = colorOverride.a > 0.01f ? colorOverride : data.lightColor;
        light2D.pointLightOuterRadius = radiusOverride > 0.1f ? radiusOverride : data.outerRadius;
        light2D.pointLightInnerRadius = data.innerRadius;
        light2D.shadowsEnabled = data.shadowsEnabled;
        light2D.shadowIntensity = data.shadowIntensity;
        light2D.intensity = data.pattern == LightFlickerPattern.Dead ? 0f : data.maxIntensity;
        light2D.enabled = data.pattern != LightFlickerPattern.Dead;
        lastIntensity = light2D.intensity;
    }

    void SetupAudio()
    {
        if (data == null || data.pattern == LightFlickerPattern.Dead) return;
        if (data.humVolume <= 0.001f && data.crackleVolume <= 0.001f) return;

        if (data.humVolume > 0.001f)
        {
            humSource = gameObject.AddComponent<AudioSource>();
            humSource.loop = true;
            humSource.playOnAwake = false;
            humSource.spatialBlend = 1f;
            humSource.rolloffMode = AudioRolloffMode.Linear;
            humSource.minDistance = 1f;
            humSource.maxDistance = Mathf.Max(2f, data.audioMaxDistance);
            humSource.volume = data.humVolume;
            humSource.clip = data.humClip != null ? data.humClip : GetSynthHum(data.humBaseFrequency);
            humSource.Play();
        }

        if (data.crackleVolume > 0.001f && (data.pattern == LightFlickerPattern.ChaoticFlicker ||
            data.pattern == LightFlickerPattern.DyingLamp || data.pattern == LightFlickerPattern.SparkingBurnout))
        {
            crackleSource = gameObject.AddComponent<AudioSource>();
            crackleSource.loop = false;
            crackleSource.playOnAwake = false;
            crackleSource.spatialBlend = 1f;
            crackleSource.rolloffMode = AudioRolloffMode.Linear;
            crackleSource.minDistance = 1f;
            crackleSource.maxDistance = Mathf.Max(2f, data.audioMaxDistance);
            crackleSource.volume = data.crackleVolume;
            crackleSource.clip = data.crackleClip != null ? data.crackleClip : GetSynthCrackle();
        }
    }

    void ResetStateTimer()
    {
        if (data == null) return;
        inOutage = false;
        stateTimer = Random.Range(data.minStableDuration, Mathf.Max(data.minStableDuration, data.maxStableDuration));
    }

    void Update()
    {
        if (light2D == null || data == null || !budgetActive) return;

        float targetIntensity = data.maxIntensity;
        bool triggerCrackle = false;
        bool triggerSpark = false;

        switch (data.pattern)
        {
            case LightFlickerPattern.Stable:
                targetIntensity = data.maxIntensity;
                break;

            case LightFlickerPattern.Dead:
                targetIntensity = 0f;
                light2D.enabled = false;
                break;

            case LightFlickerPattern.EmergencyRedPulse:
            {
                float wave = 0.5f + 0.5f * Mathf.Sin((Time.time + phaseOffset) * data.frequency * Mathf.PI * 2f);
                targetIntensity = Mathf.Lerp(data.minIntensity, data.maxIntensity, wave * wave);
                break;
            }

            case LightFlickerPattern.ChaoticFlicker:
            {
                float n = Mathf.PerlinNoise(Time.time * data.frequency, phaseOffset + 3.17f);
                float threshold = 1f - Mathf.Clamp01(data.glitchChance);
                if (n > threshold)
                {
                    float dip = Mathf.PerlinNoise(Time.time * data.frequency * 3.5f, phaseOffset + 9.4f);
                    targetIntensity = Mathf.Lerp(data.minIntensity, data.maxIntensity * 0.45f, dip);
                    if (lastIntensity > data.maxIntensity * 0.7f) triggerCrackle = true;
                }
                else
                {
                    targetIntensity = Mathf.Lerp(data.maxIntensity * 0.85f, data.maxIntensity, n);
                }
                break;
            }

            case LightFlickerPattern.DyingLamp:
            {
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                {
                    inOutage = !inOutage;
                    if (inOutage)
                    {
                        stateTimer = Random.Range(data.minOutageDuration, Mathf.Max(data.minOutageDuration, data.maxOutageDuration));
                        triggerCrackle = true;
                    }
                    else
                    {
                        stateTimer = Random.Range(data.minStableDuration, Mathf.Max(data.minStableDuration, data.maxStableDuration));
                        triggerCrackle = true;
                    }
                }

                if (inOutage)
                {
                    targetIntensity = data.minIntensity;
                }
                else
                {
                    float n = Mathf.PerlinNoise(Time.time * data.frequency, phaseOffset);
                    targetIntensity = n < data.glitchChance * 0.5f ? data.minIntensity : data.maxIntensity;
                }
                break;
            }

            case LightFlickerPattern.SparkingBurnout:
            {
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                {
                    inOutage = !inOutage;
                    if (inOutage)
                    {
                        stateTimer = Random.Range(data.minOutageDuration, Mathf.Max(data.minOutageDuration, data.maxOutageDuration));
                    }
                    else
                    {
                        stateTimer = Random.Range(0.12f, 0.45f);
                        if (Random.value <= Mathf.Max(0.25f, data.glitchChance))
                            triggerSpark = true;
                        triggerCrackle = true;
                    }
                }

                if (inOutage)
                {
                    targetIntensity = data.minIntensity;
                }
                else
                {
                    float n = Mathf.PerlinNoise(Time.time * data.frequency * 2f, phaseOffset + 5.1f);
                    targetIntensity = Mathf.Lerp(data.minIntensity, data.maxIntensity, n);
                }
                break;
            }
        }

        light2D.intensity = targetIntensity;

        if (humSource != null && data.maxIntensity > 0.001f)
        {
            float norm = Mathf.Clamp01(targetIntensity / data.maxIntensity);
            humSource.volume = data.humVolume * (0.25f + 0.75f * norm);
        }

        if (triggerCrackle && crackleSource != null && !crackleSource.isPlaying)
        {
            crackleSource.pitch = Random.Range(0.85f, 1.25f);
            crackleSource.PlayOneShot(crackleSource.clip, data.crackleVolume);
        }

        if (triggerSpark && Time.time >= nextSparkTime)
        {
            nextSparkTime = Time.time + Mathf.Max(0.4f, data.sparkCooldown);
            if (!string.IsNullOrEmpty(data.sparkVfxId))
                VFXManager.Instance.Play(data.sparkVfxId, transform.position);
        }

        lastIntensity = targetIntensity;
    }

    static AudioClip GetSynthHum(float baseFreq)
    {
        if (cachedHumClip != null) return cachedHumClip;
        int sr = 16000;
        int samples = sr * 2;
        float[] pcm = new float[samples];
        float f1 = Mathf.Clamp(baseFreq, 50f, 220f);
        float f2 = f1 * 2f;
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sr;
            pcm[i] = (Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.25f) * 0.35f;
        }
        cachedHumClip = AudioClip.Create("Synth_LampHum", samples, 1, sr, false);
        cachedHumClip.SetData(pcm, 0);
        return cachedHumClip;
    }

    static AudioClip GetSynthCrackle()
    {
        if (cachedCrackleClip != null) return cachedCrackleClip;
        int sr = 22050;
        int samples = Mathf.CeilToInt(sr * 0.14f);
        float[] pcm = new float[samples];
        var rng = new System.Random(1337);
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 28f);
            float burst = (i % 90 < 18) ? 1f : 0.25f;
            pcm[i] = ((float)rng.NextDouble() * 2f - 1f) * env * burst * 0.8f;
        }
        cachedCrackleClip = AudioClip.Create("Synth_LampCrackle", samples, 1, sr, false);
        cachedCrackleClip.SetData(pcm, 0);
        return cachedCrackleClip;
    }
}
