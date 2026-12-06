using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Builds Assets/Scenes/AutoService.unity (GDD 5.3 building 4: City Auto Service) by hand-placed data:
// Main workshop with hydraulic car lifts, car wash, locked oil storage, office, and inspection pit under cars.
// Traps: oil puddles (8m + slip), falling car lifts (lever -> 20m + crush), explosive fuel canisters (fire zone DoT).
// Enemies: patrolling mechanics between lifts, 3 sleeping zombies (office + oil storage), 1 Large Zombie in pit (EnemyData).
// Key part: Turbocharger & Engine Parts (2x2) inside locked oil storage (Key in office or Lockpick).
// Menu: DeadQuiet > Build AutoService Scene
public static class AutoServiceBuilder
{
    const string ScenePath = "Assets/Scenes/AutoService.unity";
    const string ProtoPath = "Assets/Scenes/Prototype.unity";
    const string DataDir = "Assets/Data/AutoService/";
    const string TileDir = "Assets/Data/AutoService/Tiles/";
    const string TrapDir = "Assets/Data/AutoService/Traps/";
    const string LootDir = "Assets/Data/AutoService/Loot/";
    const string PrefabDir = "Assets/Prefabs/Traps/";
    const string ItemsDir = "Assets/Data/Items/";
    const string LitMaterialGuid = "8302a079eb1a6da4d8aeb352f26b971d";
    const int ObstacleLayer = 6;

    static Sprite square;
    static Sprite circle;
    static Material lit;
    static Transform levelRoot;
    static Tilemap floorMap, doorMap, wallMap;

    // ---------------- layout (meters; 1 cell = 1 m) ----------------

    static Rect R(float x0, float y0, float x1, float y1) => new Rect(x0, y0, x1 - x0, y1 - y0);

    static readonly Rect[] WallRects =
    {
        // outer lot fence
        R(-1, -1, 54, 0), R(-1, 33, 54, 34), R(-1, 0, 0, 33), R(53, 0, 54, 33),
        // building outer walls: south, north, east
        R(10, 1, 52, 2), R(10, 31, 52, 32), R(51, 2, 52, 31),
        // west wall: main garage entrance (y 12..15) and car wash entrance (y 25..28)
        R(10, 2, 11, 12), R(10, 15, 11, 25), R(10, 28, 11, 31),
        // car wash | main workshop divider (y 22..23), door at x 19..21
        R(11, 22, 19, 23), R(21, 22, 30, 23),
        // car wash | office divider (x 30..31), door at y 26..28
        R(30, 20, 31, 26), R(30, 28, 31, 31),
        // office south wall (y 20..21): workshop door at x 34..36, locked oil storage back door at x 44..46
        R(31, 20, 34, 21), R(36, 20, 44, 21), R(46, 20, 51, 21),
        // main workshop | locked oil storage divider (x 38..39): locked main door at y 10..12
        R(38, 2, 39, 10), R(38, 12, 39, 20),
    };

    static readonly Vector2Int[] DoorCells =
    {
        // main garage entrance
        new Vector2Int(10, 12), new Vector2Int(10, 13), new Vector2Int(10, 14),
        // car wash entrance
        new Vector2Int(10, 25), new Vector2Int(10, 26), new Vector2Int(10, 27),
        // car wash -> workshop
        new Vector2Int(19, 22), new Vector2Int(20, 22),
        // car wash -> office
        new Vector2Int(30, 26), new Vector2Int(30, 27),
        // workshop -> office
        new Vector2Int(34, 20), new Vector2Int(35, 20),
        // locked door 1 (workshop -> oil storage)
        new Vector2Int(38, 10), new Vector2Int(38, 11),
        // locked door 2 (office -> oil storage)
        new Vector2Int(44, 20), new Vector2Int(45, 20),
    };

    struct Prop { public string name; public Rect rect; public Color color; }
    static Prop P(string name, Rect r, Color c) => new Prop { name = name, rect = r, color = c };

