using UnityEngine;

/// <summary>
/// Tunable English objective texts, intro banner, and objective waypoint marker settings
/// for Highway 66 Blockpost.
/// </summary>
[CreateAssetMenu(fileName = "BlockpostObjectiveData_Highway66", menuName = "DeadQuiet/Blockpost Objective Data")]
public class BlockpostObjectiveData : ScriptableObject
{
    [Header("HUD Panel Texts")]
    public string panelHeader = "Objective";
    public string reachBoothText = "Reach the control booth";
    public string insertKeycardText = "Insert the highway keycard";
    public string startGeneratorText = "Start the generator";
    public string raiseBarrierText = "Raise the barrier";
    public string runToVanText = "Run back to the van!";

    [Header("Missing Keycard Flow")]
    public string missingKeycardNotice = "You need the highway keycard";
    public string findKeycardObjective = "Find the highway keycard in Apartment Block";

    [Header("Intro Banner")]
    [TextArea(2, 4)]
    public string introBannerText = "Highway 66 Blockpost: Reach the booth, start the generator, raise the barrier, return to the van.";
    public float introBannerDuration = 4.0f;

    [Header("Objective Marker")]
    [Tooltip("Hide the screen-edge directional arrow when target is on screen and closer than this distance (meters)")]
    public float hideArrowDistance = 5.0f;
    [Tooltip("Margin in pixels from screen edge for the directional arrow")]
    public float edgeMarginPx = 64f;

    [Header("Van Finish Feedback")]
    public string barrierDownHint = "The barrier is still down. Start the generator and raise it.";
    public float barrierDownHintCooldown = 10f;
    public string driveAwayPrompt = "[E] Drive away";
    public float finishFadeDuration = 1.5f;

    [Header("Van Headlights")]
    [Tooltip("Distance from van at which headlights dim/switch off after player leaves")]
    public float headlightShutoffDistance = 18f;
}
