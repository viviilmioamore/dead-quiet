using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Builds Assets/Scenes/GasStation.unity (GDD 5.3 building 1) by hand-placed data: tilemap walls/doors/floors,
// traps (prefabs + TrapData), loot containers with variants, zombies, lamps, exit zone and tutorial hints.
// The scene starts as a copy of Prototype (player, camera, vision, UI, sound, pathfinding), everything else is rebuilt.
// Menu: DeadQuiet > Build Gas Station Scene
public static class GasStationBuilder
{
    const string ScenePath = "Assets/Scenes/GasStation.unity";
    const string ProtoPath = "Assets/Scenes/Prototype.unity";
    const string DataDir = "Assets/Data/GasStation/";
    const string TileDir = "Assets/Data/GasStation/Tiles/";
    const string TrapDir = "Assets/Data/GasStation/Traps/";
    const string LootDir = "Assets/Data/GasStation/Loot/";
    const string PrefabDir = "Assets/Prefabs/Traps/";
    const string ItemsDir = "Assets/Data/Items/";
    const string LitMaterialGuid = "8302a079eb1a6da4d8aeb352f26b971d";
    const int ObstacleLayer = 6;

    static Sprite square;
    static Material lit;
    static Transform levelRoot;
    static Tilemap floorMap, doorMap, wallMap;

    // ---------------- layout (meters; 1 cell = 1 m) ----------------

    static Rect R(float x0, float y0, float x1, float y1) => new Rect(x0, y0, x1 - x0, y1 - y0);

    static readonly Rect[] WallRects =
    {
        // lot fence
        R(-1, -1, 45, 0), R(-1, 24, 45, 25), R(-1, 0, 0, 24), R(44, 0, 45, 24),
        // building: south, north, east
        R(15, 0, 43, 1), R(15, 22, 43, 23), R(42, 1, 43, 22),
        // west wall: shop door (y 14-16) and garage roll-up door (y 3-6)
        R(15, 1, 16, 3), R(15, 6, 16, 14), R(15, 16, 16, 22),
        // garage | shop+storeroom divider, door to the storeroom at x 35-37
        R(16, 9, 35, 10), R(37, 9, 42, 10),
        // shop | storeroom divider, door at y 15-17
        R(29, 10, 30, 15), R(29, 17, 30, 22),
    };

    static readonly Vector2Int[] DoorCells =
    {
        new Vector2Int(15, 14), new Vector2Int(15, 15),                                   // shop door
        new Vector2Int(15, 3), new Vector2Int(15, 4), new Vector2Int(15, 5),              // garage roll-up door
        new Vector2Int(29, 15), new Vector2Int(29, 16),                                   // shop -> storeroom
        new Vector2Int(35, 9), new Vector2Int(36, 9),                                     // storeroom -> garage
    };

    struct Prop { public string name; public Rect rect; public Color color; }

    static Prop P(string name, Rect r, Color c) => new Prop { name = name, rect = r, color = c };

    static readonly Prop[] Props =
    {
        P("Pump_1", R(7, 6, 9, 7.5f), new Color(0.55f, 0.15f, 0.12f)),
        P("Pump_2", R(7, 10, 9, 11.5f), new Color(0.55f, 0.15f, 0.12f)),
        P("Van", R(1, 18, 9, 21), new Color(0.35f, 0.38f, 0.42f)),
        P("Shelf_Shop_1", R(20, 12, 26, 13), new Color(0.30f, 0.32f, 0.30f)),
        P("Shelf_Shop_2", R(20, 15, 26, 16), new Color(0.30f, 0.32f, 0.30f)),
        P("Counter", R(22, 18, 27, 19), new Color(0.40f, 0.33f, 0.25f)),
        P("Shelf_Store_1", R(31, 13, 38, 14), new Color(0.32f, 0.30f, 0.26f)),
        P("Shelf_Store_2", R(31, 17, 38, 18), new Color(0.32f, 0.30f, 0.26f)),
        P("Boxes_Store", R(40, 11, 41.5f, 13), new Color(0.38f, 0.30f, 0.20f)),
        P("Car_1", R(18, 6, 22, 8), new Color(0.25f, 0.30f, 0.38f)),
        P("Car_2", R(30, 6, 35, 8), new Color(0.38f, 0.28f, 0.25f)),
    };