    static readonly Prop[] Props =
    {
        // van parked outside
        P("Van", R(1, 16, 9, 19), new Color(0.35f, 0.38f, 0.42f)),
        // cars parked over the inspection pit wall (forming narrow sneak tunnel underneath at y 2.5..6.8)
        P("Pit_Car_West", R(15.5f, 7.2f, 22.0f, 8.6f), new Color(0.28f, 0.34f, 0.44f)),
        P("Pit_Car_East", R(25.0f, 7.2f, 31.5f, 8.6f), new Color(0.42f, 0.28f, 0.24f)),
        P("Pit_Divider_Beam", R(22.0f, 7.5f, 25.0f, 8.2f), new Color(0.30f, 0.30f, 0.32f)),
        // pit internal supports (narrow serpentine passage)
        P("Pit_Pillar_1", R(18.5f, 2.0f, 19.6f, 3.6f), new Color(0.26f, 0.26f, 0.28f)),
        P("Pit_Pillar_2", R(27.4f, 5.4f, 28.5f, 7.0f), new Color(0.26f, 0.26f, 0.28f)),
        // workshop central workbench / tool island (cover between lifts)
        P("Workshop_ToolIsland", R(23.6f, 10.6f, 26.2f, 12.0f), new Color(0.46f, 0.30f, 0.18f)),
        P("Workshop_TireRack", R(11.4f, 16.5f, 12.6f, 19.5f), new Color(0.20f, 0.20f, 0.22f)),
        // car wash spray arches & pump unit
        P("CarWash_Arch_1", R(15.5f, 29.0f, 16.5f, 31.0f), new Color(0.28f, 0.45f, 0.56f)),
        P("CarWash_Arch_2", R(22.5f, 23.0f, 23.5f, 24.8f), new Color(0.28f, 0.45f, 0.56f)),
        P("CarWash_Pump", R(28.2f, 23.2f, 29.8f, 25.0f), new Color(0.34f, 0.38f, 0.42f)),
        // office furniture
        P("Office_Desk", R(39.0f, 27.5f, 44.0f, 28.8f), new Color(0.44f, 0.34f, 0.22f)),
        P("Office_Cabinet_Row", R(48.5f, 24.0f, 50.8f, 28.5f), new Color(0.32f, 0.35f, 0.38f)),
        P("Office_Table", R(33.0f, 24.0f, 35.8f, 25.5f), new Color(0.40f, 0.32f, 0.24f)),
        // oil storage barrel racks
        P("OilStorage_Rack_1", R(42.5f, 13.0f, 44.0f, 17.5f), new Color(0.24f, 0.28f, 0.26f)),
        P("OilStorage_Rack_2", R(42.5f, 4.5f, 44.0f, 8.8f), new Color(0.24f, 0.28f, 0.26f)),
        P("OilStorage_Barrels", R(48.8f, 15.0f, 50.6f, 18.8f), new Color(0.38f, 0.26f, 0.14f)),
    };

    // ---------------- entry point ----------------

    [MenuItem("DeadQuiet/Build AutoService Scene")]
    public static void Build()
    {
        foreach (string d in new[] { DataDir, TileDir, TrapDir, LootDir, PrefabDir })
            System.IO.Directory.CreateDirectory(d.TrimEnd('/'));

        if (!System.IO.File.Exists(ScenePath)) AssetDatabase.CopyAsset(ProtoPath, ScenePath);
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        CleanScene(scene);

        square = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Square.png");
        circle = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Circle.png");
        lit = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(LitMaterialGuid));

        // ---- map & building data ----
        var building = AssetDatabase.LoadAssetAtPath<BuildingData>("Assets/Data/Map/Buildings/Building_autoservice.asset");
        if (building == null)
        {
            MapDataBuilder.EnsureMapData();
            building = AssetDatabase.LoadAssetAtPath<BuildingData>("Assets/Data/Map/Buildings/Building_autoservice.asset");
        }
        if (building != null && building.raidSceneName != "AutoService")
        {
            building.raidSceneName = "AutoService";
            EditorUtility.SetDirty(building);
        }

        // ---- items ----
        RepairDataBuilder.EnsureRepairData();
        ItemData turbo = Existing("Turbocharger");
        if (turbo != null)
        {
            turbo.displayName = "Турбокомпрессор и детали двигателя";
            turbo.slotsTaken = 4;
            turbo.category = ItemCategory.KeyPart;
            EditorUtility.SetDirty(turbo);
        }
        ItemData sparkPlug = Existing("SparkPlug");
        ItemData oil = Existing("Oil");
        ItemData filter = Existing("Filter");
        ItemData fuel = Existing("FuelCanister");
        ItemData repairKit = Existing("RepairKit");
        ItemData cutters = Existing("WireCutters");
        ItemData lockpick = Existing("Lockpick") ?? Item("Lockpick", "Отмычка", new Color(0.85f, 0.80f, 0.45f), ItemCategory.Misc, 3, false, 0f);
        ItemData bandage = Existing("Bandage");
        ItemData bottle = AssetDatabase.LoadAssetAtPath<ItemData>(ItemsDir + "Item_ThrowBottle.asset");
        ItemData oilKey = Item("OilStorageKey", "Ключ от склада масла", new Color(0.95f, 0.78f, 0.22f), ItemCategory.Misc, 1, false, 0f);

        // ---- enemy data (Large Zombie) ----
        EnemyData largeZombieData = MakeLargeZombieData();

