using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Sweeps or rotates a 2D spotlight / emergency beacon Light2D when activated (e.g. by blockpost siren).
/// Works smoothly alongside LightBudgetManager without bypassing active-light limits.
/// </summary>
public class RotatingSpotlight2D : MonoBehaviour
{
    public enum MotionMode { ContinuousSpin, BackAndForthSweep }

    public MotionMode mode = MotionMode.BackAndForthSweep;
    public float speedDegPerSec = 48f;
    public float sweepHalfAngle = 55f;
    public bool startActive = false;
    public bool pulseIntensity = false;
    public float minIntensity = 0.4f;
    public float maxIntensity = 1.6f;
    public float pulseSpeed = 4.5f;

    Light2D targetLight;
    float baseZ;
    float elapsed;
    bool isRunning;

    void Awake()
    {
        targetLight = GetComponent<Light2D>();
        baseZ = transform.localEulerAngles.z;
        SetActiveState(startActive);
    }

    public void SetActiveState(bool active)
    {
        isRunning = active;
        if (targetLight != null)
            targetLight.enabled = active;
    }

    void Update()
    {
        if (!isRunning) return;

        elapsed += Time.deltaTime;
        if (mode == MotionMode.ContinuousSpin)
        {
            transform.localRotation = Quaternion.Euler(0f, 0f, baseZ + elapsed * speedDegPerSec);
        }
        else
        {
            float rad = elapsed * (speedDegPerSec * Mathf.Deg2Rad);
            float offset = Mathf.Sin(rad) * sweepHalfAngle;
            transform.localRotation = Quaternion.Euler(0f, 0f, baseZ + offset);
        }

        if (pulseIntensity && targetLight != null)
        {
            float t = 0.5f + 0.5f * Mathf.Sin(elapsed * pulseSpeed);
            targetLight.intensity = Mathf.Lerp(minIntensity, maxIntensity, t);
        }
    }
}
