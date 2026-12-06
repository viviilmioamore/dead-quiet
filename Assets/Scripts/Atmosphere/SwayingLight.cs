using UnityEngine;

// Gently sways a hanging Light2D from workshop drafts so shadows subtly shift.
public class SwayingLight : MonoBehaviour
{
    public SwayingLightData data;
    public float phaseOffset;

    Vector3 anchorPos;

    void Awake()
    {
        anchorPos = transform.localPosition;
        if (phaseOffset == 0f)
            phaseOffset = Mathf.Abs(transform.position.x * 0.73f + transform.position.y * 1.41f) % 6.28f;
    }

    void Update()
    {
        if (data == null) return;
        float t = Time.time;
        float ox = Mathf.Sin(t * data.swayFrequency * Mathf.PI * 2f + phaseOffset) * data.swayAmplitude.x;
        float oy = Mathf.Cos(t * data.secondaryFrequency * Mathf.PI * 2f + phaseOffset * 1.3f) * data.swayAmplitude.y;
        transform.localPosition = anchorPos + new Vector3(ox, oy, 0f);
    }
}
