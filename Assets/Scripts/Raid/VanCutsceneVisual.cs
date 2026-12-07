using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Controls the top-down cutscene van visual, orientation, child anchors, and Light 2D lamps.
/// The van sprites (van_default / van_damaged) are authored nose-UP (local +Y = forward, -Y = rear).
/// Root rotation uses Atan2(dir.y, dir.x) * Rad2Deg - 90f with strictly positive scale (never flip/negative scale).
/// All anchors are child Transforms so they rotate automatically with the van.
/// </summary>
public class VanCutsceneVisual : MonoBehaviour
{
    [Header("Child Visual")]
    public SpriteRenderer visualRenderer;

    [Header("Child Anchors (Local to Van Root)")]
    public Transform frontLeftHeadlight;
    public Transform frontRightHeadlight;
    public Transform rearLeftTail;
    public Transform rearRightTail;
    public Transform exhaust;
    public Transform frontBumper;
    public Transform wheelFL;
    public Transform wheelFR;
    public Transform wheelRL;
    public Transform wheelRR;

    [Header("Lights")]
    public Light2D headlightLeft;
    public Light2D headlightRight;
    public Light2D taillightLeft;
    public Light2D taillightRight;

    float baseAngleDeg = -90f;

    public float CurrentAngleDeg => transform.eulerAngles.z;

    /// <summary>
    /// Builds the child Visual sprite (nose-UP, positive scale) and all local anchors from CutsceneData.
    /// </summary>
    public void Initialize(CutsceneData data)
    {
        // Child Visual object holds the SpriteRenderer
        var visGo = new GameObject("Visual");
        visGo.transform.SetParent(transform, false);
        visGo.transform.localPosition = Vector3.zero;
        visGo.transform.localRotation = Quaternion.identity;

        visualRenderer = visGo.AddComponent<SpriteRenderer>();
        visualRenderer.sprite = data != null ? data.vanDefaultSprite : null;
        visualRenderer.sortingLayerName = "Characters";
        visualRenderer.sortingOrder = 10;

        // Scale positively based on sprite height (nose-to-tail is along local Y)
        float targetLen = data != null ? Mathf.Max(1f, data.vanLengthTiles) : 3.2f;
        if (visualRenderer.sprite != null)
        {
            float spriteHeight = Mathf.Max(0.1f, visualRenderer.sprite.bounds.size.y);
            float scale = Mathf.Abs(targetLen / spriteHeight);
            visGo.transform.localScale = new Vector3(scale, scale, 1f);
        }
        else
        {
            visGo.transform.localScale = Vector3.one;
        }

        // Create child anchors in local van space (+Y = nose/front, -Y = rear/tail, -X = left, +X = right)
        Vector2 hlLeftPos = data != null ? data.anchorFrontLeftHeadlight : new Vector2(-0.46f, 1.48f);
        Vector2 hlRightPos = data != null ? data.anchorFrontRightHeadlight : new Vector2(0.46f, 1.48f);
        Vector2 tlLeftPos = data != null ? data.anchorRearLeftTail : new Vector2(-0.46f, -1.52f);
        Vector2 tlRightPos = data != null ? data.anchorRearRightTail : new Vector2(0.46f, -1.52f);
        Vector2 exhaustPos = data != null ? data.anchorExhaust : new Vector2(-0.24f, -1.62f);
        Vector2 bumperPos = data != null ? data.anchorFrontBumper : new Vector2(0.0f, 1.60f);
        Vector2 wFL = data != null ? data.anchorWheelFL : new Vector2(-0.62f, 0.92f);
        Vector2 wFR = data != null ? data.anchorWheelFR : new Vector2(0.62f, 0.92f);
        Vector2 wRL = data != null ? data.anchorWheelRL : new Vector2(-0.62f, -0.96f);
        Vector2 wRR = data != null ? data.anchorWheelRR : new Vector2(0.62f, -0.96f);

        frontLeftHeadlight = CreateAnchor("FrontLeftHeadlight", hlLeftPos);
        frontRightHeadlight = CreateAnchor("FrontRightHeadlight", hlRightPos);
        rearLeftTail = CreateAnchor("RearLeftTail", tlLeftPos);
        rearRightTail = CreateAnchor("RearRightTail", tlRightPos);
        exhaust = CreateAnchor("Exhaust", exhaustPos);
        frontBumper = CreateAnchor("FrontBumper", bumperPos);
        wheelFL = CreateAnchor("WheelFL", wFL);
        wheelFR = CreateAnchor("WheelFR", wFR);
        wheelRL = CreateAnchor("WheelRL", wRL);
        wheelRR = CreateAnchor("WheelRR", wRR);

        // Attach Light 2D cones to headlight anchors (localRotation = 0 -> shines along local +Y = nose forward!)
        Color hlCol = data != null ? data.headlightColor : new Color(1.0f, 0.92f, 0.72f, 1f);
        float hlInt = data != null ? data.headlightIntensity : 1.45f;
        float hlRange = data != null ? data.headlightRange : 13.5f;
        headlightLeft = AttachLight("Light_HL_Left", frontLeftHeadlight, data, hlCol, hlInt, hlRange, 24f, 48f);
        headlightRight = AttachLight("Light_HL_Right", frontRightHeadlight, data, hlCol, hlInt, hlRange, 24f, 48f);

        // Attach small circular red Light 2D pools to rear taillight anchors
        Color tlCol = data != null ? data.taillightColor : new Color(1.0f, 0.14f, 0.12f, 1f);
        float tlInt = data != null ? data.taillightIntensity : 1.15f;
        float tlRange = data != null ? data.taillightRange : 2.8f;
        taillightLeft = AttachLight("Light_TL_Left", rearLeftTail, data, tlCol, tlInt, tlRange, 360f, 360f);
        taillightRight = AttachLight("Light_TL_Right", rearRightTail, data, tlCol, tlInt, tlRange, 360f, 360f);
    }

