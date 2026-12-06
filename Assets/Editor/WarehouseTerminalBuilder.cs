using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Builds Assets/Scenes/WarehouseTerminal.unity (GDD 5.3 building 7: Warehouse Terminal)
// ~120x80 tiles, BuildingDifficultyData (highest multipliers), DistanceCullingManager,
// 22 enemies (14 loaders, 3 armored guards/loaders, 3 screamers, 2 runners), 6 trap types,
// 3 locked doors, 2 alarms (35m, disabled via Guard Post panel), 4 routes + escape route,
// 2 bonus zones (Dispatch Room & Valuable Cargo Warehouse), 7 mini-stories, 5 notes, 3 scripted events.
// Menu: DeadQuiet > Build WarehouseTerminal Scene
public static class WarehouseTerminalBuilder
{
    const string ScenePath = "Assets/Scenes/WarehouseTerminal.unity";
    const string ProtoPath = "Assets/Scenes/Prototype.unity";
    const string DataDir = "Assets/Data/WarehouseTerminal/";
    const string TrapDir = "Assets/Data/WarehouseTerminal/Traps/";
    const string LootDir = "Assets/Data/WarehouseTerminal/Loot/";
    const string AtmoDir = "Assets/Data/WarehouseTerminal/Atmosphere/";
    const string FloorDir = "Assets/Data/WarehouseTerminal/FloorTiles/";
    const string PrefabDir = "Assets/Prefabs/Traps/";
    const string ItemsDir = "Assets/Data/Items/";
    const string LitMaterialGuid = "8302a079eb1a6da4d8aeb352f26b971d";
    const int ObstacleLayer = 6;

    static Sprite square, circle;
    static Material lit;
    static VisualDressingConfig visualCfg;
    static Transform levelRoot;
    static Tilemap floorMap, railMap, wallMap;

    static Rect R(float x0, float y0, float x1, float y1) => new Rect(x0, y0, x1 - x0, y1 - y0);

    static readonly Rect[] WallRects =
    {
        // Outer terminal perimeter (120x80)
        R(0, 79, 120, 80), R(0, 0, 120, 1), R(0, 1, 1, 79), R(119, 1, 120, 79),

        // West Gate fence separating Van entry bay (x 0..14) from yard (main gate at y 35..44, south rail escape gap at y 6..12)
        R(14, 1, 15, 6), R(14, 12, 15, 35), R(14, 44, 15, 79),

        // Guard Post (Пост охраны: x 15..26, y 48..58) — locked door at south wall (x 19..22, y 48)
        R(15, 57, 26, 58), R(25, 48, 26, 57), R(15, 48, 19, 49), R(22, 48, 25, 49),

        // Dispatch Room (Диспетчерская - Bonus Zone 1: x 42..64, y 66..77) — alarmed door at west wall (x 42, y 69..72)
        R(42, 76, 64, 77), R(63, 66, 64, 76), R(42, 66, 64, 67),
        R(42, 67, 43, 69), R(42, 72, 43, 76),

        // Hangar 1 (North-East, 2-tier racks + metal catwalk: x 72..116, y 44..66)
        R(72, 65, 116, 66), R(115, 44, 116, 65),
        R(72, 44, 86, 45), R(91, 44, 108, 45), R(112, 44, 115, 45), // South wall (passages to Hangar 2)
        R(72, 45, 73, 51), R(72, 55, 73, 65),                       // West wall (main entry y 51..55)

        // Hangar 2 / Valuable Cargo Warehouse (South-East - Main Goal + Bonus Zone 2: x 72..116, y 18..40)
        R(72, 39, 116, 40), R(115, 18, 116, 39),
        R(72, 18, 94, 19), R(99, 18, 115, 19),                      // South wall (escape exit to Railroad at x 94..99!)
        R(72, 19, 73, 27), R(72, 32, 73, 39),                       // West wall (loading dock entry y 27..32)
        // Internal divider between Loading Dock (x 73..90) and Valuable Cargo Vault (x 91..115): locked+alarmed gate at y 27..31
        R(90, 19, 91, 27), R(90, 31, 91, 39),
    };

    [MenuItem("DeadQuiet/Build WarehouseTerminal Scene")]
    public static void Build()
    {
        EnsureDirs(DataDir, TrapDir, LootDir, AtmoDir, AtmoDir + "Lights/", AtmoDir + "Notes/",
            AtmoDir + "Ambient/", AtmoDir + "Events/", FloorDir, PrefabDir);

        if (!System.IO.File.Exists(ScenePath)) AssetDatabase.CopyAsset(ProtoPath, ScenePath);
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        CleanScene(scene);

        square = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Square.png");
        circle = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Circle.png");
        lit = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(LitMaterialGuid));
        visualCfg = LoadOrCreate<VisualDressingConfig>("Assets/Data/GasStation/Atmosphere/VisualDressingConfig_GasStation.asset");

        // ---- 1. BuildingData & BuildingDifficultyData ----
        RepairDataBuilder.EnsureRepairData();
        MapDataBuilder.EnsureMapData();

        var building = AssetDatabase.LoadAssetAtPath<BuildingData>("Assets/Data/Map/Buildings/Building_warehouse.asset");
        ItemData scrapMetal = Existing("ScrapMetal");
        ItemData bolt = Existing("Bolt");
        ItemData belt = Existing("Belt");
        ItemData fuel = Existing("FuelCanister");
        ItemData wire = Existing("Wire");
        ItemData repairKit = Existing("RepairKit");
        ItemData cutters = Existing("WireCutters");
        ItemData lockpick = Existing("Lockpick") ?? CreateItem("Lockpick", "Отмычка", new Color(0.85f, 0.80f, 0.45f), ItemCategory.Misc, 3);
        ItemData bandage = Existing("Bandage");
        ItemData bottle = AssetDatabase.LoadAssetAtPath<ItemData>(ItemsDir + "Item_ThrowBottle.asset");
        ItemData guardKey = CreateItem("WH_GuardPostKey", "Ключ от поста охраны", new Color(0.95f, 0.78f, 0.25f), ItemCategory.Misc, 1);
        ItemData vaultKey = CreateItem("WH_ValuableCargoKey", "Ключ от склада ценных грузов", new Color(0.98f, 0.84f, 0.20f), ItemCategory.Misc, 1);

        if (building != null)
        {
            building.raidSceneName = "WarehouseTerminal";
            building.difficulty = "Высокая";
            building.dangerLevel = 3;
            building.intel = "Огромная территория, много патрулей, кран на рельсах.";
            if (scrapMetal != null) building.mainGoal = scrapMetal;
            EditorUtility.SetDirty(building);
        }

        var difficulty = LoadOrCreate<BuildingDifficultyData>(DataDir + "BuildingDifficultyData_WarehouseTerminal.asset");
        difficulty.buildingId = "warehouse";
        difficulty.displayName = "Складской терминал";
        difficulty.areaTiles = new Vector2Int(120, 80);
        difficulty.targetEnemyCount = 22;
        difficulty.trapTypesCount = 6;
        difficulty.lockedDoorsCount = 3;
        difficulty.alarmsCount = 2;
        difficulty.routesToGoal = 4;
        difficulty.enemyHealthMultiplier = 1.50f;
        difficulty.enemyVisionRangeMultiplier = 1.35f;
        difficulty.enemyHearingMultiplier = 1.30f;
        difficulty.enemySpeedMultiplier = 1.12f;
        difficulty.enemyDamageMultiplier = 1.25f;
        EditorUtility.SetDirty(difficulty);

        // ---- 2. EnemyData (reuse Runner & ArmoredGuard, create Screamer variant using existing EnemyData class) ----
        EnemyData armoredData = AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/Data/ConstructionSite/EnemyData_ArmoredGuard.asset");
        EnemyData runnerData = AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/Data/ConstructionSite/EnemyData_Runner.asset");
        EnemyData screamerData = MakeScreamerEnemyData();

        // ---- 3. TrapData SOs & Prefabs (6 types) ----
        TrapData craneData = MakeTrap("TrapData_BridgeCrane", t =>
        {
            t.displayName = "Мостовой кран";
            t.noiseRadius = 15f;
            t.damage = 38f;
            t.zombieDamage = 180f;
            t.firedMessage = "Вас задел мостовой кран! (15 м)";
            t.swingAmplitude = 9.0f;
            t.swingPeriod = 5.6f;
            t.cranePauseSeconds = 1.8f;
            t.swingHitRadius = 1.8f;
            t.swingHitCooldown = 1.1f;
            t.craneDropNoiseRadius = 25f;
            t.craneDropCrushRadius = 3.8f;
        });

        TrapData guardLockData = MakeTrap("TrapData_WH_GuardPostLock", t =>
        {
            t.displayName = "Дверь поста охраны";
            t.keyItem = guardKey; t.keyUnlockTime = 0.5f; t.consumeKey = false;
            t.disarmItem = lockpick; t.consumeDisarmItem = true; t.disarmHoldTime = 2.0f; t.disarmRange = 1.8f;
            t.allowForceBreak = true; t.crowbarItem = repairKit; t.crowbarBreakHoldTime = 1.5f; t.crowbarBreakNoiseRadius = 8f;
            t.forceBreakHoldTime = 2.5f; t.forceBreakNoiseRadius = 14f;
            t.idleColor = new Color(0.95f, 0.85f, 0.72f, 1f); t.disarmedColor = new Color(0.4f, 0.65f, 0.4f, 0.3f);
        });

        TrapData vaultLockData = MakeTrap("TrapData_WH_VaultGateLock", t =>
        {
            t.displayName = "Ворота склада ценных грузов";
            t.keyItem = vaultKey; t.keyUnlockTime = 0.5f; t.consumeKey = false;
            t.disarmItem = lockpick; t.consumeDisarmItem = true; t.disarmHoldTime = 2.4f; t.disarmRange = 2.0f;
            t.allowForceBreak = true; t.crowbarItem = repairKit; t.crowbarBreakHoldTime = 1.6f; t.crowbarBreakNoiseRadius = 10f;
            t.forceBreakHoldTime = 2.8f; t.forceBreakNoiseRadius = 16f;
            t.idleColor = new Color(0.95f, 0.75f, 0.65f, 1f); t.disarmedColor = new Color(0.4f, 0.65f, 0.4f, 0.3f);
        });

