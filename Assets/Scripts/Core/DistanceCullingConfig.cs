using UnityEngine;

// Distance-based performance culling parameters for large raid scenes (ScriptableObject).
[CreateAssetMenu(fileName = "DistanceCullingConfig", menuName = "DeadQuiet/Distance Culling Config")]
public class DistanceCullingConfig : ScriptableObject
{
    [Tooltip("Max distance from player at which zombie AI remains active")]
    public float aiActiveRadius = 38f;
    [Tooltip("Max distance from player at which ambient particle systems remain active")]
    public float particleActiveRadius = 28f;
    [Tooltip("Seconds between culling checks")]
    public float checkInterval = 0.25f;
}
