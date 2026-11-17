using System.Collections.Generic;
using UnityEngine;

public class PathfindingGrid : MonoBehaviour
{
    public static PathfindingGrid Instance { get; private set; }

    [Header("Configuration")]
    [SerializeField] private PathfindingConfig config;

    [Header("Grid Bounds")]
    [Tooltip("Center of the pathfinding grid in world coordinates")]
    [SerializeField] private Vector2 gridCenter = new Vector2(15f, 0f);

    [Tooltip("Size (width, height) of the grid in world units")]
    [SerializeField] private Vector2 gridSize = new Vector2(60f, 30f);

    [Tooltip("If true, automatically adjusts grid size to encompass all Obstacle colliders")]
    [SerializeField] private bool autoDetectBounds = false;

    public class PathNode
    {
        public int x;
        public int y;
        public Vector2 worldPos;
        public bool isWalkable;

        public int gCost;
        public int hCost;
        public int fCost => gCost + hCost;
        public PathNode parent;

        public PathNode(int x, int y, Vector2 worldPos, bool isWalkable)
        {
            this.x = x;
            this.y = y;
            this.worldPos = worldPos;
            this.isWalkable = isWalkable;
        }
    }

    private PathNode[,] nodes;
    private int gridWidth;
    private int gridHeight;
    private Vector2 gridOrigin;

