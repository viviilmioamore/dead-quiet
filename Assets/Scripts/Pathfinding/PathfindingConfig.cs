using UnityEngine;

[CreateAssetMenu(fileName = "PathfindingConfig", menuName = "DeadQuiet/PathfindingConfig")]
public class PathfindingConfig : ScriptableObject
{
    [Header("Grid Setup")]
    [Tooltip("Size of each grid cell in world units (0.5 units)")]
    [SerializeField] private float cellSize = 0.5f;

    [Tooltip("Radius of the agent used to check cell walkability (0.4 units)")]
    [SerializeField] private float agentRadius = 0.4f;

    [Tooltip("Layer mask containing walls and obstacles")]
    [SerializeField] private LayerMask obstacleMask;

    [Header("Path Following & Smoothing")]
    [Tooltip("Time interval in seconds between path recalculations when chasing a moving target (0.25s)")]
    [SerializeField] private float repathInterval = 0.25f;

    [Tooltip("Distance target must move to trigger an immediate repath (1.0 unit)")]
    [SerializeField] private float repathDistanceThreshold = 1.0f;

    [Tooltip("Enable raycast/circlecast path smoothing to remove redundant waypoints")]
    [SerializeField] private bool smoothingEnabled = true;

    [Header("Debug Visualization")]
    [Tooltip("Draw non-walkable cells in red in Scene view")]
    [SerializeField] private bool showGridGizmos = false;

    [Tooltip("Draw active zombie paths in Scene view")]
    [SerializeField] private bool showPathGizmos = true;

    public float CellSize => cellSize;
    public float AgentRadius => agentRadius;
    public LayerMask ObstacleMask => obstacleMask;
    public float RepathInterval => repathInterval;
    public float RepathDistanceThreshold => repathDistanceThreshold;
    public bool SmoothingEnabled => smoothingEnabled;
    public bool ShowGridGizmos => showGridGizmos;
    public bool ShowPathGizmos => showPathGizmos;
}
