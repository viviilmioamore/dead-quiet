using UnityEngine;

/// <summary>
/// Tunable parameters for SceneBoundary perimeter colliders and player out-of-bounds recovery.
/// </summary>
[CreateAssetMenu(fileName = "SceneBoundaryConfig_Default", menuName = "DeadQuiet/Scene Boundary Config")]
public class SceneBoundaryConfig : ScriptableObject
{
    [Tooltip("Inward margin in meters from the outer Tilemap bounds for the perimeter EdgeCollider2D")]
    public float perimeterInset = 1.0f;

    [Tooltip("Seconds between recording the player's last safe in-bounds position")]
    public float safePositionRecordInterval = 1.0f;

    [Tooltip("Extra safety tolerance in meters before snapping the player back to the last safe position")]
    public float outOfBoundsTolerance = 0.25f;

    [Tooltip("Physics layer index for the generated perimeter EdgeCollider2D (6 = Walls/Obstacles)")]
    public int boundaryLayer = 6;
}
