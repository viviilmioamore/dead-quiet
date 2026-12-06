using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

// Imports all sprites under Assets/Art/Exterior/ with project-standard settings (Sprite, Bilinear, Uncompressed,
// Full Rect, PPU=288 matching Floors), builds 8 Tile + 3 WeightedFloorTile assets, creates the "Exterior" Tile Palette,
// and builds 32 visual-only prefabs under Assets/Prefabs/Exterior/ (Sprite-Lit-Default, Props layer, Order 2).
// Does NOT modify any existing sprites, scenes, prefabs, tiles, palettes, or gameplay logic.
// Menu: DeadQuiet > Build Exterior Assets
public static class ExteriorAssetsBuilder
{
    const string ArtRoot = "Assets/Art/Exterior/";
    const string TilesDir = "Assets/Art/Exterior/Tiles/";
    const string PaletteDir = "Assets/Art/Exterior/TilePalette/";
    const string PrefabRoot = "Assets/Prefabs/Exterior/";
    const string LitMaterialGuid = "8302a079eb1a6da4d8aeb352f26b971d";
    const float TargetPpu = 288f;
    const int ObstacleLayer = 6;
    const int PropsSortingOrder = 2;

    enum ColliderMode { None, FullBox, TrunkBox, PoleBaseBox }

    struct PrefabSpec
    {
        public string folder;
        public string stem;
        public ColliderMode collider;
        public Vector2 scale;
    }