        TrapData containerLockData = MakeTrap("TrapData_WH_LockedContainer", t =>
        {
            t.displayName = "Запертый контейнер";
            t.keyItem = null;
            t.disarmItem = lockpick; t.consumeDisarmItem = true; t.disarmHoldTime = 2.0f; t.disarmRange = 1.8f;
            t.allowForceBreak = true; t.crowbarItem = repairKit; t.crowbarBreakHoldTime = 1.4f; t.crowbarBreakNoiseRadius = 9f;
            t.forceBreakHoldTime = 2.5f; t.forceBreakNoiseRadius = 15f;
            t.idleColor = new Color(0.75f, 0.85f, 0.95f, 1f); t.disarmedColor = new Color(0.4f, 0.65f, 0.4f, 0.3f);
        });

        TrapData trapCrateData = MakeTrap("TrapData_WH_TrapCrate", t =>
        {
            t.displayName = "Ящик-ловушка";
            t.noiseRadius = 12f;
            t.firedMessage = "Ящик-ловушка рассыпался с грохотом! (12 м)";
            t.disarmRange = 1.7f;
            t.disarmHoldTime = 1.2f;
            t.firedColor = new Color(0.35f, 0.30f, 0.25f, 0.55f);
        });

        TrapData chemData = MakeTrap("TrapData_WH_ChemicalPuddle", t =>
        {
            t.displayName = "Лужа химии";
            t.noiseRadius = 8f;
            t.damage = 8f;
            t.firedMessage = "Химикаты обжигают и скользят! (8 м)";
            t.emitAtPlayer = true;
            t.crouchSafe = false;
            t.repeatWhileMoving = true;
            t.repeatInterval = 0.65f;
            t.slipSpeed = 5.2f;
            t.slipDuration = 0.28f;
            t.idleColor = new Color(0.85f, 1.0f, 0.78f, 0.92f);
            t.firedColor = new Color(0.65f, 1.0f, 0.45f, 1.0f);
            t.vfxId = "trap_oil_splash";
        });

        TrapData alarmData = MakeTrap("TrapData_WH_Alarm", t =>
        {
            t.displayName = "Сигнализация терминала";
            t.noiseRadius = 35f;
            t.firedMessage = "СРАБОТАЛА СИГНАЛИЗАЦИЯ ТЕРМИНАЛА! (35 м)";
            t.emitAtPlayer = false;
            t.triggerOnce = true;
            t.canBeDisarmed = true;
            t.disarmItem = cutters; t.consumeDisarmItem = true; t.disarmHoldTime = 2.0f; t.disarmRange = 1.8f;
            t.idleColor = new Color(0.95f, 0.25f, 0.20f, 0.65f);
            t.firedColor = new Color(1f, 0.15f, 0.10f, 0.90f);
            t.disarmedColor = new Color(0.25f, 0.75f, 0.35f, 0.45f);
            t.vfxId = "trap_electric_sparks";
        });

        TrapData railcarData = MakeTrap("TrapData_WH_Railcar", t =>
        {
            t.displayName = "Железнодорожный вагон";
            t.noiseRadius = 20f;
            t.damage = 45f;
            t.zombieDamage = 240f;
            t.firedMessage = "Вас сбил катящийся вагон! (20 м)";
            t.railcarSpeed = 14f;
            t.railcarWarningDelay = 2.2f;
            t.railcarTriggerRadius = 11f;
        });

