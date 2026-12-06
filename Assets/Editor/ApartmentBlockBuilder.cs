using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Builds Assets/Scenes/ApartmentBlock.unity (GDD 5.3 building 3: Residential Block "Panelka")
// 4 distinct floors + basement + roof (each ~50x30 tiles), ring corridors, 2 staircases, fire escape,
// noisy elevator shaft ladder-rungs, BuildingDifficultyData, 12 enemies, 5 trap types, 2 locked doors,
// 0 alarms, roof scouting viewpoint (early map reveal), 4 notes, 8 mini-stories, 3 scripted sound events.
// Menu: DeadQuiet > Build ApartmentBlock Scene
public static class ApartmentBlockBuilder
{
    const string ScenePath = "Assets/Scenes/ApartmentBlock.unity";
    const string ProtoPath = "Assets/Scenes/Prototype.unity";
    const string DataDir = "Assets/Data/ApartmentBlock/";
    const string TrapDir = "Assets/Data/ApartmentBlock/Traps/";
    const string LootDir = "Assets/Data/ApartmentBlock/Loot/";
    const string AtmoDir = "Assets/Data/ApartmentBlock/Atmosphere/";
    const string FloorDir = "Assets/Data/ApartmentBlock/FloorTiles/";
    const string PrefabDir = "Assets/Prefabs/Traps/";
    const string ItemsDir = "Assets/Data/Items/";
    const string LitMaterialGuid = "8302a079eb1a6da4d8aeb352f26b971d";
    const int ObstacleLayer = 6;

    // 3x2 grid of 50x30 floor zones with 12-tile dark gaps
    static readonly Vector2Int F1 = new Vector2Int(0, 0);
    static readonly Vector2Int F2 = new Vector2Int(62, 0);
    static readonly Vector2Int F3 = new Vector2Int(124, 0);
    static readonly Vector2Int B0 = new Vector2Int(0, 42);    // Basement
    static readonly Vector2Int F4 = new Vector2Int(62, 42);
    static readonly Vector2Int RF = new Vector2Int(124, 42);  // Roof

    static Sprite square, circle;
    static Material lit;
    static VisualDressingConfig visualCfg;
    static Transform levelRoot;
    static Tilemap floorMap, wallMap;
    static Tile tWallConcrete, tWallInner;
    static Transform shadowRoot;

    static Rect R(float x0, float y0, float x1, float y1) => new Rect(x0, y0, x1 - x0, y1 - y0);
    static Vector2 P(Vector2Int o, float x, float y) => new Vector2(o.x + x, o.y + y);

    [MenuItem("DeadQuiet/Build ApartmentBlock Scene")]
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

        var building = AssetDatabase.LoadAssetAtPath<BuildingData>("Assets/Data/Map/Buildings/Building_panelka.asset");
        ItemData wire = Existing("Wire");
        ItemData fuse = Existing("Fuse");
        ItemData bandage = Existing("Bandage");
        ItemData repairKit = Existing("RepairKit");
        ItemData cutters = Existing("WireCutters");
        ItemData lockpick = Existing("Lockpick") ?? CreateItem("Lockpick", "Отмычка", new Color(0.85f, 0.80f, 0.45f), ItemCategory.Misc, 3);
        ItemData bottle = AssetDatabase.LoadAssetAtPath<ItemData>(ItemsDir + "Item_ThrowBottle.asset");
        ItemData battery = CreateItem("Battery", "Батарейка", new Color(0.30f, 0.72f, 0.85f), ItemCategory.CraftingMaterial, 6);
        ItemData cannedFood = CreateItem("CannedFood", "Консервы", new Color(0.76f, 0.44f, 0.24f), ItemCategory.Misc, 4);
        ItemData aptKey = CreateItem("Apartment203Key", "Ключ от кв. 203", new Color(0.95f, 0.82f, 0.26f), ItemCategory.Misc, 1);

        if (building != null)
        {
            building.raidSceneName = "ApartmentBlock";
            building.difficulty = "Низкая–Средняя";
            building.dangerLevel = 2;
            building.intel = "Много этажей, сломанные ступени, запертые двери.";
            if (wire != null) building.mainGoal = wire;
            // GDD 5.2 Level 2 buildings revealed early from the Roof viewpoint
            building.revealsBuildingIds.Clear();
            building.revealsBuildingIds.Add("hospital");
            building.revealsBuildingIds.Add("monolit");
            EditorUtility.SetDirty(building);
        }

        var difficulty = LoadOrCreate<BuildingDifficultyData>(DataDir + "BuildingDifficultyData_ApartmentBlock.asset");
        difficulty.buildingId = "panelka";
        difficulty.displayName = "Жилой дом «Панелька»";
        difficulty.areaTiles = new Vector2Int(50, 30);
        difficulty.targetEnemyCount = 12;
        difficulty.trapTypesCount = 5;
        difficulty.lockedDoorsCount = 2;
        difficulty.alarmsCount = 0;
        difficulty.routesToGoal = 3;
        difficulty.enemyHealthMultiplier = 0.95f;
        difficulty.enemyVisionRangeMultiplier = 0.95f;
        difficulty.enemyHearingMultiplier = 1.00f;
        difficulty.enemySpeedMultiplier = 0.95f;
        difficulty.enemyDamageMultiplier = 0.90f;
        EditorUtility.SetDirty(difficulty);

        // ---- 2. TrapData SOs & Prefabs (5 types) ----
        TrapData brokenStepsData = MakeTrap("TrapData_BrokenSteps", t =>
        {
            t.displayName = "Сломанные ступени";
            t.noiseRadius = 8f;
            t.damage = 12f;
            t.firedMessage = "Сломанная ступень провалилась! (шум 8 м)";
            t.emitAtPlayer = true;
            t.crouchSafe = false;
            t.rearmDelay = 1.6f;
            t.idleColor = new Color(0.88f, 0.84f, 0.78f, 0.95f);
            t.firedColor = new Color(0.75f, 0.55f, 0.45f, 1f);
            t.vfxId = "trap_debris_dust";
        });

        TrapData aptLock1Data = MakeTrap("TrapData_AptDoorLock_203", t =>
        {
            t.displayName = "Дверь кв. 203";
            t.noiseRadius = 0f;
            t.keyItem = aptKey;
            t.keyUnlockTime = 0.5f;
            t.consumeKey = false;
            t.disarmItem = lockpick;
            t.consumeDisarmItem = true;
            t.disarmHoldTime = 1.8f;
            t.disarmRange = 1.8f;
            t.allowForceBreak = true;
            t.crowbarItem = repairKit;
            t.crowbarBreakHoldTime = 1.4f;
            t.crowbarBreakNoiseRadius = 8f;
            t.forceBreakHoldTime = 2.4f;
            t.forceBreakNoiseRadius = 14f;
            t.idleColor = new Color(0.95f, 0.85f, 0.72f, 1f);
            t.disarmedColor = new Color(0.45f, 0.65f, 0.45f, 0.30f);
        });

        TrapData aptLock2Data = MakeTrap("TrapData_AptDoorLock_304", t =>
        {
            t.displayName = "Дверь кв. 304";
            t.noiseRadius = 0f;
            t.keyItem = null;
            t.disarmItem = lockpick;
            t.consumeDisarmItem = true;
            t.disarmHoldTime = 2.0f;
            t.disarmRange = 1.8f;
            t.allowForceBreak = true;
            t.crowbarItem = repairKit;
            t.crowbarBreakHoldTime = 1.4f;
            t.crowbarBreakNoiseRadius = 8f;
            t.forceBreakHoldTime = 2.5f;
            t.forceBreakNoiseRadius = 14f;
            t.idleColor = new Color(0.95f, 0.82f, 0.68f, 1f);
            t.disarmedColor = new Color(0.45f, 0.65f, 0.45f, 0.30f);
        });

        TrapData slammingData = MakeTrap("TrapData_SlammingDoor", t =>
        {
            t.displayName = "Коридорная дверь";
            t.noiseRadius = 10f;
            t.damage = 0f;
            t.firedMessage = "Коридорная дверь громко захлопнулась! (10 м)";
            t.slamDelay = 0.35f;
            t.rearmDelay = 3.5f;
            t.disarmRange = 1.8f;
            t.disarmedColor = new Color(0.75f, 0.72f, 0.65f, 0.45f);
            t.firedColor = new Color(0.85f, 0.62f, 0.45f, 1f);
            t.vfxId = "hit_wood";
        });

        TrapData tripwireData = MakeTrap("TrapData_AptTripwire", t =>
        {
            t.displayName = "Растяжка с банками и кастрюлями";
            t.noiseRadius = 12f;
            t.damage = 0f;
            t.firedMessage = "Зазвенели банки и кастрюли на растяжке! (12 м)";
            t.emitAtPlayer = true;
            t.crouchSafe = true;
            t.triggerOnce = true;
            t.canBeDisarmed = true;
            t.disarmItem = cutters;
            t.consumeDisarmItem = true;
            t.disarmHoldTime = 1.8f;
            t.disarmRange = 1.7f;
            t.idleColor = new Color(0.95f, 0.82f, 0.35f, 0.9f);
            t.firedColor = new Color(0.95f, 0.30f, 0.20f, 0.9f);
            t.disarmedColor = new Color(0.35f, 0.72f, 0.40f, 0.45f);
            t.vfxId = "hit_metal";
        });

        TrapData shaftData = MakeTrap("TrapData_ElevatorShaft", t =>
        {
            t.displayName = "Шахта лифта";
            t.noiseRadius = 12f;
            t.damage = 28f;
            t.firedMessage = "Вы сорвались в шахту лифта!";
            t.emitAtPlayer = true;
            t.rearmDelay = 2.0f;
            t.holeDustInterval = 4.0f;
            t.idleColor = new Color(0.45f, 0.45f, 0.50f, 1f);
            t.vfxId = "trap_debris_dust";
        });

        GameObject brokenStepsPrefab = BuildZoneTrapPrefab("Trap_BrokenSteps", brokenStepsData, "Assets/Sprites/Floors/floor_rubble_bricks.png", new Vector2(1.8f, 2.0f));
        GameObject aptLock1Prefab = BuildLockedDoorPrefab("Trap_AptLockedDoor_203", aptLock1Data, "Assets/Sprites/Doors/door_wooden_closed_01.png", new Vector2(1.0f, 2.0f));
        GameObject aptLock2Prefab = BuildLockedDoorPrefab("Trap_AptLockedDoor_304", aptLock2Data, "Assets/Sprites/Doors/door_wooden_closed_02.png", new Vector2(1.0f, 2.0f));
        GameObject slammingPrefab = BuildSlammingDoorPrefab(slammingData);
        GameObject tripwirePrefab = BuildZoneTrapPrefab("Trap_AptTripwire", tripwireData, "Assets/Sprites/Traps/trap_barbed_wire_coil_01.png", new Vector2(2.2f, 0.9f));
        GameObject shaftPrefab = BuildShaftFallPrefab(shaftData);

