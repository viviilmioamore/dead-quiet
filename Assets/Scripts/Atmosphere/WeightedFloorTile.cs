using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Weighted random TileBase ScriptableObject: picks deterministically from 3-5 sprite variations per cell
// using cell coordinates so floors never show uniform repetition or solid-color fills.
[CreateAssetMenu(fileName = "WeightedFloorTile", menuName = "DeadQuiet/Atmosphere/Weighted Floor Tile")]
public class WeightedFloorTile : TileBase
{
    [Serializable]
    public struct Variant
    {
        public Sprite sprite;
        [Min(0.01f)] public float weight;
        public Color tint;
        public bool allowRandom90Rotation;
    }

    public List<Variant> variants = new List<Variant>();
    public int seed = 101;
    public Tile.ColliderType colliderType = Tile.ColliderType.None;

    public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
    {
        tileData.colliderType = colliderType;
        if (variants == null || variants.Count == 0) return;

        float total = 0f;
        for (int i = 0; i < variants.Count; i++)
            if (variants[i].sprite != null) total += Mathf.Max(0.01f, variants[i].weight);

        if (total <= 0f) return;

        uint h = HashCell(position.x, position.y, seed);
        float pick = (h % 10000u) / 10000f * total;

        Variant chosen = variants[0];
        float acc = 0f;
        for (int i = 0; i < variants.Count; i++)
        {
            if (variants[i].sprite == null) continue;
            acc += Mathf.Max(0.01f, variants[i].weight);
            if (pick <= acc)
            {
                chosen = variants[i];
                break;
            }
        }

        tileData.sprite = chosen.sprite;
        tileData.color = chosen.tint.a > 0.001f ? chosen.tint : Color.white;
        tileData.flags = TileFlags.LockColor | TileFlags.LockTransform;

        if (chosen.allowRandom90Rotation)
        {
            int rotSteps = (int)((h >> 16) & 3u);
            tileData.transform = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, rotSteps * 90f), Vector3.one);
        }
        else
        {
            tileData.transform = Matrix4x4.identity;
        }
    }

    static uint HashCell(int x, int y, int s)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }
}
