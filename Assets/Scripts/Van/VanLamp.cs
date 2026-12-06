using UnityEngine;
using UnityEngine.Rendering.Universal;

// Warm amber lamp (URP Light 2D). All values come from VanInteriorConfig.
[RequireComponent(typeof(Light2D))]
public class VanLamp : MonoBehaviour
{
    public VanInteriorConfig config;

    Light2D lamp;
    float seed;

    void Awake()
    {
        lamp = GetComponent<Light2D>();
        seed = Random.value * 100f;
        Apply();
    }

    void OnValidate()
    {
        if (lamp == null) lamp = GetComponent<Light2D>();
        Apply();
    }

    void Apply()
    {
        if (config == null || lamp == null) return;
        lamp.lightType = Light2D.LightType.Point;
        lamp.color = config.lampColor;
        lamp.intensity = config.lampIntensity;
        lamp.pointLightOuterRadius = config.lampOuterRadius;
        lamp.pointLightInnerRadius = config.lampInnerRadius;
        lamp.falloffIntensity = config.lampFalloff;
        lamp.shadowsEnabled = false;
    }

    void Update()
    {
        if (config == null || lamp == null || !Application.isPlaying) return;
        bool powered = VanRepairState.IsKeyPartInstalled(config.electricsSystemIndex);
        float baseIntensity = powered ? config.poweredLampIntensity : config.lampIntensity * config.unpoweredLampMultiplier;
        lamp.color = powered ? config.poweredLampColor : config.lampColor;
        float flicker = powered ? config.lampFlicker * 0.25f : config.lampFlicker;
        float n = Mathf.PerlinNoise(Time.time * config.lampFlickerSpeed, seed);
        lamp.intensity = baseIntensity * (1f - flicker * n);
    }
}
