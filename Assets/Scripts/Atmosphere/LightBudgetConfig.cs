using UnityEngine;

// Global lighting budget settings so no more than maxActiveLights Light2D sources are active in camera view.
[CreateAssetMenu(fileName = "LightBudgetConfig", menuName = "DeadQuiet/Atmosphere/Light Budget Config")]
public class LightBudgetConfig : ScriptableObject
{
    [Tooltip("Maximum simultaneously enabled LightFlicker Light2D components in view")]
    public int maxActiveLights = 8;

    [Tooltip("Default max distance from player before a lamp is disabled")]
    public float defaultCullDistance = 24f;

    [Tooltip("Viewport padding around camera rect so lights do not pop at screen edges")]
    public float viewportPadding = 0.35f;

    [Tooltip("How often (seconds) the budget manager re-evaluates active lights")]
    public float updateInterval = 0.12f;
}
