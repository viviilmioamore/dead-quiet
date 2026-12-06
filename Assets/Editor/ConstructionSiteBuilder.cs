using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Builds Assets/Scenes/ConstructionSite.unity (GDD 5.3 building 6: Construction Site "Monolit")
// ~100x65 tiles, BuildingDifficultyData, 18 enemies (14 workers, 2 perched runners, 2 armored guards with flashlights),
// 6 trap types, 4 routes to goal + escape route, 2 bonus zones, 2 loot variants, full atmospheric dressing,
// <= 8 active Light2D budget, 5 mini-stories, 4 notes, 3 scripted sound events.
// Menu: DeadQuiet > Build ConstructionSite Scene
public static class ConstructionSiteBuilder
{
    const string ScenePath = "Assets/Scenes/ConstructionSite.unity";
    const string ProtoPath = "Assets/Scenes/Prototype.unity";
    const string DataDir = "Assets/Data/ConstructionSite/";
    const string TrapDir = "Assets/Data/ConstructionSite/Traps/";
    const string LootDir = "Assets/Data/ConstructionSite/Loot/";
    const string AtmoDir = "Assets/Data/ConstructionSite/Atmosphere/";
    const string FloorDir = "Assets/Data/ConstructionSite/FloorTiles/";
    const string PrefabDir = "Assets/Prefabs/Traps/";
    const string ItemsDir = "Assets/Data/Items/";
    const string LitMaterialGuid = "8302a079eb1a6da4d8aeb352f26b971d";
    const int ObstacleLayer = 6;

    static Sprite square;
    static Sprite circle;
    static Material lit;
    static VisualDressingConfig visualCfg;
    static Transform levelRoot;
    static Tilemap floorMap, decalMap, wallMap;

    static Rect R(float x0, float y0, float x1, float y1) => new Rect(x0, y0, x1 - x0, y1 - y0);

    // Outer perimeter (100x65) + cabins + foreman's office + 3-level unfinished building + pit retaining walls + warehouse
    static readonly Rect[] WallRects =
    {
        // Outer perimeter fence (100x65) with west main gate (y 28..36), north breach (x 24..27), south breach (x 26..29)
        R(0, 64, 24, 65), R(27, 64, 100, 65),       // North fence (breach at x 24..27)
        R(0, 0, 26, 1), R(29, 0, 100, 1),           // South fence (breach at x 26..29)
        R(0, 1, 1, 64),                             // Far west lot border
        R(99, 1, 100, 64),                          // Far east fence

        // Inner West Gate fence separating Van entry bay (x 0..12) from site yard
        R(12, 1, 13, 28), R(12, 36, 13, 64),

        // Workers' Cabins (Бытовки: x 16..34, y 52..62)
        R(16, 61, 34, 62),                          // North wall
        R(16, 52, 17, 61),                          // West wall
        R(33, 52, 34, 61),                          // East wall
        R(17, 52, 21, 53), R(24, 52, 29, 53), R(32, 52, 33, 53), // South wall (2 doors: x 21..24, 29..32)
        R(25, 53, 26, 58),                          // Interior divider between Cabin West & Cabin East (panel room)

        // Foreman's Office (Конторка прораба - Bonus Zone 1: x 38..52, y 52..62)
        R(38, 61, 52, 62),                          // North wall
        R(51, 52, 52, 61),                          // East wall
        R(38, 52, 51, 53),                          // South wall
        R(38, 53, 39, 55), R(38, 58, 39, 61),       // West wall (locked door at y 55..58)

        // Unfinished 3-Level Building (x 45..76, y 20..50)
        // West wall with main entry (y 24..27) and wall breach (y 34..37)
        R(45, 20, 46, 24), R(45, 27, 46, 34), R(45, 37, 46, 50),
        // North wall with scaffolding entry (x 53..57) and upper exit (x 69..72)
        R(46, 49, 53, 50), R(57, 49, 69, 50), R(72, 49, 76, 50),
        // South wall with pit-side entry (x 50..54) and east exit (x 66..70)
        R(46, 20, 50, 21), R(54, 20, 66, 21), R(70, 20, 76, 21),
        // East wall facing warehouse yard (gaps at y 27..31 and y 40..44)
        R(75, 21, 76, 27), R(75, 31, 76, 40), R(75, 44, 76, 49),
        // Internal structural shear walls between Level 1 / Level 2 / Level 3
        R(57, 21, 58, 28), R(57, 33, 58, 41), R(57, 45, 58, 49),
        R(67, 21, 68, 25), R(67, 30, 68, 38), R(67, 43, 68, 49),

        // Excavation Pit / Basement (Котлован: x 24..74, y 4..18)
        R(24, 17, 44, 18), R(48, 17, 71, 18),       // North retaining wall (entrances at x 44..48 and east x 71..74)
        R(24, 4, 25, 14),                           // West retaining wall (west stairs at y 14..17)
        R(25, 4, 74, 5),                            // South retaining wall
        R(73, 5, 74, 14),                           // East retaining wall (east stairs at y 14..17)
        // Concrete columns inside the pit (narrow stealth passages)
        R(31, 7, 33, 10), R(31, 13, 33, 15),
        R(39, 9, 41, 13), R(47, 7, 49, 11),
        R(55, 11, 57, 15), R(63, 7, 65, 11), R(68, 12, 70, 14),

        // Tool Warehouse & Main Goal (Склад инструментов - Main Goal + Bonus Zone 2: x 78..97, y 20..48)
        R(78, 47, 97, 48),                          // North wall
        R(96, 20, 97, 47),                          // East wall
        R(78, 20, 90, 21), R(94, 20, 96, 21),       // South wall (spare escape exit at x 90..94!)
        R(78, 21, 79, 31), R(78, 35, 79, 47),       // West wall (main locked+alarmed gate at y 31..35)
        // Divider between Main Warehouse (y 29..47) and Bonus Tool Storage (y 21..28), doorway at x 84..87
        R(79, 28, 84, 29), R(87, 28, 96, 29),
    };

    [MenuItem("DeadQuiet/Build ConstructionSite Scene")]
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
        UpdateVanArmorSprites();

        var building = AssetDatabase.LoadAssetAtPath<BuildingData>("Assets/Data/Map/Buildings/Building_monolit.asset");
        ItemData steelPlates = Existing("SteelPlates");
        if (steelPlates != null)
        {
            steelPlates.displayName = "Листы закалённой стали и сварочный аппарат";
            steelPlates.slotsTaken = 4; // 2x2 heavy cargo
            steelPlates.category = ItemCategory.KeyPart;
            EditorUtility.SetDirty(steelPlates);
        }

        if (building != null)
        {
            building.raidSceneName = "ConstructionSite";
            building.difficulty = "Средняя–Высокая";
            building.dangerLevel = 3;
            building.intel = "Открытая площадка, много леса, ждите обвалов.";
            if (steelPlates != null) building.mainGoal = steelPlates;
            EditorUtility.SetDirty(building);
        }

        var difficulty = LoadOrCreate<BuildingDifficultyData>(DataDir + "BuildingDifficultyData_ConstructionSite.asset");
        difficulty.buildingId = "monolit";
        difficulty.displayName = "Стройплощадка «Монолит»";
        difficulty.areaTiles = new Vector2Int(100, 65);
        difficulty.targetEnemyCount = 18;
        difficulty.trapTypesCount = 6;
        difficulty.lockedDoorsCount = 2;
        difficulty.alarmsCount = 1;
        difficulty.routesToGoal = 4;
        difficulty.enemyHealthMultiplier = 1.35f;
        difficulty.enemyVisionRangeMultiplier = 1.25f;
        difficulty.enemyHearingMultiplier = 1.20f;
        difficulty.enemySpeedMultiplier = 1.08f;
        difficulty.enemyDamageMultiplier = 1.20f;
        EditorUtility.SetDirty(difficulty);

        // ---- 2. Items ----
        ItemData scrapMetal = Existing("ScrapMetal");
        ItemData bolt = Existing("Bolt");
        ItemData wire = Existing("Wire");
        ItemData fuel = Existing("FuelCanister");
        ItemData repairKit = Existing("RepairKit");
        ItemData cutters = Existing("WireCutters");
        ItemData lockpick = Existing("Lockpick") ?? CreateItem("Lockpick", "Отмычка", new Color(0.85f, 0.80f, 0.45f), ItemCategory.Misc, 3);
        ItemData bandage = Existing("Bandage");
        ItemData bottle = AssetDatabase.LoadAssetAtPath<ItemData>(ItemsDir + "Item_ThrowBottle.asset");
        ItemData warehouseKey = CreateItem("WarehouseGateKey", "Ключ от ворот склада", new Color(0.95f, 0.78f, 0.20f), ItemCategory.Misc, 1);
        ItemData officeKey = CreateItem("ForemanOfficeKey", "Ключ от конторы прораба", new Color(0.85f, 0.65f, 0.25f), ItemCategory.Misc, 1);

        // ---- 3. EnemyData (Runner & Armored Guard) ----
        EnemyData runnerData = MakeRunnerEnemyData();
        EnemyData guardData = MakeArmoredGuardEnemyData();

        // ---- 4. TrapData SOs & Prefabs (6 types) ----
        TrapData scaffoldData = MakeTrap("TrapData_ScaffoldingCollapse", t =>
        {
            t.displayName = "Строительные леса";
            t.pushPrompt = "[E] Толкнуть леса";
            t.noiseRadius = 20f;
            t.damage = 55f;
            t.zombieDamage = 260f;
            t.firedMessage = "Строительные леса обрушились!";
            t.emitAtPlayer = false;
            t.triggerOnce = true;
            t.disarmRange = 2.0f;
            t.fallDistance = 2.6f;
            t.fallDuration = 0.26f;
            t.gunshotMinSoundRadius = 7f;
            t.gunshotTriggerDistance = 5.5f;
            t.crushZoneSize = new Vector2(4.8f, 2.8f);
            t.idleColor = Color.white;
            t.firedColor = new Color(0.55f, 0.50f, 0.45f, 0.9f);
            t.vfxId = "trap_debris_dust";
        });

        TrapData holeData = MakeTrap("TrapData_FloorHole", t =>
        {
            t.displayName = "Пробоина в перекрытии";
            t.noiseRadius = 8f;
            t.damage = 22f;
            t.firedMessage = "Вы провалились в пробоину перекрытия!";
            t.emitAtPlayer = true;
            t.rearmDelay = 2.0f;
            t.holeDustInterval = 3.2f;
            t.idleColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            t.vfxId = "trap_debris_dust";
        });

        TrapData rebarData = MakeTrap("TrapData_SharpRebar", t =>
        {
            t.displayName = "Острая арматура";
            t.noiseRadius = 3f;
            t.damage = 15f;
            t.firedMessage = "Вы напоролись на острую арматуру!";
            t.emitAtPlayer = true;
            t.crouchSafe = false;
            t.rearmDelay = 1.2f;
            t.idleColor = new Color(0.95f, 0.90f, 0.85f, 1f);
            t.firedColor = new Color(0.95f, 0.55f, 0.45f, 1f);
            t.vfxId = "hit_metal";
        });

