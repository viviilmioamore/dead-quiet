using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class ZombieMover : MonoBehaviour
{
    [Header("Configuration")]
    [SerializeField] private PathfindingConfig pathfindingConfig;

    [Header("Debug Status")]
    [SerializeField] private bool hasPath = false;
    [SerializeField] private int currentPathIndex = 0;

    private Rigidbody2D rb;
    private List<Vector2> currentPath;
    private Vector2 currentDestination;
    private Vector2 lastPathTarget;
    private float repathTimer = 0f;

    public bool HasPath => hasPath && currentPath != null && currentPath.Count > 0;
    public bool HasReachedDestination => !HasPath || currentPathIndex >= currentPath.Count;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    public void SetDestination(Vector2 targetPos, bool forceImmediateRepath = false)
    {
        currentDestination = targetPos;

        float repathDist = pathfindingConfig != null ? pathfindingConfig.RepathDistanceThreshold : 1.0f;
        float repathInt = pathfindingConfig != null ? pathfindingConfig.RepathInterval : 0.25f;

        bool targetMovedFar = Vector2.Distance(targetPos, lastPathTarget) > repathDist;
        repathTimer += Time.deltaTime;

        if (forceImmediateRepath || targetMovedFar || repathTimer >= repathInt || currentPath == null)
        {
            RequestNewPath(targetPos);
        }
    }

    private void RequestNewPath(Vector2 targetPos)
    {
        repathTimer = 0f;
        lastPathTarget = targetPos;

        if (PathfindingGrid.Instance != null)
        {
            var path = PathfindingGrid.Instance.FindPath(transform.position, targetPos);
            if (path != null && path.Count > 0)
            {
                currentPath = path;
                currentPathIndex = 0;
                hasPath = true;
                return;
            }
        }

        currentPath = null;
        hasPath = false;
        if (rb != null) rb.linearVelocity = Vector2.zero;
    }

    public void MoveAlongPath(float speed)
    {
        if (!HasPath || currentPathIndex >= currentPath.Count)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 currentWaypoint = currentPath[currentPathIndex];
        Vector2 toWaypoint = currentWaypoint - (Vector2)transform.position;
        float distToWaypoint = toWaypoint.magnitude;

        float reachThreshold = 0.35f;

        while (distToWaypoint < reachThreshold && currentPathIndex < currentPath.Count - 1)
        {
            currentPathIndex++;
            currentWaypoint = currentPath[currentPathIndex];
            toWaypoint = currentWaypoint - (Vector2)transform.position;
            distToWaypoint = toWaypoint.magnitude;
        }

        if (currentPathIndex >= currentPath.Count - 1 && distToWaypoint < 0.2f)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        rb.linearVelocity = toWaypoint.normalized * speed;

        if (toWaypoint.sqrMagnitude > 0.001f)
        {
            float targetAngle = Mathf.Atan2(toWaypoint.y, toWaypoint.x) * Mathf.Rad2Deg - 90f;
            rb.MoveRotation(targetAngle);
        }
    }

    public void Stop()
    {
        if (rb != null) rb.linearVelocity = Vector2.zero;
        currentPath = null;
        hasPath = false;
    }

    private void OnDrawGizmos()
    {
        if (pathfindingConfig == null || !pathfindingConfig.ShowPathGizmos) return;
        if (currentPath == null || currentPath.Count == 0) return;

        Gizmos.color = Color.cyan;
        for (int i = currentPathIndex; i < currentPath.Count; i++)
        {
            Gizmos.DrawSphere(currentPath[i], 0.12f);
            if (i == currentPathIndex)
            {
                Gizmos.DrawLine(transform.position, currentPath[i]);
            }
            else
            {
                Gizmos.DrawLine(currentPath[i - 1], currentPath[i]);
            }
        }
    }
}