    Transform CreateAnchor(string anchorName, Vector2 localPos)
    {
        var go = new GameObject(anchorName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(localPos.x, localPos.y, 0f);
        go.transform.localRotation = Quaternion.identity;
        return go.transform;
    }

    Light2D AttachLight(string lightName, Transform anchor, CutsceneData data, Color color, float intensity, float range, float innerAngle, float outerAngle)
    {
        GameObject go;
        Light2D l;
        if (data != null && data.light2DTemplatePrefab != null)
        {
            go = Instantiate(data.light2DTemplatePrefab, anchor);
            go.name = lightName;
            l = go.GetComponent<Light2D>();
            if (l == null) l = go.AddComponent<Light2D>();
        }
        else
        {
            go = new GameObject(lightName);
            go.transform.SetParent(anchor, false);
            l = go.AddComponent<Light2D>();
        }

        go.transform.localPosition = Vector3.zero;
        // Local 0 deg points Light2D along local +Y (same as van nose forward)
        go.transform.localRotation = Quaternion.identity;
        l.lightType = Light2D.LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.pointLightOuterRadius = range;
        l.pointLightInnerRadius = range * 0.15f;
        l.pointLightInnerAngle = innerAngle;
        l.pointLightOuterAngle = outerAngle;
        return l;
    }

    /// <summary>
    /// Orients the van root so local +Y (nose) points along travel direction.
    /// Formula: Atan2(dir.y, dir.x) * Rad2Deg - 90f (e.g. moving right (+1,0) => -90 deg).
    /// </summary>
    public void SetTravelDirection(Vector2 direction, float wobbleOffsetDeg = 0f)
    {
        if (direction.sqrMagnitude > 0.0001f)
            baseAngleDeg = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;

        transform.rotation = Quaternion.Euler(0f, 0f, baseAngleDeg + wobbleOffsetDeg);
    }

    /// <summary>
    /// Returns world rotation pointing opposite to the van's forward direction (for exhaust & wheel dust).
    /// </summary>
    public Quaternion GetBackwardRotation()
    {
        Vector2 back = -transform.up;
        float ang = Mathf.Atan2(back.y, back.x) * Mathf.Rad2Deg;
        return Quaternion.Euler(0f, 0f, ang);
    }

    public void SwapToDamagedSprite(Sprite damagedSprite)
    {
        if (visualRenderer != null && damagedSprite != null)
            visualRenderer.sprite = damagedSprite;
    }

    public void SetHeadlightsEnabled(bool leftOn, bool rightOn)
    {
        if (headlightLeft != null) headlightLeft.enabled = leftOn;
        if (headlightRight != null) headlightRight.enabled = rightOn;
    }

    void OnDrawGizmos()
    {
        DrawAnchorGizmo(frontLeftHeadlight, Color.yellow, 0.12f);
        DrawAnchorGizmo(frontRightHeadlight, Color.yellow, 0.12f);
        DrawAnchorGizmo(rearLeftTail, Color.red, 0.11f);
        DrawAnchorGizmo(rearRightTail, Color.red, 0.11f);
        DrawAnchorGizmo(exhaust, new Color(0.6f, 0.6f, 0.6f, 1f), 0.14f);
        DrawAnchorGizmo(frontBumper, new Color(1f, 0.5f, 0.1f, 1f), 0.14f);
        DrawAnchorGizmo(wheelFL, Color.cyan, 0.10f);
        DrawAnchorGizmo(wheelFR, Color.cyan, 0.10f);
        DrawAnchorGizmo(wheelRL, Color.blue, 0.11f);
        DrawAnchorGizmo(wheelRR, Color.blue, 0.11f);

        Gizmos.color = Color.green;
        Gizmos.DrawRay(transform.position, transform.up * 2.2f);
    }

    static void DrawAnchorGizmo(Transform t, Color c, float r)
    {
        if (t == null) return;
        Gizmos.color = c;
        Gizmos.DrawWireSphere(t.position, r);
    }
}
