using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Defines world-space camera bounds for a scene or a single floor/zone in a multi-floor building.
/// Computes bounds automatically from Floor and Walls Tilemaps via CompressBounds(), with optional
/// cell-region filtering for multi-floor scenes that share Tilemap layers, and SpriteRenderer fallback
/// for non-Tilemap scenes (e.g. Van).
/// </summary>
public class CameraBounds : MonoBehaviour
{
    [Header("Zone Identity")]
    public string zoneName = "Main";

    [Header("Tilemap Sources (Floor & Walls)")]
    [Tooltip("Tilemaps used to compute bounds. If empty, Floor and Walls Tilemaps in the scene are auto-detected.")]
    public List<Tilemap> tilemaps = new List<Tilemap>();

    [Header("Multi-Floor Region Filter (optional)")]
    [Tooltip("Restricts tile scanning to a specific cell rectangle when multiple floors share one Tilemap.")]
    public bool useRegionFilter = false;
    public RectInt regionCellRect = new RectInt(0, 0, 50, 30);

    [Header("Fallback")]
    [Tooltip("Use enabled SpriteRenderers in the scene if no Tilemaps have tiles (e.g. Van scene).")]
    public bool fallbackToRenderers = true;

    [Header("Startup")]
    [Tooltip("Allow CameraFollow to select this zone automatically on scene start.")]
    public bool applyOnStart = true;

    private bool hasCachedBounds;
    private Bounds cachedBounds;

    /// <summary>Activates these bounds on the active CameraFollow.</summary>
    public void SetBounds(bool snapImmediately = true)
    {
        CameraFollow.SetBounds(this, snapImmediately);
    }

    /// <summary>Invalidates cached bounds so they are recomputed on the next query.</summary>
    public void InvalidateCache()
    {
        hasCachedBounds = false;
    }

    /// <summary>Computes (or returns cached) world-space bounds for this zone.</summary>
    public bool TryGetWorldBounds(out Bounds worldBounds, bool forceRecalculate = false)
    {
        if (hasCachedBounds && !forceRecalculate)
        {
            worldBounds = cachedBounds;
            return true;
        }

        if (TryComputeFromTilemaps(out worldBounds))
        {
            cachedBounds = worldBounds;
            hasCachedBounds = true;
            return true;
        }

        if (fallbackToRenderers && TryComputeFromRenderers(out worldBounds))
        {
            cachedBounds = worldBounds;
            hasCachedBounds = true;
            return true;
        }

        worldBounds = default;
        return false;
    }

    public bool ContainsPoint(Vector2 worldPos)
    {
        if (!TryGetWorldBounds(out Bounds b)) return false;
        return worldPos.x >= b.min.x && worldPos.x <= b.max.x
            && worldPos.y >= b.min.y && worldPos.y <= b.max.y;
    }

    /// <summary>Finds the best CameraBounds zone in the scene for a given world position.</summary>
    public static CameraBounds FindZoneContaining(Vector2 worldPos)
    {
        CameraBounds[] zones = FindObjectsByType<CameraBounds>(FindObjectsSortMode.None);
        CameraBounds bestFallback = null;
        float bestDistSq = float.MaxValue;

        foreach (CameraBounds z in zones)
        {
            if (z == null || !z.isActiveAndEnabled) continue;
            if (!z.TryGetWorldBounds(out Bounds b)) continue;

            if (worldPos.x >= b.min.x && worldPos.x <= b.max.x
                && worldPos.y >= b.min.y && worldPos.y <= b.max.y)
            {
                return z;
            }

            Vector2 closest = new Vector2(
                Mathf.Clamp(worldPos.x, b.min.x, b.max.x),
                Mathf.Clamp(worldPos.y, b.min.y, b.max.y));
            float dSq = (worldPos - closest).sqrMagnitude;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                bestFallback = z;
            }
        }

