using UnityEngine;
using UnityEngine.Rendering.Universal;

// Flickering ceiling lamp (Supermarket trap, GDD 5.3): periodically plunges part of an aisle into darkness.
// All durations, intensities and colors come from TrapData.
[RequireComponent(typeof(Light2D))]
public class FlickeringLamp : MonoBehaviour
{
    public TrapData data;
    [Tooltip("Initial phase offset in seconds so lamps do not all blink in unison")]
    public float phaseOffset = 0f;

    Light2D lamp;

    void Awake()
    {
        lamp = GetComponent<Light2D>();
        ApplyStaticSettings();
    }

    void ApplyStaticSettings()
    {
        if (lamp == null || data == null) return;
        lamp.lightType = Light2D.LightType.Point;
        lamp.color = data.lampColor;
        lamp.pointLightOuterRadius = data.lampOuterRadius;
        lamp.pointLightInnerRadius = 0.5f;
        lamp.shadowsEnabled = true;
        lamp.shadowIntensity = 0.85f;
        lamp.intensity = data.lampOnIntensity;
    }

    void Update()
    {
        if (lamp == null || data == null) return;

        float onDur = Mathf.Max(0.1f, data.lampOnDuration);
        float offDur = Mathf.Max(0.1f, data.lampOffDuration);
        float flkDur = Mathf.Max(0.05f, data.lampFlickerDuration);
        float cycle = onDur + flkDur + offDur + flkDur;
        float t = (Time.time + phaseOffset) % cycle;

        if (t < onDur)
        {
            lamp.intensity = data.lampOnIntensity;
        }
        else if (t < onDur + flkDur)
        {
            float n = Mathf.PerlinNoise(Time.time * 28f, phaseOffset + 1.3f);
            lamp.intensity = n > 0.45f ? data.lampOnIntensity : data.lampOffIntensity;
        }
        else if (t < onDur + flkDur + offDur)
        {
            lamp.intensity = data.lampOffIntensity;
        }
        else
        {
            float n = Mathf.PerlinNoise(Time.time * 28f, phaseOffset + 7.7f);
            lamp.intensity = n > 0.5f ? data.lampOnIntensity : data.lampOffIntensity;
        }
    }
}
