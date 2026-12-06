using UnityEngine;
using UnityEngine.UI;

// Draws a sagging red route thread between the van marker and the selected building icon,
// with progressive draw animation and a soft drop shadow.
public class MapThreadGraphic : MaskableGraphic
{
    public Vector2 startPoint;
    public Vector2 endPoint;
    public float sag = 36f;
    public float thickness = 5f;
    public int segments = 24;
    [Range(0f, 1f)] public float progress = 1f;
    public Color shadowColor = new Color(0.05f, 0.02f, 0.02f, 0.45f);
    public Vector2 shadowOffset = new Vector2(3f, -4f);

    public void SetRoute(Vector2 start, Vector2 end, float sagAmount, float lineThickness, int segCount, Color lineColor, Color dropShadowColor)
    {
        startPoint = start;
        endPoint = end;
        sag = sagAmount;
        thickness = lineThickness;
        segments = Mathf.Clamp(segCount, 6, 48);
        color = lineColor;
        shadowColor = dropShadowColor;
        SetVerticesDirty();
    }

    public void SetProgress(float t)
    {
        float clamped = Mathf.Clamp01(t);
        if (Mathf.Approximately(progress, clamped)) return;
        progress = clamped;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (progress <= 0.001f) return;
        float dist = Vector2.Distance(startPoint, endPoint);
        if (dist < 2f) return;

        // Subtle gravity sag proportional to distance, capped by configured sag
        float actualSag = Mathf.Min(sag, dist * 0.18f);
        Vector2 mid = (startPoint + endPoint) * 0.5f + Vector2.down * actualSag;

        int steps = Mathf.Max(2, Mathf.CeilToInt(segments * progress));
        DrawCurvePass(vh, mid, shadowOffset, thickness * 1.15f, shadowColor, steps);
        DrawCurvePass(vh, mid, Vector2.zero, thickness, color, steps);
    }

    void DrawCurvePass(VertexHelper vh, Vector2 control, Vector2 offset, float width, Color passColor, int steps)
    {
        float halfW = width * 0.5f;
        int baseIndex = vh.currentVertCount;

        for (int i = 0; i <= steps; i++)
        {
            float t = (i / (float)steps) * progress;
            Vector2 p = EvalBezier(startPoint, control, endPoint, t) + offset;
            Vector2 tangent = EvalTangent(startPoint, control, endPoint, t);
            if (tangent.sqrMagnitude < 0.0001f) tangent = (endPoint - startPoint).normalized;
            else tangent.Normalize();

            Vector2 normal = new Vector2(-tangent.y, tangent.x) * halfW;

            UIVertex v0 = UIVertex.simpleVert;
            v0.color = passColor;
            v0.position = p - normal;
            vh.AddVert(v0);

            UIVertex v1 = UIVertex.simpleVert;
            v1.color = passColor;
            v1.position = p + normal;
            vh.AddVert(v1);

            if (i > 0)
            {
                int idx = baseIndex + (i - 1) * 2;
                vh.AddTriangle(idx, idx + 1, idx + 3);
                vh.AddTriangle(idx, idx + 3, idx + 2);
            }
        }
    }

    static Vector2 EvalBezier(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }

    static Vector2 EvalTangent(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        return 2f * (1f - t) * (b - a) + 2f * t * (c - b);
    }
}