    public PathfindingConfig Config => config;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        BuildGrid();
    }

    public void BuildGrid()
    {
        float cellSize = config != null ? config.CellSize : 0.5f;
        float agentRadius = config != null ? config.AgentRadius : 0.4f;
        LayerMask mask = config != null ? config.ObstacleMask : LayerMask.GetMask("Obstacle");

        if (autoDetectBounds)
        {
            var colliders = FindObjectsByType<Collider2D>(FindObjectsSortMode.None);
            Bounds combined = new Bounds(Vector3.zero, Vector3.zero);
            bool first = true;
            foreach (var col in colliders)
            {
                if (col.gameObject.layer == LayerMask.NameToLayer("Obstacle"))
                {
                    if (first) { combined = col.bounds; first = false; }
                    else combined.Encapsulate(col.bounds);
                }
            }
            if (!first)
            {
                gridCenter = combined.center;
                gridSize = new Vector2(combined.size.x + 2f, combined.size.y + 2f);
            }
        }

        gridWidth = Mathf.RoundToInt(gridSize.x / cellSize);
        gridHeight = Mathf.RoundToInt(gridSize.y / cellSize);
        gridOrigin = gridCenter - (gridSize * 0.5f);

        nodes = new PathNode[gridWidth, gridHeight];

        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                Vector2 worldPos = gridOrigin + new Vector2((x + 0.5f) * cellSize, (y + 0.5f) * cellSize);
                // Check if agent circle overlaps any obstacle
                bool blocked = Physics2D.OverlapCircle(worldPos, agentRadius, mask) != null;
                nodes[x, y] = new PathNode(x, y, worldPos, !blocked);
            }
        }
    }

    public List<Vector2> FindPath(Vector2 startPos, Vector2 targetPos)
    {
        if (nodes == null)
        {
            BuildGrid();
            if (nodes == null) return null;
        }

        PathNode startNode = NodeFromWorldPoint(startPos);
        PathNode targetNode = NodeFromWorldPoint(targetPos);

        if (startNode == null || targetNode == null) return null;

        // If target or start node is inside an obstacle, find nearest walkable node
        if (!startNode.isWalkable) startNode = FindNearestWalkableNode(startNode);
        if (!targetNode.isWalkable) targetNode = FindNearestWalkableNode(targetNode);

        if (startNode == null || targetNode == null) return null;
        if (startNode == targetNode) return new List<Vector2> { targetNode.worldPos };

        List<PathNode> openSet = new List<PathNode>();
        HashSet<PathNode> closedSet = new HashSet<PathNode>();

        // Reset costs
        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                nodes[x, y].gCost = int.MaxValue;
                nodes[x, y].parent = null;
            }
        }

        startNode.gCost = 0;
        startNode.hCost = GetManhattanDistance(startNode, targetNode);
        openSet.Add(startNode);

        // 8-neighbor offsets: 4 orthogonal, 4 diagonal
        int[] dx = { 0, 0, 1, -1, 1, -1, 1, -1 };
        int[] dy = { 1, -1, 0, 0, 1, 1, -1, -1 };
        int[] stepCost = { 10, 10, 10, 10, 14, 14, 14, 14 };

        while (openSet.Count > 0)
        {
            // Find node with lowest fCost (or hCost if tied)
            PathNode current = openSet[0];
            for (int i = 1; i < openSet.Count; i++)
            {
                if (openSet[i].fCost < current.fCost || (openSet[i].fCost == current.fCost && openSet[i].hCost < current.hCost))
                {
                    current = openSet[i];
                }
            }

            if (current == targetNode)
            {
                var rawPath = RetracePath(startNode, targetNode);
                if (config != null && config.SmoothingEnabled)
                {
                    return SmoothPath(rawPath);
                }
                return rawPath;
            }

            openSet.Remove(current);
            closedSet.Add(current);

            for (int i = 0; i < 8; i++)
            {
                int nx = current.x + dx[i];
                int ny = current.y + dy[i];

                if (nx < 0 || nx >= gridWidth || ny < 0 || ny >= gridHeight) continue;

                PathNode neighbor = nodes[nx, ny];
                if (!neighbor.isWalkable || closedSet.Contains(neighbor)) continue;

                // Corner-cutting prevention: diagonal requires both adjacent cardinal cells to be walkable
                if (i >= 4)
                {
                    bool sideA = nodes[current.x + dx[i], current.y].isWalkable;
                    bool sideB = nodes[current.x, current.y + dy[i]].isWalkable;
                    if (!sideA || !sideB) continue;
                }

                int newCost = current.gCost + stepCost[i];
                if (newCost < neighbor.gCost)
                {
                    neighbor.gCost = newCost;
                    neighbor.hCost = GetManhattanDistance(neighbor, targetNode);
                    neighbor.parent = current;

                    if (!openSet.Contains(neighbor))
                    {
                        openSet.Add(neighbor);
                    }
                }
            }
        }

        // No path found
        return null;
    }

    private List<Vector2> RetracePath(PathNode startNode, PathNode endNode)
    {
        List<Vector2> path = new List<Vector2>();
        PathNode current = endNode;

        while (current != startNode)
        {
            path.Add(current.worldPos);
            current = current.parent;
        }

        path.Reverse();
        return path;
    }

    private List<Vector2> SmoothPath(List<Vector2> rawPath)
    {
        if (rawPath == null || rawPath.Count <= 2) return rawPath;

        List<Vector2> smoothed = new List<Vector2>();
        smoothed.Add(rawPath[0]);

        float agentRadius = config != null ? config.AgentRadius : 0.4f;
        LayerMask mask = config != null ? config.ObstacleMask : LayerMask.GetMask("Obstacle");

        int current = 0;
        while (current < rawPath.Count - 1)
        {
            int furthest = current + 1;
            for (int check = rawPath.Count - 1; check > current + 1; check--)
            {
                Vector2 from = rawPath[current];
                Vector2 to = rawPath[check];
                Vector2 dir = to - from;
                float dist = dir.magnitude;

                // CircleCast to check if direct path is free of obstacles
                RaycastHit2D hit = Physics2D.CircleCast(from, agentRadius * 0.9f, dir.normalized, dist, mask);
                if (hit.collider == null)
                {
                    furthest = check;
                    break;
                }
            }
            smoothed.Add(rawPath[furthest]);
            current = furthest;
        }

        return smoothed;
    }

    private PathNode FindNearestWalkableNode(PathNode node)
    {
        int maxRadius = 15;
        for (int r = 1; r <= maxRadius; r++)
        {
            for (int x = -r; x <= r; x++)
            {
                for (int y = -r; y <= r; y++)
                {
                    if (Mathf.Abs(x) != r && Mathf.Abs(y) != r) continue;
                    int nx = node.x + x;
                    int ny = node.y + y;
                    if (nx >= 0 && nx < gridWidth && ny >= 0 && ny < gridHeight)
                    {
                        if (nodes[nx, ny].isWalkable) return nodes[nx, ny];
                    }
                }
            }
        }
        return null;
    }

    public PathNode NodeFromWorldPoint(Vector2 worldPos)
    {
        if (nodes == null) return null;

        float cellSize = config != null ? config.CellSize : 0.5f;
        float percentX = (worldPos.x - gridOrigin.x) / gridSize.x;
        float percentY = (worldPos.y - gridOrigin.y) / gridSize.y;

        int x = Mathf.FloorToInt((worldPos.x - gridOrigin.x) / cellSize);
        int y = Mathf.FloorToInt((worldPos.y - gridOrigin.y) / cellSize);

        x = Mathf.Clamp(x, 0, gridWidth - 1);
        y = Mathf.Clamp(y, 0, gridHeight - 1);

        return nodes[x, y];
    }

    private int GetManhattanDistance(PathNode a, PathNode b)
    {
        int dstX = Mathf.Abs(a.x - b.x);
        int dstY = Mathf.Abs(a.y - b.y);

        if (dstX > dstY)
            return 14 * dstY + 10 * (dstX - dstY);
        return 14 * dstX + 10 * (dstY - dstX);
    }

    private void OnDrawGizmos()
    {
        if (config == null || !config.ShowGridGizmos || nodes == null) return;

        float cellSize = config != null ? config.CellSize : 0.5f;
        Gizmos.color = new Color(1f, 0f, 0f, 0.3f);

        for (int x = 0; x < gridWidth; x++)
        {
            for (int y = 0; y < gridHeight; y++)
            {
                if (!nodes[x, y].isWalkable)
                {
                    Gizmos.DrawCube(nodes[x, y].worldPos, Vector3.one * (cellSize * 0.9f));
                }
            }
        }
    }
}