    // ---------------- entry point ----------------

    [MenuItem("DeadQuiet/Build Gas Station Scene")]
    public static void Build()
    {
        foreach (string d in new[] { DataDir, TileDir, TrapDir, LootDir, PrefabDir }) System.IO.Directory.CreateDirectory(d.TrimEnd('/'));

        // open the scene first: opening a scene unloads unused assets, so data assets are created/loaded after it
        if (!System.IO.File.Exists(ScenePath)) AssetDatabase.CopyAsset(ProtoPath, ScenePath);
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        CleanScene(scene);

        square = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Square.png");
        lit = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(LitMaterialGuid));

        // ---- data assets ----
        var building = AssetDatabase.LoadAssetAtPath<BuildingData>("Assets/Data/Map/Buildings/Building_azs.asset");
        if (building == null) { MapDataBuilder.EnsureMapData(); building = AssetDatabase.LoadAssetAtPath<BuildingData>("Assets/Data/Map/Buildings/Building_azs.asset"); }
        if (building != null && building.raidSceneName != "GasStation") { building.raidSceneName = "GasStation"; EditorUtility.SetDirty(building); }

        ItemData fuel = Item("FuelCanister", "Fuel Canister", new Color(0.75f, 0.2f, 0.12f), ItemCategory.Misc, 3);
        ItemData repairKit = Item("RepairKit", "Repair Kit", new Color(0.9f, 0.7f, 0.2f), ItemCategory.CraftingMaterial, 1);
        ItemData cutters = Item("WireCutters", "Wire Cutters", new Color(0.7f, 0.7f, 0.75f), ItemCategory.Misc, 1);
        ItemData bottle = ThrowBottle();
        ItemData wire = Existing("Wire"), fuse = Existing("Fuse"), plug = Existing("SparkPlug"), oil = Existing("Oil"), filter = Existing("Filter");
        ItemData bolt = Existing("Bolt"), hose = Existing("Hose"), belt = Existing("Belt"), bandage = Existing("Bandage");

        TrapData tripwire = MakeTrap("TrapData_Tripwire", t =>
        {
            t.displayName = "Растяжка с банками"; t.noiseRadius = 12f; t.damage = 0f; t.firedMessage = "Банки загремели!";
            t.emitAtPlayer = false; t.crouchSafe = true; t.triggerOnce = true;
            t.canBeDisarmed = true; t.disarmItem = cutters; t.consumeDisarmItem = true; t.disarmHoldTime = 2f; t.disarmRange = 1.6f;
            t.idleColor = new Color(0.8f, 0.8f, 0.7f, 0.55f);
        });
        TrapData glass = MakeTrap("TrapData_BrokenGlass", t =>
        {
            t.displayName = "Битое стекло"; t.noiseRadius = 8f; t.damage = 0f; t.firedMessage = "Хруст стекла!";
            t.emitAtPlayer = true; t.crouchSafe = true; t.repeatWhileMoving = true; t.repeatInterval = 0.6f;
            t.idleColor = new Color(0.6f, 0.8f, 0.9f, 0.45f);
        });
        TrapData puddle = MakeTrap("TrapData_FuelPuddle", t =>
        {
            t.displayName = "Лужа бензина"; t.noiseRadius = 8f; t.damage = 0f; t.firedMessage = "Вы поскользнулись в луже!";
            t.emitAtPlayer = true; t.crouchSafe = false; t.rearmDelay = 1.5f;
            t.idleColor = new Color(0.25f, 0.2f, 0.1f, 0.6f);
        });
        GameObject tripPrefab = TrapPrefab("Trap_Tripwire", tripwire, new Vector2(2f, 0.3f));
        GameObject glassPrefab = TrapPrefab("Trap_BrokenGlass", glass, new Vector2(3f, 3f));
        GameObject puddlePrefab = TrapPrefab("Trap_FuelPuddle", puddle, new Vector2(3f, 3f));

        var site = LoadOrCreate<RaidSiteData>(DataDir + "RaidSiteData_GasStation.asset");
        site.building = building;
        EditorUtility.SetDirty(site);

