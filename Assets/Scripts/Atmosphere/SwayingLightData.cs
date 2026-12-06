using UnityEngine;

// Tunable parameters for gently swaying overhead industrial lamps (e.g. AutoService draft).
[CreateAssetMenu(fileName = "SwayingLightData", menuName = "DeadQuiet/Atmosphere/Swaying Light Data")]
public class SwayingLightData : ScriptableObject
{
    public Vector2 swayAmplitude = new Vector2(0.32f, 0.14f);
    public float swayFrequency = 0.42f;
    public float secondaryFrequency = 0.27f;
}