        // ---- 3. Transition & Viewpoint & Site Data ----
        var stairsData = LoadOrCreate<FloorTransitionData>(DataDir + "Transition_Stairs.asset");
        stairsData.interactRange = 1.8f; stairsData.fadeOutSeconds = 0.15f; stairsData.fadeInSeconds = 0.18f;
        stairsData.transitionNoiseRadius = 0f; stairsData.defaultPrompt = "[E] Лестница";
        EditorUtility.SetDirty(stairsData);

        var fireEscapeData = LoadOrCreate<FloorTransitionData>(DataDir + "Transition_FireEscape.asset");
        fireEscapeData.interactRange = 1.8f; fireEscapeData.fadeOutSeconds = 0.16f; fireEscapeData.fadeInSeconds = 0.18f;
        fireEscapeData.transitionNoiseRadius = 3.5f; fireEscapeData.defaultPrompt = "[E] Пожарная лестница";
        EditorUtility.SetDirty(fireEscapeData);

        var shaftLadderData = LoadOrCreate<FloorTransitionData>(DataDir + "Transition_ElevatorLadder.asset");
        shaftLadderData.interactRange = 1.8f; shaftLadderData.fadeOutSeconds = 0.14f; shaftLadderData.fadeInSeconds = 0.16f;
        shaftLadderData.transitionNoiseRadius = 8.5f; shaftLadderData.defaultPrompt = "[E] Скобы шахты лифта (шумно)";
        EditorUtility.SetDirty(shaftLadderData);

        var roofVpData = LoadOrCreate<RoofViewpointData>(DataDir + "RoofViewpointData_ApartmentBlock.asset");
        roofVpData.sourceBuilding = building;
        roofVpData.interactRange = 2.2f;
        roofVpData.scoutHoldTime = 1.4f;
        roofVpData.promptText = "Удерживайте [E] — осмотреть окрестности с крыши";
        roofVpData.completedMessage = "С крыши замечены новые здания! Вернитесь в фургон, чтобы отметить их на карте.";
        roofVpData.alreadyUsedPrompt = "Окрестности уже осмотрены (вернитесь в фургон)";
        EditorUtility.SetDirty(roofVpData);

        var site = LoadOrCreate<RaidSiteData>(DataDir + "RaidSiteData_ApartmentBlock.asset");
        site.building = building;
        site.difficulty = difficulty;
        EditorUtility.SetDirty(site);

        var hintData = LoadOrCreate<TutorialHintData>(DataDir + "TutorialHints_ApartmentBlock.asset");
        hintData.hints.Clear();
        hintData.hints.Add(new TutorialHintData.Hint
        {
            id = "ab_broken_steps",
            text = "Сломанные ступени шумят. Иди по краю",
            seconds = 6.5f
        });
        EditorUtility.SetDirty(hintData);

        // ---- 4. Scene Root & Tilemaps (all 6 unique floors) ----
        levelRoot = new GameObject("AB_Level").transform;
        BuildTilemapsAndLayouts();

        // ---- 5. Portals connecting all 3 vertical routes (Main Stairs x2, Fire Escape, Elevator Shaft Ladder) ----
        BuildFloorPortals(stairsData, fireEscapeData, shaftLadderData);

        // ---- 6. Props, Furniture & 8 Mini-Stories ----
        BuildPropsAndStories(roofVpData);

        // ---- 7. Traps & Tutorial Hint ----
        BuildTraps(brokenStepsPrefab, aptLock1Prefab, aptLock2Prefab, slammingPrefab, tripwirePrefab, shaftPrefab, hintData);

        // ---- 8. Loot (room-specific + 2 variants) ----
        BuildLoot(wire, fuse, battery, aptKey, bandage, cannedFood, lockpick, cutters, repairKit, bottle);

        // ---- 9. 12 Enemies (existing Zombie prefab, manual patrol routes) ----
        BuildEnemies();

        // ---- 10. Atmosphere: Lighting (<= 8 active), 4 Notes, 4 Ambient, 3 Scripted Events ----
        BuildAtmosphere();

        // ---- 11. Van Door, Site Controller, Player, CameraSettings, Pathfinding ----
        BuildVanDoorAndController(site);
        SetupPlayerAndCamera(P(F1, 6.0f, 11.2f));
        SetupPathfinding();
        FixAllLightsAndShadowsTargetLayers();