        var hints = LoadOrCreate<TutorialHintData>(DataDir + "TutorialHints_GasStation.asset");
        if (hints.hints.Count == 0)
        {
            hints.hints.Add(new TutorialHintData.Hint { id = "crate", text = "Ящики и шкафы: удерживайте E, чтобы вскрыть. Взлом шумит.", seconds = 5f });
            hints.hints.Add(new TutorialHintData.Hint { id = "bottle", text = "Бросок: наведите курсор и нажмите G. Бутылка шумит там, где упала, и отвлекает зомби.", seconds = 6f, requiresItem = bottle });
            hints.hints.Add(new TutorialHintData.Hint { id = "noise", text = "Кольцо на земле — это шум. Зомби внутри кольца слышат вас. Бег шумит сильнее, присед тише.", seconds = 6f });
            hints.hints.Add(new TutorialHintData.Hint { id = "crouch", text = "Присед: Ctrl или C. Шаг в присяде бесшумен, так можно пройти растяжку и битое стекло.", seconds = 6f });
        }
        EditorUtility.SetDirty(hints);

        // loot tables (one asset per container; counts live here)
        LootTable tStart = Table("Start", bottle, bottle, bandage);
        LootTable tDrawer = Table("CashDrawer", cutters, repairKit);
        LootTable tGarageFuel = Table("GarageLocker", fuel, fuel);
        LootTable tStoreFuel = Table("StoreCrate", fuel);
        LootTable tV1 = Table("Shop_WireFuse", wire, wire, fuse);
        LootTable tV4 = Table("Shop_BeltHose", belt, hose);
        LootTable tV2 = Table("Store_BoltOil", bolt, bolt, oil);
        LootTable tV3 = Table("Garage_PlugFilter", plug, plug, filter);

        // tiles
        Tile tAsphalt = MakeTile("Asphalt", new Color(0.16f, 0.17f, 0.19f), false);
        Tile tCanopy = MakeTile("Canopy", new Color(0.22f, 0.23f, 0.25f), false);
        Tile tShop = MakeTile("ShopFloor", new Color(0.27f, 0.30f, 0.30f), false);
        Tile tStore = MakeTile("StoreFloor", new Color(0.26f, 0.25f, 0.23f), false);
        Tile tGarage = MakeTile("GarageFloor", new Color(0.21f, 0.21f, 0.22f), false);
        Tile tPit = MakeTile("Pit", new Color(0.07f, 0.07f, 0.08f), false);
        Tile tWall = MakeTile("Wall", new Color(0.33f, 0.36f, 0.40f), true);
        Tile tWindow = MakeTile("Window", new Color(0.45f, 0.62f, 0.70f), true);
        Tile tDoor = MakeTile("Door", new Color(0.50f, 0.36f, 0.20f), false);
        AssetDatabase.SaveAssets();

        // ---- scene ----
        levelRoot = new GameObject("GS_Level").transform;
        BuildTilemaps(tAsphalt, tCanopy, tShop, tStore, tGarage, tPit, tWall, tWindow, tDoor);
        BuildProps();
        BuildLights();

        // traps
        Transform trapRoot = Child(levelRoot, "GS_Traps");
        PlaceTrap(trapRoot, tripPrefab, new Vector2(28.4f, 16f), 90f, new Vector2(2f, 0.3f));
        PlaceTrap(trapRoot, glassPrefab, new Vector2(17.5f, 19f), 0f, new Vector2(3f, 4f));
        PlaceTrap(trapRoot, puddlePrefab, new Vector2(11.5f, 4.5f), 0f, new Vector2(3.5f, 3f));

        // loot
        Transform lootRoot = Child(levelRoot, "GS_Loot");
        Container(lootRoot, "Crate_Start", new Vector2(3f, 14.5f), new Vector2(1f, 1f), tStart, Crate);
        Container(lootRoot, "Cash_Drawer", new Vector2(24.5f, 17.7f), new Vector2(1f, 0.6f), tDrawer, Cabinet);
        Container(lootRoot, "Locker_Garage_Fuel", new Vector2(40.5f, 2.2f), new Vector2(1.4f, 1f), tGarageFuel, Cabinet);
        Container(lootRoot, "Crate_Store_Fuel", new Vector2(35.5f, 20.8f), new Vector2(1.2f, 0.8f), tStoreFuel, Crate);
        Variants(lootRoot, "Variants_Shop_WireFuse", tV1, Cabinet, new Vector2(16.8f, 20.5f), new Vector2(27.5f, 10.8f));
        Variants(lootRoot, "Variants_Shop_BeltHose", tV4, Crate, new Vector2(20.5f, 10.7f), new Vector2(28.2f, 13.3f));
        Variants(lootRoot, "Variants_Store_BoltOil", tV2, Crate, new Vector2(31f, 11f), new Vector2(40.5f, 14.5f));
        Variants(lootRoot, "Variants_Garage_PlugFilter", tV3, Cabinet, new Vector2(16.8f, 7.6f), new Vector2(24.5f, 1.8f));