        TrapData brickData = MakeTrap("TrapData_BrokenBrick", t =>
        {
            t.displayName = "Битый кирпич и щебень";
            t.noiseRadius = 8f;
            t.damage = 0f;
            t.firedMessage = "Хруст битого кирпича под ногами!";
            t.emitAtPlayer = true;
            t.crouchSafe = true;
            t.repeatWhileMoving = true;
            t.repeatInterval = 0.7f;
            t.idleColor = new Color(0.92f, 0.88f, 0.84f, 0.95f);
            t.firedColor = new Color(1f, 0.78f, 0.65f, 0.95f);
            t.vfxId = "hit_stone";
        });

        TrapData craneData = MakeTrap("TrapData_CraneLoad", t =>
        {
            t.displayName = "Груз на кране";
            t.noiseRadius = 15f;
            t.damage = 35f;
            t.zombieDamage = 140f;
            t.firedMessage = "Вас задел раскачивающийся груз крана!";
            t.swingAmplitude = 5.2f;
            t.swingPeriod = 4.6f;
            t.swingHitRadius = 1.45f;
            t.swingHitCooldown = 1.1f;
            t.vfxId = "hit_metal";
        });

        TrapData officeLockData = MakeTrap("TrapData_OfficeDoorLock", t =>
        {
            t.displayName = "Дверь конторы прораба";
            t.noiseRadius = 0f;
            t.keyItem = officeKey;
            t.keyUnlockTime = 0.5f;
            t.consumeKey = false;
            t.disarmItem = lockpick;
            t.consumeDisarmItem = true;
            t.disarmHoldTime = 2.0f;
            t.disarmRange = 1.8f;
            t.idleColor = new Color(0.95f, 0.82f, 0.68f, 1f);
            t.disarmedColor = new Color(0.45f, 0.65f, 0.45f, 0.30f);
        });

        TrapData warehouseLockData = MakeTrap("TrapData_WarehouseGateLock", t =>
        {
            t.displayName = "Ворота склада";
            t.noiseRadius = 0f;
            t.keyItem = warehouseKey;
            t.keyUnlockTime = 0.5f;
            t.consumeKey = false;
            t.disarmItem = lockpick;
            t.consumeDisarmItem = true;
            t.disarmHoldTime = 2.4f;
            t.disarmRange = 2.0f;
            t.idleColor = new Color(0.92f, 0.72f, 0.65f, 1f);
            t.disarmedColor = new Color(0.45f, 0.65f, 0.45f, 0.30f);
        });

        TrapData alarmData = MakeTrap("TrapData_WarehouseAlarm", t =>
        {
            t.displayName = "Сигнализация ворот склада";
            t.noiseRadius = 35f;
            t.damage = 0f;
            t.firedMessage = "СРАБОТАЛА СИГНАЛИЗАЦИЯ СКЛАДА! (35 м)";
            t.emitAtPlayer = false;
            t.triggerOnce = true;
            t.canBeDisarmed = true;
            t.disarmItem = cutters;
            t.consumeDisarmItem = true;
            t.disarmHoldTime = 2.0f;
            t.disarmRange = 1.8f;
            t.idleColor = new Color(0.95f, 0.25f, 0.20f, 0.65f);
            t.firedColor = new Color(1f, 0.15f, 0.10f, 0.90f);
            t.disarmedColor = new Color(0.25f, 0.75f, 0.35f, 0.45f);
            t.vfxId = "trap_electric_sparks";
        });

