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

    public VisionConfig Config => visionConfig;

    private void Awake()
    {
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

#if UNITY_EDITOR
    private void Update()
    {
        if (!Application.isPlaying)
        {
            ApplyConfig();
        }
    }
#endif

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
