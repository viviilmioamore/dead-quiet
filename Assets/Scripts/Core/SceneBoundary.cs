using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Automatically computes the playable area from Floor/Walls Tilemaps, builds an
/// invisible perimeter EdgeCollider2D on the Walls layer so player & enemies cannot leave,
/// and records a safe in-bounds position every second as a fallback safety net.
/// </summary>
public class SceneBoundary : MonoBehaviour
{
    [Header("Configuration (ScriptableObject)")]
    public SceneBoundaryConfig config;

    [Header("Optional Explicit Tilemaps (auto-detected if empty)")]
    public Tilemap[] tilemaps;

    Bounds playableBounds;
    bool hasBounds;
    Transform player;
    Rigidbody2D playerRb;
    Vector3 lastSafePosition;
    bool hasSafePosition;
    float nextSafeRecordTime;
    EdgeCollider2D perimeterCollider;

    public Bounds PlayableBounds => playableBounds;
    public bool HasBounds => hasBounds;

    void Awake()
    {
        BuildBoundary();
    }

    void Start()
    {
        FindPlayer();
        if (player != null && hasBounds)
        {
            Vector3 clamped = ClampPoint(player.position);
            lastSafePosition = clamped;
            hasSafePosition = true;
        }
    }

    public void BuildBoundary()
    {
        if (!ComputeTilemapBounds(out Bounds raw))
            return;

        float inset = config != null ? Mathf.Max(0f, config.perimeterInset) : 1.0f;
        float minX = raw.min.x + inset;
        float maxX = raw.max.x - inset;
        float minY = raw.min.y + inset;
        float maxY = raw.max.y - inset;
        if (maxX <= minX + 1f) { minX = raw.min.x; maxX = raw.max.x; }
        if (maxY <= minY + 1f) { minY = raw.min.y; maxY = raw.max.y; }

        playableBounds = new Bounds(
            new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, 0f),
            new Vector3(maxX - minX, maxY - minY, 2f));
        hasBounds = true;

        int layer = config != null ? config.boundaryLayer : 6;
        if (layer >= 0 && layer < 32)
            gameObject.layer = layer;

        perimeterCollider = GetComponent<EdgeCollider2D>();
        if (perimeterCollider == null)
            perimeterCollider = gameObject.AddComponent<EdgeCollider2D>();

        Vector2 p0 = transform.InverseTransformPoint(new Vector3(minX, minY, 0f));
        Vector2 p1 = transform.InverseTransformPoint(new Vector3(maxX, minY, 0f));
        Vector2 p2 = transform.InverseTransformPoint(new Vector3(maxX, maxY, 0f));
        Vector2 p3 = transform.InverseTransformPoint(new Vector3(minX, maxY, 0f));
        perimeterCollider.points = new[] { p0, p1, p2, p3, p0 };
        perimeterCollider.isTrigger = false;
    }

    void Update()
    {
        if (!hasBounds) return;
        if (player == null)
        {
            FindPlayer();
            if (player == null) return;
        }

        Vector3 pos = player.position;
        float tol = config != null ? Mathf.Max(0f, config.outOfBoundsTolerance) : 0.25f;
        bool inside = pos.x >= playableBounds.min.x - tol
                   && pos.x <= playableBounds.max.x + tol
                   && pos.y >= playableBounds.min.y - tol
                   && pos.y <= playableBounds.max.y + tol;

        if (inside)
        {
            float interval = config != null ? Mathf.Max(0.2f, config.safePositionRecordInterval) : 1.0f;
            if (!hasSafePosition || Time.time >= nextSafeRecordTime)
            {
                nextSafeRecordTime = Time.time + interval;
                lastSafePosition = ClampPoint(pos);
                hasSafePosition = true;
            }
        }
        else
        {
            Vector3 target = hasSafePosition ? lastSafePosition : ClampPoint(pos);
            player.position = target;
            if (playerRb != null) playerRb.linearVelocity = Vector2.zero;
        }
    }

    public Vector3 ClampPoint(Vector3 pos)
    {
        if (!hasBounds) return pos;
        float pad = 0.35f;
        float x = Mathf.Clamp(pos.x, playableBounds.min.x + pad, playableBounds.max.x - pad);
        float y = Mathf.Clamp(pos.y, playableBounds.min.y + pad, playableBounds.max.y - pad);
        return new Vector3(x, y, pos.z);
    }

    void FindPlayer()
    {
        if (PlayerInventory.Instance != null)
            player = PlayerInventory.Instance.transform;
        else
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }
        if (player != null) playerRb = player.GetComponent<Rigidbody2D>();
    }

    bool ComputeTilemapBounds(out Bounds result)
    {
        result = default;
        bool found = false;

        Tilemap[] list = (tilemaps != null && tilemaps.Length > 0)
            ? tilemaps
            : FindObjectsByType<Tilemap>(FindObjectsSortMode.None);

        foreach (var tm in list)
        {
            if (tm == null) continue;
            string n = tm.name.ToLowerInvariant();
            if ((tilemaps == null || tilemaps.Length == 0) && !n.Contains("floor") && !n.Contains("wall"))
                continue;

            tm.CompressBounds();
            if (tm.cellBounds.size.x <= 0 || tm.cellBounds.size.y <= 0) continue;

            Bounds local = tm.localBounds;
            Vector3 wMin = tm.transform.TransformPoint(local.min);
            Vector3 wMax = tm.transform.TransformPoint(local.max);
            var wb = new Bounds((wMin + wMax) * 0.5f, new Vector3(Mathf.Abs(wMax.x - wMin.x), Mathf.Abs(wMax.y - wMin.y), 1f));

            if (!found) { result = wb; found = true; }
            else result.Encapsulate(wb);
        }

        return found;
    }
}