    static readonly PrefabSpec[] PrefabSpecs =
    {
        // Vegetation
        new PrefabSpec { folder = "Vegetation", stem = "ext_tree_dead", collider = ColliderMode.TrunkBox, scale = new Vector2(2.0f, 2.0f) },
        new PrefabSpec { folder = "Vegetation", stem = "ext_tree_deciduous", collider = ColliderMode.TrunkBox, scale = new Vector2(2.0f, 2.0f) },
        new PrefabSpec { folder = "Vegetation", stem = "ext_tree_pine", collider = ColliderMode.TrunkBox, scale = new Vector2(2.0f, 2.0f) },
        new PrefabSpec { folder = "Vegetation", stem = "ext_bush_green", collider = ColliderMode.None, scale = new Vector2(1.2f, 1.2f) },
        new PrefabSpec { folder = "Vegetation", stem = "ext_bush_dead", collider = ColliderMode.None, scale = new Vector2(1.2f, 1.2f) },
        new PrefabSpec { folder = "Vegetation", stem = "ext_grass_tuft_dry", collider = ColliderMode.None, scale = new Vector2(1.0f, 1.0f) },
        new PrefabSpec { folder = "Vegetation", stem = "ext_tree_stump", collider = ColliderMode.None, scale = new Vector2(1.0f, 1.0f) },
        new PrefabSpec { folder = "Vegetation", stem = "ext_log_fallen", collider = ColliderMode.None, scale = new Vector2(1.6f, 1.6f) },

        // Vehicles (scaled from uniform 288px cells to realistic world footprints)
        new PrefabSpec { folder = "Vehicles", stem = "ext_vehicle_sedan_rusty", collider = ColliderMode.FullBox, scale = new Vector2(3.2f, 3.2f) },
        new PrefabSpec { folder = "Vehicles", stem = "ext_vehicle_sedan_burned", collider = ColliderMode.FullBox, scale = new Vector2(3.2f, 3.2f) },
        new PrefabSpec { folder = "Vehicles", stem = "ext_vehicle_pickup_brown", collider = ColliderMode.FullBox, scale = new Vector2(3.4f, 3.4f) },
        new PrefabSpec { folder = "Vehicles", stem = "ext_vehicle_police_car", collider = ColliderMode.FullBox, scale = new Vector2(3.2f, 3.2f) },
        new PrefabSpec { folder = "Vehicles", stem = "ext_vehicle_ambulance", collider = ColliderMode.FullBox, scale = new Vector2(3.4f, 3.4f) },
        new PrefabSpec { folder = "Vehicles", stem = "ext_vehicle_bus_city", collider = ColliderMode.FullBox, scale = new Vector2(4.8f, 4.8f) },
        new PrefabSpec { folder = "Vehicles", stem = "ext_vehicle_motorcycle", collider = ColliderMode.FullBox, scale = new Vector2(1.8f, 1.8f) },
        new PrefabSpec { folder = "Vehicles", stem = "ext_vehicle_van_white", collider = ColliderMode.FullBox, scale = new Vector2(3.2f, 3.2f) },

        // StreetFurniture
        new PrefabSpec { folder = "StreetFurniture", stem = "ext_street_lamp", collider = ColliderMode.PoleBaseBox, scale = new Vector2(1.8f, 1.8f) },
        new PrefabSpec { folder = "StreetFurniture", stem = "ext_street_lamp_broken", collider = ColliderMode.PoleBaseBox, scale = new Vector2(1.8f, 1.8f) },
        new PrefabSpec { folder = "StreetFurniture", stem = "ext_traffic_light", collider = ColliderMode.PoleBaseBox, scale = new Vector2(1.8f, 1.8f) },
        new PrefabSpec { folder = "StreetFurniture", stem = "ext_road_sign_arrow", collider = ColliderMode.PoleBaseBox, scale = new Vector2(1.4f, 1.4f) },
        new PrefabSpec { folder = "StreetFurniture", stem = "ext_bus_stop", collider = ColliderMode.FullBox, scale = new Vector2(3.0f, 3.0f) },
        new PrefabSpec { folder = "StreetFurniture", stem = "ext_park_bench", collider = ColliderMode.FullBox, scale = new Vector2(2.0f, 2.0f) },
        new PrefabSpec { folder = "StreetFurniture", stem = "ext_trash_bin", collider = ColliderMode.FullBox, scale = new Vector2(1.1f, 1.1f) },
        new PrefabSpec { folder = "StreetFurniture", stem = "ext_fire_hydrant", collider = ColliderMode.FullBox, scale = new Vector2(1.0f, 1.0f) },

        // Barricades
        new PrefabSpec { folder = "Barricades", stem = "ext_barricade_sandbags", collider = ColliderMode.FullBox, scale = new Vector2(2.0f, 2.0f) },
        new PrefabSpec { folder = "Barricades", stem = "ext_barricade_wooden", collider = ColliderMode.FullBox, scale = new Vector2(2.0f, 2.0f) },
        new PrefabSpec { folder = "Barricades", stem = "ext_barricade_road_striped", collider = ColliderMode.FullBox, scale = new Vector2(2.0f, 2.0f) },

        // Debris
        new PrefabSpec { folder = "Debris", stem = "ext_rocks_cluster", collider = ColliderMode.FullBox, scale = new Vector2(1.8f, 1.8f) },
        new PrefabSpec { folder = "Debris", stem = "ext_boulder_large", collider = ColliderMode.FullBox, scale = new Vector2(2.0f, 2.0f) },
        new PrefabSpec { folder = "Debris", stem = "ext_debris_newspapers", collider = ColliderMode.None, scale = new Vector2(1.2f, 1.2f) },
        new PrefabSpec { folder = "Debris", stem = "ext_camp_tent", collider = ColliderMode.FullBox, scale = new Vector2(2.4f, 2.4f) },
        new PrefabSpec { folder = "Debris", stem = "ext_campfire", collider = ColliderMode.None, scale = new Vector2(1.2f, 1.2f) },
    };

    [MenuItem("DeadQuiet/Build Exterior Assets")]
    public static void Build()
    {
        System.IO.Directory.CreateDirectory(TilesDir.TrimEnd('/'));
        System.IO.Directory.CreateDirectory(PaletteDir.TrimEnd('/'));
        foreach (string sub in new[] { "Vegetation", "Vehicles", "StreetFurniture", "Barricades", "Debris" })
            System.IO.Directory.CreateDirectory(PrefabRoot + sub);

        Material litMat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(LitMaterialGuid));

