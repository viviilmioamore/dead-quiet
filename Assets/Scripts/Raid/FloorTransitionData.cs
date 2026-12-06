using UnityEngine;

// Tunable parameters for multi-floor stair / fire-escape / elevator-shaft transitions (ScriptableObject).
[CreateAssetMenu(fileName = "FloorTransitionData_New", menuName = "DeadQuiet/Floor Transition Data")]
public class FloorTransitionData : ScriptableObject
{
    [Header("Interaction")]
    public float interactRange = 1.8f;
    public float fadeOutSeconds = 0.16f;
    public float fadeInSeconds = 0.20f;
    public float cooldownSeconds = 0.6f;

    [Header("Noise")]
    [Tooltip("SoundWave radius emitted on arrival (0 = quiet stairs, >0 = noisy elevator ladder rungs)")]
    public float transitionNoiseRadius = 0f;

    [Header("Text")]
    public string defaultPrompt = "[E] Change Floor";
}