        // ---- traps (TrapData SOs + prefabs) ----
        TrapData oilPuddleData = MakeTrap("TrapData_OilPuddle", t =>
        {
            t.displayName = "Масляное пятно";
            t.noiseRadius = 8f;
            t.damage = 0f;
            t.firedMessage = "Вы поскользнулись на масляном пятне!";
            t.emitAtPlayer = true;
            t.crouchSafe = false;
            t.rearmDelay = 1.5f;
            t.slipSpeed = 5.5f;
            t.slipDuration = 0.35f;
            t.idleColor = new Color(0.08f, 0.08f, 0.10f, 0.78f);
            t.firedColor = new Color(0.16f, 0.14f, 0.10f, 0.85f);
        });

        TrapData carLiftData = MakeTrap("TrapData_CarLift", t =>
        {
            t.displayName = "Машина на подъёмнике";
            t.noiseRadius = 20f;
            t.damage = 55f;
            t.zombieDamage = 250f;
            t.firedMessage = "Машина рухнула с подъёмника!";
            t.emitAtPlayer = false;
            t.triggerOnce = true;
            t.disarmRange = 1.8f;
            t.fallDuration = 0.24f;
            t.crushZoneSize = new Vector2(4.6f, 2.4f);
            t.leverZombieTriggerRadius = 0.75f;
            t.idleColor = new Color(0.32f, 0.52f, 0.68f, 0.88f);
            t.firedColor = new Color(0.22f, 0.24f, 0.28f, 1f);
            t.disarmedColor = new Color(0.35f, 0.35f, 0.35f, 1f);
        });

        TrapData canisterData = MakeTrap("TrapData_FuelCanister", t =>
        {
            t.displayName = "Канистра с горючим";
            t.noiseRadius = 20f;
            t.firedMessage = "Канистра с горючим взорвалась!";
            t.explosionRadius = 3.0f;
            t.explosionDamagePlayer = 35f;
            t.explosionDamageZombie = 120f;
            t.fireDuration = 7.0f;
            t.fireRadius = 2.6f;
            t.fireTickInterval = 0.5f;
            t.fireDamagePerTickPlayer = 8f;
            t.fireDamagePerTickZombie = 20f;
            t.fireColor = new Color(1f, 0.42f, 0.08f, 0.65f);
            t.idleColor = new Color(0.85f, 0.18f, 0.12f, 1f);
        });

        TrapData lockedDoorData = MakeTrap("TrapData_OilStorageLock", t =>
        {
            t.displayName = "Дверь склада масла";
            t.noiseRadius = 0f;
            t.keyItem = oilKey;
            t.keyUnlockTime = 0.5f;
            t.consumeKey = false;
            t.disarmItem = lockpick;
            t.consumeDisarmItem = true;
            t.disarmHoldTime = 2.0f;
            t.disarmRange = 1.7f;
            t.idleColor = new Color(0.65f, 0.26f, 0.16f, 1f);
            t.disarmedColor = new Color(0.30f, 0.45f, 0.28f, 0.25f);
        });

        GameObject oilPuddlePrefab = ZoneTrapPrefab("Trap_OilPuddle", oilPuddleData, new Vector2(2.8f, 2.2f));
        GameObject carLiftPrefab = CarLiftPrefab("Trap_CarLift", carLiftData, new Vector2(4.4f, 2.0f));
        GameObject canisterPrefab = CanisterPrefab("Trap_FuelCanister", canisterData);
        GameObject lockedDoorPrefab = LockedDoorPrefab("Trap_LockedDoor", lockedDoorData, new Vector2(1.0f, 2.0f));

        // ---- site data & tutorial hint ----
        var site = LoadOrCreate<RaidSiteData>(DataDir + "RaidSiteData_AutoService.asset");
        site.building = building;
        EditorUtility.SetDirty(site);

        var hintData = LoadOrCreate<TutorialHintData>(DataDir + "TutorialHints_AutoService.asset");
        hintData.hints.Clear();
        hintData.hints.Add(new TutorialHintData.Hint
        {
            id = "as_car_lift",
            text = "Толкни рычаг подъёмника, чтобы обрушить машину на врагов",
            seconds = 6f
        });
        EditorUtility.SetDirty(hintData);

        // ---- loot tables ----
        LootTable tTurbo = Table("AS_Turbocharger", turbo);
        LootTable tOfficeKey = Table("AS_OfficeKey", oilKey, bandage);
        LootTable tStart = Table("AS_Start", bottle, bottle, bandage);
        LootTable tPlugs1 = Table("AS_SparkPlugs_1", sparkPlug, sparkPlug);
        LootTable tPlugs2 = Table("AS_SparkPlugs_2", sparkPlug, sparkPlug);
        LootTable tOil = Table("AS_MotorOil", oil, oil);
        LootTable tFilter = Table("AS_AirFilter", filter, sparkPlug);
        LootTable tFuel = Table("AS_FuelCanisters", fuel, fuel);
        LootTable tTools = Table("AS_Tools", repairKit, cutters, lockpick);

