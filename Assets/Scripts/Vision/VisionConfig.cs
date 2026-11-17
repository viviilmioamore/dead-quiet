using UnityEngine;

[CreateAssetMenu(fileName = "VisionConfig", menuName = "DeadQuiet/VisionConfig")]
public class VisionConfig : ScriptableObject
{
    [Header("Field Of View (Cone Light)")]
    [Tooltip("Outer angle of the flashlight cone in degrees (~110 deg)")]
    [Range(10f, 180f)]
    [SerializeField] private float coneOuterAngle = 110f;

    [Tooltip("Inner angle of the flashlight cone (defines edge softness)")]
    [Range(5f, 180f)]
    [SerializeField] private float coneInnerAngle = 90f;

    [Tooltip("Maximum reach / outer radius of the flashlight cone in meters")]
    [SerializeField] private float coneRange = 12f;

    [Tooltip("Brightness intensity of the flashlight cone")]
    [SerializeField] private float flashlightIntensity = 1.0f;

    [Tooltip("Color tint of the flashlight")]
    [SerializeField] private Color flashlightColor = Color.white;

    [Header("Close-Range Ambient Glow (Around Player)")]
    [Tooltip("Radius of the circular light around the player (so player is always slightly visible)")]
    [SerializeField] private float closeRangeRadius = 1.5f;

    [Tooltip("Brightness intensity of the close-range light")]
    [SerializeField] private float closeRangeIntensity = 0.5f;

    [Tooltip("Color tint of the close-range light")]
    [SerializeField] private Color closeRangeColor = new Color(0.85f, 0.9f, 1f, 1f);

    [Header("Global Ambient Light (Darkness)")]
    [Tooltip("Global ambient intensity (almost black, so the room layout is barely hinted at)")]
    [Range(0f, 0.2f)]
    [SerializeField] private float ambientIntensity = 0.04f;

    [Tooltip("Color tint of the global ambient darkness")]
    [SerializeField] private Color ambientColor = new Color(0.06f, 0.07f, 0.1f, 1f);

    public float ConeOuterAngle => coneOuterAngle;
    public float ConeInnerAngle => coneInnerAngle;
    public float ConeRange => coneRange;
    public float FlashlightIntensity => flashlightIntensity;
    public Color FlashlightColor => flashlightColor;

    public float CloseRangeRadius => closeRangeRadius;
    public float CloseRangeIntensity => closeRangeIntensity;
    public Color CloseRangeColor => closeRangeColor;

    public float AmbientIntensity => ambientIntensity;
    public Color AmbientColor => ambientColor;
}