        // zombies: 3 sleeping + 1 patrol in the shop
        Transform zRoot = Child(levelRoot, "GS_Zombies");
        var zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie.prefab");
        Zombie(zRoot, zombiePrefab, "Zombie_Sleep_Store", new Vector2(39.5f, 19.5f), new Vector2(0f, -1f), null);
        Zombie(zRoot, zombiePrefab, "Zombie_Sleep_Garage", new Vector2(27.5f, 6.8f), new Vector2(0f, -1f), null);
        Zombie(zRoot, zombiePrefab, "Zombie_Sleep_Shop", new Vector2(27.5f, 20.5f), new Vector2(-1f, 0f), null);
        Transform wpRoot = Child(levelRoot, "GS_PatrolRoute");
        var route = new List<Transform>();
        foreach (var p in new[] { new Vector2(18f, 15f), new Vector2(27f, 14f), new Vector2(27.5f, 17f), new Vector2(19f, 17.5f) })
            route.Add(Child(wpRoot, "WP_" + route.Count, p));
        Zombie(zRoot, zombiePrefab, "Zombie_Patrol_Shop", new Vector2(18f, 15f), new Vector2(1f, 0f), route);

        // van door = entry + exit, site controller, tutorial hints
        BuildVanDoor(site);
        Transform hintRoot = Child(levelRoot, "GS_Hints");
        Hint(hintRoot, hints, "crate", new Vector2(3f, 14.5f), 3f);
        Hint(hintRoot, hints, "bottle", new Vector2(11f, 13f), 3.5f);
        Hint(hintRoot, hints, "noise", new Vector2(13.5f, 14.5f), 2f);
        Hint(hintRoot, hints, "crouch", new Vector2(24.5f, 16.7f), 2.5f);

        // player, camera, pathfinding grid
        SetupPlayerAndCamera(new Vector2(5f, 15.6f));
        SetupPathfinding();