        // ---- tiles ----
        Tile tAsphalt = MakeTile("Asphalt", new Color(0.14f, 0.15f, 0.17f), false);
        Tile tWorkshopFloor = MakeTile("WorkshopFloor", new Color(0.24f, 0.25f, 0.26f), false);
        Tile tCarWashFloor = MakeTile("CarWashFloor", new Color(0.18f, 0.27f, 0.32f), false);
        Tile tOfficeFloor = MakeTile("OfficeFloor", new Color(0.28f, 0.25f, 0.20f), false);
        Tile tOilStorageFloor = MakeTile("OilStorageFloor", new Color(0.19f, 0.19f, 0.17f), false);
        Tile tPitFloor = MakeTile("PitFloor", new Color(0.12f, 0.13f, 0.15f), false);
        Tile tPitBorder = MakeTile("PitBorder", new Color(0.36f, 0.30f, 0.12f), false);
        Tile tWall = MakeTile("Wall", new Color(0.32f, 0.34f, 0.37f), true);
        Tile tWindow = MakeTile("Window", new Color(0.42f, 0.58f, 0.68f), true);
        Tile tDoor = MakeTile("Door", new Color(0.48f, 0.35f, 0.20f), false);
        AssetDatabase.SaveAssets();

        // ---- scene ----
        levelRoot = new GameObject("AS_Level").transform;
        BuildTilemaps(tAsphalt, tWorkshopFloor, tCarWashFloor, tOfficeFloor, tOilStorageFloor, tPitFloor, tPitBorder, tWall, tWindow, tDoor);
        BuildProps();
        BuildLights();

        // ---- traps ----
        Transform trapRoot = Child(levelRoot, "AS_Traps");
        PlaceZoneTrap(trapRoot, oilPuddlePrefab, "OilPuddle_Workshop_W", new Vector2(15.0f, 13.0f), 0f, new Vector2(2.6f, 2.0f));
        PlaceZoneTrap(trapRoot, oilPuddlePrefab, "OilPuddle_Workshop_E", new Vector2(33.5f, 12.8f), 0f, new Vector2(2.6f, 2.0f));
        PlaceZoneTrap(trapRoot, oilPuddlePrefab, "OilPuddle_CarWash", new Vector2(17.5f, 26.5f), 0f, new Vector2(3.0f, 2.2f));

        // 2 falling car lifts (patrols pass directly underneath!)
        PlaceCarLift(trapRoot, carLiftPrefab, "CarLift_West", new Vector2(19.0f, 15.5f), new Vector2(-3.8f, 2.1f));
        PlaceCarLift(trapRoot, carLiftPrefab, "CarLift_East", new Vector2(31.0f, 15.5f), new Vector2(3.8f, 2.1f));

        // 3 explosive fuel canisters
        PlaceCanister(trapRoot, canisterPrefab, "FuelCanister_Workshop_Mid", new Vector2(25.0f, 14.5f));
        PlaceCanister(trapRoot, canisterPrefab, "FuelCanister_PitExit", new Vector2(34.5f, 6.2f));
        PlaceCanister(trapRoot, canisterPrefab, "FuelCanister_CarWash", new Vector2(25.5f, 25.5f));

        // 2 locked doors into Oil Storage (main from workshop + back door from office)
        PlaceLockedDoor(trapRoot, lockedDoorPrefab, "LockedDoor_OilStorage_Main", new Vector2(38.5f, 11.0f), new Vector2(1.0f, 2.0f));
        PlaceLockedDoor(trapRoot, lockedDoorPrefab, "LockedDoor_OilStorage_Office", new Vector2(45.0f, 20.5f), new Vector2(2.0f, 1.0f));

        // ---- tutorial hint zone (near first car lift lever) ----
        var hintGo = new GameObject("AS_TutorialHint_CarLift");
        hintGo.transform.SetParent(levelRoot, false);
        hintGo.transform.position = new Vector2(15.2f, 16.5f);
        var hz = hintGo.AddComponent<TutorialHintZone>();
        hz.data = hintData;
        hz.hintId = "as_car_lift";
        hz.radius = 4.2f;

        // ---- loot ----
        Transform lootRoot = Child(levelRoot, "AS_Loot");
        Container(lootRoot, "Crate_Turbocharger", new Vector2(48.5f, 5.0f), new Vector2(1.5f, 1.1f), tTurbo, new Color(0.85f, 0.45f, 0.16f));
        Container(lootRoot, "Office_Desk_Key", new Vector2(41.5f, 29.6f), new Vector2(1.2f, 0.8f), tOfficeKey, new Color(0.82f, 0.68f, 0.22f));
        Container(lootRoot, "Crate_Start", new Vector2(3.0f, 12.0f), new Vector2(1.0f, 1.0f), tStart, Crate);