        return bestFallback;
    }

    /// <summary>Auto-computes world bounds from all Floor and Walls Tilemaps in the active scene.</summary>
    public static bool TryComputeSceneBounds(out Bounds worldBounds, bool allowRendererFallback = true)
    {
        List<Tilemap> found = FindFloorAndWallTilemaps();
        if (TryComputeFromTilemapList(found, false, default, out worldBounds))
            return true;

        if (allowRendererFallback && TryComputeFromRenderers(out worldBounds))
            return true;

        worldBounds = default;
        return false;
    }

    private bool TryComputeFromTilemaps(out Bounds worldBounds)
    {
        List<Tilemap> sources = tilemaps != null && tilemaps.Count > 0
            ? tilemaps
            : FindFloorAndWallTilemaps();

        return TryComputeFromTilemapList(sources, useRegionFilter, regionCellRect, out worldBounds);
    }

    private static List<Tilemap> FindFloorAndWallTilemaps()
    {
        Tilemap[] all = FindObjectsByType<Tilemap>(FindObjectsSortMode.None);
        List<Tilemap> matched = new List<Tilemap>();

        foreach (Tilemap tm in all)
        {
            if (tm == null || !tm.gameObject.activeInHierarchy) continue;
            string n = tm.name.ToLowerInvariant();
            if (n == "floor" || n == "walls" || n.Contains("floor") || n.Contains("wall"))
            {
                if (n.Contains("edge")) continue;
                matched.Add(tm);
            }
        }

        if (matched.Count == 0)
        {
            foreach (Tilemap tm in all)
                if (tm != null && tm.gameObject.activeInHierarchy) matched.Add(tm);
        }

        return matched;
    }

    private static bool TryComputeFromTilemapList(
        List<Tilemap> list,
        bool filterByRegion,
        RectInt region,
        out Bounds worldBounds)
    {
        worldBounds = default;
        bool hasAny = false;

        foreach (Tilemap tm in list)
        {
            if (tm == null) continue;
            tm.CompressBounds();
            BoundsInt cb = tm.cellBounds;
            if (cb.size.x <= 0 || cb.size.y <= 0) continue;

            if (!filterByRegion)
            {
                Vector3 minW = tm.CellToWorld(cb.min);
                Vector3 maxW = tm.CellToWorld(cb.max);
                EncapsulateRect(ref worldBounds, ref hasAny, minW, maxW);
            }
            else
            {
                int xStart = Mathf.Max(cb.xMin, region.xMin);
                int xEnd = Mathf.Min(cb.xMax, region.xMax);
                int yStart = Mathf.Max(cb.yMin, region.yMin);
                int yEnd = Mathf.Min(cb.yMax, region.yMax);

                int minX = int.MaxValue, minY = int.MaxValue;
                int maxX = int.MinValue, maxY = int.MinValue;
                bool foundCell = false;

                for (int x = xStart; x < xEnd; x++)
                {
                    for (int y = yStart; y < yEnd; y++)
                    {
                        if (!tm.HasTile(new Vector3Int(x, y, 0))) continue;
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                        foundCell = true;
                    }
                }

                if (foundCell)
                {
                    Vector3 minW = tm.CellToWorld(new Vector3Int(minX, minY, 0));
                    Vector3 maxW = tm.CellToWorld(new Vector3Int(maxX + 1, maxY + 1, 0));
                    EncapsulateRect(ref worldBounds, ref hasAny, minW, maxW);
                }
            }
        }

        return hasAny;
    }

    private static bool TryComputeFromRenderers(out Bounds worldBounds)
    {
        worldBounds = default;
        bool hasAny = false;
        SpriteRenderer[] renderers = FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None);

        foreach (SpriteRenderer sr in renderers)
        {
            if (sr == null || !sr.enabled || sr.sprite == null) continue;
            // Ignore player, enemies, VFX, and UI sprites so bounds track static environment
            if (sr.GetComponentInParent<PlayerController>() != null) continue;
            if (sr.GetComponentInParent<ZombieController>() != null) continue;
            if (sr.GetComponentInParent<VFXInstance>() != null) continue;

            Bounds b = sr.bounds;
            if (b.size.x <= 0.001f || b.size.y <= 0.001f) continue;
            if (!hasAny)
            {
                worldBounds = b;
                hasAny = true;
            }
            else
            {
                worldBounds.Encapsulate(b);
            }
        }

        return hasAny;
    }

    private static void EncapsulateRect(ref Bounds b, ref bool hasAny, Vector3 minW, Vector3 maxW)
    {
        Vector3 lo = Vector3.Min(minW, maxW);
        Vector3 hi = Vector3.Max(minW, maxW);
        Bounds rectBounds = new Bounds((lo + hi) * 0.5f, hi - lo);
        if (!hasAny)
        {
            b = rectBounds;
            hasAny = true;
        }
        else
        {
            b.Encapsulate(rectBounds);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (!TryGetWorldBounds(out Bounds b, true)) return;
        Gizmos.color = new Color(0.2f, 0.95f, 0.35f, 0.9f);
        Gizmos.DrawWireCube(b.center, new Vector3(b.size.x, b.size.y, 0.1f));
    }
}