        EditorUtility.SetDirty(site);
        AddToBuildSettings();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Gas station scene built: " + ScenePath);
    }

    // ---------------- scene cleanup ----------------

    static void CleanScene(Scene scene)
    {
        var drop = new HashSet<string> { "ExtractionZone", "Walls", "LootContainers", "Environment", "SoundDummies", "Zombies", "Waypoints_Patrol", "Floor" };
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            string n = root.name;
            bool remove = drop.Contains(n) || n.StartsWith("GS_") || n.StartsWith("Wall") || n.StartsWith("Box_") || n.StartsWith("Crate") || n.StartsWith("Cabinet")
                          || root.layer == ObstacleLayer;
            if (remove) Object.DestroyImmediate(root);
        }
    }

    // ---------------- tilemaps ----------------

    static void BuildTilemaps(Tile asphalt, Tile canopy, Tile shop, Tile store, Tile garage, Tile pit, Tile wall, Tile window, Tile door)
    {
        var gridGo = new GameObject("GS_Grid");
        gridGo.transform.SetParent(levelRoot, false);
        gridGo.AddComponent<Grid>().cellSize = Vector3.one;

        floorMap = NewTilemap(gridGo.transform, "Floor", 0);
        doorMap = NewTilemap(gridGo.transform, "Doors", 1);
        wallMap = NewTilemap(gridGo.transform, "Walls", 3);

        Fill(floorMap, asphalt, R(0, 0, 44, 24));
        Fill(floorMap, canopy, R(4, 4, 14, 13));
        Fill(floorMap, shop, R(16, 10, 29, 22));
        Fill(floorMap, store, R(30, 10, 42, 22));
        Fill(floorMap, garage, R(16, 1, 42, 9));
        Fill(floorMap, pit, R(22, 3, 30, 5));

        foreach (var c in DoorCells) doorMap.SetTile(new Vector3Int(c.x, c.y, 0), door);

        // walls: collider tilemap on the Obstacle layer (Merge -> one composite collider)
        wallMap.gameObject.layer = ObstacleLayer;
        var rb = wallMap.gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Static;
        var composite = wallMap.gameObject.AddComponent<CompositeCollider2D>();
        composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        var tc = wallMap.gameObject.AddComponent<TilemapCollider2D>();
        tc.compositeOperation = Collider2D.CompositeOperation.Merge;

        foreach (Rect r in WallRects) Fill(wallMap, wall, r);
        for (int y = 17; y <= 20; y++) wallMap.SetTile(new Vector3Int(15, y, 0), window);   // shop display window

        // shadows for the flashlight
        Transform shadowRoot = Child(levelRoot, "GS_WallShadows");
        foreach (Rect r in WallRects) AddShadow(shadowRoot, r);
    }

    static Tilemap NewTilemap(Transform parent, string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tm = go.AddComponent<Tilemap>();
        var tr = go.AddComponent<TilemapRenderer>();
        tr.sortingOrder = order;
        if (lit != null) tr.sharedMaterial = lit;
        return tm;
    }

    static void Fill(Tilemap tm, TileBase tile, Rect r)
    {
        for (int x = Mathf.RoundToInt(r.xMin); x < Mathf.RoundToInt(r.xMax); x++)
            for (int y = Mathf.RoundToInt(r.yMin); y < Mathf.RoundToInt(r.yMax); y++)
                tm.SetTile(new Vector3Int(x, y, 0), tile);
    }

    static Tile MakeTile(string name, Color color, bool solid)
    {
        string path = TileDir + "Tile_" + name + ".asset";
        var t = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (t == null)
        {
            t = ScriptableObject.CreateInstance<Tile>();
            AssetDatabase.CreateAsset(t, path);
        }
        t.sprite = square;
        t.color = color;
        t.colliderType = solid ? Tile.ColliderType.Grid : Tile.ColliderType.None;
        EditorUtility.SetDirty(t);
        return t;
    }

    static void AddShadow(Transform parent, Rect r)
    {
        var go = new GameObject("Shadow");
        go.transform.SetParent(parent, false);
        go.transform.position = r.center;
        var sc = go.AddComponent<ShadowCaster2D>();
        var so = new SerializedObject(sc);
        var path = so.FindProperty("m_ShapePath");
        if (path == null) { Debug.LogWarning("ShadowCaster2D shape path not found"); return; }
        Vector2 h = r.size * 0.5f;
        path.arraySize = 4;
        path.GetArrayElementAtIndex(0).vector3Value = new Vector3(-h.x, -h.y, 0f);
        path.GetArrayElementAtIndex(1).vector3Value = new Vector3(-h.x, h.y, 0f);
        path.GetArrayElementAtIndex(2).vector3Value = new Vector3(h.x, h.y, 0f);
        path.GetArrayElementAtIndex(3).vector3Value = new Vector3(h.x, -h.y, 0f);
        var hash = so.FindProperty("m_ShapePathHash");
        if (hash != null) hash.intValue = Random.Range(1, int.MaxValue);
        var silhouette = so.FindProperty("m_UseRendererSilhouette");
        if (silhouette != null) silhouette.boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------- props (obstacles) ----------------

    static void BuildProps()
    {
        Transform root = Child(levelRoot, "GS_Props");
        Transform shadowRoot = Child(levelRoot, "GS_PropShadows");
        foreach (Prop p in Props)
        {
            Box(root, p.name, p.rect.center, p.rect.size, p.color, 4, true);
            AddShadow(shadowRoot, p.rect);
        }

        // the van body outside (decor) with a visible door
        Box(root, "VanDoor_Marker", new Vector2(5f, 17.75f), new Vector2(2f, 0.5f), new Color(0.35f, 0.55f, 0.65f), 5, false);
    }

    static GameObject Box(Transform parent, string name, Vector2 pos, Vector2 size, Color color, int order, bool solid)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        Vector2 ss = square != null ? (Vector2)square.bounds.size : Vector2.one;
        go.transform.localScale = new Vector3(size.x / ss.x, size.y / ss.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.color = color;
        sr.sortingOrder = order;
        if (lit != null) sr.sharedMaterial = lit;
        if (solid)
        {
            go.layer = ObstacleLayer;
            var bc = go.AddComponent<BoxCollider2D>();
            bc.size = ss;
        }
        return go;
    }

    // ---------------- lights ----------------

    static void BuildLights()
    {
        Transform root = Child(levelRoot, "GS_Lamps");
        Lamp(root, "Lamp_Van", new Vector2(5f, 16.5f), new Color(0.55f, 0.75f, 1f), 0.5f, 6f);
        Lamp(root, "Lamp_Canopy", new Vector2(10f, 8f), new Color(1f, 0.85f, 0.55f), 0.45f, 8f);
        Lamp(root, "Lamp_Shop", new Vector2(22f, 14.5f), new Color(0.85f, 1f, 0.85f), 0.35f, 7f);
        Lamp(root, "Lamp_Store", new Vector2(36f, 15.5f), new Color(1f, 0.8f, 0.5f), 0.3f, 7f);
        Lamp(root, "Lamp_Garage", new Vector2(28f, 3f), new Color(0.9f, 0.9f, 1f), 0.3f, 8f);
    }

    static void Lamp(Transform parent, string name, Vector2 pos, Color color, float intensity, float radius)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.pointLightOuterRadius = radius;
        l.pointLightInnerRadius = 0.5f;
        l.shadowsEnabled = true;
        l.shadowIntensity = 0.8f;
    }

    // ---------------- traps ----------------

    static TrapData MakeTrap(string file, System.Action<TrapData> setup)
    {
        string path = TrapDir + file + ".asset";
        var t = AssetDatabase.LoadAssetAtPath<TrapData>(path);
        if (t != null) return t;
        t = ScriptableObject.CreateInstance<TrapData>();
        setup(t);
        AssetDatabase.CreateAsset(t, path);
        return t;
    }

    static GameObject TrapPrefab(string name, TrapData data, Vector2 size)
    {
        string path = PrefabDir + name + ".prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        var go = new GameObject(name);
        var trap = go.AddComponent<Trap>();
        trap.data = data;
        trap.size = size;

        var vis = new GameObject("Visual");
        vis.transform.SetParent(go.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.sortingOrder = 2;
        sr.color = data.idleColor;
        if (lit != null) sr.sharedMaterial = lit;
        trap.visual = vis.transform;

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    static void PlaceTrap(Transform parent, GameObject prefab, Vector2 pos, float angle, Vector2 size)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        var so = new SerializedObject(go.GetComponent<Trap>());
        so.FindProperty("size").vector2Value = size;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------- loot ----------------

    static readonly Color Crate = new Color(0.45f, 0.32f, 0.18f);
    static readonly Color Cabinet = new Color(0.30f, 0.38f, 0.45f);

    static LootTable Table(string name, params ItemData[] items)
    {
        string path = LootDir + "Loot_" + name + ".asset";
        var t = AssetDatabase.LoadAssetAtPath<LootTable>(path);
        if (t != null) return t;
        t = ScriptableObject.CreateInstance<LootTable>();
        t.interactRange = 1.5f;
        t.searchTime = 1.5f;
        t.searchNoiseRadius = 3f;
        t.noiseInterval = 0.75f;
        foreach (var i in items) if (i != null) t.items.Add(i);
        AssetDatabase.CreateAsset(t, path);
        return t;
    }

    static GameObject Container(Transform parent, string name, Vector2 pos, Vector2 size, LootTable table, Color color)
    {
        GameObject go = Box(parent, name, pos, size, color, 4, true);
        go.AddComponent<LootContainer>().table = table;
        return go;
    }

    static void Variants(Transform parent, string name, LootTable table, Color color, params Vector2[] positions)
    {
        var group = Child(parent, name);
        var g = group.gameObject.AddComponent<LootVariantGroup>();
        g.activeCount = 1;
        for (int i = 0; i < positions.Length; i++)
        {
            GameObject c = Container(group, name + "_" + (char)('A' + i), positions[i], new Vector2(0.9f, 0.9f), table, color);
            g.variants.Add(c);
        }
    }

    // ---------------- zombies ----------------

    static void Zombie(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 facing, List<Transform> route)
    {
        if (prefab == null) { Debug.LogError("Zombie prefab not found"); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var zc = go.GetComponent<ZombieController>();
        var so = new SerializedObject(zc);
        so.FindProperty("startInPatrol").boolValue = route != null;
        so.FindProperty("initialFacingDirection").vector2Value = facing;
        var wp = so.FindProperty("waypoints");
        wp.arraySize = route != null ? route.Count : 0;
        for (int i = 0; route != null && i < route.Count; i++) wp.GetArrayElementAtIndex(i).objectReferenceValue = route[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------- van door, hints, player ----------------

    static void BuildVanDoor(RaidSiteData site)
    {
        var door = new GameObject("GS_VanDoor");
        door.transform.SetParent(levelRoot, false);
        door.transform.position = new Vector2(5f, 17.2f);
        door.AddComponent<RaidExitZone>().site = site;

        var ctrl = new GameObject("GS_SiteController");
        ctrl.transform.SetParent(levelRoot, false);
        ctrl.AddComponent<RaidSiteController>().site = site;
    }

    static void Hint(Transform parent, TutorialHintData data, string id, Vector2 pos, float radius)
    {
        var go = Child(parent, "Hint_" + id, pos);
        var z = go.gameObject.AddComponent<TutorialHintZone>();
        z.data = data;
        z.hintId = id;
        z.radius = radius;
    }

    static void SetupPlayerAndCamera(Vector2 spawn)
    {
        var player = GameObject.Find("Player");
        if (player == null) { Debug.LogError("Player not found in the copied scene"); return; }
        player.transform.position = spawn;
        player.transform.rotation = Quaternion.Euler(0f, 0f, 0f);

        var cam = GameObject.FindWithTag("MainCamera");
        if (cam != null) cam.transform.position = new Vector3(spawn.x, spawn.y, cam.transform.position.z);
    }

    static void SetupPathfinding()
    {
        var grid = Object.FindFirstObjectByType<PathfindingGrid>();
        if (grid == null) { Debug.LogError("PathfindingGrid not found"); return; }
        var so = new SerializedObject(grid);
        so.FindProperty("gridCenter").vector2Value = new Vector2(22f, 12f);
        so.FindProperty("gridSize").vector2Value = new Vector2(48f, 28f);
        so.FindProperty("autoDetectBounds").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void AddToBuildSettings()
    {
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (var s in list) if (s.path == ScenePath) return;
        list.Add(new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    // ---------------- helpers ----------------

    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null)
        {
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
        }
        return a;
    }

    static Transform Child(Transform parent, string name) => Child(parent, name, Vector2.zero);

    static Transform Child(Transform parent, string name, Vector2 worldPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        return go.transform;
    }

    static ItemData Existing(string file) => AssetDatabase.LoadAssetAtPath<ItemData>(ItemsDir + "Item_" + file + ".asset");

    static ItemData Item(string file, string display, Color color, ItemCategory cat, int maxStack)
    {
        var item = Existing(file);
        if (item != null) return item;
        item = ScriptableObject.CreateInstance<ItemData>();
        item.displayName = display;
        item.color = color;
        item.slotsTaken = 1;
        item.category = cat;
        item.stackable = maxStack > 1;
        item.maxStack = maxStack;
        AssetDatabase.CreateAsset(item, ItemsDir + "Item_" + file + ".asset");
        return item;
    }

    static ItemData ThrowBottle()
    {
        string path = ItemsDir + "Item_ThrowBottle.asset";
        var item = AssetDatabase.LoadAssetAtPath<DistractionItemData>(path);
        if (item != null) return item;
        item = ScriptableObject.CreateInstance<DistractionItemData>();
        item.displayName = "Bottle";
        item.color = new Color(0.3f, 0.6f, 0.75f);
        item.slotsTaken = 1;
        item.category = ItemCategory.Misc;
        item.stackable = true;
        item.maxStack = 3;
        item.soundRadius = 10f;
        AssetDatabase.CreateAsset(item, path);
        return item;
    }
}


