using TMPro;
using UnityEngine;

// Dashboard readiness gauge in the cabin (world-space, simple sprites + TMP text).
public class VanReadinessGauge : MonoBehaviour
{
    public VanSystemData data;
    public Transform fill;          // scaled on X between 0 and fullWidth, pivot is its center
    public float fullWidth = 3f;
    public TMP_Text tmpLabel;
    public TextMesh label;

    float lastShown = -1f;

    void Awake()
    {
        if (data != null) VanRepairState.Data = data;
    }

    void Update()
    {
        float p = VanRepairState.TotalPercent();
        if (Mathf.Approximately(p, lastShown)) return;
        lastShown = p;

        if (fill != null)
        {
            float w = fullWidth * Mathf.Clamp01(p / 100f);
            Vector3 s = fill.localScale;
            // keep the left edge fixed
            fill.localScale = new Vector3(Mathf.Max(0.0001f, w * ScaleUnit), s.y, s.z);
            fill.localPosition = new Vector3(-fullWidth / 2f + w / 2f, fill.localPosition.y, fill.localPosition.z);
            var sr = fill.GetComponent<SpriteRenderer>();
            if (sr != null && data != null) sr.color = p >= 99.99f ? data.barDone : data.barFill;
        }
        string txt = "READINESS " + Mathf.RoundToInt(p) + "%";
        if (tmpLabel != null) tmpLabel.text = txt;
        if (label != null) label.text = txt;
    }

    // Scale per world unit of the fill sprite (set by the builder: 1 / sprite width)
    public float ScaleUnit = 1f;
}