        // 2 variant positions for each small loot group
        Variants(lootRoot, "Variants_SparkPlugs_1", tPlugs1, Crate, new Vector2(12.5f, 20.5f), new Vector2(12.5f, 29.8f));
        Variants(lootRoot, "Variants_SparkPlugs_2", tPlugs2, Cabinet, new Vector2(23.5f, 3.0f), new Vector2(40.5f, 18.2f));
        Variants(lootRoot, "Variants_MotorOil", tOil, Crate, new Vector2(49.5f, 12.0f), new Vector2(12.5f, 4.0f));
        Variants(lootRoot, "Variants_AirFilter", tFilter, Cabinet, new Vector2(27.5f, 29.8f), new Vector2(33.0f, 29.5f));
        Variants(lootRoot, "Variants_FuelCanisters", tFuel, Crate, new Vector2(22.0f, 29.8f), new Vector2(41.0f, 3.5f));
        Variants(lootRoot, "Variants_Tools", tTools, Cabinet, new Vector2(25.0f, 20.8f), new Vector2(49.5f, 22.5f));

        // ---- zombies: 3 patrolling mechanics + 3 sleeping (office & oil storage) + 1 Large Zombie in pit ----
        Transform zRoot = Child(levelRoot, "AS_Zombies");
        var zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie.prefab");

        // Sleeping zombies in Office & Oil Storage
        Zombie(zRoot, zombiePrefab, "Zombie_Sleep_Office_1", new Vector2(38.0f, 29.0f), new Vector2(0f, -1f), null, null);
        Zombie(zRoot, zombiePrefab, "Zombie_Sleep_Office_2", new Vector2(46.8f, 26.2f), new Vector2(-1f, 0f), null, null);
        Zombie(zRoot, zombiePrefab, "Zombie_Sleep_OilStorage", new Vector2(46.2f, 15.5f), new Vector2(-1f, 0f), null, null);

        // Mechanic Patrol 1: walks under CarLift_West!
        Transform wpRoot1 = Child(levelRoot, "AS_PatrolRoute_Mechanic1");
        var route1 = new List<Transform>();
        foreach (var p in new[] { new Vector2(16.0f, 15.5f), new Vector2(22.5f, 15.5f), new Vector2(22.5f, 19.5f), new Vector2(16.0f, 19.5f) })
            route1.Add(Child(wpRoot1, "WP_" + route1.Count, p));
        Zombie(zRoot, zombiePrefab, "Zombie_Mechanic_Patrol1", new Vector2(16.0f, 15.5f), new Vector2(1f, 0f), route1, null);

        // Mechanic Patrol 2: walks under CarLift_East!
        Transform wpRoot2 = Child(levelRoot, "AS_PatrolRoute_Mechanic2");
        var route2 = new List<Transform>();
        foreach (var p in new[] { new Vector2(28.0f, 15.5f), new Vector2(34.5f, 15.5f), new Vector2(34.5f, 11.0f), new Vector2(28.0f, 11.0f) })
            route2.Add(Child(wpRoot2, "WP_" + route2.Count, p));
        Zombie(zRoot, zombiePrefab, "Zombie_Mechanic_Patrol2", new Vector2(28.0f, 15.5f), new Vector2(1f, 0f), route2, null);

        // Mechanic Patrol 3: patrols lower-west workshop
        Transform wpRoot3 = Child(levelRoot, "AS_PatrolRoute_Mechanic3");
        var route3 = new List<Transform>();
        foreach (var p in new[] { new Vector2(14.0f, 10.5f), new Vector2(21.5f, 10.5f), new Vector2(21.5f, 12.8f), new Vector2(14.0f, 12.8f) })
            route3.Add(Child(wpRoot3, "WP_" + route3.Count, p));
        Zombie(zRoot, zombiePrefab, "Zombie_Mechanic_Patrol3", new Vector2(14.0f, 10.5f), new Vector2(1f, 0f), route3, null);

        // Large Zombie in Inspection Pit (uses EnemyData_LargeZombie!)
        Transform wpPit = Child(levelRoot, "AS_PatrolRoute_LargePit");
        var routePit = new List<Transform>();
        foreach (var p in new[] { new Vector2(16.2f, 4.8f), new Vector2(23.5f, 4.8f), new Vector2(30.8f, 3.6f), new Vector2(23.5f, 4.8f) })
            routePit.Add(Child(wpPit, "WP_" + routePit.Count, p));
        Zombie(zRoot, zombiePrefab, "Zombie_Large_Pit", new Vector2(16.2f, 4.8f), new Vector2(1f, 0f), routePit, largeZombieData);