        GameObject scaffoldPrefab = BuildScaffoldingPrefab(scaffoldData);
        GameObject holePrefab = BuildFloorHolePrefab(holeData);
        GameObject rebarPrefab = BuildZoneTrapPrefab("Trap_SharpRebar", rebarData, "Assets/Sprites/Walls/wall_rubble_concrete_slab.png", new Vector2(2.0f, 1.8f));
        GameObject brickPrefab = BuildZoneTrapPrefab("Trap_BrokenBrick", brickData, "Assets/Sprites/Floors/floor_rubble_bricks.png", new Vector2(2.6f, 2.2f));
        GameObject cranePrefab = BuildCraneLoadPrefab(craneData);
        GameObject officeDoorPrefab = BuildLockedDoorPrefab("Trap_LockedDoor_Office", officeLockData, "Assets/Sprites/Doors/door_wooden_closed_01.png", new Vector2(1.0f, 3.0f));
        GameObject warehouseGatePrefab = BuildLockedDoorPrefab("Trap_LockedGate_Warehouse", warehouseLockData, "Assets/Sprites/Doors/door_metal_barred_01.png", new Vector2(1.0f, 4.0f));
        GameObject alarmPrefab = BuildZoneTrapPrefab("Trap_WarehouseAlarm", alarmData, "Assets/Sprites/Traps/trap_alarm_sensor.png", new Vector2(2.0f, 3.6f));
        GameObject panelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "Trap_AlarmPanel.prefab");

        // ---- 5. RaidSiteData & Tutorial Hint ----
        var site = LoadOrCreate<RaidSiteData>(DataDir + "RaidSiteData_ConstructionSite.asset");
        site.building = building;
        site.difficulty = difficulty;
        EditorUtility.SetDirty(site);

        var hintData = LoadOrCreate<TutorialHintData>(DataDir + "TutorialHints_ConstructionSite.asset");
        hintData.hints.Clear();
        hintData.hints.Add(new TutorialHintData.Hint
        {
            id = "cs_scaffolding",
            text = "Леса шатаются. Толкни их, когда рядом враги",
            seconds = 6.5f
        });
        EditorUtility.SetDirty(hintData);

        // ---- 6. Build Scene Root & Tilemaps ----
        levelRoot = new GameObject("CS_Level").transform;
        BuildTilemaps();

        // ---- 7. Props, Barricades, Machinery, Mini-Stories & Visuals ----
        BuildEnvironmentProps();

        // ---- 8. Traps ----
        Transform trapRoot = Child(levelRoot, "CS_Traps");

        // 3 Collapsing Scaffolding traps right above patrol routes
        PlaceScaffolding(trapRoot, scaffoldPrefab, "Scaffolding_Building_North", new Vector2(54.0f, 43.0f), new Vector2(4.4f, 1.6f), Vector2.down);
        PlaceScaffolding(trapRoot, scaffoldPrefab, "Scaffolding_Building_Mid", new Vector2(62.5f, 34.5f), new Vector2(4.4f, 1.6f), Vector2.left);
        PlaceScaffolding(trapRoot, scaffoldPrefab, "Scaffolding_WarehouseApproach", new Vector2(72.5f, 35.5f), new Vector2(4.4f, 1.6f), Vector2.down);

        // 3 Floor Holes on Level 2 (with plank bridges next to them & drop targets to Level 1)
        PlaceFloorHole(trapRoot, holePrefab, "FloorHole_North", new Vector2(61.5f, 44.5f), new Vector2(53.0f, 44.5f));
        PlaceFloorHole(trapRoot, holePrefab, "FloorHole_Center", new Vector2(61.5f, 30.5f), new Vector2(52.5f, 30.5f));
        PlaceFloorHole(trapRoot, holePrefab, "FloorHole_South", new Vector2(62.0f, 23.0f), new Vector2(52.5f, 23.0f));

        // 4 Sharp Rebar traps
        PlaceZoneTrap(trapRoot, rebarPrefab, "SharpRebar_YardRubble", new Vector2(36.0f, 23.0f), 12f, new Vector2(2.0f, 1.8f));
        PlaceZoneTrap(trapRoot, rebarPrefab, "SharpRebar_BuildingL1", new Vector2(51.5f, 38.0f), -18f, new Vector2(2.0f, 1.8f));
        PlaceZoneTrap(trapRoot, rebarPrefab, "SharpRebar_PitWest", new Vector2(36.0f, 7.5f), 25f, new Vector2(2.0f, 1.8f));
        PlaceZoneTrap(trapRoot, rebarPrefab, "SharpRebar_PitEast", new Vector2(59.0f, 14.5f), -10f, new Vector2(2.0f, 1.8f));

        // 5 Broken Brick & Rubble noise traps (8m)
        PlaceZoneTrap(trapRoot, brickPrefab, "BrokenBrick_YardWest", new Vector2(20.5f, 32.0f), 0f, new Vector2(2.8f, 2.4f));
        PlaceZoneTrap(trapRoot, brickPrefab, "BrokenBrick_YardSouth", new Vector2(29.0f, 23.5f), 15f, new Vector2(2.8f, 2.2f));
        PlaceZoneTrap(trapRoot, brickPrefab, "BrokenBrick_BreachEntry", new Vector2(47.2f, 35.5f), 0f, new Vector2(2.4f, 2.4f));
        PlaceZoneTrap(trapRoot, brickPrefab, "BrokenBrick_BuildingSouth", new Vector2(52.0f, 25.0f), -12f, new Vector2(2.6f, 2.2f));
        PlaceZoneTrap(trapRoot, brickPrefab, "BrokenBrick_WarehouseYard", new Vector2(77.0f, 26.5f), 5f, new Vector2(2.4f, 2.2f));

        // 1 Swinging Crane Load in central yard
        PlaceCraneLoad(trapRoot, cranePrefab, "CraneLoad_MainYard", new Vector2(38.0f, 41.0f), Vector2.right, 0f);

        // 2 Locked Doors: Foreman's Office & Warehouse Gate
        PlaceLockedDoor(trapRoot, officeDoorPrefab, "LockedDoor_ForemanOffice", new Vector2(38.5f, 56.5f), new Vector2(1.0f, 3.0f));
        PlaceLockedDoor(trapRoot, warehouseGatePrefab, "LockedGate_Warehouse", new Vector2(78.5f, 33.0f), new Vector2(1.0f, 4.0f));

        // Warehouse Gate Alarm (35m) + Alarm Panel in Eastern Cabin
        Trap warehouseAlarm = PlaceZoneTrap(trapRoot, alarmPrefab, "WarehouseGate_Alarm", new Vector2(79.6f, 33.0f), 0f, new Vector2(1.8f, 3.6f));
        PlaceAlarmPanel(trapRoot, panelPrefab, "Cabin_AlarmPanel", new Vector2(31.5f, 59.8f), warehouseAlarm, alarmData);

        // Tutorial hint zone near first scaffolding
        var hintGo = new GameObject("CS_TutorialHint_Scaffolding");
        hintGo.transform.SetParent(levelRoot, false);
        hintGo.transform.position = new Vector2(51.0f, 43.0f);
        var hz = hintGo.AddComponent<TutorialHintZone>();
        hz.data = hintData;
        hz.hintId = "cs_scaffolding";
        hz.radius = 5.5f;

        // ---- 9. Loot & 2 Variants ----
        BuildLoot(steelPlates, warehouseKey, officeKey, scrapMetal, bolt, wire, fuel, repairKit, cutters, lockpick, bandage, bottle);

        // ---- 10. 18 Enemies (14 workers, 2 perched runners, 2 armored guards with flashlights) ----
        BuildEnemies(runnerData, guardData);

        // ---- 11. Atmosphere: Lighting (<= 8 active), Notes (4), Ambient Zones (4), Scripted Events (3) ----
        BuildAtmosphere();

        // ---- 12. Van Door, Site Controller, Player, CameraSettings, Pathfinding ----
        BuildVanDoorAndController(site);
        SetupPlayerAndCamera(new Vector2(6.5f, 27.5f));
        SetupPathfinding();
        FixAllLightsAndShadowsTargetLayers();

        AddToBuildSettings();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[ConstructionSiteBuilder] Built ConstructionSite scene (100x65, 18 enemies, 6 trap types, 4 routes).");
    }

    // ---------------- Tilemaps (WeightedFloorTile variations) ----------------

    static void BuildTilemaps()
    {
        var gridGo = new GameObject("CS_Grid");
        gridGo.transform.SetParent(levelRoot, false);
        gridGo.AddComponent<Grid>().cellSize = Vector3.one;

        floorMap = NewTilemap(gridGo.transform, "Floor", "Floor", 0);
        decalMap = NewTilemap(gridGo.transform, "FloorDetails", "Floor", 1);
        wallMap = NewTilemap(gridGo.transform, "Walls", "Walls", 0);

        // Weighted floor tiles (dirt, gravel, mud, asphalt, concrete, planks, metal grate)
        var wfYard = MakeWeightedTile(FloorDir + "WF_CS_Yard.asset", 601,
            ("Assets/Art/Exterior/Ground/ext_floor_gravel.png", 4f, new Color(0.82f, 0.80f, 0.76f, 1f), true),
            ("Assets/Art/Exterior/Ground/ext_floor_dead_grass.png", 2f, new Color(0.76f, 0.72f, 0.64f, 1f), true),
            ("Assets/Art/Exterior/Ground/ext_floor_mud_puddles.png", 1.5f, new Color(0.72f, 0.70f, 0.66f, 1f), true),
            ("Assets/Sprites/Floors/floor_dirt_grass.png", 1.5f, new Color(0.76f, 0.74f, 0.68f, 1f), true));

        var wfAsphalt = MakeWeightedTile(FloorDir + "WF_CS_Asphalt.asset", 602,
            ("Assets/Sprites/Floors/floor_asphalt_cracked.png", 5f, new Color(0.72f, 0.74f, 0.78f, 1f), true),
            ("Assets/Art/Exterior/Ground/ext_floor_gravel.png", 1.2f, new Color(0.68f, 0.70f, 0.72f, 1f), true));

        var wfConcrete = MakeWeightedTile(FloorDir + "WF_CS_Concrete.asset", 603,
            ("Assets/Sprites/Floors/floor_concrete_smooth.png", 3f, new Color(0.84f, 0.86f, 0.88f, 1f), false),
            ("Assets/Sprites/Floors/floor_concrete_cracked.png", 3f, new Color(0.80f, 0.82f, 0.84f, 1f), true),
            ("Assets/Sprites/Floors/floor_concrete_stained.png", 1.5f, new Color(0.75f, 0.76f, 0.78f, 1f), true));

        var wfLevel2 = MakeWeightedTile(FloorDir + "WF_CS_Level2.asset", 604,
            ("Assets/Sprites/Floors/floor_concrete_cracked.png", 4f, new Color(0.92f, 0.94f, 0.96f, 1f), true),
            ("Assets/Sprites/Floors/floor_concrete_smooth.png", 2f, new Color(0.94f, 0.95f, 0.98f, 1f), false));

        var wfCabins = MakeWeightedTile(FloorDir + "WF_CS_Cabins.asset", 605,
            ("Assets/Sprites/Floors/floor_wooden_planks.png", 4f, new Color(0.85f, 0.78f, 0.68f, 1f), false),
            ("Assets/Sprites/Floors/floor_linoleum_dirty.png", 2f, new Color(0.80f, 0.78f, 0.72f, 1f), false));

        var wfPit = MakeWeightedTile(FloorDir + "WF_CS_Pit.asset", 606,
            ("Assets/Art/Exterior/Ground/ext_floor_mud_puddles.png", 4f, new Color(0.55f, 0.56f, 0.60f, 1f), true),
            ("Assets/Sprites/Floors/floor_concrete_stained.png", 2f, new Color(0.50f, 0.52f, 0.56f, 1f), true));

        var wfWarehouse = MakeWeightedTile(FloorDir + "WF_CS_Warehouse.asset", 607,
            ("Assets/Sprites/Floors/floor_concrete_stained.png", 4f, new Color(0.74f, 0.76f, 0.80f, 1f), true),
            ("Assets/Sprites/Floors/floor_metal_grate_01.png", 1.4f, new Color(0.70f, 0.74f, 0.78f, 1f), false),
            ("Assets/Sprites/Floors/floor_metal_grate_02.png", 1.0f, new Color(0.70f, 0.74f, 0.78f, 1f), false));

        // Base fills
        Fill(floorMap, wfYard, R(0, 0, 100, 65));
        Fill(floorMap, wfAsphalt, R(1, 20, 14, 44));         // Entrance asphalt apron
        Fill(floorMap, wfCabins, R(17, 53, 33, 61));         // Cabins floor
        Fill(floorMap, wfCabins, R(39, 53, 51, 61));         // Foreman's Office floor
        Fill(floorMap, wfConcrete, R(46, 21, 58, 49));       // Building Level 1
        Fill(floorMap, wfLevel2, R(58, 21, 68, 49));         // Building Level 2
        Fill(floorMap, wfLevel2, R(68, 21, 75, 49));         // Building Level 3
        Fill(floorMap, wfPit, R(25, 5, 73, 17));             // Excavation Pit
        Fill(floorMap, wfWarehouse, R(79, 21, 96, 47));      // Warehouse + Tool Storage

        // Concrete wall & fence tiles
        Tile tConcreteWall = MakeSpriteTile("Wall_Concrete", "Assets/Sprites/Walls/wall_concrete_cracked.png", new Color(0.74f, 0.76f, 0.80f, 1f), true);
        Tile tFenceWall = MakeSpriteTile("Wall_Fence", "Assets/Sprites/Walls/wall_chainlink_fence_01.png", new Color(0.72f, 0.76f, 0.82f, 1f), true);

        wallMap.gameObject.layer = ObstacleLayer;
        var rb = wallMap.gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Static;
        var composite = wallMap.gameObject.AddComponent<CompositeCollider2D>();
        composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        var tc = wallMap.gameObject.AddComponent<TilemapCollider2D>();
        tc.compositeOperation = Collider2D.CompositeOperation.Merge;

        for (int i = 0; i < WallRects.Length; i++)
        {
            // First 8 rects are perimeter & gate chainlink fences
            Tile t = i < 8 ? tFenceWall : tConcreteWall;
            Fill(wallMap, t, WallRects[i]);
        }

        // Shadow casters for solid walls (skip thin chainlink fences so outdoor floodlights shine through fence!)
        Transform shadowRoot = Child(levelRoot, "CS_WallShadows");
        for (int i = 8; i < WallRects.Length; i++)
        {
            AddShadow(shadowRoot, WallRects[i]);
        }
    }

    // ---------------- Props, Machinery, Planks, Stairs & Mini-Stories ----------------

    static void BuildEnvironmentProps()
    {
        Transform propRoot = Child(levelRoot, "CS_Props");
        Transform decalRoot = Child(levelRoot, "CS_Decals");
        Transform shadowRoot = Child(levelRoot, "CS_PropShadows");

        // 1. White Van at West Entry (solid obstacle)
        PlaceProp(propRoot, shadowRoot, "Prop_PlayerVan", "Assets/Art/Exterior/Vehicles/ext_vehicle_van_white.png",
            new Vector2(6.5f, 32.0f), new Vector2(7.6f, 3.4f), 0f, true);

        // 2. Mini-Story #2: Barricade of concrete blocks & barrels at the main west gate
        PlaceProp(propRoot, shadowRoot, "Barricade_Concrete_N", "Assets/Sprites/Walls/wall_concrete_barrier.png", new Vector2(14.5f, 35.8f), new Vector2(2.6f, 1.2f), 12f, true);
        PlaceProp(propRoot, shadowRoot, "Barricade_Concrete_S", "Assets/Sprites/Walls/wall_concrete_barrier.png", new Vector2(14.5f, 28.0f), new Vector2(2.6f, 1.2f), -10f, true);
        PlaceProp(propRoot, shadowRoot, "Barricade_Barrel_1", "Assets/Sprites/Containers/container_barrel_metal_blue.png", new Vector2(15.2f, 34.4f), new Vector2(1.0f, 1.0f), 0f, true);
        PlaceProp(propRoot, shadowRoot, "Barricade_Barrel_2", "Assets/Sprites/Containers/container_barrel_metal_blue.png", new Vector2(15.0f, 29.4f), new Vector2(1.0f, 1.0f), 0f, true);
        PlaceProp(propRoot, null, "Barricade_RoadStriped", "Assets/Art/Exterior/Barricades/ext_barricade_road_striped.png", new Vector2(11.0f, 26.2f), new Vector2(2.4f, 1.0f), 5f, false);

        // 3. Open Yard Machinery & Material Stacks (cover & silhouette)
        PlaceProp(propRoot, shadowRoot, "Yard_BrickStack_1", "Assets/Sprites/Walls/wall_bricks_stack.png", new Vector2(22.0f, 39.0f), new Vector2(3.2f, 1.8f), 0f, true);
        PlaceProp(propRoot, shadowRoot, "Yard_SteelBeams_1", "Assets/Sprites/Walls/wall_steel_beams_stack.png", new Vector2(28.0f, 34.0f), new Vector2(3.6f, 2.2f), 0f, true);
        PlaceProp(propRoot, shadowRoot, "Yard_ConcretePipes", "Assets/Sprites/Walls/wall_concrete_pipes_stack.png", new Vector2(24.0f, 25.5f), new Vector2(3.4f, 1.8f), 8f, true);
        PlaceProp(propRoot, shadowRoot, "Yard_Forklift", "Assets/Sprites/Furniture/furniture_forklift_yellow.png", new Vector2(33.5f, 30.0f), new Vector2(3.0f, 2.6f), -15f, true);
        PlaceProp(propRoot, shadowRoot, "Yard_ConcreteMixer", "Assets/Sprites/Furniture/furniture_concrete_mixer.png", new Vector2(39.5f, 26.5f), new Vector2(1.8f, 1.8f), 20f, true);
        PlaceProp(propRoot, shadowRoot, "Yard_PickupTruck", "Assets/Art/Exterior/Vehicles/ext_vehicle_pickup_brown.png", new Vector2(19.0f, 19.5f), new Vector2(4.4f, 2.4f), 6f, true);
        PlaceProp(propRoot, shadowRoot, "Yard_ShippingContainer", "Assets/Sprites/Containers/container_shipping_blue.png", new Vector2(32.0f, 47.0f), new Vector2(5.0f, 2.5f), 0f, true);
        PlaceProp(propRoot, shadowRoot, "Yard_Pallets_1", "Assets/Sprites/Furniture/furniture_pallets_stack.png", new Vector2(39.0f, 33.5f), new Vector2(2.4f, 1.5f), 0f, true);
        PlaceProp(propRoot, shadowRoot, "Yard_Dumpster", "Assets/Sprites/Containers/container_dumpster_rubble.png", new Vector2(18.0f, 46.5f), new Vector2(2.8f, 1.6f), 0f, true);
        PlaceProp(propRoot, shadowRoot, "Yard_Generator", "Assets/Sprites/Furniture/furniture_generator_industrial.png", new Vector2(16.5f, 50.2f), new Vector2(2.4f, 1.4f), 0f, true);

        // Crane Tower Base (north of swinging load)
        PlaceProp(propRoot, shadowRoot, "Crane_TowerBase", "Assets/Sprites/Walls/wall_steel_beams_stack.png", new Vector2(38.0f, 46.5f), new Vector2(3.4f, 3.0f), 0f, true);
        PlaceDecal(decalRoot, "Crane_WarningSign_W", "Assets/Sprites/Traps/trap_warning_sign.png", new Vector2(31.8f, 41.0f), new Vector2(1.0f, 1.0f), 0f);
        PlaceDecal(decalRoot, "Crane_WarningSign_E", "Assets/Sprites/Traps/trap_warning_sign.png", new Vector2(44.0f, 41.0f), new Vector2(1.0f, 1.0f), 0f);

        // Floodlight poles around the yard
        PlaceProp(propRoot, null, "FloodlightPole_W", "Assets/Art/Exterior/StreetFurniture/ext_street_lamp.png", new Vector2(20.5f, 35.5f), new Vector2(1.2f, 2.2f), 0f, false);
        PlaceProp(propRoot, null, "FloodlightPole_C", "Assets/Art/Exterior/StreetFurniture/ext_street_lamp.png", new Vector2(37.0f, 28.5f), new Vector2(1.2f, 2.2f), 0f, false);
        PlaceProp(propRoot, null, "FloodlightPole_E", "Assets/Art/Exterior/StreetFurniture/ext_street_lamp.png", new Vector2(76.5f, 41.5f), new Vector2(1.2f, 2.2f), 0f, false);

        // 4. Burning Barrel outside Cabins + Mini-Story #5: Abandoned lunch with gas stove on table inside Cabin
        PlaceProp(propRoot, null, "Cabin_FireBarrel_Base", "Assets/Sprites/Containers/container_barrel_metal_blue.png", new Vector2(23.5f, 49.6f), new Vector2(1.1f, 1.1f), 0f, true);
        PlaceDecal(decalRoot, "Cabin_FireBarrel_Flame", "Assets/Art/Exterior/Debris/ext_campfire.png", new Vector2(23.5f, 49.8f), new Vector2(1.2f, 1.2f), 0f, "Props", 3);
        PlaceProp(propRoot, shadowRoot, "Cabin_LunchTable", "Assets/Sprites/Furniture/furniture_table_wooden_01.png", new Vector2(20.0f, 56.5f), new Vector2(2.4f, 1.3f), 0f, true);
        PlaceDecal(decalRoot, "Cabin_GasStove", "Assets/Sprites/Van/van_gas_stove_kettle.png", new Vector2(19.6f, 56.6f), new Vector2(0.85f, 0.85f), 0f, "Props", 3);
        PlaceDecal(decalRoot, "Cabin_CannedFood", "Assets/Sprites/Items/item_canned_food.png", new Vector2(20.6f, 56.5f), new Vector2(0.55f, 0.55f), 15f, "Props", 3);
        PlaceProp(propRoot, null, "Cabin_Chair", "Assets/Sprites/Furniture/furniture_chair_wooden.png", new Vector2(20.0f, 55.2f), new Vector2(0.9f, 0.9f), 18f, false);
        PlaceProp(propRoot, shadowRoot, "Cabin_Locker", "Assets/Sprites/Containers/container_locker_metal_open.png", new Vector2(27.5f, 59.8f), new Vector2(1.2f, 1.2f), 0f, true);

        // 5. Foreman's Office (Bonus Zone 1) + Mini-Story #1: Hard hat & Foreman's Note
        PlaceProp(propRoot, shadowRoot, "Office_Desk", "Assets/Sprites/Furniture/furniture_desk_office.png", new Vector2(45.5f, 58.2f), new Vector2(3.0f, 1.5f), 0f, true);
        PlaceDecal(decalRoot, "Office_Computer", "Assets/Sprites/Furniture/furniture_computer_retro.png", new Vector2(44.8f, 58.3f), new Vector2(0.9f, 0.9f), 0f, "Props", 3);
        PlaceDecal(decalRoot, "Office_Radio", "Assets/Sprites/Furniture/furniture_radio_old.png", new Vector2(46.5f, 58.3f), new Vector2(0.7f, 0.7f), -10f, "Props", 3);
        // Hard hat proxy marker (no dedicated helmet sprite — noted in final report)
        PlaceDecal(decalRoot, "Office_ForemanHardHat_Proxy", "Assets/Sprites/Traps/trap_warning_sign.png", new Vector2(45.7f, 57.1f), new Vector2(0.55f, 0.55f), 25f, "Props", 3);
        PlaceProp(propRoot, shadowRoot, "Office_Cabinet", "Assets/Sprites/Containers/container_cabinet_wooden.png", new Vector2(49.5f, 59.5f), new Vector2(1.4f, 1.2f), 0f, true);

        // 6. Unfinished 3-Level Building: Stairs, Ladders, Scaffolding Decks, Plank Bridges around Floor Holes
        PlaceDecal(decalRoot, "Stairs_L1_to_L2_N", "Assets/Sprites/Floors/floor_stairs_concrete_01.png", new Vector2(57.5f, 43.0f), new Vector2(2.4f, 2.6f), 0f);
        PlaceDecal(decalRoot, "Stairs_L1_to_L2_S", "Assets/Sprites/Floors/floor_stairs_concrete_02.png", new Vector2(57.5f, 30.5f), new Vector2(2.4f, 2.6f), 0f);
        PlaceDecal(decalRoot, "Stairs_L2_to_L3_N", "Assets/Sprites/Floors/floor_stairs_concrete_03.png", new Vector2(67.5f, 40.5f), new Vector2(2.4f, 2.6f), 0f);
        PlaceDecal(decalRoot, "Stairs_L2_to_L3_S", "Assets/Sprites/Floors/floor_stairs_concrete_04.png", new Vector2(67.5f, 27.5f), new Vector2(2.4f, 2.6f), 0f);
        PlaceDecal(decalRoot, "Ladder_Scaffolding_N", "Assets/Sprites/Furniture/furniture_ladder_metal_01.png", new Vector2(55.0f, 49.5f), new Vector2(1.2f, 2.2f), 0f);
        PlaceDecal(decalRoot, "Ladder_Scaffolding_E", "Assets/Sprites/Furniture/furniture_ladder_metal_02.png", new Vector2(75.5f, 42.0f), new Vector2(1.2f, 2.2f), 90f);

        // Wooden plank bypass walkways right beside each Floor Hole so player clearly sees how to bypass
        PlaceDecal(decalRoot, "PlankBridge_HoleN", "Assets/Sprites/Floors/floor_wooden_planks.png", new Vector2(64.5f, 44.5f), new Vector2(1.6f, 3.2f), 0f);
        PlaceDecal(decalRoot, "PlankBridge_HoleC", "Assets/Sprites/Floors/floor_wooden_planks.png", new Vector2(64.5f, 30.5f), new Vector2(1.6f, 3.2f), 0f);
        PlaceDecal(decalRoot, "PlankBridge_HoleS", "Assets/Sprites/Floors/floor_wooden_planks.png", new Vector2(65.0f, 23.0f), new Vector2(1.6f, 3.0f), 0f);

        // Mini-Story #3: Worker's body near scaffolding + blood puddle
        PlaceDecal(decalRoot, "Story_WorkerBody_Blood", "Assets/Sprites/Floors/floor_blood_puddle_01.png", new Vector2(52.0f, 41.2f), new Vector2(1.8f, 1.5f), 20f);
        PlaceDecal(decalRoot, "Story_WorkerBody_Tools", "Assets/Sprites/Containers/container_toolbox_red.png", new Vector2(53.2f, 40.6f), new Vector2(0.85f, 0.85f), -30f, "Props", 2);

        // Dangling sparking wires in building & pit
        PlaceDecal(decalRoot, "SparkingWire_Building", "Assets/Sprites/Traps/trap_live_wires_sparking.png", new Vector2(49.0f, 29.0f), new Vector2(1.4f, 1.4f), 0f, "Props", 2);
        PlaceDecal(decalRoot, "SparkingWire_Pit", "Assets/Sprites/Traps/trap_live_wires_sparking.png", new Vector2(43.5f, 12.5f), new Vector2(1.4f, 1.4f), 30f, "Props", 2);

        // 7. Excavation Pit Stairs & Mini-Story #4: Trail of bloody footprints into the pit
        PlaceDecal(decalRoot, "Stairs_Pit_West", "Assets/Sprites/Floors/floor_basement_stairs.png", new Vector2(24.5f, 15.5f), new Vector2(2.2f, 2.2f), 0f);
        PlaceDecal(decalRoot, "Stairs_Pit_North", "Assets/Sprites/Floors/floor_basement_stairs.png", new Vector2(46.0f, 17.5f), new Vector2(2.4f, 2.0f), 90f);
        PlaceDecal(decalRoot, "Stairs_Pit_East", "Assets/Sprites/Floors/floor_basement_stairs.png", new Vector2(73.5f, 15.5f), new Vector2(2.2f, 2.2f), 0f);

        Vector2[] bloodTrail =
        {
            new Vector2(22.0f, 17.0f), new Vector2(24.2f, 15.8f), new Vector2(26.8f, 14.5f),
            new Vector2(29.0f, 12.6f), new Vector2(32.5f, 11.4f), new Vector2(36.0f, 10.8f)
        };
        for (int i = 0; i < bloodTrail.Length; i++)
            PlaceDecal(decalRoot, "BloodTrail_Pit_" + i, "Assets/Sprites/Floors/floor_blood_drop_small.png", bloodTrail[i], new Vector2(0.75f, 0.75f), i * 35f);
        PlaceDecal(decalRoot, "BloodPuddle_PitEnd", "Assets/Sprites/Floors/floor_blood_puddle_02.png", new Vector2(37.2f, 10.6f), new Vector2(1.6f, 1.4f), 15f);

        // 8. Tool Warehouse & Bonus Tool Storage Props
        PlaceProp(propRoot, shadowRoot, "Warehouse_Workbench", "Assets/Sprites/Furniture/furniture_workbench_garage.png", new Vector2(88.5f, 45.2f), new Vector2(3.4f, 1.4f), 0f, true);
        PlaceProp(propRoot, shadowRoot, "Warehouse_WeldingKit", "Assets/Sprites/Van/van_welding_kit.png", new Vector2(93.8f, 40.5f), new Vector2(1.3f, 1.3f), 0f, true);
        PlaceProp(propRoot, shadowRoot, "Warehouse_SteelStack", "Assets/Sprites/Walls/wall_steel_beams_stack.png", new Vector2(83.5f, 41.0f), new Vector2(3.2f, 2.0f), 0f, true);
        PlaceProp(propRoot, shadowRoot, "Warehouse_Pallets", "Assets/Sprites/Furniture/furniture_pallets_stack.png", new Vector2(84.0f, 31.5f), new Vector2(2.6f, 1.5f), 0f, true);
        PlaceProp(propRoot, shadowRoot, "ToolStorage_Rack_1", "Assets/Sprites/Containers/container_lockers_mesh_police.png", new Vector2(81.5f, 22.8f), new Vector2(2.8f, 1.4f), 0f, true);
        PlaceProp(propRoot, shadowRoot, "ToolStorage_Rack_2", "Assets/Sprites/Furniture/furniture_shelf_supermarket_empty.png", new Vector2(93.5f, 24.5f), new Vector2(2.6f, 1.4f), 90f, true);

        // Exterior bushes, boulders, puddles & decals around perimeter edges
        PlaceDecal(decalRoot, "Puddle_Yard_1", "Assets/Sprites/Traps/trap_water_puddle.png", new Vector2(17.5f, 38.0f), new Vector2(2.4f, 1.8f), 10f);
        PlaceDecal(decalRoot, "Puddle_Yard_2", "Assets/Sprites/Traps/trap_water_puddle.png", new Vector2(31.0f, 20.5f), new Vector2(2.6f, 1.9f), -20f);
        PlaceDecal(decalRoot, "Puddle_Pit", "Assets/Sprites/Traps/trap_water_puddle.png", new Vector2(51.5f, 9.5f), new Vector2(2.4f, 1.8f), 5f);
        PlaceDecal(decalRoot, "Manhole_Yard", "Assets/Sprites/Floors/floor_manhole_grate_01.png", new Vector2(26.5f, 29.5f), new Vector2(1.2f, 1.2f), 0f);
        PlaceProp(propRoot, null, "Ext_Boulder_SW", "Assets/Art/Exterior/Debris/ext_boulder_large.png", new Vector2(8.0f, 5.5f), new Vector2(2.6f, 2.4f), 0f, true);
        PlaceProp(propRoot, null, "Ext_Rocks_NW", "Assets/Art/Exterior/Debris/ext_rocks_cluster.png", new Vector2(15.0f, 62.5f), new Vector2(2.4f, 1.6f), 15f, true);
        PlaceProp(propRoot, null, "Ext_Bush_NE", "Assets/Art/Exterior/Vegetation/ext_bush_dead.png", new Vector2(95.5f, 61.0f), new Vector2(1.8f, 1.6f), 0f, false);
        PlaceProp(propRoot, null, "Ext_Sandbags_SE", "Assets/Art/Exterior/Barricades/ext_barricade_sandbags.png", new Vector2(86.0f, 14.5f), new Vector2(2.6f, 1.3f), 0f, true);
    }

    // ---------------- Loot & 2 Variants ----------------

    static void BuildLoot(ItemData steelPlates, ItemData warehouseKey, ItemData officeKey,
        ItemData scrapMetal, ItemData bolt, ItemData wire, ItemData fuel,
        ItemData repairKit, ItemData cutters, ItemData lockpick, ItemData bandage, ItemData bottle)
    {
        Transform lootRoot = Child(levelRoot, "CS_Loot");

        // Fixed key items & start kit
        LootTable tMainGoal = MakeLootTable("CS_SteelPlates_Welder", steelPlates);
        LootTable tWarehouseKey = MakeLootTable("CS_WarehouseKey", warehouseKey, bandage);
        LootTable tCabinTools = MakeLootTable("CS_CabinTools", lockpick, cutters, officeKey);
        LootTable tStart = MakeLootTable("CS_Start", bottle, bottle, bandage);

        // Small loot tables (2 variant positions each!)
        LootTable tTin1 = MakeLootTable("CS_TinSheets_1", scrapMetal, scrapMetal, scrapMetal);
        LootTable tTin2 = MakeLootTable("CS_TinSheets_2", scrapMetal, scrapMetal, scrapMetal);
        LootTable tBolts1 = MakeLootTable("CS_Bolts_1", bolt, bolt, bolt, bolt, bolt);
        LootTable tBolts2 = MakeLootTable("CS_Bolts_2", bolt, bolt, bolt, bolt, bolt);
        LootTable tWires = MakeLootTable("CS_Wires", wire, wire, repairKit);
        LootTable tFuel = MakeLootTable("CS_FuelCanisters", fuel, fuel);
        LootTable tBonusTools = MakeLootTable("CS_BonusTools", repairKit, cutters, lockpick, bandage);

        // Main Goal in Warehouse (behind locked + alarmed gate)
        PlaceLootContainer(lootRoot, "Crate_MainGoal_SteelPlates", new Vector2(92.0f, 39.5f), new Vector2(1.6f, 1.2f),
            tMainGoal, "Assets/Sprites/Containers/container_crate_wooden_boarded.png", new Color(1.0f, 0.90f, 0.70f, 1f), true);

        // Warehouse Key inside Foreman's Office (Bonus Zone 1)
        PlaceLootContainer(lootRoot, "Safe_ForemanOffice_Key", new Vector2(49.2f, 55.2f), new Vector2(1.1f, 1.1f),
            tWarehouseKey, "Assets/Sprites/Containers/container_safe_small.png", new Color(1.0f, 0.92f, 0.72f, 1f), true);

        // Lockpick + Cutters + Office Key copy in Workers' Cabin
        PlaceLootContainer(lootRoot, "Toolbox_Cabin_Tools", new Vector2(21.5f, 59.6f), new Vector2(1.1f, 0.9f),
            tCabinTools, "Assets/Sprites/Containers/container_toolbox_red.png", Color.white, true);

        // Starting supply crate near Van
        PlaceLootContainer(lootRoot, "Crate_Start_Van", new Vector2(10.2f, 25.5f), new Vector2(1.1f, 1.1f),
            tStart, "Assets/Sprites/Containers/container_crate_wooden.png", Color.white, false);

        // 2-variant small loot groups
        PlaceLootVariants(lootRoot, "Variants_TinSheets_1", tTin1, "Assets/Sprites/Containers/container_crate_wooden.png",
            new Vector2(27.5f, 41.5f), new Vector2(48.5f, 46.5f));
        PlaceLootVariants(lootRoot, "Variants_TinSheets_2", tTin2, "Assets/Sprites/Containers/container_crate_wooden.png",
            new Vector2(82.0f, 45.2f), new Vector2(89.5f, 24.5f));
        PlaceLootVariants(lootRoot, "Variants_Bolts_1", tBolts1, "Assets/Sprites/Containers/container_toolbox_red.png",
            new Vector2(53.5f, 23.0f), new Vector2(69.5f, 45.5f));
        PlaceLootVariants(lootRoot, "Variants_Bolts_2", tBolts2, "Assets/Sprites/Containers/container_toolbox_red.png",
            new Vector2(34.0f, 14.5f), new Vector2(65.5f, 8.5f));
        PlaceLootVariants(lootRoot, "Variants_Wires", tWires, "Assets/Sprites/Containers/container_chest_metal_rusty.png",
            new Vector2(29.0f, 55.5f), new Vector2(71.5f, 23.5f));
        PlaceLootVariants(lootRoot, "Variants_FuelCanisters", tFuel, "Assets/Sprites/Containers/container_barrel_metal_blue.png",
            new Vector2(16.5f, 21.5f), new Vector2(86.5f, 22.5f));
        PlaceLootVariants(lootRoot, "Variants_BonusToolStorage", tBonusTools, "Assets/Sprites/Containers/container_chest_metal_rusty.png",
            new Vector2(85.0f, 24.5f), new Vector2(91.5f, 26.2f));
    }

    // ---------------- 18 Enemies (14 Workers, 2 Perched Runners, 2 Armored Guards) ----------------

    static void BuildEnemies(EnemyData runnerData, EnemyData guardData)
    {
        Transform zRoot = Child(levelRoot, "CS_Zombies");
        Transform wpAll = Child(levelRoot, "CS_PatrolRoutes");
        var zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie.prefab");

        // --- 4 Sleeping Worker Zombies (Cabins, Foreman's Office, Tool Storage) ---
        PlaceZombie(zRoot, zombiePrefab, "Worker_Sleep_CabinWest", new Vector2(18.5f, 59.0f), Vector2.down, null, null);
        PlaceZombie(zRoot, zombiePrefab, "Worker_Sleep_CabinEast", new Vector2(30.5f, 55.0f), Vector2.left, null, null);
        PlaceZombie(zRoot, zombiePrefab, "Worker_Sleep_Office", new Vector2(43.0f, 55.0f), Vector2.left, null, null);
        PlaceZombie(zRoot, zombiePrefab, "Worker_Sleep_ToolStorage", new Vector2(88.5f, 23.5f), Vector2.left, null, null);

        // --- 10 Patrolling Worker Zombies (manually placed routes) ---
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Worker_Patrol_YardWest", null,
            new[] { new Vector2(18.0f, 34.0f), new Vector2(25.5f, 34.0f), new Vector2(25.5f, 28.0f), new Vector2(18.0f, 28.0f) });

        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Worker_Patrol_YardCrane", null,
            new[] { new Vector2(33.5f, 39.5f), new Vector2(42.5f, 39.5f), new Vector2(42.5f, 43.0f), new Vector2(33.5f, 43.0f) });

        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Worker_Patrol_YardSouth", null,
            new[] { new Vector2(25.0f, 21.5f), new Vector2(41.0f, 21.5f), new Vector2(41.0f, 24.0f), new Vector2(25.0f, 24.0f) });

        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Worker_Patrol_NorthLane", null,
            new[] { new Vector2(35.5f, 50.5f), new Vector2(54.0f, 50.5f), new Vector2(54.0f, 57.0f), new Vector2(35.5f, 57.0f) });

        // Building Level 1 (passes directly under Scaffolding_Building_North!)
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Worker_Patrol_BuildingL1_N", null,
            new[] { new Vector2(48.5f, 41.2f), new Vector2(55.5f, 41.2f), new Vector2(55.5f, 46.0f), new Vector2(48.5f, 46.0f) });

        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Worker_Patrol_BuildingL1_S", null,
            new[] { new Vector2(48.5f, 24.0f), new Vector2(55.0f, 24.0f), new Vector2(55.0f, 33.5f), new Vector2(48.5f, 33.5f) });

        // Building Level 2 (passes near Scaffolding_Building_Mid!)
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Worker_Patrol_BuildingL2", null,
            new[] { new Vector2(60.0f, 34.5f), new Vector2(65.5f, 34.5f), new Vector2(65.5f, 39.5f), new Vector2(60.0f, 39.5f) });

        // Building Level 3 (passes under Scaffolding_WarehouseApproach!)
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Worker_Patrol_BuildingL3", null,
            new[] { new Vector2(70.0f, 33.8f), new Vector2(74.0f, 33.8f), new Vector2(74.0f, 42.5f), new Vector2(70.0f, 42.5f) });

        // Excavation Pit (2 patrols through narrow column maze)
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Worker_Patrol_PitWest", null,
            new[] { new Vector2(28.0f, 11.5f), new Vector2(36.0f, 11.5f), new Vector2(43.5f, 8.5f), new Vector2(36.0f, 14.5f) });

        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Worker_Patrol_PitEast", null,
            new[] { new Vector2(51.5f, 13.5f), new Vector2(60.5f, 10.5f), new Vector2(69.5f, 8.5f), new Vector2(60.5f, 14.5f) });

        // --- 2 «Бегун» (Runners perched on scaffolding, jump down on Alert with noise!) ---
        PlaceZombie(zRoot, zombiePrefab, "Runner_Scaffolding_North", new Vector2(61.0f, 41.0f), Vector2.left, null, runnerData);
        PlaceZombie(zRoot, zombiePrefab, "Runner_Scaffolding_South", new Vector2(63.5f, 26.5f), Vector2.left, null, runnerData);

        // --- 2 Armored Guards with Flashlights patrolling Warehouse approach & interior ---
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "ArmoredGuard_WarehouseYard", guardData,
            new[] { new Vector2(77.0f, 23.5f), new Vector2(77.0f, 37.5f), new Vector2(77.0f, 45.5f), new Vector2(77.0f, 32.0f) });

        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "ArmoredGuard_WarehouseInside", guardData,
            new[] { new Vector2(82.0f, 35.5f), new Vector2(91.5f, 35.5f), new Vector2(91.5f, 43.0f), new Vector2(82.0f, 43.0f) });
    }

    // ---------------- Atmosphere: Lights (<= 8 active), 4 Notes, 4 Ambient, 3 Scripted Events ----------------

    static void BuildAtmosphere()
    {
        Transform atmoRoot = Child(levelRoot, "CS_Atmosphere");

        // Global cold dusk/night ambient light
        var globalGo = new GameObject("CS_GlobalAmbient");
        globalGo.transform.SetParent(atmoRoot, false);
        var gl = globalGo.AddComponent<Light2D>();
        gl.lightType = Light2D.LightType.Global;
        gl.color = new Color(0.32f, 0.44f, 0.68f, 1f);
        gl.intensity = 0.14f;

        // LightBudgetManager (max 8 active lights in view!)
        var budgetCfg = LoadOrCreate<LightBudgetConfig>(AtmoDir + "LightBudgetConfig_ConstructionSite.asset");
        budgetCfg.maxActiveLights = 8;
        budgetCfg.defaultCullDistance = 26f;
        budgetCfg.viewportPadding = 0.35f;
        budgetCfg.updateInterval = 0.12f;
        EditorUtility.SetDirty(budgetCfg);
        var bmGo = new GameObject("LightBudgetManager");
        bmGo.transform.SetParent(atmoRoot, false);
        bmGo.AddComponent<LightBudgetManager>().config = budgetCfg;

        // LightFlickerData assets
        var lFloodOrange = MakeLightData("Light_CS_FloodlightOrange", LightFlickerPattern.Stable, new Color(1.0f, 0.66f, 0.24f, 1f), 0.72f, 0.80f, 12.0f, 0.05f, 0f, 3, shadows: true);
        var lCraneRed = MakeLightData("Light_CS_CraneRed", LightFlickerPattern.EmergencyRedPulse, new Color(1.0f, 0.18f, 0.12f, 1f), 0.15f, 0.85f, 8.5f, 0.04f, 0f, 2, freq: 1.4f, shadows: false);
        var lFireBarrel = MakeLightData("Light_CS_FireBarrel", LightFlickerPattern.ChaoticFlicker, new Color(1.0f, 0.48f, 0.14f, 1f), 0.48f, 0.78f, 8.5f, 0.08f, 0.05f, 3, freq: 7.5f, glitch: 0.18f, shadows: true);
        var lSparkWire = MakeLightData("Light_CS_SparkingWire", LightFlickerPattern.SparkingBurnout, new Color(0.62f, 0.88f, 1.0f, 1f), 0.05f, 0.70f, 6.5f, 0.06f, 0.28f, 2, freq: 9f, glitch: 0.32f, shadows: false);
        var lOfficeWarm = MakeLightData("Light_CS_OfficeWarm", LightFlickerPattern.Stable, new Color(1.0f, 0.82f, 0.50f, 1f), 0.50f, 0.58f, 8.0f, 0.04f, 0f, 2, shadows: true);
        var lWarehouseRed = MakeLightData("Light_CS_WarehouseAlarm", LightFlickerPattern.EmergencyRedPulse, new Color(1.0f, 0.24f, 0.16f, 1f), 0.20f, 0.72f, 8.5f, 0.06f, 0f, 2, freq: 1.8f, shadows: true);
        var lVanBlue = MakeLightData("Light_CS_VanBeacon", LightFlickerPattern.Stable, new Color(0.50f, 0.74f, 1.0f, 1f), 0.52f, 0.58f, 8.0f, 0f, 0f, 3, shadows: false);

        Transform lightsRoot = Child(atmoRoot, "Lights");
        AddLight(lightsRoot, "Light_VanEntry", new Vector2(9.5f, 30.5f), lVanBlue, 0f);
        AddLight(lightsRoot, "Light_Floodlight_YardW", new Vector2(21.0f, 35.5f), lFloodOrange, 0.3f);
        AddLight(lightsRoot, "Light_Floodlight_YardC", new Vector2(37.0f, 28.5f), lFloodOrange, 0.9f);
        AddLight(lightsRoot, "Light_Floodlight_YardE", new Vector2(76.5f, 41.5f), lFloodOrange, 1.4f);
        AddLight(lightsRoot, "Light_CraneRed_Tower", new Vector2(38.0f, 45.5f), lCraneRed, 0f);
        AddLight(lightsRoot, "Light_FireBarrel_Cabins", new Vector2(23.5f, 49.8f), lFireBarrel, 0.5f);
        AddLight(lightsRoot, "Light_OfficeLamp", new Vector2(45.5f, 57.5f), lOfficeWarm, 0f);
        AddLight(lightsRoot, "Light_SparkWire_Building", new Vector2(49.0f, 29.0f), lSparkWire, 0.2f);
        AddLight(lightsRoot, "Light_SparkWire_Pit", new Vector2(43.5f, 12.5f), lSparkWire, 1.1f);
        AddLight(lightsRoot, "Light_WarehouseEmergency", new Vector2(88.0f, 38.0f), lWarehouseRed, 0.7f);

        // 4 Readable Notes (NoteData SOs)
        var n1 = MakeNote("Note_CS_01_Foreman", "Записка прораба",
            "Ключ от ворот склада оставил в сейфе. Если полезет кто — щиток сигнализации в восточной бытовке, второй рубильник сверху. Леса на втором уровне держатся на честном слове — не толкать!");
        var n2 = MakeNote("Note_CS_02_WorkerBody", "Обрывок журнала смены",
            "Эти твари залезли прямо на леса. Один спрыгнул на Петровича сверху — даже крикнуть не успел. Перекрытие треснуло, обходите дыры по доскам.");
        var n3 = MakeNote("Note_CS_03_PitTrail", "Запись на куске гипсокартона",
            "Уходили через котлован к складу. Внизу темно, торчит арматура, зато с двора нас не видно. Охранник у ворот в бронежилете и с фонарём — в луч не попадаться.");
        var n4 = MakeNote("Note_CS_04_WarehouseLog", "Накладная склада «Монолит»",
            "Отгружено в бокс №2: листы закалённой стали 6 мм и сварочный аппарат «Титан». Тяжёлые, вдвоём еле дотащили. Запасной выход со склада на юг — к пролому в заборе.");

        Transform notesRoot = Child(atmoRoot, "Notes");
        PlaceNote(notesRoot, "Note_01_ForemanOffice", n1, new Vector2(45.5f, 56.5f));
        PlaceNote(notesRoot, "Note_02_WorkerBody", n2, new Vector2(51.5f, 40.4f));
        PlaceNote(notesRoot, "Note_03_PitTrail", n3, new Vector2(37.8f, 11.2f));
        PlaceNote(notesRoot, "Note_04_WarehouseLog", n4, new Vector2(86.5f, 44.5f));

        // 4 Ambient Zones
        var ambWind = MakeAmbient("Ambient_CS_Wind", "Ветер на стройке", AmbientSoundKind.WindOutside, 0.16f, 34f, true);
        var ambCreak = MakeAmbient("Ambient_CS_MetalCreak", "Скрип крана и лесов", AmbientSoundKind.MetalCreak, 0.14f, 22f, false, 7f, 15f);
        var ambGen = MakeAmbient("Ambient_CS_Generator", "Гул генератора бытовок", AmbientSoundKind.VentilationHum, 0.13f, 18f, true);
        var ambPit = MakeAmbient("Ambient_CS_PitDrip", "Сырость котлована", AmbientSoundKind.DrippingWater, 0.14f, 20f, false, 4f, 9f);

        Transform ambRoot = Child(atmoRoot, "AmbientZones");
        PlaceAmbient(ambRoot, "Ambient_YardWind", ambWind, new Vector2(30f, 35f));
        PlaceAmbient(ambRoot, "Ambient_CraneCreak", ambCreak, new Vector2(55f, 38f));
        PlaceAmbient(ambRoot, "Ambient_CabinGen", ambGen, new Vector2(22f, 52f));
        PlaceAmbient(ambRoot, "Ambient_PitDrip", ambPit, new Vector2(48f, 11f));

        // 3 Scripted Sound Events (max 3 per building: wind/rumble/scaffolding creak)
        var evRumble = MakeEvent("Event_CS_DistantRumble", "Далёкий грохот бетона", 14f, 6.5f, 0.6f, 0.45f, "trap_debris_dust", "Где-то на стройке глухо осыпался бетон...");
        var evCreak = MakeEvent("Event_CS_ScaffoldingCreak", "Треск шатких лесов", 10f, 5.5f, 0.4f, 0.40f, "trap_debris_dust", "Металлические леса опасно заскрипели на ветру...");
        var evWire = MakeEvent("Event_CS_WireArc", "Вспышка провисших проводов", 11f, 5.0f, 0.3f, 0.38f, "trap_electric_sparks", "Провисший кабель в котловане высек сноп искр!");

        Transform evRoot = Child(atmoRoot, "ScriptedEvents");
        PlaceScriptedEvent(evRoot, "Event_DistantRumble", evRumble, new Vector2(28.0f, 32.0f), new Vector2(38.0f, 38.0f));
        PlaceScriptedEvent(evRoot, "Event_ScaffoldingCreak", evCreak, new Vector2(52.0f, 34.0f), new Vector2(56.0f, 41.0f));
        PlaceScriptedEvent(evRoot, "Event_WireArc", evWire, new Vector2(46.0f, 12.0f), new Vector2(43.5f, 12.5f));
    }

    // ---------------- Van Door, Player, CameraSettings, Pathfinding ----------------

    static void BuildVanDoorAndController(RaidSiteData site)
    {
        var door = new GameObject("CS_VanDoor");
        door.transform.SetParent(levelRoot, false);
        door.transform.position = new Vector2(6.5f, 29.8f);
        door.AddComponent<RaidExitZone>().site = site;

        var ctrl = new GameObject("CS_SiteController");
        ctrl.transform.SetParent(levelRoot, false);
        ctrl.AddComponent<RaidSiteController>().site = site;
    }

    static void SetupPlayerAndCamera(Vector2 spawn)
    {
        var player = GameObject.Find("Player");
        if (player == null) { Debug.LogError("[ConstructionSiteBuilder] Player not found"); return; }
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
        so.FindProperty("gridCenter").vector2Value = new Vector2(50f, 32.5f);
        so.FindProperty("gridSize").vector2Value = new Vector2(102f, 67f);
        so.FindProperty("autoDetectBounds").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------- EnemyData Builders ----------------

    static EnemyData MakeRunnerEnemyData()
    {
        string path = DataDir + "EnemyData_Runner.asset";
        var ed = LoadOrCreate<EnemyData>(path);
        var so = new SerializedObject(ed);
        so.FindProperty("moveSpeedPatrol").floatValue = 2.6f;
        so.FindProperty("moveSpeedChase").floatValue = 6.2f;
        so.FindProperty("visionConeAngle").floatValue = 110f;
        so.FindProperty("visionRange").floatValue = 9.5f;
        so.FindProperty("loudSoundThreshold").floatValue = 9f;
        so.FindProperty("screamRadius").floatValue = 6f;
        so.FindProperty("maxHealth").floatValue = 55f;
        so.FindProperty("attackDamage").floatValue = 16f;
        so.FindProperty("attackCooldown").floatValue = 0.75f;
        so.FindProperty("visualScale").floatValue = 0.92f;
        so.FindProperty("tintColor").colorValue = new Color(0.95f, 0.65f, 0.35f, 1f);
        so.FindProperty("startsPerchedOnScaffolding").boolValue = true;
        so.FindProperty("jumpDownDuration").floatValue = 0.28f;
        so.FindProperty("jumpDownNoiseRadius").floatValue = 10f;
        so.FindProperty("jumpDownDistance").floatValue = 1.8f;
        so.FindProperty("hasFlashlight").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ed);
        return ed;
    }

    static EnemyData MakeArmoredGuardEnemyData()
    {
        string path = DataDir + "EnemyData_ArmoredGuard.asset";
        var ed = LoadOrCreate<EnemyData>(path);
        var so = new SerializedObject(ed);
        so.FindProperty("moveSpeedPatrol").floatValue = 1.35f;
        so.FindProperty("moveSpeedChase").floatValue = 2.75f;
        so.FindProperty("visionConeAngle").floatValue = 80f;
        so.FindProperty("visionRange").floatValue = 8.5f;
        so.FindProperty("loudSoundThreshold").floatValue = 11f;
        so.FindProperty("screamRadius").floatValue = 7f;
        so.FindProperty("maxHealth").floatValue = 240f;
        so.FindProperty("attackDamage").floatValue = 32f;
        so.FindProperty("attackCooldown").floatValue = 1.25f;
        so.FindProperty("footstepNoiseRadius").floatValue = 4.0f;
        so.FindProperty("footstepInterval").floatValue = 0.9f;
        so.FindProperty("visualScale").floatValue = 1.28f;
        so.FindProperty("tintColor").colorValue = new Color(0.55f, 0.66f, 0.80f, 1f);
        so.FindProperty("startsPerchedOnScaffolding").boolValue = false;
        so.FindProperty("hasFlashlight").boolValue = true;
        so.FindProperty("flashlightRange").floatValue = 11.5f;
        so.FindProperty("flashlightAngle").floatValue = 46f;
        so.FindProperty("flashlightColor").colorValue = new Color(1.0f, 0.93f, 0.72f, 1f);
        so.FindProperty("flashlightIntensity").floatValue = 1.35f;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ed);
        return ed;
    }

    // ---------------- Trap Prefab Builders ----------------

    static GameObject BuildScaffoldingPrefab(TrapData data)
    {
        string path = PrefabDir + "Trap_ScaffoldingCollapse.prefab";
        var root = new GameObject("Trap_ScaffoldingCollapse");
        root.layer = ObstacleLayer;
        var bc = root.AddComponent<BoxCollider2D>();
        bc.size = new Vector2(4.4f, 1.6f);
        var sc = root.AddComponent<ShadowCaster2D>();
        ConfigureShadowBox(sc, new Vector2(4.4f, 1.6f));

        var vis = new GameObject("Visual");
        vis.transform.SetParent(root.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Furniture/furniture_scaffolding_01.png") ?? square;
        sr.sortingLayerName = "Props";
        sr.sortingOrder = 3;
        if (lit != null) sr.sharedMaterial = lit;

        var trap = root.AddComponent<FallingShelfTrap>();
        trap.data = data;
        trap.shelfSize = new Vector2(4.4f, 1.6f);
        trap.visual = vis.transform;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject BuildFloorHolePrefab(TrapData data)
    {
        string path = PrefabDir + "Trap_FloorHole.prefab";
        var root = new GameObject("Trap_FloorHole");

        var vis = new GameObject("Visual");
        vis.transform.SetParent(root.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Floors/floor_pit_dirt_01.png") ?? square;
        sr.sortingLayerName = "Floor";
        sr.sortingOrder = 2;
        if (lit != null) sr.sharedMaterial = lit;

        var hole = root.AddComponent<FloorHoleTrap>();
        hole.data = data;
        hole.size = new Vector2(2.6f, 2.2f);
        hole.visual = vis.transform;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject BuildZoneTrapPrefab(string name, TrapData data, string spritePath, Vector2 defaultSize)
    {
        string path = PrefabDir + name + ".prefab";
        var root = new GameObject(name);

        var vis = new GameObject("Visual");
        vis.transform.SetParent(root.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath) ?? square;
        sr.sortingLayerName = "Floor";
        sr.sortingOrder = 3;
        if (lit != null) sr.sharedMaterial = lit;

        var trap = root.AddComponent<Trap>();
        trap.data = data;
        trap.size = defaultSize;
        trap.visual = vis.transform;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject BuildCraneLoadPrefab(TrapData data)
    {
        string path = PrefabDir + "Trap_CraneLoad.prefab";
        var root = new GameObject("Trap_CraneLoad");

        // Ground hazard zone stripe under swing path
        var zone = new GameObject("HazardZone");
        zone.transform.SetParent(root.transform, false);
        var zsr = zone.AddComponent<SpriteRenderer>();
        zsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Exterior/Barricades/ext_barricade_road_striped.png") ?? square;
        zsr.color = new Color(1f, 0.78f, 0.20f, 0.42f);
        zsr.sortingLayerName = "Floor";
        zsr.sortingOrder = 2;
        if (lit != null) zsr.sharedMaterial = lit;
        Vector2 zss = zsr.sprite != null ? (Vector2)zsr.sprite.bounds.size : Vector2.one;
        zone.transform.localScale = new Vector3(11.0f / zss.x, 2.4f / zss.y, 1f);

        // Swinging hook + steel beam load
        var load = new GameObject("SwingingLoad");
        load.transform.SetParent(root.transform, false);
        var lsr = load.AddComponent<SpriteRenderer>();
        lsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Furniture/furniture_crane_hook.png") ?? square;
        lsr.sortingLayerName = "Props";
        lsr.sortingOrder = 6;
        if (lit != null) lsr.sharedMaterial = lit;
        Vector2 lss = lsr.sprite != null ? (Vector2)lsr.sprite.bounds.size : Vector2.one;
        load.transform.localScale = new Vector3(2.4f / lss.x, 2.6f / lss.y, 1f);

        var crane = root.AddComponent<SwingingCraneTrap>();
        crane.data = data;
        crane.loadTransform = load.transform;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject BuildLockedDoorPrefab(string name, TrapData data, string spritePath, Vector2 defaultSize)
    {
        string path = PrefabDir + name + ".prefab";
        var root = new GameObject(name);
        root.layer = ObstacleLayer;
        var bc = root.AddComponent<BoxCollider2D>();
        bc.size = defaultSize;
        var sc = root.AddComponent<ShadowCaster2D>();
        ConfigureShadowBox(sc, defaultSize);

        var vis = new GameObject("Visual");
        vis.transform.SetParent(root.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath) ?? square;
        sr.sortingLayerName = "Props";
        sr.sortingOrder = 4;
        if (lit != null) sr.sharedMaterial = lit;

        var door = root.AddComponent<LockedDoor>();
        door.data = data;
        door.doorSize = defaultSize;
        door.visual = vis.transform;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ---------------- Placement Helpers ----------------

    static void PlaceScaffolding(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 size, Vector2 fallDir)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var t = go.GetComponent<FallingShelfTrap>();
        t.shelfSize = size;
        t.fallDirection = fallDir;
        var bc = go.GetComponent<BoxCollider2D>();
        if (bc != null) bc.size = size;
    }

    static void PlaceFloorHole(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 dropWorldPos)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var drop = new GameObject(name + "_DropTarget");
        drop.transform.SetParent(go.transform, false);
        drop.transform.position = dropWorldPos;
        go.GetComponent<FloorHoleTrap>().dropTarget = drop.transform;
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

    static void PlaceCraneLoad(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 axis, float phase)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var c = go.GetComponent<SwingingCraneTrap>();
        c.swingAxis = axis;
        c.phaseOffset = phase;
    }

    static void PlaceLockedDoor(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 size)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var d = go.GetComponent<LockedDoor>();
        d.doorSize = size;
        var bc = go.GetComponent<BoxCollider2D>();
        if (bc != null) bc.size = size;
        var sc = go.GetComponent<ShadowCaster2D>();
        if (sc != null) ConfigureShadowBox(sc, size);
    }

    static void PlaceAlarmPanel(Transform parent, GameObject prefab, string name, Vector2 pos, Trap targetAlarm, TrapData data)
    {
        GameObject go = prefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(prefab) : new GameObject(name);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var sr = go.GetComponentInChildren<SpriteRenderer>();
        if (sr == null)
        {
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Furniture/furniture_breaker_box.png") ?? square;
            sr.sortingLayerName = "Props";
            sr.sortingOrder = 4;
            if (lit != null) sr.sharedMaterial = lit;
        }
        var panel = go.GetComponent<AlarmPanel>() ?? go.AddComponent<AlarmPanel>();
        panel.targetAlarm = targetAlarm;
        panel.data = data;
    }

    static void PlaceProp(Transform parent, Transform shadowRoot, string name, string spPath, Vector2 pos, Vector2 size, float rotDeg, bool solid)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp != null ? sp : square;
        sr.sortingLayerName = "Props";
        sr.sortingOrder = 2;
        if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
        go.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1f);
        if (solid)
        {
            go.layer = ObstacleLayer;
            var bc = go.AddComponent<BoxCollider2D>();
            bc.size = b;
            if (shadowRoot != null) AddShadow(shadowRoot, new Rect(pos.x - size.x * 0.5f, pos.y - size.y * 0.5f, size.x, size.y));
        }
    }

    static void PlaceDecal(Transform parent, string name, string spPath, Vector2 pos, Vector2 size, float rotDeg, string layer = "Floor", int order = 2)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath);
        if (sp == null) return;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sp.bounds.size;
        go.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1f);
    }

    static GameObject PlaceLootContainer(Transform parent, string name, Vector2 pos, Vector2 size, LootTable table, string spPath, Color tint, bool addHalo)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath) ?? square;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.layer = ObstacleLayer;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.color = tint;
        sr.sortingLayerName = "Items";
        sr.sortingOrder = 2;
        if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sp.bounds.size;
        go.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1f);
        var bc = go.AddComponent<BoxCollider2D>();
        bc.size = b;
        go.AddComponent<LootContainer>().table = table;

        if (addHalo && circle != null && visualCfg != null)
        {
            var halo = new GameObject("InteractiveHalo");
            halo.transform.SetParent(go.transform, false);
            var hsr = halo.AddComponent<SpriteRenderer>();
            hsr.sprite = circle;
            hsr.color = visualCfg.interactiveHaloColor;
            hsr.sortingLayerName = "Items";
            hsr.sortingOrder = 0;
            if (lit != null) hsr.sharedMaterial = lit;
            Vector2 cb = circle.bounds.size;
            halo.transform.localScale = new Vector3((b.x * 1.45f) / cb.x, (b.y * 1.45f) / cb.y, 1f);
        }
        return go;
    }

    static void PlaceLootVariants(Transform parent, string name, LootTable table, string spPath, params Vector2[] positions)
    {
        var group = Child(parent, name);
        var g = group.gameObject.AddComponent<LootVariantGroup>();
        g.activeCount = 1;
        for (int i = 0; i < positions.Length; i++)
        {
            var c = PlaceLootContainer(group, name + "_" + (char)('A' + i), positions[i], new Vector2(1.0f, 1.0f), table, spPath, Color.white, false);
            g.variants.Add(c);
        }
    }

    static void PlacePatrolZombie(Transform zRoot, Transform wpAll, GameObject prefab, string name, ZombieConfig cfg, Vector2[] points)
    {
        var wpRoot = Child(wpAll, "Route_" + name);
        var route = new List<Transform>();
        for (int i = 0; i < points.Length; i++)
        {
            var wp = new GameObject("WP_" + i).transform;
            wp.SetParent(wpRoot, false);
            wp.position = points[i];
            route.Add(wp);
        }
        Vector2 facing = points.Length > 1 ? (points[1] - points[0]).normalized : Vector2.right;
        PlaceZombie(zRoot, prefab, name, points[0], facing, route, cfg);
    }

    static void PlaceZombie(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 facing, List<Transform> route, ZombieConfig customConfig)
    {
        if (prefab == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        var zc = go.GetComponent<ZombieController>();
        var so = new SerializedObject(zc);
        if (customConfig != null) so.FindProperty("config").objectReferenceValue = customConfig;
        so.FindProperty("startInPatrol").boolValue = route != null && route.Count > 0;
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

            // Pre-create GuardFlashlight Light2D so FixAllLightsAndShadowsTargetLayers targets all sorting layers
            if (customConfig is EnemyData ed && ed.HasFlashlight)
            {
                var lgo = new GameObject("GuardFlashlight");
                lgo.transform.SetParent(go.transform, false);
                lgo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                var l = lgo.AddComponent<Light2D>();
                l.lightType = Light2D.LightType.Point;
                l.color = ed.FlashlightColor;
                l.intensity = ed.FlashlightIntensity;
                l.pointLightOuterRadius = ed.FlashlightRange;
                l.pointLightInnerRadius = 0.4f;
                l.pointLightOuterAngle = ed.FlashlightAngle;
                l.pointLightInnerAngle = ed.FlashlightAngle * 0.55f;
                l.falloffIntensity = 0.45f;
                l.shadowsEnabled = true;
            }
        }

        foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
        {
            bool isIcon = sr.gameObject.name.Contains("Alert") || sr.gameObject.name.Contains("Icon") || sr.gameObject.name.Contains("Mark");
            sr.sortingLayerName = isIcon ? "Effects" : "Characters";
            if (!isIcon && lit != null) sr.sharedMaterial = lit;
        }
    }

    // ---------------- Atmosphere & Van Asset Helpers ----------------

    static void UpdateVanArmorSprites()
    {
        var vanCfg = AssetDatabase.LoadAssetAtPath<VanInteriorConfig>("Assets/Data/Van/VanInteriorConfig.asset");
        if (vanCfg == null) return;
        vanCfg.windowGrateSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Van/van_window_grate.png");
        vanCfg.armorPlateSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Van/van_armor_plate.png");
        vanCfg.weldingKitSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Van/van_welding_kit.png");
        EditorUtility.SetDirty(vanCfg);
    }

    static LightFlickerData MakeLightData(string name, LightFlickerPattern pat, Color col, float minI, float maxI, float rad,
        float humV, float crkV, int prio, float freq = 6f, float glitch = 0.25f, bool shadows = true)
    {
        var d = LoadOrCreate<LightFlickerData>(AtmoDir + "Lights/" + name + ".asset");
        d.pattern = pat; d.lightColor = col; d.minIntensity = minI; d.maxIntensity = maxI;
        d.outerRadius = rad; d.innerRadius = 0.45f; d.shadowsEnabled = shadows; d.shadowIntensity = 0.78f;
        d.frequency = freq; d.glitchChance = glitch; d.humVolume = humV; d.crackleVolume = crkV;
        d.priority = prio; d.cullDistance = 26f; d.sparkVfxId = "trap_electric_sparks";
        EditorUtility.SetDirty(d);
        return d;
    }

    static void AddLight(Transform parent, string name, Vector2 pos, LightFlickerData data, float phase)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = data.lightColor;
        l.intensity = data.maxIntensity;
        l.pointLightOuterRadius = data.outerRadius;
        l.pointLightInnerRadius = data.innerRadius;
        l.shadowsEnabled = data.shadowsEnabled;
        l.shadowIntensity = data.shadowIntensity;
        var lf = go.AddComponent<LightFlicker>();
        lf.data = data;
        lf.phaseOffset = phase;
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
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Exterior/Debris/ext_debris_newspapers.png") ?? square;
        sr.color = new Color(1.0f, 0.95f, 0.80f, 1f);
        sr.sortingLayerName = "Items";
        sr.sortingOrder = 3;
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
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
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
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = trigPos;
        var origin = new GameObject(name + "_Origin");
        origin.transform.SetParent(go.transform, false);
        origin.transform.position = soundPos;
        var trig = go.AddComponent<ScriptedSoundEventTrigger>();
        trig.data = data;
        trig.soundOrigin = origin.transform;
    }

    // ---------------- Low-level Utilities ----------------

    static void CleanScene(Scene scene)
    {
        var drop = new HashSet<string> { "ExtractionZone", "Walls", "LootContainers", "Environment", "SoundDummies", "Zombies", "Waypoints_Patrol", "Floor", "Global Light 2D" };
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            string n = root.name;
            bool remove = drop.Contains(n) || n.StartsWith("CS_") || n.StartsWith("AS_") || n.StartsWith("SM_") || n.StartsWith("GS_")
                          || n.StartsWith("Wall") || n.StartsWith("Box_") || n.StartsWith("Crate") || n.StartsWith("Cabinet")
                          || root.layer == ObstacleLayer;
            if (remove) Object.DestroyImmediate(root);
        }
    }

    static Tilemap NewTilemap(Transform parent, string name, string sortingLayer, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tm = go.AddComponent<Tilemap>();
        var tr = go.AddComponent<TilemapRenderer>();
        tr.mode = TilemapRenderer.Mode.Chunk;
        tr.sortingLayerName = sortingLayer;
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

    static Tile MakeSpriteTile(string name, string spPath, Color tint, bool solid)
    {
        float ppu = visualCfg != null ? visualCfg.tilemapSpritePpu : 288f;
        var imp = AssetImporter.GetAtPath(spPath) as TextureImporter;
        if (imp != null && Mathf.Abs(imp.spritePixelsPerUnit - ppu) > 0.5f) { imp.spritePixelsPerUnit = ppu; imp.SaveAndReimport(); }
        var t = LoadOrCreate<Tile>(FloorDir + "Tile_CS_" + name + ".asset");
        t.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spPath) ?? square;
        t.color = tint;
        t.colliderType = solid ? Tile.ColliderType.Grid : Tile.ColliderType.None;
        EditorUtility.SetDirty(t);
        return t;
    }

    static WeightedFloorTile MakeWeightedTile(string assetPath, int seed, params (string path, float w, Color tint, bool rot)[] entries)
    {
        float ppu = visualCfg != null ? visualCfg.tilemapSpritePpu : 288f;
        var wt = LoadOrCreate<WeightedFloorTile>(assetPath);
        wt.seed = seed; wt.colliderType = Tile.ColliderType.None;
        wt.variants.Clear();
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
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(l);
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
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(sc);
            }
        }
    }

    static TrapData MakeTrap(string name, System.Action<TrapData> configure)
    {
        var t = LoadOrCreate<TrapData>(TrapDir + name + ".asset");
        configure(t);
        EditorUtility.SetDirty(t);
        return t;
    }

    static LootTable MakeLootTable(string name, params ItemData[] items)
    {
        var t = LoadOrCreate<LootTable>(LootDir + "Loot_" + name + ".asset");
        t.interactRange = 1.6f; t.searchTime = 1.5f; t.searchNoiseRadius = 3f; t.noiseInterval = 0.75f;
        t.items.Clear();
        foreach (var i in items) if (i != null) t.items.Add(i);
        EditorUtility.SetDirty(t);
        return t;
    }

    static ItemData Existing(string name) => AssetDatabase.LoadAssetAtPath<ItemData>(ItemsDir + "Item_" + name + ".asset");

    static ItemData CreateItem(string file, string display, Color color, ItemCategory cat, int maxStack)
    {
        string path = ItemsDir + "Item_" + file + ".asset";
        var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
        if (item == null) { item = ScriptableObject.CreateInstance<ItemData>(); AssetDatabase.CreateAsset(item, path); }
        item.displayName = display; item.color = color; item.slotsTaken = 1;
        item.category = cat; item.stackable = maxStack > 1; item.maxStack = maxStack;
        EditorUtility.SetDirty(item);
        return item;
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