        AddToBuildSettings();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[ApartmentBlockBuilder] Built ApartmentBlock scene (4 floors + basement + roof, 12 enemies, 5 trap types, roof scouting).");
    }

    // ---------------- Tilemaps & Distinct Layouts Per Floor ----------------

    static void BuildTilemapsAndLayouts()
    {
        var gridGo = new GameObject("AB_Grid");
        gridGo.transform.SetParent(levelRoot, false);
        gridGo.AddComponent<Grid>().cellSize = Vector3.one;

        floorMap = NewTilemap(gridGo.transform, "Floor", "Floor", 0);
        wallMap = NewTilemap(gridGo.transform, "Walls", "Walls", 0);
        shadowRoot = Child(levelRoot, "AB_WallShadows");

        tWallConcrete = MakeSpriteTile("Wall_Concrete", "Assets/Sprites/Walls/wall_concrete_straight_01.png", new Color(0.70f, 0.72f, 0.76f, 1f), true);
        tWallInner = MakeSpriteTile("Wall_Inner", "Assets/Sprites/Walls/wall_concrete_cracked.png", new Color(0.78f, 0.76f, 0.72f, 1f), true);

        var wfAsphalt = MakeWeightedTile(FloorDir + "WF_AB_Asphalt.asset", 301,
            ("Assets/Sprites/Floors/floor_asphalt_cracked.png", 4f, new Color(0.72f, 0.74f, 0.78f, 1f), true),
            ("Assets/Art/Exterior/Ground/ext_floor_sidewalk_cracked.png", 1.5f, new Color(0.74f, 0.75f, 0.76f, 1f), true));

        var wfCorridor = MakeWeightedTile(FloorDir + "WF_AB_Corridor.asset", 302,
            ("Assets/Sprites/Floors/floor_concrete_smooth.png", 4f, new Color(0.76f, 0.78f, 0.82f, 1f), false),
            ("Assets/Sprites/Floors/floor_concrete_cracked.png", 2f, new Color(0.72f, 0.74f, 0.78f, 1f), true));

        var wfWood = MakeWeightedTile(FloorDir + "WF_AB_Parquet.asset", 303,
            ("Assets/Sprites/Floors/floor_wooden_planks.png", 5f, new Color(0.88f, 0.80f, 0.68f, 1f), false),
            ("Assets/Sprites/Floors/floor_wooden_planks.png", 2f, new Color(0.80f, 0.72f, 0.60f, 1f), false));

        var wfLinoleum = MakeWeightedTile(FloorDir + "WF_AB_Linoleum.asset", 304,
            ("Assets/Sprites/Floors/floor_linoleum_dirty.png", 4f, new Color(0.86f, 0.84f, 0.78f, 1f), false),
            ("Assets/Sprites/Floors/floor_tile_checkered_dirty.png", 1.5f, new Color(0.82f, 0.82f, 0.80f, 1f), false));

        var wfKitchenTile = MakeWeightedTile(FloorDir + "WF_AB_KitchenTile.asset", 305,
            ("Assets/Sprites/Floors/floor_tile_checkered_dirty.png", 4f, new Color(0.88f, 0.90f, 0.88f, 1f), false),
            ("Assets/Sprites/Floors/floor_tile_hospital_mint.png", 2f, new Color(0.82f, 0.88f, 0.86f, 1f), false));

        var wfBasement = MakeWeightedTile(FloorDir + "WF_AB_Basement.asset", 306,
            ("Assets/Sprites/Floors/floor_concrete_stained.png", 4f, new Color(0.54f, 0.56f, 0.60f, 1f), true),
            ("Assets/Sprites/Floors/floor_concrete_cracked.png", 2f, new Color(0.48f, 0.50f, 0.54f, 1f), true));

        var wfRoof = MakeWeightedTile(FloorDir + "WF_AB_Roof.asset", 307,
            ("Assets/Sprites/Floors/floor_asphalt_cracked.png", 4f, new Color(0.62f, 0.64f, 0.68f, 1f), true),
            ("Assets/Sprites/Floors/floor_concrete_cracked.png", 2f, new Color(0.66f, 0.68f, 0.72f, 1f), true));

        wallMap.gameObject.layer = ObstacleLayer;
        var rb = wallMap.gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Static;
        var composite = wallMap.gameObject.AddComponent<CompositeCollider2D>();
        composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        var tc = wallMap.gameObject.AddComponent<TilemapCollider2D>();
        tc.compositeOperation = Collider2D.CompositeOperation.Merge;

        // --- FLOOR 1 (Lobby + Van Yard + 4 distinct apartments: 101 Studio, 102 2-Room, 103 Communal, 104 Corner) ---
        Fill(floorMap, wfAsphalt, R(F1.x, F1.y, F1.x + 12, F1.y + 30));
        Fill(floorMap, wfCorridor, R(F1.x + 11, F1.y + 1, F1.x + 49, F1.y + 29));
        Fill(floorMap, wfWood, R(F1.x + 12, F1.y + 21, F1.x + 28, F1.y + 29));      // Apt 101 (NW)
        Fill(floorMap, wfKitchenTile, R(F1.x + 22, F1.y + 25, F1.x + 28, F1.y + 29));
        Fill(floorMap, wfLinoleum, R(F1.x + 29, F1.y + 21, F1.x + 48, F1.y + 29));  // Apt 102 (NE 2-room)
        Fill(floorMap, wfWood, R(F1.x + 12, F1.y + 1, F1.x + 26, F1.y + 9));        // Apt 103 (SW studio)
        Fill(floorMap, wfKitchenTile, R(F1.x + 27, F1.y + 1, F1.x + 48, F1.y + 9)); // Apt 104 (SE communal)

        AddZoneOuterWalls(F1, 11, 49, 1, 29, westGapY0: 13, westGapY1: 17, eastBalconyGap: true);
        AddOuterLotWalls(F1, 0, 12, 0, 30);
        AddCentralCoreWalls(F1, hasElevatorOpenLedge: false);
        // Distinct F1 apartment walls
        AddWall(F1, 12, 20, 19, 21, true); AddWall(F1, 21, 20, 35, 21, true); AddWall(F1, 37, 20, 48, 21, true); // North apt row
        AddWall(F1, 28, 21, 29, 29, true); // Divider 101 | 102
        AddWall(F1, 38, 21, 39, 25, true); // Interior wall inside 102 (2-room)
        AddWall(F1, 12, 9, 17, 10, true); AddWall(F1, 19, 9, 32, 10, true); AddWall(F1, 34, 9, 48, 10, true); // South apt row
        AddWall(F1, 26, 1, 27, 9, true);   // Divider 103 | 104
        AddWall(F1, 37, 1, 38, 6, true);   // Communal room partition in 104

        // --- FLOOR 2 (5 distinct apartments: 201 Studio, 202 Barricaded, 203 Locked, 204 Kids' Room, 205 Balcony) ---
        Fill(floorMap, wfCorridor, R(F2.x + 1, F2.y + 1, F2.x + 49, F2.y + 29));
        Fill(floorMap, wfWood, R(F2.x + 2, F2.y + 21, F2.x + 18, F2.y + 29));       // Apt 201
        Fill(floorMap, wfLinoleum, R(F2.x + 19, F2.y + 21, F2.x + 34, F2.y + 29));  // Apt 202 (Barricaded!)
        Fill(floorMap, wfWood, R(F2.x + 35, F2.y + 21, F2.x + 48, F2.y + 29));      // Apt 203 (Locked #1)
        Fill(floorMap, wfWood, R(F2.x + 2, F2.y + 1, F2.x + 24, F2.y + 9));         // Apt 204 (Kids' Room)
        Fill(floorMap, wfKitchenTile, R(F2.x + 25, F2.y + 1, F2.x + 48, F2.y + 9)); // Apt 205 (Kitchen + Balcony)

        AddZoneOuterWalls(F2, 1, 49, 1, 29, westGapY0: -1, westGapY1: -1, eastBalconyGap: true);
        AddCentralCoreWalls(F2, hasElevatorOpenLedge: true);
        // Distinct F2 apartment walls (3 north apts, 2 south apts)
        AddWall(F2, 2, 20, 10, 21, true); AddWall(F2, 12, 20, 24, 21, true); AddWall(F2, 26, 20, 40, 21, true); AddWall(F2, 42, 20, 48, 21, true);
        AddWall(F2, 18, 21, 19, 29, true); AddWall(F2, 34, 21, 35, 29, true);
        AddWall(F2, 2, 9, 12, 10, true); AddWall(F2, 14, 9, 31, 10, true); AddWall(F2, 33, 9, 48, 10, true);
        AddWall(F2, 24, 1, 25, 9, true);
        // Locked door #1 frame at Apt 203 entrance (x 40..42, y 20) -> left open for LockedDoor prefab!

        // --- FLOOR 3 (5 distinct apartments: 301 Blue TV, 302 Communal, 303 Evac Trail, 304 Locked #2, 305 West Flat) ---
        Fill(floorMap, wfCorridor, R(F3.x + 1, F3.y + 1, F3.x + 49, F3.y + 29));
        Fill(floorMap, wfLinoleum, R(F3.x + 2, F3.y + 21, F3.x + 22, F3.y + 29));   // Apt 301 (Blue TV)
        Fill(floorMap, wfKitchenTile, R(F3.x + 23, F3.y + 21, F3.x + 48, F3.y + 29)); // Apt 302 (Communal)
        Fill(floorMap, wfWood, R(F3.x + 2, F3.y + 1, F3.x + 18, F3.y + 9));         // Apt 303 (Evac Trail)
        Fill(floorMap, wfWood, R(F3.x + 19, F3.y + 1, F3.x + 34, F3.y + 9));        // Apt 304 (Locked #2)
        Fill(floorMap, wfLinoleum, R(F3.x + 35, F3.y + 1, F3.x + 48, F3.y + 9));    // Apt 305 (SE flat)

        AddZoneOuterWalls(F3, 1, 49, 1, 29, westGapY0: -1, westGapY1: -1, eastBalconyGap: true);
        AddCentralCoreWalls(F3, hasElevatorOpenLedge: true);
        // Distinct F3 apartment walls (2 north apts, 3 south apts)
        AddWall(F3, 2, 20, 14, 21, true); AddWall(F3, 16, 20, 32, 21, true); AddWall(F3, 34, 20, 48, 21, true);
        AddWall(F3, 22, 21, 23, 29, true); AddWall(F3, 35, 24, 36, 29, true);
        AddWall(F3, 2, 9, 8, 10, true); AddWall(F3, 10, 9, 25, 10, true); AddWall(F3, 27, 9, 41, 10, true); AddWall(F3, 43, 9, 48, 10, true);
        AddWall(F3, 18, 1, 19, 9, true); AddWall(F3, 34, 1, 35, 9, true);
        // Locked door #2 at Apt 304 entrance (x 25..27, y 9)

        // --- FLOOR 4 (4 larger attic/penthouse flats + Red Roof Access) ---
        Fill(floorMap, wfCorridor, R(F4.x + 1, F4.y + 1, F4.x + 49, F4.y + 29));
        Fill(floorMap, wfWood, R(F4.x + 2, F4.y + 21, F4.x + 25, F4.y + 29));       // Apt 401 (Radio flat)
        Fill(floorMap, wfKitchenTile, R(F4.x + 26, F4.y + 21, F4.x + 48, F4.y + 29)); // Apt 402 (Electrical/Main Goal)
        Fill(floorMap, wfLinoleum, R(F4.x + 2, F4.y + 1, F4.x + 28, F4.y + 9));     // Apt 403 (Storage flat)
        Fill(floorMap, wfWood, R(F4.x + 29, F4.y + 1, F4.x + 48, F4.y + 9));        // Apt 404 (SE flat)

        AddZoneOuterWalls(F4, 1, 49, 1, 29, westGapY0: -1, westGapY1: -1, eastBalconyGap: true);
        AddCentralCoreWalls(F4, hasElevatorOpenLedge: true);
        AddWall(F4, 2, 20, 12, 21, true); AddWall(F4, 14, 20, 36, 21, true); AddWall(F4, 38, 20, 48, 21, true);
        AddWall(F4, 25, 21, 26, 29, true);
        AddWall(F4, 2, 9, 15, 10, true); AddWall(F4, 17, 9, 38, 10, true); AddWall(F4, 40, 9, 48, 10, true);
        AddWall(F4, 28, 1, 29, 9, true);

        // --- BASEMENT (Подвал с кладовками) ---
        Fill(floorMap, wfBasement, R(B0.x + 1, B0.y + 1, B0.x + 49, B0.y + 29));
        AddZoneOuterWalls(B0, 1, 49, 1, 29, westGapY0: -1, westGapY1: -1, eastBalconyGap: false);
        // 4 storage rooms (кладовки) north & south of central basement corridor
        AddWall(B0, 2, 18, 10, 19, true); AddWall(B0, 12, 18, 26, 19, true); AddWall(B0, 28, 18, 48, 19, true);
        AddWall(B0, 19, 19, 20, 29, true); AddWall(B0, 35, 19, 36, 29, true);
        AddWall(B0, 2, 10, 14, 11, true); AddWall(B0, 16, 10, 32, 11, true); AddWall(B0, 34, 10, 48, 11, true);
        AddWall(B0, 24, 1, 25, 10, true);

        // --- ROOF (Крыша) ---
        Fill(floorMap, wfRoof, R(RF.x + 1, RF.y + 1, RF.x + 49, RF.y + 29));
        AddZoneOuterWalls(RF, 1, 49, 1, 29, westGapY0: -1, westGapY1: -1, eastBalconyGap: false);
        // Roof stairwell penthouse box around hatch
        AddWall(RF, 14, 12, 22, 13, true); AddWall(RF, 14, 18, 22, 19, true); AddWall(RF, 14, 13, 15, 18, true);
    }

    static void AddOuterLotWalls(Vector2Int o, int x0, int x1, int y0, int y1)
    {
        AddWall(o, x0, y0, x1, y0 + 1, false);
        AddWall(o, x0, y1 - 1, x1, y1, false);
        AddWall(o, x0, y0 + 1, x0 + 1, y1 - 1, false);
    }

    static void AddZoneOuterWalls(Vector2Int o, int x0, int x1, int y0, int y1, int westGapY0, int westGapY1, bool eastBalconyGap)
    {
        AddWall(o, x0, y0, x1, y0 + 1, false);
        AddWall(o, x0, y1 - 1, x1, y1, false);
        if (westGapY0 > 0)
        {
            AddWall(o, x0, y0 + 1, x0 + 1, westGapY0, false);
            AddWall(o, x0, westGapY1, x0 + 1, y1 - 1, false);
        }
        else
        {
            AddWall(o, x0, y0 + 1, x0 + 1, y1 - 1, false);
        }
        if (eastBalconyGap)
        {
            // Fire escape balcony door at y 14..16 on east wall (closed perimeter behind balcony at x=49)
            AddWall(o, x1 - 1, y0 + 1, x1, y1 - 1, false);
        }
        else
        {
            AddWall(o, x1 - 1, y0 + 1, x1, y1 - 1, false);
        }
    }

    // Central stairwell + elevator shaft core creating the ring corridor around (x 18..34, y 12..18)
    static void AddCentralCoreWalls(Vector2Int o, bool hasElevatorOpenLedge)
    {
        AddWall(o, 19, 17, 33, 18, true); // North core wall
        if (hasElevatorOpenLedge)
        {
            // South core wall with open elevator shaft doorway at x 25..27!
            AddWall(o, 19, 12, 25, 13, true);
            AddWall(o, 27, 12, 33, 13, true);
        }
        else
        {
            AddWall(o, 19, 12, 33, 13, true);
        }
        AddWall(o, 19, 13, 20, 17, true);
        AddWall(o, 32, 13, 33, 17, true);
    }

    static void AddWall(Vector2Int o, int x0, int y0, int x1, int y1, bool inner)
    {
        Rect r = R(o.x + x0, o.y + y0, o.x + x1, o.y + y1);
        Fill(wallMap, inner ? tWallInner : tWallConcrete, r);
        AddShadow(shadowRoot, r);
    }

    // ---------------- Floor Portals (3 vertical routes: Main Stairs x2, Fire Escape, Elevator Shaft) ----------------

    static void BuildFloorPortals(FloorTransitionData stairs, FloorTransitionData fireEscape, FloorTransitionData shaftLadder)
    {
        Transform portalRoot = Child(levelRoot, "AB_Portals");

        // Route 1A: West Main Staircase (F1 <-> F2 <-> F3 <-> F4 <-> Roof)
        LinkPair(portalRoot, "StairsW_F1_F2", P(F1, 16.5f, 15.0f), P(F2, 16.5f, 15.0f), stairs, "[E] Лестница (запад) → 2 этаж", "[E] Лестница (запад) → 1 этаж", "2-й этаж", "1-й этаж");
        LinkPair(portalRoot, "StairsW_F2_F3", P(F2, 16.5f, 18.5f), P(F3, 16.5f, 15.0f), stairs, "[E] Лестница (запад) → 3 этаж", "[E] Лестница (запад) → 2 этаж", "3-й этаж", "2-й этаж");
        LinkPair(portalRoot, "StairsW_F3_F4", P(F3, 16.5f, 18.5f), P(F4, 16.5f, 15.0f), stairs, "[E] Лестница (запад) → 4 этаж", "[E] Лестница (запад) → 3 этаж", "4-й этаж", "3-й этаж");
        LinkPair(portalRoot, "StairsW_F4_Roof", P(F4, 16.5f, 18.5f), P(RF, 17.5f, 15.5f), stairs, "[E] Выход на крышу", "[E] Спуститься на 4 этаж", "Крыша «Панельки»", "4-й этаж");

        // Route 1B: East Main Staircase (F1 <-> F2 <-> F3 <-> F4) + Basement stairs (F1 <-> Basement)
        LinkPair(portalRoot, "StairsE_F1_F2", P(F1, 35.5f, 15.0f), P(F2, 35.5f, 15.0f), stairs, "[E] Лестница (восток) → 2 этаж", "[E] Лестница (восток) → 1 этаж", "2-й этаж", "1-й этаж");
        LinkPair(portalRoot, "StairsE_F2_F3", P(F2, 35.5f, 18.5f), P(F3, 35.5f, 15.0f), stairs, "[E] Лестница (восток) → 3 этаж", "[E] Лестница (восток) → 2 этаж", "3-й этаж", "2-й этаж");
        LinkPair(portalRoot, "StairsE_F3_F4", P(F3, 35.5f, 18.5f), P(F4, 35.5f, 15.0f), stairs, "[E] Лестница (восток) → 4 этаж", "[E] Лестница (восток) → 3 этаж", "4-й этаж", "3-й этаж");
        LinkPair(portalRoot, "Stairs_F1_Basement", P(F1, 21.0f, 11.2f), P(B0, 8.0f, 14.5f), stairs, "[E] Спуститься в подвал", "[E] Подняться на 1 этаж", "Подвал с кладовками", "1-й этаж");

        // Route 2: Exterior Fire Escape (East balcony: F1 <-> F2 <-> F3 <-> F4 <-> Roof — spare escape route!)
        LinkPair(portalRoot, "FireEsc_F1_F2", P(F1, 46.8f, 15.0f), P(F2, 46.8f, 15.0f), fireEscape, "[E] Пожарная лестница → 2 этаж", "[E] Пожарная лестница → 1 этаж (выход)", "2-й этаж (балкон)", "1-й этаж (пожарный выход)");
        LinkPair(portalRoot, "FireEsc_F2_F3", P(F2, 46.8f, 17.5f), P(F3, 46.8f, 15.0f), fireEscape, "[E] Пожарная лестница → 3 этаж", "[E] Пожарная лестница → 2 этаж", "3-й этаж (балкон)", "2-й этаж (балкон)");
        LinkPair(portalRoot, "FireEsc_F3_F4", P(F3, 46.8f, 17.5f), P(F4, 46.8f, 15.0f), fireEscape, "[E] Пожарная лестница → 4 этаж", "[E] Пожарная лестница → 3 этаж", "4-й этаж (балкон)", "3-й этаж (балкон)");
        LinkPair(portalRoot, "FireEsc_F4_Roof", P(F4, 46.8f, 17.5f), P(RF, 45.5f, 15.0f), fireEscape, "[E] Пожарная лестница → Крыша", "[E] Пожарная лестница → 4 этаж", "Крыша (пожарная лестница)", "4-й этаж (балкон)");

        // Route 3: Elevator Shaft Ladder-Rungs (fast, NOISY 8.5m shortcut: Basement <-> F1 <-> F2 <-> F3 <-> F4)
        LinkPair(portalRoot, "Shaft_B0_F1", P(B0, 26.0f, 14.5f), P(F1, 26.0f, 11.2f), shaftLadder, "[E] Скобы шахты → 1 этаж (шумно)", "[E] Скобы шахты → Подвал (шумно)", "1-й этаж (шахта)", "Подвал (шахта)");
        LinkPair(portalRoot, "Shaft_F1_F2", P(F1, 28.0f, 11.2f), P(F2, 28.0f, 11.2f), shaftLadder, "[E] Скобы шахты → 2 этаж (шумно)", "[E] Скобы шахты → 1 этаж (шумно)", "2-й этаж (шахта)", "1-й этаж (шахта)");
        LinkPair(portalRoot, "Shaft_F2_F3", P(F2, 24.0f, 11.2f), P(F3, 28.0f, 11.2f), shaftLadder, "[E] Скобы шахты → 3 этаж (шумно)", "[E] Скобы шахты → 2 этаж (шумно)", "3-й этаж (шахта)", "2-й этаж (шахта)");
        LinkPair(portalRoot, "Shaft_F3_F4", P(F3, 24.0f, 11.2f), P(F4, 28.0f, 11.2f), shaftLadder, "[E] Скобы шахты → 4 этаж (шумно)", "[E] Скобы шахты → 3 этаж (шумно)", "4-й этаж (шахта)", "3-й этаж (шахта)");
    }

    static void LinkPair(Transform parent, string baseName, Vector2 posA, Vector2 posB, FloorTransitionData data,
        string promptA, string promptB, string bannerToB, string bannerToA)
    {
        var goA = new GameObject(baseName + "_A"); goA.transform.SetParent(parent, false); goA.transform.position = posA;
        var goB = new GameObject(baseName + "_B"); goB.transform.SetParent(parent, false); goB.transform.position = posB;

        var pA = goA.AddComponent<FloorTransitionPortal>();
        pA.data = data; pA.destination = goB.transform; pA.promptLabel = promptA; pA.arrivalBanner = bannerToB;
        var pB = goB.AddComponent<FloorTransitionPortal>();
        pB.data = data; pB.destination = goA.transform; pB.promptLabel = promptB; pB.arrivalBanner = bannerToA;

        // Visual stair/ladder marker sprite
        string spPath = baseName.StartsWith("FireEsc") || baseName.StartsWith("Shaft")
            ? "Assets/Sprites/Furniture/furniture_ladder_metal_01.png"
            : "Assets/Sprites/Floors/floor_stairs_concrete_01.png";
        PlaceDecal(goA.transform, "Marker", spPath, posA, new Vector2(1.8f, 1.8f), 0f);
        PlaceDecal(goB.transform, "Marker", spPath, posB, new Vector2(1.8f, 1.8f), 0f);
    }

    // ---------------- Props, Furniture & 8 Mini-Stories ----------------

    static void BuildPropsAndStories(RoofViewpointData roofVpData)
    {
        Transform propRoot = Child(levelRoot, "AB_Props");
        Transform decalRoot = Child(levelRoot, "AB_Decals");

        // Van parked outside F1 entrance
        PlaceProp(propRoot, "Prop_PlayerVan", "Assets/Art/Exterior/Vehicles/ext_vehicle_van_white.png", P(F1, 6.0f, 15.0f), new Vector2(7.6f, 3.4f), 0f, true);
        PlaceProp(propRoot, "Ext_Bench", "Assets/Art/Exterior/StreetFurniture/ext_park_bench.png", P(F1, 8.5f, 20.5f), new Vector2(2.2f, 1.0f), 0f, true);
        PlaceProp(propRoot, "Ext_TrashBin", "Assets/Art/Exterior/StreetFurniture/ext_trash_bin.png", P(F1, 10.0f, 11.5f), new Vector2(0.9f, 1.0f), 0f, false);
        PlaceProp(propRoot, "Ext_Tree_NW", "Assets/Art/Exterior/Vegetation/ext_tree_dead.png", P(F1, 3.5f, 25.5f), new Vector2(3.0f, 3.0f), 0f, true);
        PlaceProp(propRoot, "Ext_Car_SW", "Assets/Art/Exterior/Vehicles/ext_vehicle_sedan_rusty.png", P(F1, 5.5f, 5.5f), new Vector2(4.2f, 2.4f), 10f, true);

        // F1 Lobby: mailboxes + Mini-Story #3 Overturned stroller/wheelchair
        PlaceProp(propRoot, "Lobby_Mailboxes", "Assets/Sprites/Containers/container_locker_metal_open.png", P(F1, 13.5f, 18.8f), new Vector2(2.4f, 1.0f), 0f, true);
        PlaceProp(propRoot, "Story_LobbyStroller", "Assets/Sprites/Furniture/furniture_wheelchair.png", P(F1, 13.8f, 12.2f), new Vector2(1.2f, 1.2f), 42f, false);
        PlaceDecal(decalRoot, "Lobby_Newspapers", "Assets/Art/Exterior/Debris/ext_debris_newspapers.png", P(F1, 15.5f, 14.0f), new Vector2(1.2f, 1.0f), 20f);

        // F1 Apt 101: Mini-Story #1 Set table & cold tea
        PlaceProp(propRoot, "Story_F1_TeaTable", "Assets/Sprites/Furniture/furniture_table_wooden_01.png", P(F1, 17.5f, 25.5f), new Vector2(2.4f, 1.3f), 0f, true);
        PlaceDecal(decalRoot, "Story_F1_TeaKettle", "Assets/Sprites/Van/van_gas_stove_kettle.png", P(F1, 17.5f, 25.6f), new Vector2(0.8f, 0.8f), 0f, "Props", 3);
        PlaceProp(propRoot, "F1_Chair_1", "Assets/Sprites/Furniture/furniture_chair_wooden.png", P(F1, 16.0f, 25.5f), new Vector2(0.85f, 0.85f), 90f, false);
        PlaceProp(propRoot, "F1_Chair_2", "Assets/Sprites/Furniture/furniture_chair_wooden.png", P(F1, 19.0f, 25.5f), new Vector2(0.85f, 0.85f), -90f, false);
        PlaceProp(propRoot, "F1_Stove", "Assets/Sprites/Furniture/furniture_stove_kitchen.png", P(F1, 25.5f, 27.6f), new Vector2(1.2f, 1.2f), 0f, true);
        PlaceDecal(decalRoot, "F1_Rug", "Assets/Sprites/Floors/floor_rug_red_ornate.png", P(F1, 17.5f, 23.0f), new Vector2(2.6f, 2.0f), 0f);

        // F1 Apt 102: Mini-Story #2 Family photos on walls
        PlaceProp(propRoot, "Story_F1_PhotoShelf", "Assets/Sprites/Van/van_photo_shelf.png", P(F1, 33.5f, 28.0f), new Vector2(1.8f, 0.8f), 0f, false);
        PlaceProp(propRoot, "F1_Sofa_102", "Assets/Sprites/Furniture/furniture_sofa_worn.png", P(F1, 33.5f, 24.5f), new Vector2(2.4f, 1.2f), 0f, true);
        PlaceProp(propRoot, "F1_Bed_102", "Assets/Sprites/Furniture/furniture_bed_wooden.png", P(F1, 45.0f, 26.5f), new Vector2(1.5f, 2.4f), 0f, true);
        // F1 Apt 103 & 104
        PlaceProp(propRoot, "F1_Bed_103", "Assets/Sprites/Furniture/furniture_bed_wooden.png", P(F1, 14.5f, 3.5f), new Vector2(1.5f, 2.4f), 0f, true);
        PlaceProp(propRoot, "F1_Fridge_104", "Assets/Sprites/Containers/container_fridge_rusty.png", P(F1, 45.5f, 3.0f), new Vector2(1.2f, 1.2f), 0f, true);

        // F2 Apt 202: Mini-Story #4 Barricade of wardrobe & sofa by door + kerosene lamp
        PlaceProp(propRoot, "Story_F2_BarricadeWardrobe", "Assets/Sprites/Containers/container_wardrobe_dark.png", P(F2, 22.8f, 22.4f), new Vector2(1.8f, 1.1f), 14f, true);
        PlaceProp(propRoot, "Story_F2_BarricadeSofa", "Assets/Sprites/Furniture/furniture_sofa_worn.png", P(F2, 27.6f, 22.5f), new Vector2(2.2f, 1.1f), -12f, true);
        PlaceProp(propRoot, "F2_BarricadeLamp", "Assets/Sprites/Van/van_work_lamp.png", P(F2, 26.5f, 25.5f), new Vector2(0.8f, 0.8f), 0f, false);

        // F2 Apt 204: Mini-Story #5 Empty kids' room with toys (proxy cardboard/colored clutter)
        PlaceProp(propRoot, "Story_F2_KidsBed", "Assets/Sprites/Furniture/furniture_bed_wooden.png", P(F2, 5.0f, 3.8f), new Vector2(1.4f, 2.1f), 0f, true);
        PlaceDecal(decalRoot, "Story_F2_KidsRug", "Assets/Sprites/Floors/floor_rug_brown_dirty.png", P(F2, 11.0f, 4.5f), new Vector2(2.4f, 2.0f), 0f);
        PlaceDecal(decalRoot, "Story_F2_ToysProxy", "Assets/Sprites/Containers/container_cardboard_boxes_pile.png", P(F2, 10.6f, 4.4f), new Vector2(1.1f, 0.9f), 25f, "Props", 2);

        // F2 & F3 Balcony: Mini-Story #6 Clothes drying rack (proxy wooden barricade/rags)
        PlaceProp(propRoot, "Story_F2_ClothesRackProxy", "Assets/Art/Exterior/Barricades/ext_barricade_wooden.png", P(F2, 45.2f, 4.5f), new Vector2(2.0f, 0.9f), 0f, false);
        PlaceDecal(decalRoot, "Story_F2_ClothesRags", "Assets/Sprites/Items/item_rags.png", P(F2, 45.2f, 4.5f), new Vector2(0.9f, 0.9f), 15f, "Props", 3);

        // F3 Apt 301: Flickering Blue TV (retro monitor proxy)
        PlaceProp(propRoot, "Story_F3_BlueTV", "Assets/Sprites/Furniture/furniture_computer_retro.png", P(F3, 7.5f, 27.6f), new Vector2(1.3f, 1.1f), 0f, true);
        PlaceProp(propRoot, "F3_Sofa_TV", "Assets/Sprites/Furniture/furniture_sofa_worn.png", P(F3, 7.5f, 24.0f), new Vector2(2.4f, 1.2f), 0f, true);

        // F3 Corridor -> Fire Escape: Mini-Story #8 Evacuation trail of footprints & dropped items
        Vector2[] evacTrail = { P(F3, 8.5f, 6.5f), P(F3, 12.0f, 10.5f), P(F3, 18.0f, 10.8f), P(F3, 28.0f, 10.8f), P(F3, 39.0f, 11.5f), P(F3, 44.5f, 14.5f) };
        for (int i = 0; i < evacTrail.Length; i++)
            PlaceDecal(decalRoot, "EvacTrail_" + i, "Assets/Sprites/Floors/floor_blood_drop_small.png", evacTrail[i], new Vector2(0.7f, 0.7f), i * 25f);
        PlaceDecal(decalRoot, "EvacDropped_Rags", "Assets/Sprites/Items/item_rags.png", P(F3, 39.5f, 12.0f), new Vector2(0.75f, 0.75f), -20f, "Props", 2);
        PlaceDecal(decalRoot, "EvacDropped_Glass", "Assets/Sprites/Traps/trap_broken_glass_scatter.png", P(F3, 43.0f, 14.0f), new Vector2(1.6f, 1.4f), 10f);

        // F4 Apt 401: Radio with static + Apt 402 Electrical panel
        PlaceProp(propRoot, "F4_RadioTable", "Assets/Sprites/Furniture/furniture_desk_office.png", P(F4, 10.0f, 26.5f), new Vector2(2.4f, 1.3f), 0f, true);
        PlaceDecal(decalRoot, "F4_Radio", "Assets/Sprites/Furniture/furniture_radio_old.png", P(F4, 10.0f, 26.6f), new Vector2(0.8f, 0.8f), 0f, "Props", 3);
        PlaceProp(propRoot, "F4_BreakerBox", "Assets/Sprites/Furniture/furniture_breaker_box.png", P(F4, 42.0f, 27.6f), new Vector2(1.3f, 1.1f), 0f, true);

        // Elevator shaft edge cues (door frame + warning sign on F2, F3, F4)
        foreach (var fl in new[] { F2, F3, F4 })
        {
            PlaceDecal(decalRoot, "ElevatorDoorCue_" + fl.x + "_" + fl.y, "Assets/Sprites/Doors/door_elevator_01.png", P(fl, 26.0f, 12.5f), new Vector2(2.0f, 1.1f), 0f);
            PlaceDecal(decalRoot, "ElevatorWarn_" + fl.x + "_" + fl.y, "Assets/Sprites/Traps/trap_warning_sign.png", P(fl, 24.4f, 11.4f), new Vector2(0.85f, 0.85f), 0f);
        }

        // Basement storage pipes & sparking panel
        PlaceProp(propRoot, "Base_Pipes", "Assets/Sprites/Walls/wall_concrete_pipes_stack.png", P(B0, 38.0f, 15.0f), new Vector2(3.0f, 1.5f), 0f, true);
        PlaceDecal(decalRoot, "Base_SparkWire", "Assets/Sprites/Traps/trap_live_wires_sparking.png", P(B0, 15.0f, 14.5f), new Vector2(1.4f, 1.4f), 0f, "Props", 2);

        // ROOF: Ventilation boxes + Bonus Viewpoint (Binoculars / Antenna)
        PlaceProp(propRoot, "Roof_Vent_1", "Assets/Sprites/Furniture/furniture_generator_industrial.png", P(RF, 28.0f, 22.0f), new Vector2(2.8f, 1.8f), 0f, true);
        PlaceProp(propRoot, "Roof_Vent_2", "Assets/Sprites/Furniture/furniture_generator_industrial.png", P(RF, 28.0f, 8.0f), new Vector2(2.8f, 1.8f), 0f, true);

        var vpGo = new GameObject("Roof_Viewpoint_Antenna");
        vpGo.transform.SetParent(propRoot, false);
        vpGo.transform.position = P(RF, 38.0f, 15.0f);
        var vpsr = vpGo.AddComponent<SpriteRenderer>();
        vpsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Furniture/furniture_radio_old.png") ?? square;
        vpsr.sortingLayerName = "Items";
        vpsr.sortingOrder = 4;
        if (lit != null) vpsr.sharedMaterial = lit;
        Vector2 vpb = vpsr.sprite != null ? (Vector2)vpsr.sprite.bounds.size : Vector2.one;
        vpGo.transform.localScale = new Vector3(1.5f / vpb.x, 1.5f / vpb.y, 1f);
        vpGo.AddComponent<RoofViewpoint>().data = roofVpData;
        AddInteractiveHalo(vpGo.transform, vpb);
    }

    // ---------------- Traps (5 types) & Tutorial Hint ----------------

    static void BuildTraps(GameObject brokenStepsPrefab, GameObject aptLock1Prefab, GameObject aptLock2Prefab,
        GameObject slammingPrefab, GameObject tripwirePrefab, GameObject shaftPrefab, TutorialHintData hintData)
    {
        Transform trapRoot = Child(levelRoot, "AB_Traps");

        // 1. Broken Steps (8m noise + fall damage; edge beside them is clear!)
        PlaceZoneTrap(trapRoot, brokenStepsPrefab, "BrokenSteps_F2_West", P(F2, 15.0f, 16.5f), 0f, new Vector2(1.6f, 2.0f));
        PlaceZoneTrap(trapRoot, brokenStepsPrefab, "BrokenSteps_F3_East", P(F3, 36.8f, 16.5f), 0f, new Vector2(1.6f, 2.0f));
        PlaceZoneTrap(trapRoot, brokenStepsPrefab, "BrokenSteps_F4_West", P(F4, 15.0f, 16.5f), 0f, new Vector2(1.6f, 2.0f));

        // Tutorial hint zone near first broken steps on F2
        var hintGo = new GameObject("AB_TutorialHint_BrokenSteps");
        hintGo.transform.SetParent(levelRoot, false);
        hintGo.transform.position = P(F2, 16.5f, 15.5f);
        var hz = hintGo.AddComponent<TutorialHintZone>();
        hz.data = hintData; hz.hintId = "ab_broken_steps"; hz.radius = 4.5f;

        // 2. Two Locked Apartment Doors (Key/Lockpick quiet, Crowbar/Force noisy)
        PlaceLockedDoor(trapRoot, aptLock1Prefab, "LockedDoor_Apt203", P(F2, 41.0f, 20.5f), new Vector2(2.0f, 1.0f));
        PlaceLockedDoor(trapRoot, aptLock2Prefab, "LockedDoor_Apt304", P(F3, 26.0f, 9.5f), new Vector2(2.0f, 1.0f));

        // 3. Slamming Corridor Doors (10m noise)
        PlaceSlammingDoor(trapRoot, slammingPrefab, "SlammingDoor_F2", P(F2, 26.0f, 19.2f));
        PlaceSlammingDoor(trapRoot, slammingPrefab, "SlammingDoor_F3", P(F3, 26.0f, 19.2f));
        PlaceSlammingDoor(trapRoot, slammingPrefab, "SlammingDoor_F4", P(F4, 26.0f, 19.2f));

        // 4. Tripwire with Cans & Pots in F2 Barricaded Apartment (12m noise)
        PlaceZoneTrap(trapRoot, tripwirePrefab, "Tripwire_F2_Barricade", P(F2, 25.0f, 23.2f), 0f, new Vector2(2.2f, 0.9f));

        // 5. Elevator Shaft Fall Traps (F2->F1, F3->F2, F4->F3)
        PlaceShaftTrap(trapRoot, shaftPrefab, "ElevatorShaft_F2", P(F2, 26.0f, 13.6f), P(F1, 26.0f, 10.6f));
        PlaceShaftTrap(trapRoot, shaftPrefab, "ElevatorShaft_F3", P(F3, 26.0f, 13.6f), P(F2, 26.0f, 10.6f));
        PlaceShaftTrap(trapRoot, shaftPrefab, "ElevatorShaft_F4", P(F4, 26.0f, 13.6f), P(F3, 26.0f, 10.6f));
    }

    // ---------------- Loot (Wires, Fuses, Batteries, Keys, Bandages, Canned Food + 2 variants) ----------------

    static void BuildLoot(ItemData wire, ItemData fuse, ItemData battery, ItemData aptKey,
        ItemData bandage, ItemData cannedFood, ItemData lockpick, ItemData cutters, ItemData repairKit, ItemData bottle)
    {
        Transform lootRoot = Child(levelRoot, "AB_Loot");

        LootTable tStart = MakeLootTable("AB_Start", bottle, bottle, bandage);
        LootTable tAptKey = MakeLootTable("AB_Apt203Key", aptKey, battery, cannedFood);
        LootTable tMainElec = MakeLootTable("AB_MainElectrics_F4", wire, wire, fuse, fuse);
        LootTable tLocked203 = MakeLootTable("AB_Locked203", wire, fuse, battery, bandage);
        LootTable tLocked304 = MakeLootTable("AB_Locked304", wire, fuse, lockpick, cutters);
        LootTable tBasementElec = MakeLootTable("AB_BasementElec", wire, fuse, repairKit);
        LootTable tKitchen = MakeLootTable("AB_Kitchen", cannedFood, cannedFood, bottle);
        LootTable tBedroom = MakeLootTable("AB_Bedroom", bandage, battery, lockpick);
        LootTable tRoofBonus = MakeLootTable("AB_RoofSupplies", fuse, battery, bandage, cutters);

        // Fixed key containers
        PlaceLootContainer(lootRoot, "Crate_Start_Van", P(F1, 9.5f, 12.2f), new Vector2(1.0f, 1.0f), tStart, "Assets/Sprites/Containers/container_crate_wooden.png", false);
        PlaceLootContainer(lootRoot, "Cabinet_F1_Apt203Key", P(F1, 45.5f, 23.0f), new Vector2(1.2f, 1.0f), tAptKey, "Assets/Sprites/Containers/container_cabinet_wooden.png", true);
        PlaceLootContainer(lootRoot, "ElectricalBox_F4_MainGoal", P(F4, 41.0f, 25.5f), new Vector2(1.3f, 1.1f), tMainElec, "Assets/Sprites/Containers/container_toolbox_red.png", true);
        PlaceLootContainer(lootRoot, "Safe_F2_Locked203", P(F2, 44.0f, 26.5f), new Vector2(1.1f, 1.1f), tLocked203, "Assets/Sprites/Containers/container_safe_small.png", true);
        PlaceLootContainer(lootRoot, "Chest_F3_Locked304", P(F3, 26.5f, 3.8f), new Vector2(1.2f, 1.0f), tLocked304, "Assets/Sprites/Containers/container_chest_metal_rusty.png", true);
        PlaceLootContainer(lootRoot, "Crate_Roof_Bonus", P(RF, 35.0f, 22.0f), new Vector2(1.2f, 1.0f), tRoofBonus, "Assets/Sprites/Containers/container_crate_wooden.png", true);

        // 2-variant small loot groups across kitchens, bedrooms & basement lockers
        PlaceLootVariants(lootRoot, "Variants_BasementElec", tBasementElec, "Assets/Sprites/Containers/container_toolbox_red.png",
            P(B0, 10.0f, 25.0f), P(B0, 42.0f, 25.0f));
        PlaceLootVariants(lootRoot, "Variants_Kitchen_F1", tKitchen, "Assets/Sprites/Containers/container_fridge_rusty.png",
            P(F1, 24.0f, 27.2f), P(F1, 43.0f, 4.0f));
        PlaceLootVariants(lootRoot, "Variants_Bedroom_F2", tBedroom, "Assets/Sprites/Containers/container_cabinet_wooden.png",
            P(F2, 8.0f, 26.5f), P(F2, 16.0f, 3.5f));
        PlaceLootVariants(lootRoot, "Variants_Kitchen_F3", tKitchen, "Assets/Sprites/Containers/container_cardboard_boxes_pile.png",
            P(F3, 41.0f, 26.5f), P(F3, 42.0f, 4.5f));
        PlaceLootVariants(lootRoot, "Variants_Bedroom_F4", tBedroom, "Assets/Sprites/Containers/container_cabinet_wooden.png",
            P(F4, 15.0f, 4.5f), P(F4, 42.0f, 4.5f));
    }

    // ---------------- 12 Enemies (existing Zombie prefab, manual patrol routes) ----------------

    static void BuildEnemies()
    {
        Transform zRoot = Child(levelRoot, "AB_Zombies");
        Transform wpAll = Child(levelRoot, "AB_PatrolRoutes");
        var zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie.prefab");

        // 5 Sleeping residents in apartments & basement
        PlaceZombie(zRoot, zombiePrefab, "Resident_Sleep_F1_102", P(F1, 42.5f, 25.5f), Vector2.left, null);
        PlaceZombie(zRoot, zombiePrefab, "Resident_Sleep_F2_Barricade", P(F2, 28.5f, 26.5f), Vector2.down, null);
        PlaceZombie(zRoot, zombiePrefab, "Resident_Sleep_F3_TV", P(F3, 12.0f, 25.5f), Vector2.down, null);
        PlaceZombie(zRoot, zombiePrefab, "Resident_Sleep_F4_Storage", P(F4, 10.5f, 5.0f), Vector2.right, null);
        PlaceZombie(zRoot, zombiePrefab, "Resident_Sleep_Basement", P(B0, 30.0f, 24.0f), Vector2.down, null);

        // 7 Patrolling residents (corridors, stairs, basement — all well clear of elevator shaft ledges!)
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Patrol_F1_Corridor",
            new[] { P(F1, 16.0f, 18.8f), P(F1, 36.0f, 18.8f), P(F1, 36.0f, 11.2f), P(F1, 16.0f, 11.2f) });

        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Patrol_F2_West",
            new[] { P(F2, 6.0f, 15.0f), P(F2, 16.0f, 19.0f), P(F2, 16.0f, 11.0f), P(F2, 6.0f, 11.0f) });

        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Patrol_F2_East",
            new[] { P(F2, 36.0f, 19.0f), P(F2, 44.0f, 19.0f), P(F2, 44.0f, 11.0f), P(F2, 36.0f, 11.0f) });

        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Patrol_F3_North",
            new[] { P(F3, 14.0f, 19.0f), P(F3, 38.0f, 19.0f), P(F3, 38.0f, 16.0f), P(F3, 14.0f, 16.0f) });

        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Patrol_F3_South",
            new[] { P(F3, 10.0f, 10.8f), P(F3, 21.0f, 10.8f), P(F3, 21.0f, 14.5f), P(F3, 10.0f, 14.5f) });

        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Patrol_F4_Ring",
            new[] { P(F4, 15.0f, 19.0f), P(F4, 37.0f, 19.0f), P(F4, 37.0f, 11.0f), P(F4, 15.0f, 11.0f) });

        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Patrol_Basement",
            new[] { P(B0, 12.0f, 14.5f), P(B0, 32.0f, 14.5f), P(B0, 32.0f, 12.5f), P(B0, 12.0f, 12.5f) });
    }

    // ---------------- Atmosphere: Lights (<= 8 active), 4 Notes, 4 Ambient, 3 Scripted Events ----------------

    static void BuildAtmosphere()
    {
        Transform atmoRoot = Child(levelRoot, "AB_Atmosphere");

        // Global dim twilight ambient
        var globalGo = new GameObject("AB_GlobalAmbient");
        globalGo.transform.SetParent(atmoRoot, false);
        var gl = globalGo.AddComponent<Light2D>();
        gl.lightType = Light2D.LightType.Global;
        gl.color = new Color(0.42f, 0.48f, 0.62f, 1f);
        gl.intensity = 0.13f;

        // LightBudgetManager (max 8 active Light2D in view)
        var budgetCfg = LoadOrCreate<LightBudgetConfig>(AtmoDir + "LightBudgetConfig_ApartmentBlock.asset");
        budgetCfg.maxActiveLights = 8; budgetCfg.defaultCullDistance = 24f; budgetCfg.viewportPadding = 0.35f; budgetCfg.updateInterval = 0.12f;
        EditorUtility.SetDirty(budgetCfg);
        var bmGo = new GameObject("LightBudgetManager"); bmGo.transform.SetParent(atmoRoot, false);
        bmGo.AddComponent<LightBudgetManager>().config = budgetCfg;

        // Distinct lighting presets per atmosphere brief
        var lWarmShade = MakeLightData("Light_AB_WarmShade", LightFlickerPattern.Stable, new Color(1.0f, 0.78f, 0.38f, 1f), 0.52f, 0.60f, 8.0f, 0.04f, 0f, 2);
        var lColdCorr = MakeLightData("Light_AB_ColdCorridor", LightFlickerPattern.Stable, new Color(0.68f, 0.84f, 1.0f, 1f), 0.38f, 0.44f, 8.5f, 0.06f, 0f, 2);
        var lLobbySensor = MakeLightData("Light_AB_LobbySensor", LightFlickerPattern.DyingLamp, new Color(0.86f, 0.94f, 1.0f, 1f), 0.05f, 0.62f, 8.0f, 0.08f, 0.20f, 3, freq: 5f, glitch: 0.25f);
        var lKerosene = MakeLightData("Light_AB_Kerosene", LightFlickerPattern.ChaoticFlicker, new Color(1.0f, 0.56f, 0.18f, 1f), 0.45f, 0.72f, 7.2f, 0.05f, 0f, 3, freq: 6.5f, glitch: 0.14f);
        var lBlueTV = MakeLightData("Light_AB_BlueTV", LightFlickerPattern.ChaoticFlicker, new Color(0.32f, 0.68f, 1.0f, 1f), 0.30f, 0.75f, 7.5f, 0.10f, 0f, 3, freq: 8.5f, glitch: 0.30f);
        var lRoofRed = MakeLightData("Light_AB_RoofRed", LightFlickerPattern.EmergencyRedPulse, new Color(1.0f, 0.18f, 0.14f, 1f), 0.18f, 0.78f, 8.0f, 0.04f, 0f, 3, freq: 1.4f, shadows: false);
        var lBaseSpark = MakeLightData("Light_AB_BasementSpark", LightFlickerPattern.SparkingBurnout, new Color(0.64f, 0.90f, 1.0f, 1f), 0.04f, 0.65f, 7.0f, 0.08f, 0.26f, 2, freq: 9f, glitch: 0.32f);

        Transform lightsRoot = Child(atmoRoot, "Lights");
        // Floor 1
        AddLight(lightsRoot, "Light_F1_LobbySensor", P(F1, 14.5f, 15.0f), lLobbySensor, 0.2f);
        AddLight(lightsRoot, "Light_F1_Apt101_Warm", P(F1, 18.0f, 25.0f), lWarmShade, 0f);
        AddLight(lightsRoot, "Light_F1_Corridor_E", P(F1, 35.0f, 15.0f), lColdCorr, 0.5f);
        // Floor 2
        AddLight(lightsRoot, "Light_F2_Kerosene", P(F2, 26.5f, 25.5f), lKerosene, 0.4f);
        AddLight(lightsRoot, "Light_F2_Corridor_W", P(F2, 16.0f, 15.0f), lColdCorr, 0f);
        AddLight(lightsRoot, "Light_F2_ShaftWarn", P(F2, 26.0f, 12.2f), lRoofRed, 0.7f);
        // Floor 3
        AddLight(lightsRoot, "Light_F3_BlueTV", P(F3, 7.5f, 26.5f), lBlueTV, 0.1f);
        AddLight(lightsRoot, "Light_F3_Corridor_E", P(F3, 35.0f, 15.0f), lColdCorr, 0.3f);
        AddLight(lightsRoot, "Light_F3_ShaftWarn", P(F3, 26.0f, 12.2f), lRoofRed, 1.2f);
        // Floor 4
        AddLight(lightsRoot, "Light_F4_RoofExitRed", P(F4, 16.5f, 18.0f), lRoofRed, 0f);
        AddLight(lightsRoot, "Light_F4_Apt402_Warm", P(F4, 38.0f, 25.5f), lWarmShade, 0.5f);
        // Basement & Roof
        AddLight(lightsRoot, "Light_Basement_Spark", P(B0, 15.0f, 14.5f), lBaseSpark, 0.2f);
        AddLight(lightsRoot, "Light_Basement_Corr", P(B0, 32.0f, 14.5f), lColdCorr, 0.8f);
        AddLight(lightsRoot, "Light_Roof_HatchRed", P(RF, 17.5f, 15.5f), lRoofRed, 0.3f);
        AddLight(lightsRoot, "Light_Roof_Antenna", P(RF, 38.0f, 15.0f), lWarmShade, 0f);

        // 4 Readable Notes (NoteData SOs)
        var n1 = MakeNote("Note_AB_01_ResidentsCode", "Объявление жильцам подъезда",
            "Соседи! Ключ от 203-й квартиры оставили у Валентины в 102-й. Осторожно на втором этаже — ступени на западной лестнице прогнили, ходите по самому краю.");
        var n2 = MakeNote("Note_AB_02_Barricade", "Записка у баррикады (кв. 202)",
            "Мы поставили растяжку из банок прямо за дверью — если кто полезет, услышим. Не хлопайте коридорными дверями, доводчик сломан, гремит на весь подъезд!");
        var n3 = MakeNote("Note_AB_03_EvacuationTrail", "Запись из 301-й квартиры",
            "Электричество моргает, телевизор шумит сам по себе. Лифт застрял, двери шахты открыты — не шагните в темноту. Если прижмут, уходите по пожарной лестнице с восточного балкона.");
        var n4 = MakeNote("Note_AB_04_RoofLookout", "Пометка у выхода на крышу",
            "С крыши видно весь центр города — больницу и стройплощадку «Монолит» как на ладони. Поднимитесь к антенне, отметьте ориентиры на карте.");

        Transform notesRoot = Child(atmoRoot, "Notes");
        PlaceNote(notesRoot, "Note_01_Lobby", n1, P(F1, 14.8f, 18.2f));
        PlaceNote(notesRoot, "Note_02_Barricade", n2, P(F2, 25.5f, 25.0f));
        PlaceNote(notesRoot, "Note_03_TVFlat", n3, P(F3, 10.0f, 24.5f));
        PlaceNote(notesRoot, "Note_04_RoofExit", n4, P(F4, 18.2f, 18.5f));

        // 4 Ambient Zones (dripping water, ticking/creak, radio hum, roof wind)
        var ambDrip = MakeAmbient("Ambient_AB_Drip", "Капающая вода", AmbientSoundKind.DrippingWater, 0.15f, 22f, false, 3.5f, 8f);
        var ambCreak = MakeAmbient("Ambient_AB_ElevatorCreak", "Скрип шахты лифта", AmbientSoundKind.MetalCreak, 0.14f, 20f, false, 6f, 14f);
        var ambRadio = MakeAmbient("Ambient_AB_RadioStatic", "Радио с помехами и часы", AmbientSoundKind.VentilationHum, 0.12f, 18f, true);
        var ambWind = MakeAmbient("Ambient_AB_RoofWind", "Ветер на крыше", AmbientSoundKind.WindOutside, 0.18f, 30f, true);

        Transform ambRoot = Child(atmoRoot, "AmbientZones");
        PlaceAmbient(ambRoot, "Ambient_BasementDrip", ambDrip, P(B0, 22f, 14f));
        PlaceAmbient(ambRoot, "Ambient_F2_ShaftCreak", ambCreak, P(F2, 26f, 15f));
        PlaceAmbient(ambRoot, "Ambient_F4_Radio", ambRadio, P(F4, 12f, 25f));
        PlaceAmbient(ambRoot, "Ambient_RoofWind", ambWind, P(RF, 28f, 15f));

        // 3 Scripted Sound Events (create SoundWave & attract nearest zombie, max 3 per building)
        var evSteps = MakeEvent("Event_AB_FootstepsAbove", "Шаги этажом выше", 12f, 5.0f, 0.5f, 0.42f, "trap_debris_dust", "Этажом выше скрипнули тяжёлые шаги...");
        var evElevator = MakeEvent("Event_AB_ElevatorGroan", "Скрип тросов лифта", 11f, 5.0f, 0.4f, 0.40f, "trap_debris_dust", "В шахте лифта скрежетнул оборванный трос...");
        var evGlass = MakeEvent("Event_AB_WindowGlass", "Осколки стекла у окна", 10f, 4.5f, 0.3f, 0.38f, "trap_glass_shards", "Порыв ветра выбил треснувшее стекло в коридоре!");

        Transform evRoot = Child(atmoRoot, "ScriptedEvents");
        PlaceScriptedEvent(evRoot, "Event_StepsAbove_F1", evSteps, P(F1, 24.0f, 19.0f), P(F1, 28.0f, 19.0f));
        PlaceScriptedEvent(evRoot, "Event_ElevatorGroan_F2", evElevator, P(F2, 26.0f, 11.2f), P(F2, 26.0f, 13.0f));
        PlaceScriptedEvent(evRoot, "Event_WindowGlass_F3", evGlass, P(F3, 38.0f, 15.0f), P(F3, 42.0f, 15.0f));
    }

    // ---------------- Van Door, Player, CameraSettings, Pathfinding ----------------

    static void BuildVanDoorAndController(RaidSiteData site)
    {
        var door = new GameObject("AB_VanDoor");
        door.transform.SetParent(levelRoot, false);
        door.transform.position = P(F1, 6.0f, 12.8f);
        door.AddComponent<RaidExitZone>().site = site;

        var ctrl = new GameObject("AB_SiteController");
        ctrl.transform.SetParent(levelRoot, false);
        ctrl.AddComponent<RaidSiteController>().site = site;
    }

    static void SetupPlayerAndCamera(Vector2 spawn)
    {
        var player = GameObject.Find("Player");
        if (player == null) { Debug.LogError("[ApartmentBlockBuilder] Player not found"); return; }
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
        if (grid == null)
        {
            var go = new GameObject("PathfindingGrid");
            grid = go.AddComponent<PathfindingGrid>();
        }
        var so = new SerializedObject(grid);
        so.FindProperty("gridCenter").vector2Value = new Vector2(87f, 36f);
        so.FindProperty("gridSize").vector2Value = new Vector2(176f, 74f);
        so.FindProperty("autoDetectBounds").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------- Trap Prefab & Placement Helpers ----------------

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

    static GameObject BuildSlammingDoorPrefab(TrapData data)
    {
        string path = PrefabDir + "Trap_SlammingDoor.prefab";
        var root = new GameObject("Trap_SlammingDoor"); root.layer = ObstacleLayer;
        var bc = root.AddComponent<BoxCollider2D>(); bc.size = new Vector2(1.0f, 2.2f); bc.enabled = false;
        var vis = new GameObject("Visual"); vis.transform.SetParent(root.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Doors/door_wooden_open_01.png") ?? square;
        sr.sortingLayerName = "Props"; sr.sortingOrder = 3;
        if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
        vis.transform.localScale = new Vector3(1.2f / b.x, 2.2f / b.y, 1f);
        var sd = root.AddComponent<SlammingDoorTrap>();
        sd.data = data; sd.visual = vis.transform;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject BuildShaftFallPrefab(TrapData data)
    {
        string path = PrefabDir + "Trap_ElevatorShaft.prefab";
        var root = new GameObject("Trap_ElevatorShaft");
        var vis = new GameObject("Visual"); vis.transform.SetParent(root.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Floors/floor_pit_dirt_02.png") ?? square;
        sr.sortingLayerName = "Floor"; sr.sortingOrder = 2;
        if (lit != null) sr.sharedMaterial = lit;
        var hole = root.AddComponent<FloorHoleTrap>();
        hole.data = data; hole.size = new Vector2(2.0f, 1.8f); hole.visual = vis.transform;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static void PlaceZoneTrap(Transform parent, GameObject prefab, string name, Vector2 pos, float angle, Vector2 size)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name; go.transform.SetParent(parent, false); go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        var so = new SerializedObject(go.GetComponent<Trap>());
        so.FindProperty("size").vector2Value = size;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void PlaceLockedDoor(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 size)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name; go.transform.SetParent(parent, false); go.transform.position = pos;
        go.GetComponent<LockedDoor>().doorSize = size;
        var bc = go.GetComponent<BoxCollider2D>(); if (bc != null) bc.size = size;
        var sc = go.GetComponent<ShadowCaster2D>(); if (sc != null) ConfigureShadowBox(sc, size);
    }

    static void PlaceSlammingDoor(Transform parent, GameObject prefab, string name, Vector2 pos)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name; go.transform.SetParent(parent, false); go.transform.position = pos;
    }

    static void PlaceShaftTrap(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 dropWorldPos)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name; go.transform.SetParent(parent, false); go.transform.position = pos;
        var drop = new GameObject(name + "_Drop"); drop.transform.SetParent(go.transform, false); drop.transform.position = dropWorldPos;
        go.GetComponent<FloorHoleTrap>().dropTarget = drop.transform;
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
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath);
        if (sp == null) return;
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
        if (addHalo) AddInteractiveHalo(go.transform, b);
        return go;
    }

    static void AddInteractiveHalo(Transform parent, Vector2 b)
    {
        if (circle == null || visualCfg == null) return;
        var halo = new GameObject("InteractiveHalo"); halo.transform.SetParent(parent, false);
        var hsr = halo.AddComponent<SpriteRenderer>();
        hsr.sprite = circle; hsr.color = visualCfg.interactiveHaloColor;
        hsr.sortingLayerName = "Items"; hsr.sortingOrder = 0;
        if (lit != null) hsr.sharedMaterial = lit;
        Vector2 cb = circle.bounds.size;
        halo.transform.localScale = new Vector3((b.x * 1.45f) / cb.x, (b.y * 1.45f) / cb.y, 1f);
    }

    static void PlaceLootVariants(Transform parent, string name, LootTable table, string spPath, params Vector2[] positions)
    {
        var group = Child(parent, name);
        var g = group.gameObject.AddComponent<LootVariantGroup>(); g.activeCount = 1;
        for (int i = 0; i < positions.Length; i++)
            g.variants.Add(PlaceLootContainer(group, name + "_" + (char)('A' + i), positions[i], new Vector2(1.0f, 1.0f), table, spPath, false));
    }

    static void PlacePatrolZombie(Transform zRoot, Transform wpAll, GameObject prefab, string name, Vector2[] points)
    {
        var wpRoot = Child(wpAll, "Route_" + name);
        var route = new List<Transform>();
        for (int i = 0; i < points.Length; i++)
        {
            var wp = new GameObject("WP_" + i).transform;
            wp.SetParent(wpRoot, false); wp.position = points[i]; route.Add(wp);
        }
        Vector2 facing = points.Length > 1 ? (points[1] - points[0]).normalized : Vector2.right;
        PlaceZombie(zRoot, prefab, name, points[0], facing, route);
    }

    static void PlaceZombie(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 facing, List<Transform> route)
    {
        if (prefab == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name; go.transform.SetParent(parent, false); go.transform.position = pos;
        var so = new SerializedObject(go.GetComponent<ZombieController>());
        so.FindProperty("startInPatrol").boolValue = route != null && route.Count > 0;
        so.FindProperty("initialFacingDirection").vector2Value = facing;
        var wp = so.FindProperty("waypoints");
        wp.arraySize = route != null ? route.Count : 0;
        for (int i = 0; route != null && i < route.Count; i++) wp.GetArrayElementAtIndex(i).objectReferenceValue = route[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
        {
            bool isIcon = sr.gameObject.name.Contains("Alert") || sr.gameObject.name.Contains("Icon") || sr.gameObject.name.Contains("Mark");
            sr.sortingLayerName = isIcon ? "Effects" : "Characters";
            if (!isIcon && lit != null) sr.sharedMaterial = lit;
        }
    }

    // ---------------- Atmosphere & General Helpers ----------------

    static LightFlickerData MakeLightData(string name, LightFlickerPattern pat, Color col, float minI, float maxI, float rad,
        float humV, float crkV, int prio, float freq = 6f, float glitch = 0.25f, bool shadows = true)
    {
        var d = LoadOrCreate<LightFlickerData>(AtmoDir + "Lights/" + name + ".asset");
        d.pattern = pat; d.lightColor = col; d.minIntensity = minI; d.maxIntensity = maxI;
        d.outerRadius = rad; d.innerRadius = 0.45f; d.shadowsEnabled = shadows; d.shadowIntensity = 0.78f;
        d.frequency = freq; d.glitchChance = glitch; d.humVolume = humV; d.crackleVolume = crkV;
        d.priority = prio; d.cullDistance = 24f; d.sparkVfxId = "trap_electric_sparks";
        EditorUtility.SetDirty(d);
        return d;
    }

    static void AddLight(Transform parent, string name, Vector2 pos, LightFlickerData data, float phase)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
        var l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point; l.color = data.lightColor; l.intensity = data.maxIntensity;
        l.pointLightOuterRadius = data.outerRadius; l.pointLightInnerRadius = data.innerRadius;
        l.shadowsEnabled = data.shadowsEnabled; l.shadowIntensity = data.shadowIntensity;
        var lf = go.AddComponent<LightFlicker>(); lf.data = data; lf.phaseOffset = phase;
    }

    static NoteData MakeNote(string name, string title, string body)
    {
        var n = LoadOrCreate<NoteData>(AtmoDir + "Notes/" + name + ".asset");
        n.noteId = name; n.title = title; n.body = body;
        n.interactRange = 1.8f; n.promptText = "Нажмите E — прочитать записку";
        EditorUtility.SetDirty(n);
        return n;
    }

    static void PlaceNote(Transform parent, string name, NoteData data, Vector2 pos)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Exterior/Debris/ext_debris_newspapers.png") ?? square;
        sr.color = new Color(1.0f, 0.95f, 0.80f, 1f); sr.sortingLayerName = "Items"; sr.sortingOrder = 3;
        if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
        go.transform.localScale = new Vector3(0.65f / b.x, 0.50f / b.y, 1f);
        go.AddComponent<ReadableNote>().data = data;
    }

    static AmbientZoneData MakeAmbient(string name, string zone, AmbientSoundKind kind, float vol, float rad, bool loop, float minI = 4f, float maxI = 10f)
    {
        var a = LoadOrCreate<AmbientZoneData>(AtmoDir + "Ambient/" + name + ".asset");
        a.zoneName = zone; a.soundKind = kind; a.volume = vol; a.radius = rad; a.looping = loop;
        a.oneShotIntervalMin = minI; a.oneShotIntervalMax = maxI;
        EditorUtility.SetDirty(a);
        return a;
    }

    static void PlaceAmbient(Transform parent, string name, AmbientZoneData data, Vector2 pos)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
        go.AddComponent<AmbientZone>().data = data;
    }

    static ScriptedSoundEventData MakeEvent(string name, string desc, float soundR, float trigR, float delay, float vol, string vfxId, string hint)
    {
        var e = LoadOrCreate<ScriptedSoundEventData>(AtmoDir + "Events/" + name + ".asset");
        e.eventId = name; e.description = desc; e.soundRadius = soundR; e.triggerRadius = trigR;
        e.delaySeconds = delay; e.audioVolume = vol; e.vfxId = vfxId; e.subtitleHint = hint;
        EditorUtility.SetDirty(e);
        return e;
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
            bool remove = drop.Contains(n) || n.StartsWith("AB_") || n.StartsWith("CS_") || n.StartsWith("AS_") || n.StartsWith("SM_") || n.StartsWith("GS_")
                          || n.StartsWith("Wall") || n.StartsWith("Box_") || n.StartsWith("Crate") || n.StartsWith("Cabinet")
                          || root.layer == ObstacleLayer;
            if (remove) Object.DestroyImmediate(root);
        }
    }

    static Tilemap NewTilemap(Transform parent, string name, string sortingLayer, int order)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        var tm = go.AddComponent<Tilemap>();
        var tr = go.AddComponent<TilemapRenderer>();
        tr.mode = TilemapRenderer.Mode.Chunk; tr.sortingLayerName = sortingLayer; tr.sortingOrder = order;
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
        var t = LoadOrCreate<Tile>(FloorDir + "Tile_AB_" + name + ".asset");
        t.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spPath) ?? square;
        t.color = tint; t.colliderType = solid ? Tile.ColliderType.Grid : Tile.ColliderType.None;
        EditorUtility.SetDirty(t);
        return t;
    }

    static WeightedFloorTile MakeWeightedTile(string assetPath, int seed, params (string path, float w, Color tint, bool rot)[] entries)
    {
        float ppu = visualCfg != null ? visualCfg.tilemapSpritePpu : 288f;
        var wt = LoadOrCreate<WeightedFloorTile>(assetPath);
        wt.seed = seed; wt.colliderType = Tile.ColliderType.None; wt.variants.Clear();
        foreach (var e in entries)
        {
            var imp = AssetImporter.GetAtPath(e.path) as TextureImporter;
            if (imp != null && Mathf.Abs(imp.spritePixelsPerUnit - ppu) > 0.5f) { imp.spritePixelsPerUnit = ppu; imp.SaveAndReimport(); }
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(e.path);
            if (sp != null) wt.variants.Add(new WeightedFloorTile.Variant { sprite = sp, weight = e.w, tint = e.tint, allowRandom90Rotation = e.rot });
        }
        EditorUtility.SetDirty(wt);
        return wt;
    }

    static void AddShadow(Transform parent, Rect r)
    {
        var go = new GameObject("Shadow"); go.transform.SetParent(parent, false); go.transform.position = r.center;
        ConfigureShadowBox(go.AddComponent<ShadowCaster2D>(), r.size);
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
        var hash = so.FindProperty("m_ShapePathHash"); if (hash != null) hash.intValue = Random.Range(1, int.MaxValue);
        var sil = so.FindProperty("m_UseRendererSilhouette"); if (sil != null) sil.boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void FixAllLightsAndShadowsTargetLayers()
    {
        var allLayers = SortingLayer.layers;
        foreach (var l in Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(l);
            var prop = so.FindProperty("m_ApplyToSortingLayers");
            if (prop != null)
            {
                prop.arraySize = allLayers.Length;
                for (int i = 0; i < allLayers.Length; i++) prop.GetArrayElementAtIndex(i).intValue = allLayers[i].id;
                so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(l);
            }
        }
        foreach (var sc in Object.FindObjectsByType<ShadowCaster2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(sc);
            var prop = so.FindProperty("m_ApplyToSortingLayers");
            if (prop != null)
            {
                prop.arraySize = allLayers.Length;
                for (int i = 0; i < allLayers.Length; i++) prop.GetArrayElementAtIndex(i).intValue = allLayers[i].id;
                so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(sc);
            }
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
        item.displayName = display; item.color = color; item.slotsTaken = 1;
        item.category = cat; item.stackable = maxStack > 1; item.maxStack = maxStack;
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
