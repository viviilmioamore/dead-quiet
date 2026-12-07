using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// True CSS "object-fit: cover" layout for UI Images across any aspect ratio (16:9, 16:10, 21:9).
/// Sizes the RectTransform to completely cover its parent while preserving aspect ratio (excess is cropped),
/// applies configurable overscan (e.g. 1.10-1.12) so slow zoom/pan/sway never reveals black borders,
/// and recalculates automatically whenever the screen or parent rect changes size.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class CoverFit : MonoBehaviour
{
    [Tooltip("Extra scale multiplier above exact Cover size (e.g. 1.12 = +12% overscan for pan/zoom safety)")]
    [Range(1.0f, 1.5f)]
    public float overscan = 1.12f;

    [Tooltip("Fallback aspect ratio if Image has no sprite yet")]
    public float fallbackAspect = 16f / 9f;

    RectTransform rt;
    Image img;
    Vector2 lastParentSize;
    float lastOverscan;
    Sprite lastSprite;

    void Awake()
    {
        rt = GetComponent<RectTransform>();
        img = GetComponent<Image>();
    }

    void OnEnable()
    {
        ApplyCover();
    }

    void OnRectTransformDimensionsChange()
    {
        ApplyCover();
    }

    void LateUpdate()
    {
        if (rt == null) rt = GetComponent<RectTransform>();
        var parentRt = rt != null ? rt.parent as RectTransform : null;
        if (parentRt == null) return;

        Vector2 pSize = parentRt.rect.size;
        Sprite curSprite = img != null ? img.sprite : null;
        if (pSize != lastParentSize || !Mathf.Approximately(overscan, lastOverscan) || curSprite != lastSprite)
        {
            ApplyCover();
        }
    }

    public void ApplyCover()
    {
        if (rt == null) rt = GetComponent<RectTransform>();
        if (img == null) img = GetComponent<Image>();
        var parentRt = rt != null ? rt.parent as RectTransform : null;
        if (parentRt == null) return;

        Vector2 parentSize = parentRt.rect.size;
        if (parentSize.x <= 1f || parentSize.y <= 1f) return;

        float imgAspect = fallbackAspect;
        if (img != null && img.sprite != null && img.sprite.rect.height > 1f)
            imgAspect = img.sprite.rect.width / img.sprite.rect.height;

        float parentAspect = parentSize.x / parentSize.y;
        float w, h;
        if (parentAspect > imgAspect)
        {
            // Wider screen (e.g. 21:9): match width, expand height
            w = parentSize.x;
            h = w / imgAspect;
        }
        else
        {
            // Taller screen (e.g. 16:10): match height, expand width
            h = parentSize.y;
            w = h * imgAspect;
        }

        float mult = Mathf.Max(1.0f, overscan);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(w * mult, h * mult);

        if (img != null) img.preserveAspect = false;

        lastParentSize = parentSize;
        lastOverscan = overscan;
        lastSprite = img != null ? img.sprite : null;
    }
}
