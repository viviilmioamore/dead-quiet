using UnityEngine;
using UnityEngine.Rendering.Universal;

[ExecuteAlways]
public class PlayerVision : MonoBehaviour
{
    [Header("Configuration")]
    [Tooltip("Tunable vision parameters: cone angle, range, close-range glow, ambient brightness")]
    [SerializeField] private VisionConfig visionConfig;

    [Header("Light References")]
    [Tooltip("Spot/Point Light 2D acting as the flashlight cone")]
    [SerializeField] private Light2D coneLight;

    [Tooltip("Circular Point Light 2D around player")]
    [SerializeField] private Light2D closeLight;

    [Tooltip("Global ambient light in the scene")]
    [SerializeField] private Light2D globalLight;

    [Header("Flashlight Runtime")]
    [SerializeField] private bool flashlightOn = true;

    private static AudioClip cachedClickClip;

    public VisionConfig Config => visionConfig;
    public bool IsFlashlightOn => flashlightOn;

    private void Awake()
    {
        flashlightOn = true;
        ApplyConfig();
    }

    private void Start()
    {
        ApplyConfig();
    }

    private void OnValidate()
    {
        ApplyConfig();
    }

    private void Update()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            ApplyConfig();
            return;
        }
#endif
        if (!PlayerController.InputLocked && KeyInput.FlashlightTogglePressed())
        {
            SetFlashlight(!flashlightOn, true);
        }
    }

    public void SetFlashlight(bool on, bool playSound = false)
    {
        flashlightOn = on;
        if (coneLight != null)
            coneLight.enabled = flashlightOn;

        if (playSound && Application.isPlaying)
        {
            AudioClip clip = GetClickClip();
            if (clip != null)
                AudioSource.PlayClipAtPoint(clip, transform.position, 0.35f * UISettingsStore.SfxVolume * UISettingsStore.MasterVolume);
        }
    }

    private static AudioClip GetClickClip()
    {
        if (cachedClickClip != null) return cachedClickClip;
        int sr = 22050;
        int n = Mathf.CeilToInt(sr * 0.045f);
        float[] pcm = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 95f);
            pcm[i] = (Mathf.Sin(2f * Mathf.PI * 1850f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 720f * t) * 0.4f) * env;
        }
        cachedClickClip = AudioClip.Create("Synth_FlashlightClick", n, 1, sr, false);
        cachedClickClip.SetData(pcm, 0);
        return cachedClickClip;
    }

    public void ApplyConfig()
    {
        if (visionConfig == null) return;

        if (coneLight != null)
        {
            coneLight.lightType = Light2D.LightType.Point;
            coneLight.pointLightOuterAngle = visionConfig.ConeOuterAngle;
            coneLight.pointLightInnerAngle = Mathf.Min(visionConfig.ConeInnerAngle, visionConfig.ConeOuterAngle);
            coneLight.pointLightOuterRadius = visionConfig.ConeRange;
            coneLight.pointLightInnerRadius = 0f;
            coneLight.intensity = visionConfig.FlashlightIntensity;
            coneLight.color = visionConfig.FlashlightColor;
            coneLight.shadowsEnabled = true;
            coneLight.shadowIntensity = 1.0f;
            if (Application.isPlaying) coneLight.enabled = flashlightOn;
        }

        if (closeLight != null)
        {
            closeLight.lightType = Light2D.LightType.Point;
            closeLight.pointLightOuterAngle = 360f;
            closeLight.pointLightInnerAngle = 360f;
            closeLight.pointLightOuterRadius = visionConfig.CloseRangeRadius;
            closeLight.pointLightInnerRadius = 0.2f;
            closeLight.intensity = visionConfig.CloseRangeIntensity;
            closeLight.color = visionConfig.CloseRangeColor;
            closeLight.shadowsEnabled = false;
        }

        if (globalLight != null)
        {
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.intensity = visionConfig.AmbientIntensity;
            globalLight.color = visionConfig.AmbientColor;
        }
    }
}