        GameObject cranePrefab = BuildBridgeCranePrefab(craneData);
        GameObject guardLockPrefab = BuildLockedDoorPrefab("Trap_WH_GuardPostDoor", guardLockData, "Assets/Sprites/Doors/door_metal_closed_01.png", new Vector2(3.0f, 1.0f));
        GameObject vaultLockPrefab = BuildLockedDoorPrefab("Trap_WH_VaultGate", vaultLockData, "Assets/Sprites/Doors/door_metal_barred_01.png", new Vector2(1.0f, 4.0f));
        GameObject contLockPrefab = BuildLockedDoorPrefab("Trap_WH_LockedContainer", containerLockData, "Assets/Sprites/Doors/door_metal_closed_02.png", new Vector2(1.0f, 3.0f));
        GameObject trapCratePrefab = BuildTrapCratePrefab(trapCrateData);
        GameObject chemPrefab = BuildZoneTrapPrefab("Trap_WH_ChemicalPuddle", chemData, "Assets/Art/Decals/Liquids/decal_liquid_chemical_spill.png", new Vector2(3.0f, 2.4f));
        GameObject alarmPrefab = BuildZoneTrapPrefab("Trap_WH_Alarm", alarmData, "Assets/Sprites/Traps/trap_alarm_sensor.png", new Vector2(2.0f, 3.6f));
        GameObject panelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "Trap_AlarmPanel.prefab");
        GameObject railcarPrefab = BuildRailcarPrefab(railcarData);

        // ---- 4. Site, Tutorial Hint & Distance Culling Config ----
        var site = LoadOrCreate<RaidSiteData>(DataDir + "RaidSiteData_WarehouseTerminal.asset");
        site.building = building; site.difficulty = difficulty;
        EditorUtility.SetDirty(site);

        var hintData = LoadOrCreate<TutorialHintData>(DataDir + "TutorialHints_WarehouseTerminal.asset");
        hintData.hints.Clear();
        hintData.hints.Add(new TutorialHintData.Hint
        {
            id = "wh_bridge_crane",
            text = "Кран движется по ритму. Дождись паузы, чтобы пройти",
            seconds = 6.5f
        });
        EditorUtility.SetDirty(hintData);

        var cullingCfg = LoadOrCreate<DistanceCullingConfig>(DataDir + "DistanceCullingConfig_WarehouseTerminal.asset");
        cullingCfg.aiActiveRadius = 38f;
        cullingCfg.particleActiveRadius = 28f;
        cullingCfg.checkInterval = 0.25f;
        EditorUtility.SetDirty(cullingCfg);

        // ---- 5. Build Scene Root, Tilemaps & Culling Manager ----
        levelRoot = new GameObject("WH_Level").transform;
        var cullGo = new GameObject("DistanceCullingManager");
        cullGo.transform.SetParent(levelRoot, false);
        cullGo.AddComponent<DistanceCullingManager>().config = cullingCfg;

        BuildTilemaps();

        // ---- 6. Container Maze, Hangar Racks, Catwalks, Dispatch, Guard Post, 7 Mini-Stories ----
        BuildEnvironmentAndStories();

        // ---- 7. Traps (all 6 types) + Crane Lever + Guard Post Alarm Panel ----
        BuildTraps(cranePrefab, guardLockPrefab, vaultLockPrefab, contLockPrefab, trapCratePrefab, chemPrefab, alarmPrefab, panelPrefab, railcarPrefab, hintData, bolt, wire);

        // ---- 8. Loot (Main Goal + 2 variants) ----
        BuildLoot(scrapMetal, bolt, belt, fuel, wire, repairKit, cutters, lockpick, bandage, bottle, guardKey, vaultKey);

        // ---- 9. 22 Enemies (14 loaders, 3 armored, 3 screamers, 2 runners) ----
        BuildEnemies(armoredData, screamerData, runnerData);

        // ---- 10. Atmosphere: Lights (<= 8 active), 5 Notes, 4 Ambient, 3 Scripted Events ----
        BuildAtmosphere();

        // ---- 11. Van Door, Site Controller, Player, CameraSettings, Pathfinding ----
        BuildVanDoorAndController(site);
        SetupPlayerAndCamera(new Vector2(6.5f, 36.2f));
        SetupPathfinding();
        FixAllLightsAndShadowsTargetLayers();

        AddToBuildSettings();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[WarehouseTerminalBuilder] Built WarehouseTerminal scene (120x80, 22 enemies, 6 trap types, 4 routes, distance culling).");
    }

    // ---------------- Tilemaps (Chunk-batched for high FPS!) ----------------

    static void BuildTilemaps()
    {
        var gridGo = new GameObject("WH_Grid");
        gridGo.transform.SetParent(levelRoot, false);
        gridGo.AddComponent<Grid>().cellSize = Vector3.one;

        floorMap = NewTilemap(gridGo.transform, "Floor", "Floor", 0);
        railMap = NewTilemap(gridGo.transform, "RailsAndMarkings", "Floor", 1);
        wallMap = NewTilemap(gridGo.transform, "Walls", "Walls", 0);

        var wfYard = MakeWeightedTile(FloorDir + "WF_WH_Yard.asset", 701,
            ("Assets/Sprites/Floors/floor_asphalt_cracked.png", 4f, new Color(0.68f, 0.72f, 0.78f, 1f), true),
            ("Assets/Art/Exterior/Ground/ground_gravel_dense.png", 1.8f, new Color(0.66f, 0.68f, 0.72f, 1f), true),
            ("Assets/Art/Floors/floor_concrete_oil_stains.png", 1.2f, new Color(0.68f, 0.70f, 0.74f, 1f), true));

        var wfHangar = MakeWeightedTile(FloorDir + "WF_WH_Hangar.asset", 702,
            ("Assets/Sprites/Floors/floor_concrete_smooth.png", 3f, new Color(0.76f, 0.78f, 0.82f, 1f), false),
            ("Assets/Art/Floors/floor_concrete_oil_stains.png", 2f, new Color(0.72f, 0.74f, 0.78f, 1f), true),
            ("Assets/Art/Floors/floor_industrial_drain_grate.png", 1.0f, new Color(0.72f, 0.76f, 0.80f, 1f), false));

        var wfCatwalk = MakeWeightedTile(FloorDir + "WF_WH_Catwalk.asset", 703,
            ("Assets/Art/Floors/floor_metal_plate_bolted.png", 4f, new Color(0.84f, 0.88f, 0.92f, 1f), false),
            ("Assets/Sprites/Floors/floor_metal_grate_01.png", 2f, new Color(0.82f, 0.86f, 0.90f, 1f), false));

        var wfOffice = MakeWeightedTile(FloorDir + "WF_WH_Dispatch.asset", 704,
            ("Assets/Sprites/Floors/floor_linoleum_dirty.png", 4f, new Color(0.84f, 0.82f, 0.76f, 1f), false),
            ("Assets/Sprites/Floors/floor_tile_checkered_dirty.png", 1.5f, new Color(0.82f, 0.82f, 0.78f, 1f), false));

        Tile tRail = MakeSpriteTile("RailTrack", "Assets/Art/Exterior/Ground/ground_railroad_tracks.png", new Color(0.80f, 0.82f, 0.86f, 1f), false);
        Tile tHazard = MakeSpriteTile("HazardFloor", "Assets/Art/Floors/floor_concrete_hazard_border.png", new Color(0.86f, 0.84f, 0.76f, 1f), false);
        Tile tConcreteWall = MakeSpriteTile("Wall_Concrete", "Assets/Art/Walls/wall_concrete_plaster.png", new Color(0.70f, 0.74f, 0.80f, 1f), true);
        Tile tFenceWall = MakeSpriteTile("Wall_Fence", "Assets/Sprites/Walls/wall_chainlink_fence_01.png", new Color(0.70f, 0.76f, 0.84f, 1f), true);

        // Base fills
        Fill(floorMap, wfYard, R(0, 0, 120, 80));
        Fill(floorMap, wfHangar, R(73, 45, 115, 65));       // Hangar 1
        Fill(floorMap, wfHangar, R(73, 19, 115, 39));       // Hangar 2 + Vault
        Fill(floorMap, wfCatwalk, R(74, 59, 113, 64));      // 2nd-tier Metal Catwalk (Hangar 1)
        Fill(floorMap, wfCatwalk, R(72, 26, 78, 34));       // Loading Dock Ramp (погрузочная эстакада)
        Fill(floorMap, wfOffice, R(16, 49, 25, 57));        // Guard Post
        Fill(floorMap, wfOffice, R(43, 67, 63, 76));        // Dispatch Room

        // Railroad tracks along south edge (y 7..10) + Crane hazard plaza (x 43..63, y 35..44)
        Fill(railMap, tRail, R(15, 8, 116, 10));
        Fill(railMap, tHazard, R(43, 36, 63, 43));

        // Solid Walls + CompositeCollider2D
        wallMap.gameObject.layer = ObstacleLayer;
        var rb = wallMap.gameObject.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Static;
        var comp = wallMap.gameObject.AddComponent<CompositeCollider2D>(); comp.geometryType = CompositeCollider2D.GeometryType.Polygons;
        wallMap.gameObject.AddComponent<TilemapCollider2D>().compositeOperation = Collider2D.CompositeOperation.Merge;

        Transform shadowRoot = Child(levelRoot, "WH_WallShadows");
        for (int i = 0; i < WallRects.Length; i++)
        {
            Tile t = i < 7 ? tFenceWall : tConcreteWall;
            Fill(wallMap, t, WallRects[i]);
            if (i >= 7) AddShadow(shadowRoot, WallRects[i]);
        }
    }

    // ---------------- Container Maze, Hangars, Railroad & 7 Mini-Stories ----------------

    static void BuildEnvironmentAndStories()
    {
        Transform propRoot = Child(levelRoot, "WH_Props");
        Transform decalRoot = Child(levelRoot, "WH_Decals");

        // White Van at West Entry
        PlaceProp(propRoot, "Prop_PlayerVan", "Assets/Art/Exterior/Vehicles/ext_vehicle_van_white.png", new Vector2(6.5f, 40.0f), new Vector2(7.6f, 3.4f), 0f, true);

        // Mini-Story #1: Container & Concrete Barricade at Main Gate
        PlaceProp(propRoot, "Gate_ConcreteBarrier_N", "Assets/Art/Exterior/Barricades/prop_roadblock_concrete_barrier.png", new Vector2(16.5f, 43.2f), new Vector2(2.8f, 1.4f), 10f, true);
        PlaceProp(propRoot, "Gate_ConcreteBarrier_S", "Assets/Art/Exterior/Barricades/prop_roadblock_concrete_barrier.png", new Vector2(16.5f, 35.8f), new Vector2(2.8f, 1.4f), -12f, true);
        PlaceProp(propRoot, "Gate_Boom", "Assets/Art/Exterior/Barricades/prop_roadblock_boom_gate.png", new Vector2(15.2f, 44.5f), new Vector2(2.4f, 1.8f), 0f, false);
        PlaceProp(propRoot, "Gate_Cones", "Assets/Art/Exterior/Barricades/prop_roadblock_traffic_cones.png", new Vector2(17.8f, 37.5f), new Vector2(1.4f, 1.2f), 0f, false);

        // Mini-Story #2: Guard's Last Stand inside Guard Post
        PlaceProp(propRoot, "GuardPost_Desk", "Assets/Art/Furniture/Police/prop_police_duty_desk.png", new Vector2(22.2f, 54.5f), new Vector2(2.6f, 1.6f), 0f, true);
        PlaceDecal(decalRoot, "Story_GuardBody", "Assets/Art/Bodies/body_worker_hardhat.png", new Vector2(20.0f, 52.5f), new Vector2(1.4f, 1.8f), 35f, "Floor", 3);
        PlaceDecal(decalRoot, "Story_GuardBlood", "Assets/Art/Decals/Blood/decal_blood_pool_large.png", new Vector2(19.8f, 52.2f), new Vector2(1.8f, 1.6f), 0f);
        PlaceDecal(decalRoot, "Story_GuardBullets", "Assets/Art/Decals/Damage/decal_damage_bullet_holes.png", new Vector2(18.5f, 50.8f), new Vector2(1.2f, 1.2f), 0f);
        PlaceDecal(decalRoot, "Story_GuardCasings", "Assets/Art/Decals/Debris/decal_debris_shell_casings.png", new Vector2(21.0f, 52.0f), new Vector2(1.2f, 1.0f), 15f);

        // Container Maze (Red, Blue, Green, Open Dark containers — dead-ends, bypasses & peep-gaps!)
        string cRed = "Assets/Art/Furniture/Warehouse/prop_warehouse_container_red.png";
        string cBlue = "Assets/Art/Furniture/Warehouse/prop_warehouse_container_blue.png";
        string cGreen = "Assets/Art/Furniture/Warehouse/prop_warehouse_container_green.png";
        string cOpen = "Assets/Art/Furniture/Warehouse/prop_warehouse_container_open.png";

        // West Maze cluster (x 21..40, y 18..46) with 1.5-2m peep gaps between containers
        PlaceProp(propRoot, "Cont_W1_Red", cRed, new Vector2(24.0f, 40.0f), new Vector2(5.2f, 2.8f), 0f, true);
        PlaceProp(propRoot, "Cont_W2_Blue", cBlue, new Vector2(24.0f, 31.0f), new Vector2(5.2f, 2.8f), 0f, true);
        PlaceProp(propRoot, "Cont_W3_OpenPass", cOpen, new Vector2(24.0f, 23.0f), new Vector2(5.0f, 2.6f), 0f, false); // Pass-through open container!
        PlaceProp(propRoot, "Cont_W4_Green", cGreen, new Vector2(33.5f, 44.5f), new Vector2(5.2f, 2.8f), 0f, true);
        PlaceProp(propRoot, "Cont_W5_Red", cRed, new Vector2(33.5f, 36.5f), new Vector2(2.8f, 5.2f), 90f, true);
        PlaceProp(propRoot, "Cont_W6_Blue", cBlue, new Vector2(34.0f, 26.0f), new Vector2(5.2f, 2.8f), 0f, true);
        PlaceProp(propRoot, "Cont_W7_Green", cGreen, new Vector2(34.0f, 18.5f), new Vector2(5.2f, 2.8f), 0f, true);

        // North & South Container Lanes flanking Central Crane Plaza (x 43..64, y 35..45)
        PlaceProp(propRoot, "Cont_N1_Blue", cBlue, new Vector2(45.0f, 55.0f), new Vector2(5.4f, 2.8f), 0f, true);
        PlaceProp(propRoot, "Cont_N2_Red", cRed, new Vector2(55.5f, 55.0f), new Vector2(5.4f, 2.8f), 0f, true);
        PlaceProp(propRoot, "Cont_N3_Green", cGreen, new Vector2(64.5f, 50.0f), new Vector2(2.8f, 5.2f), 90f, true);
        PlaceProp(propRoot, "Cont_S1_Green", cGreen, new Vector2(45.5f, 25.0f), new Vector2(5.4f, 2.8f), 0f, true);
        PlaceProp(propRoot, "Cont_S2_OpenPass", cOpen, new Vector2(54.5f, 25.0f), new Vector2(5.0f, 2.6f), 0f, false); // Pass-through!
        PlaceProp(propRoot, "Cont_S3_Red", cRed, new Vector2(64.0f, 25.0f), new Vector2(5.4f, 2.8f), 0f, true);
        PlaceProp(propRoot, "Cont_S4_Blue", cBlue, new Vector2(53.0f, 17.5f), new Vector2(5.4f, 2.8f), 0f, true);

        // Mini-Story #6: Cargo spilled from a fallen crate in the yard
        PlaceProp(propRoot, "Story_SpilledPallets", "Assets/Art/Furniture/Warehouse/prop_warehouse_pallets.png", new Vector2(40.0f, 30.0f), new Vector2(2.2f, 2.0f), 28f, true);
        PlaceDecal(decalRoot, "Story_SpilledBrokenCrate", "Assets/Art/Decals/Debris/decal_debris_broken_furniture.png", new Vector2(41.5f, 29.2f), new Vector2(1.8f, 1.6f), 15f);
        PlaceDecal(decalRoot, "Story_SpilledPapers", "Assets/Art/Decals/Debris/decal_debris_papers.png", new Vector2(42.2f, 30.5f), new Vector2(1.4f, 1.2f), -12f);

        // Mini-Story #5: Blood & footprint trail from Hangar 1 to Containers
        Vector2[] hTrail = { new Vector2(72.5f, 52.5f), new Vector2(69.5f, 51.0f), new Vector2(67.2f, 48.0f), new Vector2(65.5f, 45.0f), new Vector2(63.0f, 43.2f) };
        for (int i = 0; i < hTrail.Length; i++)
            PlaceDecal(decalRoot, "HangarBloodTrail_" + i, "Assets/Art/Decals/Blood/decal_blood_drop_trail.png", hTrail[i], new Vector2(1.4f, 1.4f), i * 18f);
        PlaceDecal(decalRoot, "HangarFootprints", "Assets/Art/Decals/Liquids/decal_liquid_muddy_footprints.png", new Vector2(68.2f, 49.5f), new Vector2(1.4f, 1.6f), -45f);
        PlaceDecal(decalRoot, "HangarDragTrail", "Assets/Art/Decals/Blood/decal_blood_drag_trail.png", new Vector2(61.5f, 42.5f), new Vector2(2.0f, 1.4f), 15f);

        // Mini-Story #3 & #7: Dispatch Room (abandoned lunch on desk + radio with static)
        PlaceProp(propRoot, "Dispatch_Console", "Assets/Art/Furniture/Police/prop_police_radio_console.png", new Vector2(53.0f, 74.0f), new Vector2(2.4f, 1.6f), 0f, true);
        PlaceProp(propRoot, "Dispatch_LunchDesk", "Assets/Sprites/Furniture/furniture_desk_office.png", new Vector2(58.5f, 73.5f), new Vector2(2.6f, 1.4f), 0f, true);
        PlaceDecal(decalRoot, "Dispatch_Kettle", "Assets/Sprites/Van/van_gas_stove_kettle.png", new Vector2(58.0f, 73.6f), new Vector2(0.8f, 0.8f), 0f, "Props", 3);
        PlaceDecal(decalRoot, "Dispatch_CannedFood", "Assets/Sprites/Items/item_canned_food.png", new Vector2(59.2f, 73.5f), new Vector2(0.55f, 0.55f), 20f, "Props", 3);
        PlaceDecal(decalRoot, "Dispatch_Radio", "Assets/Sprites/Furniture/furniture_radio_old.png", new Vector2(50.0f, 74.2f), new Vector2(0.85f, 0.85f), 0f, "Props", 3);

        // Mini-Story #4: Open Railcar with bodies inside (along south railroad, x 32..39, y 12)
        PlaceProp(propRoot, "Story_OpenRailcar", cOpen, new Vector2(36.0f, 12.2f), new Vector2(6.4f, 2.8f), 0f, false);
        PlaceDecal(decalRoot, "Story_RailcarBodies", "Assets/Art/Bodies/body_tarp_two.png", new Vector2(35.5f, 12.2f), new Vector2(2.0f, 1.8f), 0f, "Floor", 3);
        PlaceDecal(decalRoot, "Story_RailcarBody2", "Assets/Art/Bodies/body_jacket_facedown.png", new Vector2(37.8f, 11.8f), new Vector2(1.5f, 1.3f), -35f, "Floor", 3);
        PlaceDecal(decalRoot, "Story_RailcarBlood", "Assets/Art/Decals/Blood/decal_blood_splatter_medium.png", new Vector2(36.5f, 11.2f), new Vector2(1.8f, 1.6f), 0f);

        // Hangar 1: 2-tier racks + stairs up to 2nd-tier catwalk
        PlaceProp(propRoot, "H1_Rack_1", "Assets/Art/Furniture/Warehouse/prop_warehouse_shelf.png", new Vector2(82.0f, 52.0f), new Vector2(3.6f, 1.8f), 0f, true);
        PlaceProp(propRoot, "H1_Rack_2", "Assets/Art/Furniture/Warehouse/prop_warehouse_shelf.png", new Vector2(96.0f, 52.0f), new Vector2(3.6f, 1.8f), 0f, true);
        PlaceProp(propRoot, "H1_Pallets", "Assets/Art/Furniture/Warehouse/prop_warehouse_pallets.png", new Vector2(107.0f, 52.0f), new Vector2(2.6f, 2.0f), 0f, true);
        PlaceDecal(decalRoot, "H1_Stairs_West", "Assets/Sprites/Floors/floor_stairs_concrete_01.png", new Vector2(76.0f, 59.5f), new Vector2(2.4f, 2.6f), 0f);
        PlaceDecal(decalRoot, "H1_Stairs_East", "Assets/Sprites/Floors/floor_stairs_concrete_02.png", new Vector2(111.5f, 59.5f), new Vector2(2.4f, 2.6f), 0f);

        // Hangar 2 / Valuable Cargo Warehouse props
        PlaceProp(propRoot, "H2_Forklift", "Assets/Sprites/Furniture/furniture_forklift_yellow.png", new Vector2(81.0f, 34.0f), new Vector2(3.0f, 2.4f), -10f, true);
        PlaceProp(propRoot, "H2_Barrels", "Assets/Art/Furniture/Warehouse/prop_warehouse_barrels.png", new Vector2(83.0f, 22.5f), new Vector2(1.8f, 1.8f), 0f, true);
        PlaceProp(propRoot, "Vault_Rack_N", "Assets/Art/Furniture/Warehouse/prop_warehouse_shelf.png", new Vector2(102.0f, 35.5f), new Vector2(4.0f, 1.8f), 0f, true);
        PlaceProp(propRoot, "Vault_Pallets", "Assets/Art/Furniture/Warehouse/prop_warehouse_pallets.png", new Vector2(108.0f, 25.0f), new Vector2(2.6f, 2.0f), 0f, true);

        // Floodlight poles & tire tracks
        PlaceProp(propRoot, "Mast_Flood_W", "Assets/Art/Exterior/Barricades/prop_roadblock_floodlight.png", new Vector2(28.0f, 47.0f), new Vector2(1.4f, 2.6f), 0f, false);
        PlaceProp(propRoot, "Mast_Flood_C", "Assets/Art/Exterior/Barricades/prop_roadblock_floodlight.png", new Vector2(53.0f, 45.5f), new Vector2(1.4f, 2.6f), 0f, false);
        PlaceProp(propRoot, "Mast_Flood_E", "Assets/Art/Exterior/Barricades/prop_roadblock_floodlight.png", new Vector2(69.0f, 36.0f), new Vector2(1.4f, 2.6f), 0f, false);
        PlaceDecal(decalRoot, "TireTracks_Entry", "Assets/Art/Decals/Liquids/decal_liquid_tire_tracks.png", new Vector2(19.5f, 39.5f), new Vector2(3.0f, 3.0f), 90f);
    }

    // ---------------- Traps (6 types) + Crane Lever + Alarm Panel ----------------

    static void BuildTraps(GameObject cranePrefab, GameObject guardLockPrefab, GameObject vaultLockPrefab,
        GameObject contLockPrefab, GameObject trapCratePrefab, GameObject chemPrefab, GameObject alarmPrefab,
        GameObject panelPrefab, GameObject railcarPrefab, TutorialHintData hintData, ItemData bolt, ItemData wire)
    {
        Transform trapRoot = Child(levelRoot, "WH_Traps");

        // 1. Overhead Bridge Crane on Central Plaza + Manual Lever in Dispatch Room
        var craneGo = (GameObject)PrefabUtility.InstantiatePrefab(cranePrefab);
        craneGo.name = "WH_BridgeCrane_Central";
        craneGo.transform.SetParent(trapRoot, false);
        craneGo.transform.position = new Vector2(53.0f, 39.5f);
        var crane = craneGo.GetComponent<BridgeCraneTrap>();
        var dropT = new GameObject("CraneDropTarget").transform;
        dropT.SetParent(craneGo.transform, false);
        dropT.position = new Vector2(53.0f, 39.5f);
        crane.dropTarget = dropT;

        var leverGo = new GameObject("Dispatch_CraneLever");
        leverGo.transform.SetParent(trapRoot, false);
        leverGo.transform.position = new Vector2(53.0f, 70.5f);
        var lsr = leverGo.AddComponent<SpriteRenderer>();
        lsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Traps/trap_alarm_panel.png") ?? square;
        lsr.sortingLayerName = "Items"; lsr.sortingOrder = 3;
        if (lit != null) lsr.sharedMaterial = lit;
        leverGo.AddComponent<CraneLever>().targetCrane = crane;

        // Tutorial hint zone approaching the crane
        var hintGo = new GameObject("WH_TutorialHint_Crane");
        hintGo.transform.SetParent(levelRoot, false);
        hintGo.transform.position = new Vector2(43.5f, 39.5f);
        var hz = hintGo.AddComponent<TutorialHintZone>();
        hz.data = hintData; hz.hintId = "wh_bridge_crane"; hz.radius = 5.5f;

        // 2. Three Locked Doors / Containers (Guard Post, Valuable Cargo Vault, Yard Locked Container)
        PlaceLockedDoor(trapRoot, guardLockPrefab, "LockedDoor_GuardPost", new Vector2(20.5f, 48.5f), new Vector2(3.0f, 1.0f));
        PlaceLockedDoor(trapRoot, vaultLockPrefab, "LockedGate_ValuableCargo", new Vector2(90.5f, 29.0f), new Vector2(1.0f, 4.0f));
        PlaceLockedDoor(trapRoot, contLockPrefab, "LockedDoor_YardContainer", new Vector2(36.2f, 26.0f), new Vector2(1.0f, 2.8f));

        // 3. Trap Crates (12m loud collapse; some empty, some drop 1 small item)
        PlaceTrapCrate(trapRoot, trapCratePrefab, "TrapCrate_Yard_1", new Vector2(29.0f, 35.0f), null);
        PlaceTrapCrate(trapRoot, trapCratePrefab, "TrapCrate_Yard_2", new Vector2(49.5f, 29.5f), bolt);
        PlaceTrapCrate(trapRoot, trapCratePrefab, "TrapCrate_Hangar1", new Vector2(90.0f, 49.0f), null);
        PlaceTrapCrate(trapRoot, trapCratePrefab, "TrapCrate_Hangar2", new Vector2(79.0f, 23.0f), wire);

        // 4. Chemical Puddles (8m noise + DoT + slip)
        PlaceZoneTrap(trapRoot, chemPrefab, "ChemPuddle_Yard", new Vector2(38.5f, 42.0f), 10f, new Vector2(3.2f, 2.4f));
        PlaceZoneTrap(trapRoot, chemPrefab, "ChemPuddle_Hangar1", new Vector2(88.0f, 55.0f), -15f, new Vector2(3.2f, 2.4f));
        PlaceZoneTrap(trapRoot, chemPrefab, "ChemPuddle_Hangar2", new Vector2(85.0f, 29.5f), 5f, new Vector2(3.0f, 2.4f));
        PlaceZoneTrap(trapRoot, chemPrefab, "ChemPuddle_Railside", new Vector2(68.0f, 13.5f), 0f, new Vector2(3.2f, 2.2f));

        // 5. Two 35m Alarms (Valuable Cargo Vault + Dispatch Room) disabled by ONE Panel in Guard Post!
        Trap alarmVault = PlaceZoneTrap(trapRoot, alarmPrefab, "Alarm_ValuableCargo", new Vector2(91.8f, 29.0f), 0f, new Vector2(2.0f, 3.8f));
        Trap alarmDispatch = PlaceZoneTrap(trapRoot, alarmPrefab, "Alarm_DispatchRoom", new Vector2(43.5f, 70.5f), 0f, new Vector2(2.0f, 3.2f));

        GameObject panelGo = panelPrefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(panelPrefab) : new GameObject("GuardPost_AlarmPanel");
        panelGo.name = "GuardPost_AlarmPanel";
        panelGo.transform.SetParent(trapRoot, false);
        panelGo.transform.position = new Vector2(17.5f, 55.8f);
        var panel = panelGo.GetComponent<AlarmPanel>() ?? panelGo.AddComponent<AlarmPanel>();
        panel.targetAlarm = alarmVault;
        panel.extraTargetAlarms.Clear();
        panel.extraTargetAlarms.Add(alarmDispatch);
        panel.data = alarmVault.data;

        // 6. Railroad Signal & Runaway Freight Railcar (20m noise + heavy damage)
        var railGo = (GameObject)PrefabUtility.InstantiatePrefab(railcarPrefab);
        railGo.name = "WH_RailcarHazard";
        railGo.transform.SetParent(trapRoot, false);
        railGo.transform.position = new Vector2(72.0f, 9.0f);
        var rc = railGo.GetComponent<RailcarHazardTrap>();
        rc.startPos = new Vector2(114.0f, 9.0f);
        rc.endPos = new Vector2(20.0f, 9.0f);
    }

    // ---------------- Loot (Tin Sheets, Bolts, Belts, Fuel, Wires, Tools + 2 variants) ----------------

    static void BuildLoot(ItemData scrapMetal, ItemData bolt, ItemData belt, ItemData fuel, ItemData wire,
        ItemData repairKit, ItemData cutters, ItemData lockpick, ItemData bandage, ItemData bottle,
        ItemData guardKey, ItemData vaultKey)
    {
        Transform lootRoot = Child(levelRoot, "WH_Loot");

        LootTable tStart = MakeLootTable("WH_Start", bottle, bottle, bandage, guardKey);
        LootTable tDispatchKey = MakeLootTable("WH_DispatchVaultKey", vaultKey, wire, bandage);
        LootTable tMainCargo = MakeLootTable("WH_MainCargo_Vault", scrapMetal, scrapMetal, scrapMetal, bolt, bolt, belt, belt);
        LootTable tFuelStash = MakeLootTable("WH_FuelCanisters", fuel, fuel);
        LootTable tBoltsTin = MakeLootTable("WH_BoltsAndTin", scrapMetal, scrapMetal, bolt, bolt, bolt);
        LootTable tTools = MakeLootTable("WH_Tools", repairKit, cutters, lockpick);
        LootTable tWiresBelts = MakeLootTable("WH_WiresBelts", wire, wire, belt);

        // Fixed key & main goal containers
        PlaceLootContainer(lootRoot, "Crate_Start_GuardKey", new Vector2(11.5f, 34.5f), new Vector2(1.1f, 1.1f), tStart, "Assets/Sprites/Containers/container_crate_wooden.png", true);
        PlaceLootContainer(lootRoot, "Safe_Dispatch_VaultKey", new Vector2(61.0f, 69.0f), new Vector2(1.1f, 1.1f), tDispatchKey, "Assets/Sprites/Containers/container_safe_small.png", true);
        PlaceLootContainer(lootRoot, "Pallet_MainGoal_ValuableCargo", new Vector2(109.0f, 31.5f), new Vector2(1.8f, 1.4f), tMainCargo, "Assets/Sprites/Containers/container_crate_wooden_boarded.png", true);
        PlaceLootContainer(lootRoot, "Crate_Vault_Fuel", new Vector2(104.0f, 22.0f), new Vector2(1.2f, 1.0f), tFuelStash, "Assets/Sprites/Containers/container_barrel_metal_blue.png", true);

        // 2-variant small loot groups
        PlaceLootVariants(lootRoot, "Variants_BoltsTin_Yard", tBoltsTin, "Assets/Sprites/Containers/container_crate_wooden.png",
            new Vector2(27.5f, 27.0f), new Vector2(49.0f, 51.0f));
        PlaceLootVariants(lootRoot, "Variants_BoltsTin_Hangar1", tBoltsTin, "Assets/Sprites/Containers/container_toolbox_red.png",
            new Vector2(85.0f, 61.5f), new Vector2(106.0f, 61.5f));
        PlaceLootVariants(lootRoot, "Variants_Tools", tTools, "Assets/Sprites/Containers/container_toolbox_red.png",
            new Vector2(18.5f, 54.0f), new Vector2(38.0f, 26.0f));
        PlaceLootVariants(lootRoot, "Variants_Fuel", tFuelStash, "Assets/Sprites/Containers/container_barrel_metal_blue.png",
            new Vector2(22.0f, 16.5f), new Vector2(78.5f, 47.0f));
        PlaceLootVariants(lootRoot, "Variants_WiresBelts", tWiresBelts, "Assets/Sprites/Containers/container_chest_metal_rusty.png",
            new Vector2(58.0f, 21.0f), new Vector2(96.0f, 22.0f));
    }

    // ---------------- 22 Enemies (14 Loaders, 3 Armored, 3 Screamers, 2 Runners) ----------------

    static void BuildEnemies(EnemyData armoredData, EnemyData screamerData, EnemyData runnerData)
    {
        Transform zRoot = Child(levelRoot, "WH_Zombies");
        Transform wpAll = Child(levelRoot, "WH_PatrolRoutes");
        var zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie.prefab");

        // 4 Sleeping Loaders (railcar, containers, hangar, cargo storage)
        PlaceZombie(zRoot, zombiePrefab, "Loader_Sleep_Railcar", new Vector2(40.5f, 12.2f), Vector2.right, null, null);
        PlaceZombie(zRoot, zombiePrefab, "Loader_Sleep_YardNW", new Vector2(29.0f, 45.0f), Vector2.down, null, null);
        PlaceZombie(zRoot, zombiePrefab, "Loader_Sleep_Hangar1", new Vector2(102.0f, 48.0f), Vector2.left, null, null);
        PlaceZombie(zRoot, zombiePrefab, "Loader_Sleep_Vault", new Vector2(111.0f, 27.0f), Vector2.left, null, null);

        // 10 Patrolling Loaders across all 4 routes
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Loader_Patrol_MazeW1", null, new[] { new Vector2(19.5f, 36.0f), new Vector2(29.0f, 36.0f), new Vector2(29.0f, 28.0f), new Vector2(19.5f, 28.0f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Loader_Patrol_MazeW2", null, new[] { new Vector2(29.5f, 41.0f), new Vector2(39.5f, 41.0f), new Vector2(39.5f, 31.0f), new Vector2(29.5f, 31.0f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Loader_Patrol_CranePlaza", null, new[] { new Vector2(46.0f, 39.5f), new Vector2(60.0f, 39.5f), new Vector2(60.0f, 34.5f), new Vector2(46.0f, 34.5f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Loader_Patrol_NorthLane", null, new[] { new Vector2(36.0f, 60.0f), new Vector2(62.0f, 60.0f), new Vector2(62.0f, 51.0f), new Vector2(36.0f, 51.0f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Loader_Patrol_RailWest", null, new[] { new Vector2(24.0f, 14.5f), new Vector2(48.0f, 14.5f), new Vector2(48.0f, 11.5f), new Vector2(24.0f, 11.5f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Loader_Patrol_RailEast", null, new[] { new Vector2(66.0f, 14.5f), new Vector2(96.0f, 14.5f), new Vector2(96.0f, 12.0f), new Vector2(66.0f, 12.0f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Loader_Patrol_Hangar1_Floor", null, new[] { new Vector2(76.0f, 48.0f), new Vector2(94.0f, 48.0f), new Vector2(94.0f, 56.0f), new Vector2(76.0f, 56.0f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Loader_Patrol_Hangar1_Catwalk", null, new[] { new Vector2(78.0f, 61.5f), new Vector2(108.0f, 61.5f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Loader_Patrol_Hangar2_Dock", null, new[] { new Vector2(76.0f, 24.0f), new Vector2(87.0f, 24.0f), new Vector2(87.0f, 35.0f), new Vector2(76.0f, 35.0f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Loader_Patrol_YardEast", null, new[] { new Vector2(68.5f, 22.0f), new Vector2(68.5f, 46.0f) });

        // 3 Armored Loaders (reusing ConstructionSite ArmoredGuard EnemyData with flashlight!)
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "ArmoredLoader_CraneCentral", armoredData, new[] { new Vector2(48.0f, 46.5f), new Vector2(60.0f, 46.5f), new Vector2(60.0f, 42.5f), new Vector2(48.0f, 42.5f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "ArmoredLoader_Hangar2Gate", armoredData, new[] { new Vector2(86.0f, 26.0f), new Vector2(86.0f, 34.0f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "ArmoredLoader_VaultInside", armoredData, new[] { new Vector2(95.0f, 26.0f), new Vector2(106.0f, 26.0f), new Vector2(106.0f, 33.0f), new Vector2(95.0f, 33.0f) });

        // 3 Screamers on elevated tiers & dispatch overlook (22m scream pulls nearby sectors!)
        PlaceZombie(zRoot, zombiePrefab, "Screamer_Catwalk_Mid", new Vector2(94.0f, 61.5f), Vector2.down, null, screamerData);
        PlaceZombie(zRoot, zombiePrefab, "Screamer_Dispatch_Porch", new Vector2(40.0f, 68.0f), Vector2.left, null, screamerData);
        PlaceZombie(zRoot, zombiePrefab, "Screamer_ContainerYard_SE", new Vector2(61.5f, 21.0f), Vector2.left, null, screamerData);

        // 2 Runners (reusing ConstructionSite Runner EnemyData!)
        PlaceZombie(zRoot, zombiePrefab, "Runner_Container_Center", new Vector2(45.5f, 52.0f), Vector2.down, null, runnerData);
        PlaceZombie(zRoot, zombiePrefab, "Runner_Hangar1_Catwalk", new Vector2(104.0f, 61.5f), Vector2.left, null, runnerData);
    }

    // ---------------- Atmosphere: Lights (<= 8 active), 5 Notes, 4 Ambient, 3 Scripted Events ----------------

    static void BuildAtmosphere()
    {
        Transform atmoRoot = Child(levelRoot, "WH_Atmosphere");

        // Nocturnal port cold blue global ambient
        var globalGo = new GameObject("WH_GlobalAmbient");
        globalGo.transform.SetParent(atmoRoot, false);
        var gl = globalGo.AddComponent<Light2D>();
        gl.lightType = Light2D.LightType.Global;
        gl.color = new Color(0.26f, 0.38f, 0.62f, 1f);
        gl.intensity = 0.13f;

        // Strict <= 8 active Light2D budget
        var budgetCfg = LoadOrCreate<LightBudgetConfig>(AtmoDir + "LightBudgetConfig_WarehouseTerminal.asset");
        budgetCfg.maxActiveLights = 8; budgetCfg.defaultCullDistance = 26f; budgetCfg.viewportPadding = 0.35f; budgetCfg.updateInterval = 0.12f;
        EditorUtility.SetDirty(budgetCfg);
        var bmGo = new GameObject("LightBudgetManager"); bmGo.transform.SetParent(atmoRoot, false);
        bmGo.AddComponent<LightBudgetManager>().config = budgetCfg;

        var lSodium = MakeLightData("Light_WH_SodiumMast", LightFlickerPattern.Stable, new Color(1.0f, 0.64f, 0.22f, 1f), 0.72f, 0.80f, 13.0f, 0.04f, 0f, 3);
        var lCraneRed = MakeLightData("Light_WH_CraneRed", LightFlickerPattern.EmergencyRedPulse, new Color(1.0f, 0.16f, 0.12f, 1f), 0.15f, 0.85f, 9.0f, 0.04f, 0f, 3, freq: 1.5f, shadows: false);
        var lHangarFlicker = MakeLightData("Light_WH_HangarFlicker", LightFlickerPattern.ChaoticFlicker, new Color(0.84f, 0.94f, 1.0f, 1f), 0.18f, 0.64f, 10.0f, 0.08f, 0.12f, 2, freq: 7f, glitch: 0.24f);
        var lWarmSafe = MakeLightData("Light_WH_WarmRespite", LightFlickerPattern.Stable, new Color(1.0f, 0.80f, 0.44f, 1f), 0.56f, 0.62f, 8.5f, 0.03f, 0f, 3);
        var lRailMist = MakeLightData("Light_WH_RailMistBlue", LightFlickerPattern.Stable, new Color(0.46f, 0.70f, 0.92f, 1f), 0.32f, 0.38f, 11.0f, 0f, 0f, 1, shadows: false);

        Transform lightsRoot = Child(atmoRoot, "Lights");
        AddLight(lightsRoot, "Light_GuardPost_Warm", new Vector2(20.5f, 53.0f), lWarmSafe, 0f);
        AddLight(lightsRoot, "Light_Dispatch_Warm", new Vector2(53.0f, 71.5f), lWarmSafe, 0.3f);
        AddLight(lightsRoot, "Light_Mast_West", new Vector2(28.0f, 46.0f), lSodium, 0f);
        AddLight(lightsRoot, "Light_Mast_Crane", new Vector2(53.0f, 44.5f), lSodium, 0.5f);
        AddLight(lightsRoot, "Light_Mast_East", new Vector2(69.0f, 36.0f), lSodium, 1.1f);
        AddLight(lightsRoot, "Light_CraneBeacon_Red", new Vector2(53.0f, 39.5f), lCraneRed, 0f);
        AddLight(lightsRoot, "Light_Hangar2Beacon_Red", new Vector2(89.5f, 31.0f), lCraneRed, 0.8f);
        AddLight(lightsRoot, "Light_Hangar1_Flicker", new Vector2(92.0f, 54.0f), lHangarFlicker, 0.4f);
        AddLight(lightsRoot, "Light_Vault_Flicker", new Vector2(102.0f, 29.0f), lHangarFlicker, 1.2f);
        AddLight(lightsRoot, "Light_RailMist_W", new Vector2(36.0f, 10.0f), lRailMist, 0f);
        AddLight(lightsRoot, "Light_RailMist_E", new Vector2(76.0f, 10.0f), lRailMist, 0.6f);

        // 5 Readable Notes (NoteData SOs)
        var n1 = MakeNote("Note_WH_01_GuardCode", "Записка у ворот терминала",
            "Ключ от поста охраны оставил в ящике у проходной. Внутри на стене щиток — он разом рубит сигнализацию и в диспетчерской, и на складе ценных грузов.");
        var n2 = MakeNote("Note_WH_02_GuardLastStand", "Рапорт дежурного охранника",
            "Отбивались до последнего патрона. Эти твари в бронежилетах грузчиков почти не пробиваются, а на мостках ангара сидят «крикуны» — один крик сгоняет весь двор.");
        var n3 = MakeNote("Note_WH_03_DispatchCrane", "Инструкция диспетчера",
            "Мостовой кран работает на автопилоте с паузами в крайних точках. Рычаг у окна переводит кран в ручной сброс — можно уронить контейнер прямо на патруль. Ключ от склада в сейфе.");
        var n4 = MakeNote("Note_WH_04_RailcarBodies", "Запись на борту вагона",
            "Не выходите на рельсы, когда мигает красный семафор — на уклоне сорвало тормоз у грузового вагона. Вдоль путей можно тихо уйти обратно к главным воротам.");
        var n5 = MakeNote("Note_WH_05_CargoManifest", "Накладная склада ценных грузов",
            "Секция Б: листы жести, болты, приводные ремни и канистры топлива. Осторожнее с разбитыми бочками химии и старыми ящиками — гнилые доски рассыпаются с грохотом.");

        Transform notesRoot = Child(atmoRoot, "Notes");
        PlaceNote(notesRoot, "Note_01_Gate", n1, new Vector2(16.8f, 41.2f));
        PlaceNote(notesRoot, "Note_02_GuardPost", n2, new Vector2(21.5f, 53.2f));
        PlaceNote(notesRoot, "Note_03_Dispatch", n3, new Vector2(56.5f, 72.5f));
        PlaceNote(notesRoot, "Note_04_Railcar", n4, new Vector2(39.0f, 14.0f));
        PlaceNote(notesRoot, "Note_05_Vault", n5, new Vector2(101.0f, 32.0f));

        // 4 Ambient Zones
        var ambWind = MakeAmbient("Ambient_WH_PortWind", "Ночной ветер в порту", AmbientSoundKind.WindOutside, 0.16f, 45f, true);
        var ambCreak = MakeAmbient("Ambient_WH_CraneCreak", "Скрип крана и контейнеров", AmbientSoundKind.MetalCreak, 0.15f, 28f, false, 6f, 14f);
        var ambDrip = MakeAmbient("Ambient_WH_ContainerDrip", "Капли с контейнеров", AmbientSoundKind.DrippingWater, 0.14f, 24f, false, 4f, 9f);
        var ambHorn = MakeAmbient("Ambient_WH_DistantHorn", "Далёкий гудок и радио", AmbientSoundKind.DistantKnocks, 0.14f, 36f, false, 11f, 22f);

        Transform ambRoot = Child(atmoRoot, "AmbientZones");
        PlaceAmbient(ambRoot, "Ambient_PortWind", ambWind, new Vector2(45f, 40f));
        PlaceAmbient(ambRoot, "Ambient_CraneCreak", ambCreak, new Vector2(53f, 39f));
        PlaceAmbient(ambRoot, "Ambient_ContainerDrip", ambDrip, new Vector2(30f, 30f));
        PlaceAmbient(ambRoot, "Ambient_DistantHorn", ambHorn, new Vector2(85f, 40f));

        // 3 Scripted Sound Events
        var evContainer = MakeEvent("Event_WH_ContainerShift", "Скрежет контейнера", 14f, 6.0f, 0.5f, 0.44f, "hit_metal", "Металлический контейнер глухо скрипнул на ветру...");
        var evHorn = MakeEvent("Event_WH_PortHorn", "Далёкий гудок в доке", 13f, 6.5f, 0.4f, 0.42f, "", "Со стороны порта донёсся протяжный гудок...");
        var evCatwalk = MakeEvent("Event_WH_CatwalkClang", "Лязг на металлических мостках", 12f, 5.5f, 0.3f, 0.40f, "hit_metal", "На верхних мостках ангара упала железная балка!");

        Transform evRoot = Child(atmoRoot, "ScriptedEvents");
        PlaceScriptedEvent(evRoot, "Event_ContainerShift", evContainer, new Vector2(31.0f, 38.0f), new Vector2(34.0f, 36.5f));
        PlaceScriptedEvent(evRoot, "Event_PortHorn", evHorn, new Vector2(55.0f, 22.0f), new Vector2(62.0f, 18.0f));
        PlaceScriptedEvent(evRoot, "Event_CatwalkClang", evCatwalk, new Vector2(86.0f, 50.0f), new Vector2(92.0f, 61.0f));
    }

    // ---------------- Van Door, Player, CameraSettings, Pathfinding ----------------

    static void BuildVanDoorAndController(RaidSiteData site)
    {
        var door = new GameObject("WH_VanDoor");
        door.transform.SetParent(levelRoot, false);
        door.transform.position = new Vector2(6.5f, 37.8f);
        door.AddComponent<RaidExitZone>().site = site;

        var ctrl = new GameObject("WH_SiteController");
        ctrl.transform.SetParent(levelRoot, false);
        ctrl.AddComponent<RaidSiteController>().site = site;
    }

    static void SetupPlayerAndCamera(Vector2 spawn)
    {
        var player = GameObject.Find("Player");
        if (player == null) { Debug.LogError("[WarehouseTerminalBuilder] Player not found"); return; }
        player.transform.position = spawn;
        player.transform.rotation = Quaternion.identity;
        foreach (var sr in player.GetComponentsInChildren<SpriteRenderer>(true))
        {
            sr.sortingLayerName = "Characters";
            if (lit != null) sr.sharedMaterial = lit;
            EditorUtility.SetDirty(sr);
        }

        var cam = GameObject.FindWithTag("MainCamera");
        if (cam != null)
        {
            cam.transform.position = new Vector3(spawn.x, spawn.y, cam.transform.position.z);
            var follow = cam.GetComponent<CameraFollow>();
            var raidCamCfg = AssetDatabase.LoadAssetAtPath<CameraSettings>("Assets/Data/Camera/CameraSettings_Raid.asset");
            if (follow != null && raidCamCfg != null)
            {
                var so = new SerializedObject(follow);
                so.FindProperty("settings").objectReferenceValue = raidCamCfg;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    static void SetupPathfinding()
    {
        var grid = Object.FindFirstObjectByType<PathfindingGrid>();
        if (grid == null) { var go = new GameObject("PathfindingGrid"); grid = go.AddComponent<PathfindingGrid>(); }
        var so = new SerializedObject(grid);
        so.FindProperty("gridCenter").vector2Value = new Vector2(60f, 40f);
        so.FindProperty("gridSize").vector2Value = new Vector2(122f, 82f);
        so.FindProperty("autoDetectBounds").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------- EnemyData & Prefab Builders ----------------

    static EnemyData MakeScreamerEnemyData()
    {
        string path = DataDir + "EnemyData_Screamer.asset";
        var ed = LoadOrCreate<EnemyData>(path);
        var so = new SerializedObject(ed);
        so.FindProperty("moveSpeedPatrol").floatValue = 1.6f;
        so.FindProperty("moveSpeedChase").floatValue = 3.8f;
        so.FindProperty("visionConeAngle").floatValue = 115f;
        so.FindProperty("visionRange").floatValue = 10.5f;
        so.FindProperty("loudSoundThreshold").floatValue = 9f;
        so.FindProperty("screamRadius").floatValue = 22f; // Pulls zombies from neighboring sectors!
        so.FindProperty("maxHealth").floatValue = 80f;
        so.FindProperty("attackDamage").floatValue = 18f;
        so.FindProperty("visualScale").floatValue = 0.96f;
        so.FindProperty("tintColor").colorValue = new Color(0.82f, 0.95f, 0.45f, 1f);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ed);
        return ed;
    }

    static GameObject BuildBridgeCranePrefab(TrapData data)
    {
        string path = PrefabDir + "Trap_BridgeCrane.prefab";
        var root = new GameObject("Trap_BridgeCrane");

        var carriage = new GameObject("CraneCarriage");
        carriage.transform.SetParent(root.transform, false);
        var sr = carriage.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Furniture/Warehouse/prop_warehouse_crane_hook.png") ?? square;
        sr.sortingLayerName = "Props"; sr.sortingOrder = 6;
        if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
        carriage.transform.localScale = new Vector3(1.8f / b.x, 3.2f / b.y, 1f);

        var dropped = new GameObject("DroppedContainer");
        dropped.transform.SetParent(root.transform, false);
        dropped.layer = ObstacleLayer;
        var dsr = dropped.AddComponent<SpriteRenderer>();
        dsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Furniture/Warehouse/prop_warehouse_container_red.png") ?? square;
        dsr.sortingLayerName = "Props"; dsr.sortingOrder = 4;
        if (lit != null) dsr.sharedMaterial = lit;
        Vector2 db = dsr.sprite != null ? (Vector2)dsr.sprite.bounds.size : Vector2.one;
        dropped.transform.localScale = new Vector3(4.8f / db.x, 2.6f / db.y, 1f);
        dropped.AddComponent<BoxCollider2D>().size = db;
        dropped.SetActive(false);

        var crane = root.AddComponent<BridgeCraneTrap>();
        crane.data = data; crane.carriageTransform = carriage.transform; crane.droppedContainerVisual = dropped;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject BuildTrapCratePrefab(TrapData data)
    {
        string path = PrefabDir + "Trap_TrapCrate.prefab";
        var root = new GameObject("Trap_TrapCrate"); root.layer = ObstacleLayer;
        var sr = root.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Containers/container_crate_wooden.png") ?? square;
        sr.sortingLayerName = "Items"; sr.sortingOrder = 2;
        if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
        root.transform.localScale = new Vector3(1.1f / b.x, 1.1f / b.y, 1f);
        root.AddComponent<BoxCollider2D>().size = b;
        root.AddComponent<TrapCrate>().data = data;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject BuildRailcarPrefab(TrapData data)
    {
        string path = PrefabDir + "Trap_Railcar.prefab";
        var root = new GameObject("Trap_Railcar");

        var car = new GameObject("FreightRailcar");
        car.transform.SetParent(root.transform, false);
        var sr = car.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Furniture/Warehouse/prop_warehouse_container_red.png") ?? square;
        sr.sortingLayerName = "Props"; sr.sortingOrder = 5;
        if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
        car.transform.localScale = new Vector3(6.2f / b.x, 2.8f / b.y, 1f);

        var rc = root.AddComponent<RailcarHazardTrap>();
        rc.data = data; rc.railcarTransform = car.transform;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject BuildZoneTrapPrefab(string name, TrapData data, string spritePath, Vector2 defaultSize)
    {
        string path = PrefabDir + name + ".prefab";
        var root = new GameObject(name);
        var vis = new GameObject("Visual"); vis.transform.SetParent(root.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath) ?? square;
        sr.sortingLayerName = "Floor"; sr.sortingOrder = 3;
        if (lit != null) sr.sharedMaterial = lit;
        var trap = root.AddComponent<Trap>();
        trap.data = data; trap.size = defaultSize; trap.visual = vis.transform;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject BuildLockedDoorPrefab(string name, TrapData data, string spritePath, Vector2 defaultSize)
    {
        string path = PrefabDir + name + ".prefab";
        var root = new GameObject(name); root.layer = ObstacleLayer;
        root.AddComponent<BoxCollider2D>().size = defaultSize;
        ConfigureShadowBox(root.AddComponent<ShadowCaster2D>(), defaultSize);
        var vis = new GameObject("Visual"); vis.transform.SetParent(root.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath) ?? square;
        sr.sortingLayerName = "Props"; sr.sortingOrder = 4;
        if (lit != null) sr.sharedMaterial = lit;
        var door = root.AddComponent<LockedDoor>();
        door.data = data; door.doorSize = defaultSize; door.visual = vis.transform;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ---------------- Placement & Utility Helpers ----------------

    static Trap PlaceZoneTrap(Transform parent, GameObject prefab, string name, Vector2 pos, float angle, Vector2 size)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name; go.transform.SetParent(parent, false); go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        var trap = go.GetComponent<Trap>();
        var so = new SerializedObject(trap); so.FindProperty("size").vector2Value = size; so.ApplyModifiedPropertiesWithoutUndo();
        return trap;
    }

    static void PlaceLockedDoor(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 size)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name; go.transform.SetParent(parent, false); go.transform.position = pos;
        go.GetComponent<LockedDoor>().doorSize = size;
        var bc = go.GetComponent<BoxCollider2D>(); if (bc != null) bc.size = size;
        var sc = go.GetComponent<ShadowCaster2D>(); if (sc != null) ConfigureShadowBox(sc, size);
    }

    static void PlaceTrapCrate(Transform parent, GameObject prefab, string name, Vector2 pos, ItemData optionalItem)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name; go.transform.SetParent(parent, false); go.transform.position = pos;
        go.GetComponent<TrapCrate>().optionalItem = optionalItem;
    }

    static void PlaceProp(Transform parent, string name, string spPath, Vector2 pos, Vector2 size, float rotDeg, bool solid)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath);
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp != null ? sp : square; sr.sortingLayerName = "Props"; sr.sortingOrder = 2;
        if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
        go.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1f);
        if (solid) { go.layer = ObstacleLayer; go.AddComponent<BoxCollider2D>().size = b; }
    }

    static void PlaceDecal(Transform parent, string name, string spPath, Vector2 pos, Vector2 size, float rotDeg, string layer = "Floor", int order = 2)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath); if (sp == null) return;
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp; sr.sortingLayerName = layer; sr.sortingOrder = order;
        if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sp.bounds.size;
        go.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1f);
    }

    static GameObject PlaceLootContainer(Transform parent, string name, Vector2 pos, Vector2 size, LootTable table, string spPath, bool addHalo)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath) ?? square;
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.transform.position = pos; go.layer = ObstacleLayer;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp; sr.sortingLayerName = "Items"; sr.sortingOrder = 2;
        if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sp.bounds.size;
        go.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1f);
        go.AddComponent<BoxCollider2D>().size = b;
        go.AddComponent<LootContainer>().table = table;
        if (addHalo && circle != null && visualCfg != null)
        {
            var halo = new GameObject("InteractiveHalo"); halo.transform.SetParent(go.transform, false);
            var hsr = halo.AddComponent<SpriteRenderer>();
            hsr.sprite = circle; hsr.color = visualCfg.interactiveHaloColor; hsr.sortingLayerName = "Items"; hsr.sortingOrder = 0;
            if (lit != null) hsr.sharedMaterial = lit;
            Vector2 cb = circle.bounds.size;
            halo.transform.localScale = new Vector3((b.x * 1.45f) / cb.x, (b.y * 1.45f) / cb.y, 1f);
        }
        return go;
    }

    static void PlaceLootVariants(Transform parent, string name, LootTable table, string spPath, params Vector2[] positions)
    {
        var group = Child(parent, name);
        var g = group.gameObject.AddComponent<LootVariantGroup>(); g.activeCount = 1;
        for (int i = 0; i < positions.Length; i++)
            g.variants.Add(PlaceLootContainer(group, name + "_" + (char)('A' + i), positions[i], new Vector2(1.0f, 1.0f), table, spPath, false));
    }

    static void PlacePatrolZombie(Transform zRoot, Transform wpAll, GameObject prefab, string name, ZombieConfig cfg, Vector2[] points)
    {
        var wpRoot = Child(wpAll, "Route_" + name);
        var route = new List<Transform>();
        for (int i = 0; i < points.Length; i++)
        {
            var wp = new GameObject("WP_" + i).transform; wp.SetParent(wpRoot, false); wp.position = points[i]; route.Add(wp);
        }
        Vector2 facing = points.Length > 1 ? (points[1] - points[0]).normalized : Vector2.right;
        PlaceZombie(zRoot, prefab, name, points[0], facing, route, cfg);
    }

    static void PlaceZombie(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 facing, List<Transform> route, ZombieConfig customConfig)
    {
        if (prefab == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name; go.transform.SetParent(parent, false); go.transform.position = pos;

        var so = new SerializedObject(go.GetComponent<ZombieController>());
        if (customConfig != null) so.FindProperty("config").objectReferenceValue = customConfig;
        so.FindProperty("startInPatrol").boolValue = route != null && route.Count > 0;
        so.FindProperty("initialFacingDirection").vector2Value = facing;
        var wp = so.FindProperty("waypoints"); wp.arraySize = route != null ? route.Count : 0;
        for (int i = 0; route != null && i < route.Count; i++) wp.GetArrayElementAtIndex(i).objectReferenceValue = route[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        if (customConfig != null)
        {
            var zh = go.GetComponent<ZombieHealth>();
            if (zh != null) { var hso = new SerializedObject(zh); hso.FindProperty("config").objectReferenceValue = customConfig; hso.ApplyModifiedPropertiesWithoutUndo(); }
            if (customConfig is EnemyData ed && ed.HasFlashlight)
            {
                var lgo = new GameObject("GuardFlashlight"); lgo.transform.SetParent(go.transform, false); lgo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                var l = lgo.AddComponent<Light2D>(); l.lightType = Light2D.LightType.Point; l.color = ed.FlashlightColor; l.intensity = ed.FlashlightIntensity;
                l.pointLightOuterRadius = ed.FlashlightRange; l.pointLightInnerRadius = 0.4f; l.pointLightOuterAngle = ed.FlashlightAngle; l.pointLightInnerAngle = ed.FlashlightAngle * 0.55f;
                l.falloffIntensity = 0.45f; l.shadowsEnabled = true;
            }
        }
        foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
        {
            bool isIcon = sr.gameObject.name.Contains("Alert") || sr.gameObject.name.Contains("Icon") || sr.gameObject.name.Contains("Mark");
            sr.sortingLayerName = isIcon ? "Effects" : "Characters";
            if (!isIcon && lit != null) sr.sharedMaterial = lit;
        }
    }

    static LightFlickerData MakeLightData(string name, LightFlickerPattern pat, Color col, float minI, float maxI, float rad, float humV, float crkV, int prio, float freq = 6f, float glitch = 0.25f, bool shadows = true)
    {
        var d = LoadOrCreate<LightFlickerData>(AtmoDir + "Lights/" + name + ".asset");
        d.pattern = pat; d.lightColor = col; d.minIntensity = minI; d.maxIntensity = maxI;
        d.outerRadius = rad; d.innerRadius = 0.45f; d.shadowsEnabled = shadows; d.shadowIntensity = 0.78f;
        d.frequency = freq; d.glitchChance = glitch; d.humVolume = humV; d.crackleVolume = crkV;
        d.priority = prio; d.cullDistance = 26f; d.sparkVfxId = "trap_electric_sparks";
        EditorUtility.SetDirty(d); return d;
    }

    static void AddLight(Transform parent, string name, Vector2 pos, LightFlickerData data, float phase)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
        var l = go.AddComponent<Light2D>(); l.lightType = Light2D.LightType.Point; l.color = data.lightColor; l.intensity = data.maxIntensity;
        l.pointLightOuterRadius = data.outerRadius; l.pointLightInnerRadius = data.innerRadius; l.shadowsEnabled = data.shadowsEnabled; l.shadowIntensity = data.shadowIntensity;
        var lf = go.AddComponent<LightFlicker>(); lf.data = data; lf.phaseOffset = phase;
    }

    static NoteData MakeNote(string name, string title, string body)
    {
        var n = LoadOrCreate<NoteData>(AtmoDir + "Notes/" + name + ".asset");
        n.noteId = name; n.title = title; n.body = body; n.interactRange = 1.8f; n.promptText = "Нажмите E — прочитать записку";
        EditorUtility.SetDirty(n); return n;
    }

    static void PlaceNote(Transform parent, string name, NoteData data, Vector2 pos)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Decals/Debris/decal_debris_papers.png") ?? square;
        sr.color = new Color(1f, 0.95f, 0.80f, 1f); sr.sortingLayerName = "Items"; sr.sortingOrder = 3;
        if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
        go.transform.localScale = new Vector3(0.70f / b.x, 0.55f / b.y, 1f);
        go.AddComponent<ReadableNote>().data = data;
    }

    static AmbientZoneData MakeAmbient(string name, string zone, AmbientSoundKind kind, float vol, float rad, bool loop, float minI = 4f, float maxI = 10f)
    {
        var a = LoadOrCreate<AmbientZoneData>(AtmoDir + "Ambient/" + name + ".asset");
        a.zoneName = zone; a.soundKind = kind; a.volume = vol; a.radius = rad; a.looping = loop; a.oneShotIntervalMin = minI; a.oneShotIntervalMax = maxI;
        EditorUtility.SetDirty(a); return a;
    }

    static void PlaceAmbient(Transform parent, string name, AmbientZoneData data, Vector2 pos)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
        go.AddComponent<AmbientZone>().data = data;
    }

    static ScriptedSoundEventData MakeEvent(string name, string desc, float soundR, float trigR, float delay, float vol, string vfxId, string hint)
    {
        var e = LoadOrCreate<ScriptedSoundEventData>(AtmoDir + "Events/" + name + ".asset");
        e.eventId = name; e.description = desc; e.soundRadius = soundR; e.triggerRadius = trigR; e.delaySeconds = delay; e.audioVolume = vol; e.vfxId = vfxId; e.subtitleHint = hint;
        EditorUtility.SetDirty(e); return e;
    }

    static void PlaceScriptedEvent(Transform parent, string name, ScriptedSoundEventData data, Vector2 trigPos, Vector2 soundPos)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = trigPos;
        var origin = new GameObject(name + "_Origin"); origin.transform.SetParent(go.transform, false); origin.transform.position = soundPos;
        var trig = go.AddComponent<ScriptedSoundEventTrigger>(); trig.data = data; trig.soundOrigin = origin.transform;
    }

    static void CleanScene(Scene scene)
    {
        var drop = new HashSet<string> { "ExtractionZone", "Walls", "LootContainers", "Environment", "SoundDummies", "Zombies", "Waypoints_Patrol", "Floor", "Global Light 2D" };
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            string n = root.name;
            bool remove = drop.Contains(n) || n.StartsWith("WH_") || n.StartsWith("AB_") || n.StartsWith("CS_") || n.StartsWith("AS_") || n.StartsWith("SM_") || n.StartsWith("GS_")
                          || n.StartsWith("Wall") || n.StartsWith("Box_") || n.StartsWith("Crate") || n.StartsWith("Cabinet") || root.layer == ObstacleLayer;
            if (remove) Object.DestroyImmediate(root);
        }
    }

    static Tilemap NewTilemap(Transform parent, string name, string sortingLayer, int order)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        var tm = go.AddComponent<Tilemap>();
        var tr = go.AddComponent<TilemapRenderer>(); tr.mode = TilemapRenderer.Mode.Chunk; tr.sortingLayerName = sortingLayer; tr.sortingOrder = order;
        if (lit != null) tr.sharedMaterial = lit;
        return tm;
    }

    static void Fill(Tilemap tm, TileBase tile, Rect r)
    {
        for (int x = Mathf.RoundToInt(r.xMin); x < Mathf.RoundToInt(r.xMax); x++)
            for (int y = Mathf.RoundToInt(r.yMin); y < Mathf.RoundToInt(r.yMax); y++)
                tm.SetTile(new Vector3Int(x, y, 0), tile);
    }

    static Tile MakeSpriteTile(string name, string spPath, Color tint, bool solid)
    {
        float ppu = visualCfg != null ? visualCfg.tilemapSpritePpu : 288f;
        var imp = AssetImporter.GetAtPath(spPath) as TextureImporter;
        if (imp != null && Mathf.Abs(imp.spritePixelsPerUnit - ppu) > 0.5f) { imp.spritePixelsPerUnit = ppu; imp.SaveAndReimport(); }
        var t = LoadOrCreate<Tile>(FloorDir + "Tile_WH_" + name + ".asset");
        t.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spPath) ?? square; t.color = tint; t.colliderType = solid ? Tile.ColliderType.Grid : Tile.ColliderType.None;
        EditorUtility.SetDirty(t); return t;
    }

    static WeightedFloorTile MakeWeightedTile(string assetPath, int seed, params (string path, float w, Color tint, bool rot)[] entries)
    {
        float ppu = visualCfg != null ? visualCfg.tilemapSpritePpu : 288f;
        var wt = LoadOrCreate<WeightedFloorTile>(assetPath); wt.seed = seed; wt.colliderType = Tile.ColliderType.None; wt.variants.Clear();
        foreach (var e in entries)
        {
            var imp = AssetImporter.GetAtPath(e.path) as TextureImporter;
            if (imp != null && Mathf.Abs(imp.spritePixelsPerUnit - ppu) > 0.5f) { imp.spritePixelsPerUnit = ppu; imp.SaveAndReimport(); }
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(e.path);
            if (sp != null) wt.variants.Add(new WeightedFloorTile.Variant { sprite = sp, weight = e.w, tint = e.tint, allowRandom90Rotation = e.rot });
        }
        EditorUtility.SetDirty(wt); return wt;
    }

    static void AddShadow(Transform parent, Rect r)
    {
        var go = new GameObject("Shadow"); go.transform.SetParent(parent, false); go.transform.position = r.center;
        ConfigureShadowBox(go.AddComponent<ShadowCaster2D>(), r.size);
    }

    static void ConfigureShadowBox(ShadowCaster2D sc, Vector2 size)
    {
        var so = new SerializedObject(sc); var path = so.FindProperty("m_ShapePath"); if (path == null) return;
        Vector2 h = size * 0.5f; path.arraySize = 4;
        path.GetArrayElementAtIndex(0).vector3Value = new Vector3(-h.x, -h.y, 0f);
        path.GetArrayElementAtIndex(1).vector3Value = new Vector3(-h.x, h.y, 0f);
        path.GetArrayElementAtIndex(2).vector3Value = new Vector3(h.x, h.y, 0f);
        path.GetArrayElementAtIndex(3).vector3Value = new Vector3(h.x, -h.y, 0f);
        var hash = so.FindProperty("m_ShapePathHash"); if (hash != null) hash.intValue = Random.Range(1, int.MaxValue);
        var sil = so.FindProperty("m_UseRendererSilhouette"); if (sil != null) sil.boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void FixAllLightsAndShadowsTargetLayers()
    {
        var allLayers = SortingLayer.layers;
        foreach (var l in Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(l); var prop = so.FindProperty("m_ApplyToSortingLayers");
            if (prop != null) { prop.arraySize = allLayers.Length; for (int i = 0; i < allLayers.Length; i++) prop.GetArrayElementAtIndex(i).intValue = allLayers[i].id; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(l); }
        }
        foreach (var sc in Object.FindObjectsByType<ShadowCaster2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(sc); var prop = so.FindProperty("m_ApplyToSortingLayers");
            if (prop != null) { prop.arraySize = allLayers.Length; for (int i = 0; i < allLayers.Length; i++) prop.GetArrayElementAtIndex(i).intValue = allLayers[i].id; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(sc); }
        }
    }

    static TrapData MakeTrap(string name, System.Action<TrapData> configure)
    {
        var t = LoadOrCreate<TrapData>(TrapDir + name + ".asset"); configure(t); EditorUtility.SetDirty(t); return t;
    }

    static LootTable MakeLootTable(string name, params ItemData[] items)
    {
        var t = LoadOrCreate<LootTable>(LootDir + "Loot_" + name + ".asset");
        t.interactRange = 1.6f; t.searchTime = 1.5f; t.searchNoiseRadius = 3f; t.noiseInterval = 0.75f;
        t.items.Clear(); foreach (var i in items) if (i != null) t.items.Add(i);
        EditorUtility.SetDirty(t); return t;
    }

    static ItemData Existing(string name) => AssetDatabase.LoadAssetAtPath<ItemData>(ItemsDir + "Item_" + name + ".asset");

    static ItemData CreateItem(string file, string display, Color color, ItemCategory cat, int maxStack)
    {
        string path = ItemsDir + "Item_" + file + ".asset";
        var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
        if (item == null) { item = ScriptableObject.CreateInstance<ItemData>(); AssetDatabase.CreateAsset(item, path); }
        item.displayName = display; item.color = color; item.slotsTaken = 1; item.category = cat; item.stackable = maxStack > 1; item.maxStack = maxStack;
        EditorUtility.SetDirty(item); return item;
    }

    static void AddToBuildSettings()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (var s in scenes) if (s.path == ScenePath) return;
        scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null) { a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, path); }
        return a;
    }

    static void EnsureDirs(params string[] dirs) { foreach (var d in dirs) System.IO.Directory.CreateDirectory(d.TrimEnd('/')); }
    static Transform Child(Transform p, string name) { var g = new GameObject(name); g.transform.SetParent(p, false); return g.transform; }
}