        // 1. Apply standardized import settings to all 40 sprites in Assets/Art/Exterior/
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot.TrimEnd('/') });
        int importedCount = 0;
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (!path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)) continue;
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;

                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.filterMode = FilterMode.Bilinear;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.spritePixelsPerUnit = TargetPpu;

                var tis = new TextureImporterSettings();
                imp.ReadTextureSettings(tis);
                tis.spriteMeshType = SpriteMeshType.FullRect;
                tis.spriteAlignment = (int)SpriteAlignment.Center;
                tis.spritePivot = new Vector2(0.5f, 0.5f);
                imp.SetTextureSettings(tis);

                imp.SaveAndReimport();
                importedCount++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        AssetDatabase.Refresh();

        // 2. Build 8 individual Tile assets + 3 WeightedFloorTile assets
        var groundTiles = new List<TileBase>
        {
            MakeTile("ExtTile_DeadGrass", "Ground/ext_floor_dead_grass.png"),
            MakeTile("ExtTile_PatchyGrass", "Ground/ext_floor_patchy_grass.png"),
            MakeTile("ExtTile_DirtPath", "Ground/ext_floor_dirt_path.png"),
            MakeTile("ExtTile_Gravel", "Ground/ext_floor_gravel.png"),
            MakeTile("ExtTile_Sidewalk", "Ground/ext_floor_sidewalk_tiles.png"),
            MakeTile("ExtTile_SidewalkCracked", "Ground/ext_floor_sidewalk_cracked.png"),
            MakeTile("ExtTile_MudPuddles", "Ground/ext_floor_mud_puddles.png"),
            MakeTile("ExtTile_Crosswalk", "Ground/ext_floor_asphalt_crosswalk.png"),
        };

        var weightedTiles = new List<TileBase>
        {
            MakeWeighted("ExtTile_Grass_Weighted", 201,
                ("Ground/ext_floor_dead_grass.png", 55f, true),
                ("Ground/ext_floor_patchy_grass.png", 45f, true)),
            MakeWeighted("ExtTile_Dirt_Weighted", 211,
                ("Ground/ext_floor_dirt_path.png", 45f, false),
                ("Ground/ext_floor_gravel.png", 35f, true),
                ("Ground/ext_floor_mud_puddles.png", 20f, true)),
            MakeWeighted("ExtTile_Sidewalk_Weighted", 223,
                ("Ground/ext_floor_sidewalk_tiles.png", 60f, false),
                ("Ground/ext_floor_sidewalk_cracked.png", 40f, false)),
        };

        // 3. Create Exterior Tile Palette prefab
        BuildExteriorTilePalette(groundTiles, weightedTiles, litMat);

        // 4. Create 32 visual-only prefabs
        int prefabsBuilt = 0;
        foreach (var spec in PrefabSpecs)
        {
            string spPath = ArtRoot + spec.folder + "/" + spec.stem + ".png";
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath);
            if (sp == null)
            {
                Debug.LogWarning("Sprite not found for prefab: " + spPath);
                continue;
            }

            var go = new GameObject(spec.stem);
            go.transform.localScale = new Vector3(spec.scale.x, spec.scale.y, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingLayerName = "Props";
            sr.sortingOrder = PropsSortingOrder;
            sr.color = Color.white;
            if (litMat != null) sr.sharedMaterial = litMat;

            Vector2 b = sp.bounds.size;
            if (spec.collider != ColliderMode.None)
            {
                go.layer = ObstacleLayer;
                var bc = go.AddComponent<BoxCollider2D>();
                switch (spec.collider)
                {
                    case ColliderMode.TrunkBox:
                        bc.size = new Vector2(b.x * 0.26f, b.y * 0.24f);
                        bc.offset = new Vector2(0f, -b.y * 0.28f);
                        break;
                    case ColliderMode.PoleBaseBox:
                        bc.size = new Vector2(Mathf.Min(b.x * 0.65f, 0.22f), Mathf.Min(b.y * 0.20f, 0.22f));
                        bc.offset = new Vector2(0f, -b.y * 0.40f);
                        break;
                    default: // FullBox
                        bc.size = new Vector2(b.x * 0.88f, b.y * 0.80f);
                        bc.offset = new Vector2(0f, -b.y * 0.04f);
                        break;
                }
            }

            string outPrefab = PrefabRoot + spec.folder + "/" + spec.stem + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(go, outPrefab);
            Object.DestroyImmediate(go);
            prefabsBuilt++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[ExteriorAssetsBuilder] Imported {importedCount} sprites (PPU={TargetPpu}, FullRect, Bilinear, Uncompressed), created {groundTiles.Count} Tile + {weightedTiles.Count} WeightedFloorTile assets, Tile Palette Exterior, and {prefabsBuilt} prefabs.");
    }

    static Tile MakeTile(string assetName, string relSpritePath)
    {
        string path = TilesDir + assetName + ".asset";
        var t = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (t == null)
        {
            t = ScriptableObject.CreateInstance<Tile>();
            AssetDatabase.CreateAsset(t, path);
        }
        t.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + relSpritePath);
        t.color = Color.white;
        t.colliderType = Tile.ColliderType.None;
        EditorUtility.SetDirty(t);
        return t;
    }

    static WeightedFloorTile MakeWeighted(string assetName, int seed, params (string relSprite, float weight, bool rot90)[] entries)
    {
        string path = TilesDir + assetName + ".asset";
        var w = AssetDatabase.LoadAssetAtPath<WeightedFloorTile>(path);
        if (w == null)
        {
            w = ScriptableObject.CreateInstance<WeightedFloorTile>();
            AssetDatabase.CreateAsset(w, path);
        }
        w.seed = seed;
        w.colliderType = Tile.ColliderType.None;
        w.variants.Clear();
        foreach (var e in entries)
        {
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + e.relSprite);
            if (sp == null) continue;
            w.variants.Add(new WeightedFloorTile.Variant
            {
                sprite = sp,
                weight = e.weight,
                tint = Color.white,
                allowRandom90Rotation = e.rot90
            });
        }
        EditorUtility.SetDirty(w);
        return w;
    }

    static void BuildExteriorTilePalette(List<TileBase> singles, List<TileBase> weighted, Material litMat)
    {
        string palettePath = PaletteDir + "Exterior.prefab";

        var root = new GameObject("Exterior");
        var grid = root.AddComponent<Grid>();
        grid.cellSize = Vector3.one;

        var layerGo = new GameObject("Layer1");
        layerGo.transform.SetParent(root.transform, false);
        var tm = layerGo.AddComponent<Tilemap>();
        var tr = layerGo.AddComponent<TilemapRenderer>();
        if (litMat != null) tr.sharedMaterial = litMat;

        for (int i = 0; i < singles.Count; i++)
            if (singles[i] != null) tm.SetTile(new Vector3Int(i, 1, 0), singles[i]);

        for (int i = 0; i < weighted.Count; i++)
            if (weighted[i] != null) tm.SetTile(new Vector3Int(i, 0, 0), weighted[i]);

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, palettePath);
        Object.DestroyImmediate(root);

        // Attach GridPalette sub-asset if not already present so Unity Tile Palette window opens it natively
        bool hasGridPalette = false;
        foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(palettePath))
            if (sub != null && sub.GetType().Name == "GridPalette") hasGridPalette = true;

        if (!hasGridPalette && prefab != null)
        {
            var gp = ScriptableObject.CreateInstance("GridPalette");
            if (gp != null)
            {
                gp.name = "Palette Settings";
                AssetDatabase.AddObjectToAsset(gp, prefab);
                EditorUtility.SetDirty(prefab);
            }
        }
    }
}
