using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Builds Assets/Scenes/Supermarket.unity (GDD 5.3 building 2: Mart-24) by hand-placed data:
// tilemap walls/doors/floors, long narrow aisles, checkout, cold storage, backroom & loading bay,
// traps (soda puddles, falling shelves, door alarm + electrical panel, flickering lamps),
// Car Battery (2x2 key part behind alarm), small loot with 2 variant spots each, zombies and van exit door.
// Menu: DeadQuiet > Build Supermarket Scene
public static class SupermarketBuilder
{
    const string ScenePath = "Assets/Scenes/Supermarket.unity";
    const string ProtoPath = "Assets/Scenes/Prototype.unity";
    const string DataDir = "Assets/Data/Supermarket/";
    const string TileDir = "Assets/Data/Supermarket/Tiles/";
    const string TrapDir = "Assets/Data/Supermarket/Traps/";
    const string LootDir = "Assets/Data/Supermarket/Loot/";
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
        // outer lot fence
        R(-1, -1, 52, 0), R(-1, 31, 52, 32), R(-1, 0, 0, 31), R(51, 0, 52, 31),
        // supermarket outer walls: south, north, east
        R(10, 1, 50, 2), R(10, 29, 50, 30), R(49, 2, 50, 29),
        // west wall: main entrance at y 12..15
        R(10, 2, 11, 12), R(10, 15, 11, 29),
        // cold storage south divider (y 23..24): doors at x 14..16 and x 33..35
        R(11, 23, 14, 24), R(16, 23, 33, 24), R(35, 23, 37, 24),
        // cold storage internal divider (x 24..25): door at y 26..28
        R(24, 24, 25, 26), R(24, 28, 25, 29),
        // backroom / loading bay divider (x 37..38): alarmed door at y 12..14, staff door at y 26..28
        R(37, 2, 38, 12), R(37, 14, 38, 26), R(37, 28, 38, 29),
        // staff backroom | secured loading bay wall (y 20..21)
        R(38, 20, 49, 21),
    };

    static readonly Vector2Int[] DoorCells =
    {
        // main entrance
        new Vector2Int(10, 12), new Vector2Int(10, 13), new Vector2Int(10, 14),
        // cold storage west & east doors
        new Vector2Int(14, 23), new Vector2Int(15, 23),
        new Vector2Int(33, 23), new Vector2Int(34, 23),
        // cold storage internal door
        new Vector2Int(24, 26), new Vector2Int(24, 27),
        // staff door (cold storage -> staff backroom)
        new Vector2Int(37, 26), new Vector2Int(37, 27),
        // alarmed warehouse door (sales floor -> loading bay)
        new Vector2Int(37, 12), new Vector2Int(37, 13),
    };

    struct Prop { public string name; public Rect rect; public Color color; }
    static Prop P(string name, Rect r, Color c) => new Prop { name = name, rect = r, color = c };

    static readonly Prop[] Props =
    {
        // van parked outside
        P("Van", R(1, 16, 9, 19), new Color(0.35f, 0.38f, 0.42f)),
        // checkout counters near entrance
        P("Checkout_1", R(14.5f, 5.5f, 16f, 7.5f), new Color(0.42f, 0.34f, 0.25f)),
        P("Checkout_2", R(14.5f, 11.5f, 16f, 13.5f), new Color(0.42f, 0.34f, 0.25f)),
        P("Checkout_3", R(14.5f, 17.5f, 16f, 19.5f), new Color(0.42f, 0.34f, 0.25f)),
        // long narrow shelving rows (broken at x 25.5..28.5 for central cross-aisle)
        P("Shelf_R1_W", R(19f, 4.5f, 25.5f, 5.5f), new Color(0.28f, 0.32f, 0.34f)),
        P("Shelf_R1_E", R(28.5f, 4.5f, 35f, 5.5f), new Color(0.28f, 0.32f, 0.34f)),
        P("Shelf_R2_W", R(19f, 8.5f, 25.5f, 9.5f), new Color(0.28f, 0.32f, 0.34f)),
        // Shelf_R2_E is a FallingShelfTrap
        // Shelf_R3_W is a FallingShelfTrap
        P("Shelf_R3_E", R(28.5f, 12.5f, 35f, 13.5f), new Color(0.28f, 0.32f, 0.34f)),
        P("Shelf_R4_W", R(19f, 16.5f, 25.5f, 17.5f), new Color(0.28f, 0.32f, 0.34f)),
        P("Shelf_R4_E", R(28.5f, 16.5f, 35f, 17.5f), new Color(0.28f, 0.32f, 0.34f)),
        P("Shelf_R5_W", R(19f, 20.5f, 25.5f, 21.5f), new Color(0.28f, 0.32f, 0.34f)),
        P("Shelf_R5_E", R(28.5f, 20.5f, 35f, 21.5f), new Color(0.28f, 0.32f, 0.34f)),
        // cold storage racks
        P("Freezer_Rack_1", R(12.2f, 25.2f, 16.5f, 26.2f), new Color(0.32f, 0.42f, 0.48f)),
        P("Freezer_Rack_2", R(26.5f, 24.8f, 31.5f, 25.8f), new Color(0.32f, 0.42f, 0.48f)),
        // staff backroom desk & lockers
        P("Staff_Desk", R(42f, 26.5f, 46f, 28f), new Color(0.36f, 0.30f, 0.24f)),
        // loading bay pallets & racks
        P("Loading_Pallet_1", R(40.5f, 16.5f, 43.5f, 18.5f), new Color(0.40f, 0.31f, 0.20f)),
        P("Loading_Pallet_2", R(40.5f, 6.5f, 43.5f, 9f), new Color(0.40f, 0.31f, 0.20f)),
        P("Loading_Dock_Rollup", R(48.3f, 8f, 49f, 14f), new Color(0.24f, 0.26f, 0.28f)),
    };

    // ---------------- entry point ----------------

    [MenuItem("DeadQuiet/Build Supermarket Scene")]
    public static void Build()
    {
        foreach (string d in new[] { DataDir, TileDir, TrapDir, LootDir, PrefabDir })
            System.IO.Directory.CreateDirectory(d.TrimEnd('/'));

        if (!System.IO.File.Exists(ScenePath)) AssetDatabase.CopyAsset(ProtoPath, ScenePath);
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        CleanScene(scene);

        square = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Square.png");
        lit = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(LitMaterialGuid));

        // ---- map & building data ----
        var building = AssetDatabase.LoadAssetAtPath<BuildingData>("Assets/Data/Map/Buildings/Building_market.asset");
        if (building == null)
        {
            MapDataBuilder.EnsureMapData();
            building = AssetDatabase.LoadAssetAtPath<BuildingData>("Assets/Data/Map/Buildings/Building_market.asset");
        }
        if (building != null && building.raidSceneName != "Supermarket")
        {
            building.raidSceneName = "Supermarket";
            EditorUtility.SetDirty(building);
        }

        // ---- items ----
        RepairDataBuilder.EnsureRepairData();
        ItemData carBattery = Existing("CarBattery");
        if (carBattery != null && carBattery.slotsTaken != 4)
        {
            carBattery.slotsTaken = 4;
            EditorUtility.SetDirty(carBattery);
        }
        ItemData wire = Existing("Wire");
        ItemData fuse = Existing("Fuse");
        ItemData fuel = Existing("FuelCanister");
        ItemData bandage = Existing("Bandage");
        ItemData bottle = AssetDatabase.LoadAssetAtPath<ItemData>(ItemsDir + "Item_ThrowBottle.asset");
        ItemData lockpick = Item("Lockpick", "Отмычка", new Color(0.85f, 0.80f, 0.45f), ItemCategory.Misc, 3, false, 0f);
        ItemData cannedFood = Item("CannedFood", "Консервы", new Color(0.75f, 0.42f, 0.22f), ItemCategory.Medical, 3, true, 25f);

        // ---- traps (TrapData SOs + prefabs) ----
        TrapData sodaData = MakeTrap("TrapData_SodaPuddle", t =>
        {
            t.displayName = "Лужа газировки";
            t.noiseRadius = 8f;
            t.damage = 0f;
            t.firedMessage = "Вы наступили в липкую лужу газировки!";
            t.emitAtPlayer = true;
            t.crouchSafe = false;
            t.rearmDelay = 1.5f;
            t.idleColor = new Color(0.55f, 0.16f, 0.10f, 0.55f);
            t.firedColor = new Color(0.75f, 0.22f, 0.14f, 0.65f);
        });

        TrapData shelfData = MakeTrap("TrapData_FallingShelf", t =>
        {
            t.displayName = "Падающий стеллаж";
            t.noiseRadius = 20f;
            t.damage = 40f;
            t.zombieDamage = 150f;
            t.firedMessage = "Стеллаж рухнул с грохотом!";
            t.emitAtPlayer = false;
            t.triggerOnce = true;
            t.disarmRange = 1.6f;
            t.fallDistance = 2.2f;
            t.fallDuration = 0.22f;
            t.gunshotMinSoundRadius = 7f;
            t.gunshotTriggerDistance = 4.5f;
            t.crushZoneSize = new Vector2(6.0f, 2.4f);
            t.idleColor = new Color(0.45f, 0.36f, 0.24f, 1f);
            t.firedColor = new Color(0.28f, 0.22f, 0.16f, 0.85f);
        });

        TrapData alarmData = MakeTrap("TrapData_DoorAlarm", t =>
        {
            t.displayName = "Сигнализация склада";
            t.noiseRadius = 35f;
            t.damage = 0f;
            t.firedMessage = "Сработала сигнализация склада!";
            t.emitAtPlayer = false;
            t.crouchSafe = false;
            t.triggerOnce = true;
            t.canBeDisarmed = true;
            t.disarmItem = lockpick;
            t.consumeDisarmItem = true;
            t.disarmHoldTime = 2f;
            t.disarmRange = 1.8f;
            t.idleColor = new Color(0.9f, 0.18f, 0.15f, 0.45f);
            t.firedColor = new Color(1f, 0.1f, 0.1f, 0.8f);
            t.disarmedColor = new Color(0.25f, 0.75f, 0.35f, 0.35f);
        });

        TrapData flickerData = MakeTrap("TrapData_FlickeringLamp", t =>
        {
            t.displayName = "Мигающая лампа";
            t.noiseRadius = 0f;
            t.lampOnDuration = 3.2f;
            t.lampOffDuration = 2.6f;
            t.lampFlickerDuration = 0.65f;
            t.lampOnIntensity = 0.75f;
            t.lampOffIntensity = 0.0f;
            t.lampOuterRadius = 7.5f;
            t.lampColor = new Color(0.75f, 0.90f, 1.0f, 1f);
        });

        GameObject sodaPrefab = ZoneTrapPrefab("Trap_SodaPuddle", sodaData, new Vector2(3f, 2.4f));
        GameObject alarmPrefab = ZoneTrapPrefab("Trap_DoorAlarm", alarmData, new Vector2(1.4f, 2.2f));
        GameObject shelfPrefab = FallingShelfPrefab("Trap_FallingShelf", shelfData, new Vector2(6f, 1f));
        GameObject panelPrefab = AlarmPanelPrefab("Trap_AlarmPanel", alarmData);
        GameObject lampPrefab = FlickeringLampPrefab("Trap_FlickeringLamp", flickerData);

        var site = LoadOrCreate<RaidSiteData>(DataDir + "RaidSiteData_Supermarket.asset");
        site.building = building;
        EditorUtility.SetDirty(site);

        // ---- loot tables ----
        LootTable tBattery = Table("SM_CarBattery", carBattery);
        LootTable tCashLockpick = Table("SM_CashLockpick", lockpick, bottle);
        LootTable tStart = Table("SM_Start", bottle, bottle, bandage);
        LootTable tFreezerFood = Table("SM_FreezerFood", cannedFood, cannedFood, bandage);
        LootTable tLoadingFuel = Table("SM_LoadingFuel", fuel, fuel);
        LootTable tWires1 = Table("SM_Wires_1", wire, wire);
        LootTable tWires2 = Table("SM_Wires_2", wire, wire);
        LootTable tFuses1 = Table("SM_Fuses_1", fuse, fuse);
        LootTable tFuses2 = Table("SM_Fuses_2", fuse, wire);
        LootTable tFoodSupplies = Table("SM_FoodSupplies", cannedFood, bandage, bottle);
        LootTable tFuelLockpick = Table("SM_FuelLockpick", fuel, lockpick);

        // ---- tiles ----
        Tile tAsphalt = MakeTile("Asphalt", new Color(0.15f, 0.16f, 0.18f), false);
        Tile tSalesFloor = MakeTile("SalesFloor", new Color(0.26f, 0.28f, 0.30f), false);
        Tile tCheckoutFloor = MakeTile("CheckoutFloor", new Color(0.24f, 0.27f, 0.27f), false);
        Tile tFreezerFloor = MakeTile("FreezerFloor", new Color(0.20f, 0.27f, 0.32f), false);
        Tile tBackroomFloor = MakeTile("BackroomFloor", new Color(0.24f, 0.23f, 0.21f), false);
        Tile tLoadingFloor = MakeTile("LoadingFloor", new Color(0.20f, 0.20f, 0.21f), false);
        Tile tWall = MakeTile("Wall", new Color(0.32f, 0.35f, 0.39f), true);
        Tile tWindow = MakeTile("Window", new Color(0.45f, 0.62f, 0.72f), true);
        Tile tDoor = MakeTile("Door", new Color(0.50f, 0.36f, 0.20f), false);
        AssetDatabase.SaveAssets();

        // ---- scene ----
        levelRoot = new GameObject("SM_Level").transform;
        BuildTilemaps(tAsphalt, tSalesFloor, tCheckoutFloor, tFreezerFloor, tBackroomFloor, tLoadingFloor, tWall, tWindow, tDoor);
        BuildProps();
        BuildLights();

        // ---- traps ----
        Transform trapRoot = Child(levelRoot, "SM_Traps");
        PlaceZoneTrap(trapRoot, sodaPrefab, "SodaPuddle_Aisle1", new Vector2(21.5f, 7.0f), 0f, new Vector2(3.0f, 2.2f));
        PlaceZoneTrap(trapRoot, sodaPrefab, "SodaPuddle_Aisle4", new Vector2(32.0f, 19.0f), 0f, new Vector2(3.0f, 2.2f));
        PlaceZoneTrap(trapRoot, sodaPrefab, "SodaPuddle_Entry", new Vector2(17.5f, 10.5f), 0f, new Vector2(2.2f, 2.4f));

        PlaceFallingShelf(trapRoot, shelfPrefab, "FallingShelf_Aisle2_West", new Vector2(22.25f, 13.0f), new Vector2(6.0f, 1.0f), Vector2.down);
        PlaceFallingShelf(trapRoot, shelfPrefab, "FallingShelf_Aisle1_East", new Vector2(31.75f, 9.0f), new Vector2(6.0f, 1.0f), Vector2.down);

        Trap doorAlarm = PlaceZoneTrap(trapRoot, alarmPrefab, "DoorAlarm_Warehouse", new Vector2(37.5f, 13.0f), 0f, new Vector2(1.6f, 2.2f));
        PlaceAlarmPanel(trapRoot, panelPrefab, "AlarmPanel_Backroom", new Vector2(42.0f, 21.6f), doorAlarm);

        PlaceFlickeringLamp(trapRoot, lampPrefab, "FlickerLamp_Aisle2", new Vector2(22.0f, 11.0f), 0.0f);
        PlaceFlickeringLamp(trapRoot, lampPrefab, "FlickerLamp_Aisle3", new Vector2(31.5f, 15.0f), 2.2f);
        PlaceFlickeringLamp(trapRoot, lampPrefab, "FlickerLamp_Aisle4", new Vector2(22.0f, 19.0f), 4.1f);

        // ---- loot ----
        Transform lootRoot = Child(levelRoot, "SM_Loot");
        Container(lootRoot, "Crate_CarBattery", new Vector2(47.2f, 14.5f), new Vector2(1.4f, 1.0f), tBattery, new Color(0.22f, 0.45f, 0.78f));
        Container(lootRoot, "Cash_Register_Lockpick", new Vector2(15.2f, 20.1f), new Vector2(1.0f, 0.7f), tCashLockpick, Cabinet);
        Container(lootRoot, "Crate_Start", new Vector2(3.0f, 12.0f), new Vector2(1.0f, 1.0f), tStart, Crate);
        Container(lootRoot, "Freezer_Food_Crate", new Vector2(19.0f, 27.8f), new Vector2(1.2f, 0.9f), tFreezerFood, Cabinet);
        Container(lootRoot, "LoadingBay_Fuel_Crate", new Vector2(46.5f, 3.5f), new Vector2(1.4f, 1.0f), tLoadingFuel, Crate);

        // 2 variant positions for each small loot group
        Variants(lootRoot, "Variants_Wires_1", tWires1, Crate, new Vector2(20.5f, 3.1f), new Vector2(34.0f, 22.3f));
        Variants(lootRoot, "Variants_Wires_2", tWires2, Cabinet, new Vector2(39.5f, 27.8f), new Vector2(47.5f, 25.0f));
        Variants(lootRoot, "Variants_Fuses_1", tFuses1, Cabinet, new Vector2(12.2f, 3.5f), new Vector2(12.2f, 21.5f));
        Variants(lootRoot, "Variants_Fuses_2", tFuses2, Crate, new Vector2(31.0f, 28.0f), new Vector2(47.0f, 22.2f));
        Variants(lootRoot, "Variants_Food_Supplies", tFoodSupplies, Crate, new Vector2(25.0f, 19.0f), new Vector2(33.5f, 3.1f));
        Variants(lootRoot, "Variants_Fuel_Lockpick", tFuelLockpick, Cabinet, new Vector2(40.0f, 3.6f), new Vector2(27.0f, 27.8f));

        // ---- zombies: 1 checkout + 4 sleeping in aisles/rooms + 2 patrols ----
        Transform zRoot = Child(levelRoot, "SM_Zombies");
        var zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie.prefab");
        Zombie(zRoot, zombiePrefab, "Zombie_Checkout", new Vector2(13.2f, 12.5f), new Vector2(-1f, 0f), null);
        Zombie(zRoot, zombiePrefab, "Zombie_Sleep_Aisle1", new Vector2(22.5f, 3.2f), new Vector2(1f, 0f), null);
        Zombie(zRoot, zombiePrefab, "Zombie_Sleep_Aisle4", new Vector2(22.5f, 19.0f), new Vector2(-1f, 0f), null);
        Zombie(zRoot, zombiePrefab, "Zombie_Sleep_Freezer", new Vector2(29.5f, 26.5f), new Vector2(-1f, 0f), null);
        Zombie(zRoot, zombiePrefab, "Zombie_Sleep_LoadingBay", new Vector2(45.5f, 7.5f), new Vector2(-1f, 0f), null);

        // Patrol 1: walks along Aisle 2 (under FallingShelf_Aisle2_West!) and Aisle 3
        Transform wpRoot1 = Child(levelRoot, "SM_PatrolRoute_1");
        var route1 = new List<Transform>();
        foreach (var p in new[] { new Vector2(19.5f, 11.0f), new Vector2(26.8f, 11.0f), new Vector2(26.8f, 15.0f), new Vector2(17.5f, 15.0f) })
            route1.Add(Child(wpRoot1, "WP_" + route1.Count, p));
        Zombie(zRoot, zombiePrefab, "Zombie_Patrol_1", new Vector2(19.5f, 11.0f), new Vector2(1f, 0f), route1);

        // Patrol 2: walks along Aisle 1 East (under FallingShelf_Aisle1_East!) and East cross-aisle
        Transform wpRoot2 = Child(levelRoot, "SM_PatrolRoute_2");
        var route2 = new List<Transform>();
        foreach (var p in new[] { new Vector2(28.5f, 7.0f), new Vector2(36.0f, 7.0f), new Vector2(36.0f, 15.0f), new Vector2(27.2f, 15.0f) })
            route2.Add(Child(wpRoot2, "WP_" + route2.Count, p));
        Zombie(zRoot, zombiePrefab, "Zombie_Patrol_2", new Vector2(28.5f, 7.0f), new Vector2(1f, 0f), route2);

        // ---- van door, site controller, player, pathfinding ----
        BuildVanDoor(site);
        SetupPlayerAndCamera(new Vector2(5.0f, 13.6f));
        SetupPathfinding();

        AddToBuildSettings();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Supermarket scene built: " + ScenePath);
    }

    // ---------------- scene cleanup ----------------

    static void CleanScene(Scene scene)
    {
        var drop = new HashSet<string> { "ExtractionZone", "Walls", "LootContainers", "Environment", "SoundDummies", "Zombies", "Waypoints_Patrol", "Floor" };
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            string n = root.name;
            bool remove = drop.Contains(n) || n.StartsWith("SM_") || n.StartsWith("GS_") || n.StartsWith("Wall") || n.StartsWith("Box_") || n.StartsWith("Crate") || n.StartsWith("Cabinet")
                          || root.layer == ObstacleLayer;
            if (remove) Object.DestroyImmediate(root);
        }
    }

    // ---------------- tilemaps ----------------

    static void BuildTilemaps(Tile asphalt, Tile sales, Tile checkout, Tile freezer, Tile backroom, Tile loading, Tile wall, Tile window, Tile door)
    {
        var gridGo = new GameObject("SM_Grid");
        gridGo.transform.SetParent(levelRoot, false);
        gridGo.AddComponent<Grid>().cellSize = Vector3.one;

        floorMap = NewTilemap(gridGo.transform, "Floor", 0);
        doorMap = NewTilemap(gridGo.transform, "Doors", 1);
        wallMap = NewTilemap(gridGo.transform, "Walls", 3);

        Fill(floorMap, asphalt, R(0, 0, 51, 31));
        Fill(floorMap, checkout, R(11, 2, 17, 23));
        Fill(floorMap, sales, R(17, 2, 37, 23));
        Fill(floorMap, freezer, R(11, 24, 37, 29));
        Fill(floorMap, backroom, R(38, 21, 49, 29));
        Fill(floorMap, loading, R(38, 2, 49, 20));

        foreach (var c in DoorCells) doorMap.SetTile(new Vector3Int(c.x, c.y, 0), door);

        wallMap.gameObject.layer = ObstacleLayer;
        var rb = wallMap.gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Static;
        var composite = wallMap.gameObject.AddComponent<CompositeCollider2D>();
        composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        var tc = wallMap.gameObject.AddComponent<TilemapCollider2D>();
        tc.compositeOperation = Collider2D.CompositeOperation.Merge;

        foreach (Rect r in WallRects) Fill(wallMap, wall, r);
        for (int y = 5; y <= 9; y++) wallMap.SetTile(new Vector3Int(10, y, 0), window);
        for (int y = 17; y <= 21; y++) wallMap.SetTile(new Vector3Int(10, y, 0), window);
        for (int x = 43; x <= 45; x++) wallMap.SetTile(new Vector3Int(x, 20, 0), window);

        Transform shadowRoot = Child(levelRoot, "SM_WallShadows");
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
        ConfigureShadowBox(sc, r.size);
    }

    static void ConfigureShadowBox(ShadowCaster2D sc, Vector2 size)
    {
        var so = new SerializedObject(sc);
        var path = so.FindProperty("m_ShapePath");
        if (path == null) return;
        Vector2 h = size * 0.5f;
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

    // ---------------- props ----------------

    static void BuildProps()
    {
        Transform root = Child(levelRoot, "SM_Props");
        Transform shadowRoot = Child(levelRoot, "SM_PropShadows");
        foreach (Prop p in Props)
        {
            Box(root, p.name, p.rect.center, p.rect.size, p.color, 4, true);
            AddShadow(shadowRoot, p.rect);
        }

        Box(root, "VanDoor_Marker", new Vector2(5f, 15.75f), new Vector2(2f, 0.5f), new Color(0.35f, 0.55f, 0.65f), 5, false);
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

    // ---------------- static lights ----------------

    static void BuildLights()
    {
        Transform root = Child(levelRoot, "SM_Lamps");
        Lamp(root, "Lamp_Van", new Vector2(5f, 14.5f), new Color(0.55f, 0.75f, 1f), 0.5f, 6.5f);
        Lamp(root, "Lamp_Checkout", new Vector2(13f, 13.5f), new Color(0.90f, 0.95f, 0.80f), 0.32f, 7.5f);
        Lamp(root, "Lamp_Freezer_W", new Vector2(18f, 26.5f), new Color(0.55f, 0.80f, 1f), 0.35f, 7f);
        Lamp(root, "Lamp_Freezer_E", new Vector2(31f, 26.5f), new Color(0.55f, 0.80f, 1f), 0.32f, 7f);
        Lamp(root, "Lamp_Backroom", new Vector2(43f, 25f), new Color(1f, 0.82f, 0.52f), 0.35f, 7.5f);
        Lamp(root, "Lamp_LoadingBay", new Vector2(44f, 12f), new Color(1f, 0.75f, 0.45f), 0.30f, 8.5f);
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
        if (t == null)
        {
            t = ScriptableObject.CreateInstance<TrapData>();
            AssetDatabase.CreateAsset(t, path);
        }
        setup(t);
        EditorUtility.SetDirty(t);
        return t;
    }

    static GameObject ZoneTrapPrefab(string name, TrapData data, Vector2 size)
    {
        string path = PrefabDir + name + ".prefab";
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

    static GameObject FallingShelfPrefab(string name, TrapData data, Vector2 size)
    {
        string path = PrefabDir + name + ".prefab";
        var go = new GameObject(name);
        go.layer = ObstacleLayer;
        var bc = go.AddComponent<BoxCollider2D>();
        bc.size = size;
        var sc = go.AddComponent<ShadowCaster2D>();
        ConfigureShadowBox(sc, size);

        var shelf = go.AddComponent<FallingShelfTrap>();
        shelf.data = data;
        shelf.shelfSize = size;
        shelf.fallDirection = Vector2.down;

        var vis = new GameObject("Visual");
        vis.transform.SetParent(go.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.sortingOrder = 4;
        sr.color = data.idleColor;
        if (lit != null) sr.sharedMaterial = lit;
        shelf.visual = vis.transform;

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject AlarmPanelPrefab(string name, TrapData data)
    {
        string path = PrefabDir + name + ".prefab";
        var go = new GameObject(name);
        Vector2 ss = square != null ? (Vector2)square.bounds.size : Vector2.one;

        var body = new GameObject("Body");
        body.transform.SetParent(go.transform, false);
        body.transform.localScale = new Vector3(0.9f / ss.x, 0.55f / ss.y, 1f);
        var sr = body.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.color = new Color(0.28f, 0.30f, 0.32f, 1f);
        sr.sortingOrder = 5;
        if (lit != null) sr.sharedMaterial = lit;

        var led = new GameObject("LED");
        led.transform.SetParent(go.transform, false);
        led.transform.localPosition = new Vector3(0.25f, 0f, 0f);
        led.transform.localScale = new Vector3(0.22f / ss.x, 0.22f / ss.y, 1f);
        var ledSr = led.AddComponent<SpriteRenderer>();
        ledSr.sprite = square;
        ledSr.color = data.firedColor;
        ledSr.sortingOrder = 6;

        var panel = go.AddComponent<AlarmPanel>();
        panel.data = data;
        panel.indicatorRenderer = ledSr;

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject FlickeringLampPrefab(string name, TrapData data)
    {
        string path = PrefabDir + name + ".prefab";
        var go = new GameObject(name);
        var l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = data.lampColor;
        l.intensity = data.lampOnIntensity;
        l.pointLightOuterRadius = data.lampOuterRadius;
        l.shadowsEnabled = true;
        l.shadowIntensity = 0.85f;

        var flk = go.AddComponent<FlickeringLamp>();
        flk.data = data;

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    static Trap PlaceZoneTrap(Transform parent, GameObject prefab, string name, Vector2 pos, float angle, Vector2 size)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        var trap = go.GetComponent<Trap>();
        var so = new SerializedObject(trap);
        so.FindProperty("size").vector2Value = size;
        so.ApplyModifiedPropertiesWithoutUndo();
        return trap;
    }

    static void PlaceFallingShelf(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 size, Vector2 fallDir)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var shelf = go.GetComponent<FallingShelfTrap>();
        var so = new SerializedObject(shelf);
        so.FindProperty("shelfSize").vector2Value = size;
        so.FindProperty("fallDirection").vector2Value = fallDir;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void PlaceAlarmPanel(Transform parent, GameObject prefab, string name, Vector2 pos, Trap alarm)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var panel = go.GetComponent<AlarmPanel>();
        var so = new SerializedObject(panel);
        so.FindProperty("targetAlarm").objectReferenceValue = alarm;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void PlaceFlickeringLamp(Transform parent, GameObject prefab, string name, Vector2 pos, float phase)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var flk = go.GetComponent<FlickeringLamp>();
        var so = new SerializedObject(flk);
        so.FindProperty("phaseOffset").floatValue = phase;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------- loot ----------------

    static readonly Color Crate = new Color(0.45f, 0.32f, 0.18f);
    static readonly Color Cabinet = new Color(0.30f, 0.38f, 0.45f);

    static LootTable Table(string name, params ItemData[] items)
    {
        string path = LootDir + "Loot_" + name + ".asset";
        var t = AssetDatabase.LoadAssetAtPath<LootTable>(path);
        if (t == null)
        {
            t = ScriptableObject.CreateInstance<LootTable>();
            AssetDatabase.CreateAsset(t, path);
        }
        t.interactRange = 1.5f;
        t.searchTime = 1.5f;
        t.searchNoiseRadius = 3f;
        t.noiseInterval = 0.75f;
        t.items.Clear();
        foreach (var i in items) if (i != null) t.items.Add(i);
        EditorUtility.SetDirty(t);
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

    // ---------------- van door, player, pathfinding ----------------

    static void BuildVanDoor(RaidSiteData site)
    {
        var door = new GameObject("SM_VanDoor");
        door.transform.SetParent(levelRoot, false);
        door.transform.position = new Vector2(5f, 15.2f);
        door.AddComponent<RaidExitZone>().site = site;

        var ctrl = new GameObject("SM_SiteController");
        ctrl.transform.SetParent(levelRoot, false);
        ctrl.AddComponent<RaidSiteController>().site = site;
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
        so.FindProperty("gridCenter").vector2Value = new Vector2(25.5f, 15.5f);
        so.FindProperty("gridSize").vector2Value = new Vector2(56f, 36f);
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

    static ItemData Item(string file, string display, Color color, ItemCategory cat, int maxStack, bool consumable, float heal)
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
        item.isConsumable = consumable;
        item.healAmount = heal;
        item.useTime = 2f;
        AssetDatabase.CreateAsset(item, ItemsDir + "Item_" + file + ".asset");
        return item;
    }
}