        // ---- van door, site controller, player, pathfinding ----
        BuildVanDoor(site);
        SetupPlayerAndCamera(new Vector2(5.0f, 13.6f));
        SetupPathfinding();

        AddToBuildSettings();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("AutoService scene built: " + ScenePath);
    }

    // ---------------- scene cleanup ----------------

    static void CleanScene(Scene scene)
    {
        var drop = new HashSet<string> { "ExtractionZone", "Walls", "LootContainers", "Environment", "SoundDummies", "Zombies", "Waypoints_Patrol", "Floor" };
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            string n = root.name;
            bool remove = drop.Contains(n) || n.StartsWith("AS_") || n.StartsWith("SM_") || n.StartsWith("GS_")
                          || n.StartsWith("Wall") || n.StartsWith("Box_") || n.StartsWith("Crate") || n.StartsWith("Cabinet")
                          || root.layer == ObstacleLayer;
            if (remove) Object.DestroyImmediate(root);
        }
    }

    // ---------------- tilemaps ----------------

    static void BuildTilemaps(Tile asphalt, Tile workshop, Tile carWash, Tile office, Tile oilStorage, Tile pit, Tile pitBorder, Tile wall, Tile window, Tile door)
    {
        var gridGo = new GameObject("AS_Grid");
        gridGo.transform.SetParent(levelRoot, false);
        gridGo.AddComponent<Grid>().cellSize = Vector3.one;

        floorMap = NewTilemap(gridGo.transform, "Floor", 0);
        doorMap = NewTilemap(gridGo.transform, "Doors", 1);
        wallMap = NewTilemap(gridGo.transform, "Walls", 3);

        Fill(floorMap, asphalt, R(0, 0, 53, 33));
        Fill(floorMap, workshop, R(11, 2, 38, 22));
        Fill(floorMap, carWash, R(11, 23, 30, 31));
        Fill(floorMap, office, R(31, 21, 51, 31));
        Fill(floorMap, oilStorage, R(39, 2, 51, 20));
        // inspection pit floor & safety border
        Fill(floorMap, pitBorder, R(14, 2, 33, 8));
        Fill(floorMap, pit, R(15, 2, 32, 7));

        foreach (var c in DoorCells) doorMap.SetTile(new Vector3Int(c.x, c.y, 0), door);

        wallMap.gameObject.layer = ObstacleLayer;
        var rb = wallMap.gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Static;
        var composite = wallMap.gameObject.AddComponent<CompositeCollider2D>();
        composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        var tc = wallMap.gameObject.AddComponent<TilemapCollider2D>();
        tc.compositeOperation = Collider2D.CompositeOperation.Merge;

        foreach (Rect r in WallRects) Fill(wallMap, wall, r);
        for (int y = 6; y <= 9; y++) wallMap.SetTile(new Vector3Int(10, y, 0), window);
        for (int y = 18; y <= 22; y++) wallMap.SetTile(new Vector3Int(10, y, 0), window);
        for (int x = 38; x <= 42; x++) wallMap.SetTile(new Vector3Int(x, 20, 0), window);

        Transform shadowRoot = Child(levelRoot, "AS_WallShadows");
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
        Transform root = Child(levelRoot, "AS_Props");
        Transform shadowRoot = Child(levelRoot, "AS_PropShadows");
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
        Transform root = Child(levelRoot, "AS_Lamps");
        Lamp(root, "Lamp_Van", new Vector2(5f, 14.5f), new Color(0.55f, 0.75f, 1f), 0.5f, 6.5f);
        Lamp(root, "Lamp_Workshop_W", new Vector2(19f, 15.5f), new Color(0.95f, 0.88f, 0.68f), 0.36f, 8.5f);
        Lamp(root, "Lamp_Workshop_E", new Vector2(31f, 15.5f), new Color(0.95f, 0.88f, 0.68f), 0.36f, 8.5f);
        Lamp(root, "Lamp_CarWash", new Vector2(20f, 27f), new Color(0.55f, 0.85f, 1f), 0.34f, 8.0f);
        Lamp(root, "Lamp_Office", new Vector2(41f, 26f), new Color(1f, 0.82f, 0.52f), 0.38f, 8.0f);
        Lamp(root, "Lamp_OilStorage", new Vector2(45f, 10f), new Color(1f, 0.72f, 0.40f), 0.32f, 8.5f);
        Lamp(root, "Lamp_Pit", new Vector2(23.5f, 4.5f), new Color(0.90f, 0.55f, 0.30f), 0.22f, 7.0f);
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

    // ---------------- enemy data ----------------

    static EnemyData MakeLargeZombieData()
    {
        string path = DataDir + "EnemyData_LargeZombie.asset";
        var ed = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
        if (ed == null)
        {
            ed = ScriptableObject.CreateInstance<EnemyData>();
            AssetDatabase.CreateAsset(ed, path);
        }
        var so = new SerializedObject(ed);
        so.FindProperty("moveSpeedPatrol").floatValue = 1.1f;
        so.FindProperty("moveSpeedChase").floatValue = 2.6f;
        so.FindProperty("visionConeAngle").floatValue = 85f;
        so.FindProperty("visionRange").floatValue = 7.5f;
        so.FindProperty("loudSoundThreshold").floatValue = 12f;
        so.FindProperty("screamRadius").floatValue = 6f;
        so.FindProperty("maxHealth").floatValue = 220f;
        so.FindProperty("attackDamage").floatValue = 40f;
        so.FindProperty("attackRange").floatValue = 0.95f;
        so.FindProperty("attackCooldown").floatValue = 1.25f;
        so.FindProperty("footstepNoiseRadius").floatValue = 5.0f;
        so.FindProperty("footstepInterval").floatValue = 0.85f;
        so.FindProperty("visualScale").floatValue = 1.35f;
        so.FindProperty("tintColor").colorValue = new Color(0.85f, 0.45f, 0.40f, 1f);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ed);
        return ed;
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

    static GameObject CarLiftPrefab(string name, TrapData data, Vector2 carSize)
    {
        string path = PrefabDir + name + ".prefab";
        var go = new GameObject(name);
        go.layer = ObstacleLayer;
        Vector2 ss = square != null ? (Vector2)square.bounds.size : Vector2.one;

        var bc = go.AddComponent<BoxCollider2D>();
        bc.size = carSize;
        bc.enabled = false;
        var sc = go.AddComponent<ShadowCaster2D>();
        ConfigureShadowBox(sc, carSize);
        sc.enabled = false;

        // Floor shadow / lift rails underneath (walkable)
        var floorMark = new GameObject("LiftFloorRails");
        floorMark.transform.SetParent(go.transform, false);
        floorMark.transform.localScale = new Vector3((carSize.x + 0.3f) / ss.x, (carSize.y + 0.3f) / ss.y, 1f);
        var fSr = floorMark.AddComponent<SpriteRenderer>();
        fSr.sprite = square;
        fSr.color = new Color(0.55f, 0.45f, 0.12f, 0.32f);
        fSr.sortingOrder = 1;
        if (lit != null) fSr.sharedMaterial = lit;

        // Raised car visual (drawn above entities so it looks lifted overhead)
        var carVis = new GameObject("RaisedCar");
        carVis.transform.SetParent(go.transform, false);
        carVis.transform.localPosition = new Vector3(0f, 0.18f, 0f);
        carVis.transform.localScale = new Vector3(carSize.x / ss.x, carSize.y / ss.y, 1f);
        var cSr = carVis.AddComponent<SpriteRenderer>();
        cSr.sprite = square;
        cSr.color = data.idleColor;
        cSr.sortingOrder = 9;
        if (lit != null) cSr.sharedMaterial = lit;

        // Control lever to the side
        var lever = new GameObject("LiftLever");
        lever.transform.SetParent(go.transform, false);
        lever.transform.localPosition = new Vector3(-3.5f, 1.8f, 0f);

        var leverBase = new GameObject("Base");
        leverBase.transform.SetParent(lever.transform, false);
        leverBase.transform.localScale = new Vector3(0.65f / ss.x, 0.65f / ss.y, 1f);
        var lbSr = leverBase.AddComponent<SpriteRenderer>();
        lbSr.sprite = square;
        lbSr.color = new Color(0.28f, 0.30f, 0.32f, 1f);
        lbSr.sortingOrder = 5;
        if (lit != null) lbSr.sharedMaterial = lit;

        var leverLed = new GameObject("Indicator");
        leverLed.transform.SetParent(lever.transform, false);
        leverLed.transform.localScale = new Vector3(0.28f / ss.x, 0.28f / ss.y, 1f);
        var ledSr = leverLed.AddComponent<SpriteRenderer>();
        ledSr.sprite = square;
        ledSr.color = new Color(1f, 0.72f, 0.15f, 1f);
        ledSr.sortingOrder = 6;

        var lift = go.AddComponent<CarLiftTrap>();
        lift.data = data;
        lift.carSize = carSize;
        lift.carVisual = carVis.transform;
        lift.leverTransform = lever.transform;
        lift.leverIndicator = ledSr;

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject CanisterPrefab(string name, TrapData data)
    {
        string path = PrefabDir + name + ".prefab";
        var go = new GameObject(name);
        go.layer = ObstacleLayer;
        Vector2 ss = square != null ? (Vector2)square.bounds.size : Vector2.one;

        var bc = go.AddComponent<BoxCollider2D>();
        bc.size = new Vector2(0.85f, 0.85f);

        var vis = new GameObject("Visual");
        vis.transform.SetParent(go.transform, false);
        vis.transform.localScale = new Vector3(0.85f / ss.x, 0.85f / ss.y, 1f);
        var sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.color = data.idleColor;
        sr.sortingOrder = 5;
        if (lit != null) sr.sharedMaterial = lit;

        var stripe = new GameObject("Stripe");
        stripe.transform.SetParent(go.transform, false);
        stripe.transform.localScale = new Vector3(0.55f / ss.x, 0.20f / ss.y, 1f);
        var stSr = stripe.AddComponent<SpriteRenderer>();
        stSr.sprite = square;
        stSr.color = new Color(1f, 0.82f, 0.18f, 1f);
        stSr.sortingOrder = 6;

        var trap = go.AddComponent<ExplosiveCanisterTrap>();
        trap.data = data;
        trap.fireCircleSprite = circle;

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject LockedDoorPrefab(string name, TrapData data, Vector2 size)
    {
        string path = PrefabDir + name + ".prefab";
        var go = new GameObject(name);
        go.layer = ObstacleLayer;

        var bc = go.AddComponent<BoxCollider2D>();
        bc.size = size;
        var sc = go.AddComponent<ShadowCaster2D>();
        ConfigureShadowBox(sc, size);

        var vis = new GameObject("Visual");
        vis.transform.SetParent(go.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.color = data.idleColor;
        sr.sortingOrder = 5;
        if (lit != null) sr.sharedMaterial = lit;

        var door = go.AddComponent<LockedDoor>();
        door.data = data;
        door.doorSize = size;
        door.visual = vis.transform;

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

    static void PlaceCarLift(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 leverLocalOffset)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var lift = go.GetComponent<CarLiftTrap>();
        if (lift != null && lift.leverTransform != null)
        {
            lift.leverTransform.localPosition = new Vector3(leverLocalOffset.x, leverLocalOffset.y, 0f);
        }
    }

    static void PlaceCanister(Transform parent, GameObject prefab, string name, Vector2 pos)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
    }

    static void PlaceLockedDoor(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 size)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var door = go.GetComponent<LockedDoor>();
        var so = new SerializedObject(door);
        so.FindProperty("doorSize").vector2Value = size;
        so.ApplyModifiedPropertiesWithoutUndo();
        var bc = go.GetComponent<BoxCollider2D>();
        if (bc != null) bc.size = size;
        var sc = go.GetComponent<ShadowCaster2D>();
        if (sc != null) ConfigureShadowBox(sc, size);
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

    static void Zombie(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 facing, List<Transform> route, ZombieConfig customConfig)
    {
        if (prefab == null) { Debug.LogError("Zombie prefab not found"); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        var zc = go.GetComponent<ZombieController>();
        var so = new SerializedObject(zc);
        if (customConfig != null) so.FindProperty("config").objectReferenceValue = customConfig;
        so.FindProperty("startInPatrol").boolValue = route != null;
        so.FindProperty("initialFacingDirection").vector2Value = facing;
        var wp = so.FindProperty("waypoints");
        wp.arraySize = route != null ? route.Count : 0;
        for (int i = 0; route != null && i < route.Count; i++) wp.GetArrayElementAtIndex(i).objectReferenceValue = route[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        if (customConfig != null)
        {
            var zh = go.GetComponent<ZombieHealth>();
            if (zh != null)
            {
                var hso = new SerializedObject(zh);
                hso.FindProperty("config").objectReferenceValue = customConfig;
                hso.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    // ---------------- van door, player, pathfinding ----------------

    static void BuildVanDoor(RaidSiteData site)
    {
        var door = new GameObject("AS_VanDoor");
        door.transform.SetParent(levelRoot, false);
        door.transform.position = new Vector2(5f, 15.2f);
        door.AddComponent<RaidExitZone>().site = site;

        var ctrl = new GameObject("AS_SiteController");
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
        so.FindProperty("gridCenter").vector2Value = new Vector2(26.5f, 16.5f);
        so.FindProperty("gridSize").vector2Value = new Vector2(58f, 38f);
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
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<ItemData>();
            AssetDatabase.CreateAsset(item, ItemsDir + "Item_" + file + ".asset");
        }
        item.displayName = display;
        item.color = color;
        item.slotsTaken = 1;
        item.category = cat;
        item.stackable = maxStack > 1;
        item.maxStack = maxStack;
        item.isConsumable = consumable;
        item.healAmount = heal;
        EditorUtility.SetDirty(item);
        return item;
    }
}
