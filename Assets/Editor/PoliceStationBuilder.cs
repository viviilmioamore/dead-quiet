using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Builds Assets/Scenes/PoliceStation.unity (GDD 5.3 building 8: Police Station #4)
// 2 floors + basement (~100x70 combined), BuildingDifficultyData (highest multipliers), DistanceCullingManager,
// 25 enemies (4 Armored SWAT w/ helmet damage reduction, 16 Police, 3 Screamers, 2 Runners), 7 trap types,
// 5 locked/electric doors, 3 alarms (35m), PowerPanel (cuts lights + opens electric locks safely),
// 2x2 Key Part (Spiked Tires & Highway Keycard), 9mm Pistol + Silencer + Ammo, 5 notes, 8 mini-stories.
// Menu: DeadQuiet > Build PoliceStation Scene
public static class PoliceStationBuilder
{
    const string ScenePath = "Assets/Scenes/PoliceStation.unity";
    const string ProtoPath = "Assets/Scenes/Prototype.unity";
    const string DataDir = "Assets/Data/PoliceStation/";
    const string TrapDir = "Assets/Data/PoliceStation/Traps/";
    const string LootDir = "Assets/Data/PoliceStation/Loot/";
    const string AtmoDir = "Assets/Data/PoliceStation/Atmosphere/";
    const string FloorDir = "Assets/Data/PoliceStation/FloorTiles/";
    const string PrefabDir = "Assets/Prefabs/Traps/";
    const string ItemsDir = "Assets/Data/Items/";
    const string LitMaterialGuid = "8302a079eb1a6da4d8aeb352f26b971d";
    const int ObstacleLayer = 6;

    // 3 zones in one compact scene (138 x 78 total)
    static readonly Vector2Int F1 = new Vector2Int(0, 0);    // 64x38 (Reception, Duty, Bullpen, Interrogation, Armory, Garage)
    static readonly Vector2Int F2 = new Vector2Int(76, 0);   // 60x36 (Chief's Office, Archive, Lockers & Gym)
    static readonly Vector2Int B0 = new Vector2Int(0, 48);   // 64x28 (Cellblock + Evidence Room)

    static Sprite square, circle;
    static Material lit;
    static VisualDressingConfig visualCfg;
    static Transform levelRoot;
    static Tilemap floorMap, wallMap;
    static Tile tWallOuter, tWallInner;
    static Transform shadowRoot;

    // References wired to PowerPanels
    static readonly List<GameObject> f1Lights = new List<GameObject>();
    static readonly List<GameObject> b0Lights = new List<GameObject>();
    static LockedDoor doorArmory, doorEvidence, doorCell1, doorCell2, doorArchive;

    static Rect R(float x0, float y0, float x1, float y1) => new Rect(x0, y0, x1 - x0, y1 - y0);
    static Vector2 P(Vector2Int o, float x, float y) => new Vector2(o.x + x, o.y + y);

    [MenuItem("DeadQuiet/Build PoliceStation Scene")]
    public static void Build()
    {
        f1Lights.Clear(); b0Lights.Clear();
        EnsureDirs(DataDir, TrapDir, LootDir, AtmoDir, AtmoDir + "Lights/", AtmoDir + "Notes/",
            AtmoDir + "Ambient/", AtmoDir + "Events/", FloorDir, PrefabDir);

        if (!System.IO.File.Exists(ScenePath)) AssetDatabase.CopyAsset(ProtoPath, ScenePath);
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        CleanScene(scene);

        square = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Square.png");
        circle = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Circle.png");
        lit = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(LitMaterialGuid));
        visualCfg = LoadOrCreate<VisualDressingConfig>("Assets/Data/GasStation/Atmosphere/VisualDressingConfig_GasStation.asset");

        // ---- 1. BuildingData, Difficulty, Van Suspension Sprite & Items ----
        RepairDataBuilder.EnsureRepairData();
        MapDataBuilder.EnsureMapData();
        UpdateVanWheelSprite();

        var building = AssetDatabase.LoadAssetAtPath<BuildingData>("Assets/Data/Map/Buildings/Building_police.asset");
        ItemData spikedTires = Existing("SpikedTires");
        if (spikedTires != null)
        {
            spikedTires.displayName = "Шипованные покрышки и ключ-карта от ворот шоссе";
            spikedTires.slotsTaken = 4; // 2x2 heavy cargo
            spikedTires.category = ItemCategory.KeyPart;
            EditorUtility.SetDirty(spikedTires);
        }
        if (building != null)
        {
            building.raidSceneName = "PoliceStation";
            building.difficulty = "Высокая";
            building.dangerLevel = 3;
            building.intel = "Электрозамки, бронированные зомби, сигнализации на дверях.";
            if (spikedTires != null) building.mainGoal = spikedTires;
            EditorUtility.SetDirty(building);
        }

        var difficulty = LoadOrCreate<BuildingDifficultyData>(DataDir + "BuildingDifficultyData_PoliceStation.asset");
        difficulty.buildingId = "police";
        difficulty.displayName = "Полицейский участок №4";
        difficulty.areaTiles = new Vector2Int(100, 70);
        difficulty.targetEnemyCount = 25;
        difficulty.trapTypesCount = 7;
        difficulty.lockedDoorsCount = 5;
        difficulty.alarmsCount = 3;
        difficulty.routesToGoal = 4;
        difficulty.enemyHealthMultiplier = 1.65f;
        difficulty.enemyVisionRangeMultiplier = 1.40f;
        difficulty.enemyHearingMultiplier = 1.35f;
        difficulty.enemySpeedMultiplier = 1.15f;
        difficulty.enemyDamageMultiplier = 1.30f;
        EditorUtility.SetDirty(difficulty);

        // Items
        ItemData chiefKeycard = CreateItem("PoliceChiefKeycard", "Ключ-карта начальника полиции", new Color(0.25f, 0.72f, 0.98f), ItemCategory.Misc, 1);
        ItemData pistol9mm = CreateItem("Pistol9mm", "Пистолет 9мм", new Color(0.32f, 0.36f, 0.42f), ItemCategory.Weapon, 1);
        ItemData ammo9mm = CreateItem("Ammo9mm", "Патроны 9мм", new Color(0.86f, 0.70f, 0.24f), ItemCategory.Ammo, 6);
        ItemData silencer = CreateItem("Silencer", "Глушитель 9мм", new Color(0.24f, 0.26f, 0.30f), ItemCategory.Misc, 1);
        ItemData belt = Existing("Belt");
        ItemData hose = Existing("Hose");
        ItemData bandage = Existing("Bandage");
        ItemData repairKit = Existing("RepairKit");
        ItemData cutters = Existing("WireCutters");
        ItemData lockpick = Existing("Lockpick") ?? CreateItem("Lockpick", "Отмычка", new Color(0.85f, 0.80f, 0.45f), ItemCategory.Misc, 3);
        ItemData bottle = AssetDatabase.LoadAssetAtPath<ItemData>(ItemsDir + "Item_ThrowBottle.asset");

        // ---- 2. EnemyData (New Armored SWAT + existing Screamer & Runner) ----
        EnemyData swatData = MakeArmoredSwatEnemyData();
        EnemyData screamerData = AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/Data/WarehouseTerminal/EnemyData_Screamer.asset");
        EnemyData runnerData = AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/Data/ConstructionSite/EnemyData_Runner.asset");

        // ---- 3. TrapData SOs & Prefabs (7 types) ----
        TrapData alarmData = MakeTrap("TrapData_PS_Alarm", t =>
        {
            t.displayName = "Охранная сигнализация участка";
            t.noiseRadius = 35f; t.firedMessage = "СРАБОТАЛА ОХРАННАЯ СИГНАЛИЗАЦИЯ! (35 м)";
            t.emitAtPlayer = false; t.triggerOnce = true; t.canBeDisarmed = true;
            t.disarmItem = lockpick; t.consumeDisarmItem = true; t.disarmHoldTime = 2.0f; t.disarmRange = 1.8f;
            t.idleColor = new Color(0.95f, 0.25f, 0.20f, 0.65f); t.firedColor = new Color(1f, 0.15f, 0.10f, 0.9f);
            t.disarmedColor = new Color(0.25f, 0.75f, 0.35f, 0.45f); t.vfxId = "trap_electric_sparks";
        });

        TrapData powerData = MakeTrap("TrapData_PS_PowerPanel", t =>
        {
            t.displayName = "Щиток питания этажа";
            t.noiseRadius = 5f; t.disarmRange = 1.8f; t.disarmHoldTime = 1.2f;
            t.firedColor = new Color(0.95f, 0.78f, 0.22f, 1f); t.disarmedColor = new Color(0.35f, 0.40f, 0.45f, 1f);
        });

        TrapData elecArmoryData = MakeTrap("TrapData_PS_ElectricArmory", t =>
        {
            t.displayName = "Электрозамок оружейной";
            t.isElectricLock = true; t.keyItem = chiefKeycard; t.keyUnlockTime = 0.5f; t.consumeKey = false;
            t.disarmItem = lockpick; t.consumeDisarmItem = true; t.disarmHoldTime = 2.2f; t.disarmRange = 1.8f;
            t.idleColor = new Color(0.45f, 0.78f, 0.95f, 1f); t.disarmedColor = new Color(0.35f, 0.65f, 0.40f, 0.3f);
        });

        TrapData elecEvidenceData = MakeTrap("TrapData_PS_ElectricEvidence", t =>
        {
            t.displayName = "Электрозамок комнаты вещдоков";
            t.isElectricLock = true; t.keyItem = chiefKeycard; t.keyUnlockTime = 0.5f; t.consumeKey = false;
            t.disarmItem = lockpick; t.consumeDisarmItem = true; t.disarmHoldTime = 2.4f; t.disarmRange = 1.9f;
            t.idleColor = new Color(0.35f, 0.72f, 0.98f, 1f); t.disarmedColor = new Color(0.35f, 0.65f, 0.40f, 0.3f);
        });

        TrapData lockedCellData = MakeTrap("TrapData_PS_LockedCell", t =>
        {
            t.displayName = "Решётка камеры";
            t.isElectricLock = true; t.keyItem = chiefKeycard; t.keyUnlockTime = 0.5f;
            t.disarmItem = lockpick; t.consumeDisarmItem = true; t.disarmHoldTime = 1.8f; t.disarmRange = 1.8f;
            t.allowForceBreak = true; t.forceBreakHoldTime = 2.2f; t.forceBreakNoiseRadius = 14f;
            t.idleColor = new Color(0.70f, 0.75f, 0.80f, 1f); t.disarmedColor = new Color(0.35f, 0.65f, 0.40f, 0.25f);
        });

        TrapData armoryGateData = MakeTrap("TrapData_PS_ArmoryGate", t =>
        {
            t.displayName = "Решётка-ловушка оружейной";
            t.noiseRadius = 15f; t.rearmDelay = 10f;
            t.firedMessage = "Решётка оружейной захлопнулась на 10 секунд! (15 м)";
        });

        TrapData tripwireData = MakeTrap("TrapData_PS_Tripwire", t =>
        {
            t.displayName = "Трос-растяжка";
            t.noiseRadius = 12f; t.firedMessage = "Сработал трос-растяжка! (12 м)";
            t.emitAtPlayer = true; t.crouchSafe = true; t.triggerOnce = true; t.canBeDisarmed = true;
            t.disarmItem = cutters; t.consumeDisarmItem = true; t.disarmHoldTime = 1.8f; t.disarmRange = 1.7f;
            t.idleColor = new Color(0.95f, 0.82f, 0.35f, 0.9f); t.firedColor = new Color(0.95f, 0.25f, 0.20f, 0.9f);
            t.disarmedColor = new Color(0.35f, 0.72f, 0.40f, 0.45f); t.vfxId = "hit_metal";
        });

        TrapData spikesData = MakeTrap("TrapData_PS_GarageSpikes", t =>
        {
            t.displayName = "Выдвижные шипы-блокираторы";
            t.noiseRadius = 15f; t.damage = 24f; t.firedMessage = "Сработали выдвижные шипы-блокираторы! (15 м)";
            t.emitAtPlayer = true; t.crouchSafe = false; t.rearmDelay = 1.8f;
            t.idleColor = new Color(0.92f, 0.92f, 0.95f, 1f); t.firedColor = new Color(1f, 0.45f, 0.40f, 1f);
            t.vfxId = "hit_metal";
        });

        TrapData slamData = MakeTrap("TrapData_PS_InterrogationSlam", t =>
        {
            t.displayName = "Дверь допросной";
            t.noiseRadius = 10f; t.slamDelay = 0.35f; t.rearmDelay = 3.5f; t.disarmRange = 1.8f;
            t.firedMessage = "Дверь допросной захлопнулась за спиной! (10 м)";
            t.disarmedColor = new Color(0.75f, 0.75f, 0.78f, 0.45f); t.firedColor = new Color(0.85f, 0.55f, 0.45f, 1f);
            t.vfxId = "hit_wood";
        });

        GameObject alarmPrefab = BuildZoneTrapPrefab("Trap_PS_Alarm", alarmData, "Assets/Sprites/Traps/trap_alarm_sensor.png", new Vector2(2.0f, 3.2f));
        GameObject elecArmoryPrefab = BuildLockedDoorPrefab("Trap_PS_ElectricArmory", elecArmoryData, "Assets/Sprites/Doors/door_metal_barred_01.png", new Vector2(1.0f, 3.0f));
        GameObject elecEvidencePrefab = BuildLockedDoorPrefab("Trap_PS_ElectricEvidence", elecEvidenceData, "Assets/Sprites/Doors/door_keypad_lock.png", new Vector2(1.0f, 3.0f));
        GameObject lockedCellPrefab = BuildLockedDoorPrefab("Trap_PS_LockedCell", lockedCellData, "Assets/Sprites/Walls/wall_prison_bars.png", new Vector2(2.4f, 1.0f));
        GameObject tripwirePrefab = BuildZoneTrapPrefab("Trap_PS_Tripwire", tripwireData, "Assets/Sprites/Traps/trap_barbed_wire_coil_01.png", new Vector2(2.4f, 0.9f));
        GameObject spikesPrefab = BuildZoneTrapPrefab("Trap_PS_GarageSpikes", spikesData, "Assets/Art/Exterior/Barricades/prop_roadblock_spike_strip.png", new Vector2(3.2f, 1.4f));
        GameObject slamPrefab = BuildSlammingDoorPrefab(slamData);
        GameObject panelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "Trap_AlarmPanel.prefab");

        // ---- 4. Site, Transitions, Hint & Distance Culling ----
        var site = LoadOrCreate<RaidSiteData>(DataDir + "RaidSiteData_PoliceStation.asset");
        site.building = building; site.difficulty = difficulty; EditorUtility.SetDirty(site);

        var hintData = LoadOrCreate<TutorialHintData>(DataDir + "TutorialHints_PoliceStation.asset");
        hintData.hints.Clear();
        hintData.hints.Add(new TutorialHintData.Hint
        {
            id = "ps_power_panel",
            text = "Отключи питание на щитке, чтобы открыть электрозамки. Но свет тоже погаснет",
            seconds = 7.0f
        });
        EditorUtility.SetDirty(hintData);

        var cullingCfg = LoadOrCreate<DistanceCullingConfig>(DataDir + "DistanceCullingConfig_PoliceStation.asset");
        cullingCfg.aiActiveRadius = 36f; cullingCfg.particleActiveRadius = 26f; cullingCfg.checkInterval = 0.25f;
        EditorUtility.SetDirty(cullingCfg);

        var stairsData = AssetDatabase.LoadAssetAtPath<FloorTransitionData>("Assets/Data/ApartmentBlock/Transition_Stairs.asset")
            ?? LoadOrCreate<FloorTransitionData>(DataDir + "Transition_PS_Stairs.asset");
        var ventData = LoadOrCreate<FloorTransitionData>(DataDir + "Transition_PS_Vent.asset");
        ventData.interactRange = 1.8f; ventData.fadeOutSeconds = 0.16f; ventData.fadeInSeconds = 0.18f;
        ventData.transitionNoiseRadius = 4f; ventData.defaultPrompt = "[E] Вентиляция"; EditorUtility.SetDirty(ventData);

        // ---- 5. Build Scene Root, Tilemaps, Portals, Props, Atmosphere, Traps, Loot, 25 Enemies ----
        levelRoot = new GameObject("PS_Level").transform;
        var cullGo = new GameObject("DistanceCullingManager"); cullGo.transform.SetParent(levelRoot, false);
        cullGo.AddComponent<DistanceCullingManager>().config = cullingCfg;

        BuildTilemapsAndLayouts();
        BuildPortals(stairsData, ventData);
        BuildPropsAndStories();
        BuildAtmosphere(); // creates lights first so PowerPanels can reference f1Lights & b0Lights!
        BuildTraps(alarmPrefab, elecArmoryPrefab, elecEvidencePrefab, lockedCellPrefab, tripwirePrefab, spikesPrefab, slamPrefab, panelPrefab, armoryGateData, powerData, hintData);
        BuildLoot(spikedTires, chiefKeycard, pistol9mm, ammo9mm, silencer, belt, hose, bandage, repairKit, cutters, lockpick, bottle);
        BuildEnemies(swatData, screamerData, runnerData);

        BuildVanDoorAndController(site);
        SetupPlayerAndCamera(P(F1, 6.5f, 15.0f));
        SetupPathfinding();
        FixAllLightsAndShadowsTargetLayers();

        AddToBuildSettings();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[PoliceStationBuilder] Built PoliceStation scene (2 floors + basement, 25 enemies, 7 trap types, power panels, 9mm pistol).");
    }

    // ---------------- Tilemaps & 3-Zone Layout ----------------

    static void BuildTilemapsAndLayouts()
    {
        var gridGo = new GameObject("PS_Grid"); gridGo.transform.SetParent(levelRoot, false);
        gridGo.AddComponent<Grid>().cellSize = Vector3.one;

        floorMap = NewTilemap(gridGo.transform, "Floor", "Floor", 0);
        wallMap = NewTilemap(gridGo.transform, "Walls", "Walls", 0);
        shadowRoot = Child(levelRoot, "PS_WallShadows");

        tWallOuter = MakeSpriteTile("Wall_Outer", "Assets/Art/Walls/wall_concrete_plaster.png", new Color(0.66f, 0.72f, 0.80f, 1f), true);
        tWallInner = MakeSpriteTile("Wall_Inner", "Assets/Art/Walls/wall_tile_white.png", new Color(0.76f, 0.80f, 0.84f, 1f), true);

        var wfPoliceTile = MakeWeightedTile(FloorDir + "WF_PS_Tile.asset", 801,
            ("Assets/Art/Floors/floor_tile_gray_utility.png", 4f, new Color(0.78f, 0.82f, 0.88f, 1f), false),
            ("Assets/Sprites/Floors/floor_concrete_smooth.png", 1.5f, new Color(0.74f, 0.78f, 0.84f, 1f), false));
        var wfLinoleum = MakeWeightedTile(FloorDir + "WF_PS_Linoleum.asset", 802,
            ("Assets/Sprites/Floors/floor_linoleum_dirty.png", 4f, new Color(0.84f, 0.82f, 0.76f, 1f), false),
            ("Assets/Sprites/Floors/floor_wooden_planks.png", 1.5f, new Color(0.80f, 0.74f, 0.66f, 1f), false));
        var wfGarage = MakeWeightedTile(FloorDir + "WF_PS_Garage.asset", 803,
            ("Assets/Sprites/Floors/floor_asphalt_cracked.png", 4f, new Color(0.66f, 0.70f, 0.76f, 1f), true),
            ("Assets/Art/Floors/floor_concrete_oil_stains.png", 2f, new Color(0.68f, 0.70f, 0.74f, 1f), true));
        var wfBasement = MakeWeightedTile(FloorDir + "WF_PS_Basement.asset", 804,
            ("Assets/Sprites/Floors/floor_concrete_stained.png", 4f, new Color(0.56f, 0.60f, 0.66f, 1f), true),
            ("Assets/Art/Floors/floor_industrial_drain_grate.png", 1.2f, new Color(0.58f, 0.62f, 0.68f, 1f), false));

        wallMap.gameObject.layer = ObstacleLayer;
        wallMap.gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
        wallMap.gameObject.AddComponent<CompositeCollider2D>().geometryType = CompositeCollider2D.GeometryType.Polygons;
        wallMap.gameObject.AddComponent<TilemapCollider2D>().compositeOperation = Collider2D.CompositeOperation.Merge;

        // --- FLOOR 1 (64x38): Van Yard (x 0..14), Courtyard/Garage (y 2..13), Reception/Duty/Bullpen (y 14..26), Detectives/Interrogation/Armory (y 27..37) ---
        Fill(floorMap, wfGarage, R(F1.x, F1.y, F1.x + 64, F1.y + 38));
        Fill(floorMap, wfPoliceTile, R(F1.x + 14, F1.y + 14, F1.x + 63, F1.y + 37));
        Fill(floorMap, wfLinoleum, R(F1.x + 15, F1.y + 27, F1.x + 44, F1.y + 36)); // Detectives & Interrogation

        AddWall(F1, 0, 0, 64, 1, false); AddWall(F1, 0, 37, 64, 38, false); AddWall(F1, 0, 1, 1, 37, false); AddWall(F1, 63, 1, 64, 37, false);
        // Building west wall (main door y 18..22, garage gate y 6..10)
        AddWall(F1, 13, 1, 14, 6, false); AddWall(F1, 13, 10, 14, 18, false); AddWall(F1, 13, 22, 14, 37, false);
        // Garage | Reception/Bullpen divider (y 13..14, doors at x 24..27 and x 53..56)
        AddWall(F1, 14, 13, 24, 14, true); AddWall(F1, 27, 13, 53, 14, true); AddWall(F1, 56, 13, 63, 14, true);
        // Reception/Duty | Detectives/Interrogation/Armory divider (y 26..27, doors at x 20..23, x 35..38, Armory door at x 45..46)
        AddWall(F1, 14, 26, 20, 27, true); AddWall(F1, 23, 26, 35, 27, true); AddWall(F1, 38, 26, 63, 27, true);
        // Interrogation | Detectives | Armory vertical dividers
        AddWall(F1, 30, 27, 31, 37, true);
        AddWall(F1, 44, 27, 45, 30, true); AddWall(F1, 44, 33, 45, 37, true); // Armory locked entrance at x 44, y 30..33!

        // --- FLOOR 2 (60x36): Chief's Office (NE), Archive (NW), Locker Room & Gym (South) ---
        Fill(floorMap, wfPoliceTile, R(F2.x + 1, F2.y + 1, F2.x + 59, F2.y + 35));
        Fill(floorMap, wfLinoleum, R(F2.x + 36, F2.y + 21, F2.x + 58, F2.y + 34)); // Chief's Office
        AddWall(F2, 0, 0, 60, 1, false); AddWall(F2, 0, 35, 60, 36, false); AddWall(F2, 0, 1, 1, 35, false); AddWall(F2, 59, 1, 60, 35, false);
        // Central corridor walls (y 20..21 & y 14..15)
        AddWall(F2, 1, 20, 14, 21, true); AddWall(F2, 17, 20, 42, 21, true); AddWall(F2, 45, 20, 59, 21, true); // Archive door x 14..17, Chief door x 42..45
        AddWall(F2, 35, 21, 36, 35, true); // Archive | Chief's Office divider
        AddWall(F2, 1, 14, 22, 15, true); AddWall(F2, 25, 14, 59, 15, true); // Lockers & Gym south wing
        AddWall(F2, 32, 1, 33, 14, true); // Locker Room | Gym divider

        // --- BASEMENT (64x28): Cellblock (x 1..41) + Evidence Room (x 42..63) ---
        Fill(floorMap, wfBasement, R(B0.x + 1, B0.y + 1, B0.x + 63, B0.y + 27));
        AddWall(B0, 0, 0, 64, 1, false); AddWall(B0, 0, 27, 64, 28, false); AddWall(B0, 0, 1, 1, 27, false); AddWall(B0, 63, 1, 64, 27, false);
        // 4 Prison Cells along north & south of central detention corridor (y 11..17)
        AddWall(B0, 1, 17, 9, 18, true); AddWall(B0, 12, 17, 25, 18, true); AddWall(B0, 28, 17, 41, 18, true);
        AddWall(B0, 20, 18, 21, 27, true);
        AddWall(B0, 1, 10, 12, 11, true); AddWall(B0, 15, 10, 28, 11, true); AddWall(B0, 31, 10, 41, 11, true);
        AddWall(B0, 22, 1, 23, 10, true);
        // Evidence Room wall (x 41..42, electric locked door at y 12..15!)
        AddWall(B0, 41, 1, 42, 12, true); AddWall(B0, 41, 15, 42, 27, true);
    }

    static void AddWall(Vector2Int o, int x0, int y0, int x1, int y1, bool inner)
    {
        Rect r = R(o.x + x0, o.y + y0, o.x + x1, o.y + y1);
        Fill(wallMap, inner ? tWallInner : tWallOuter, r);
        AddShadow(shadowRoot, r);
    }

    // ---------------- Floor Portals (4 interconnected routes!) ----------------

    static void BuildPortals(FloorTransitionData stairs, FloorTransitionData vent)
    {
        Transform pRoot = Child(levelRoot, "PS_Portals");
        LinkPair(pRoot, "Stairs_F1_F2_Main", P(F1, 58.0f, 20.0f), P(F2, 54.0f, 17.5f), stairs, "[E] Лестница → 2 этаж", "[E] Лестница → 1 этаж", "2-й этаж (кабинет начальника и архив)", "1-й этаж (дежурная часть)");
        LinkPair(pRoot, "FireEsc_Garage_F2", P(F1, 59.0f, 6.0f), P(F2, 54.0f, 6.0f), stairs, "[E] Пожарная лестница → 2 этаж (спортзал)", "[E] Пожарная лестница → Двор и гараж", "2-й этаж (спортзал)", "Двор и гараж");
        LinkPair(pRoot, "Stairs_F1_Basement", P(F1, 17.5f, 34.0f), P(B0, 5.5f, 14.0f), stairs, "[E] Спуск в подвал (камеры)", "[E] Подъём на 1 этаж", "Подвал (камеры и вещдоки)", "1-й этаж (следователи)");
        LinkPair(pRoot, "Vent_F2Gym_Basement", P(F2, 10.0f, 5.0f), P(B0, 38.0f, 14.0f), vent, "[E] Вентиляция → Подвал (обход камер)", "[E] Вентиляция → 2 этаж (раздевалка)", "Подвал (выход из вентиляции)", "2-й этаж (раздевалка)");
    }

    static void LinkPair(Transform parent, string name, Vector2 a, Vector2 b, FloorTransitionData data, string pA, string pB, string bToB, string bToA)
    {
        var gA = new GameObject(name + "_A"); gA.transform.SetParent(parent, false); gA.transform.position = a;
        var gB = new GameObject(name + "_B"); gB.transform.SetParent(parent, false); gB.transform.position = b;
        var fa = gA.AddComponent<FloorTransitionPortal>(); fa.data = data; fa.destination = gB.transform; fa.promptLabel = pA; fa.arrivalBanner = bToB;
        var fb = gB.AddComponent<FloorTransitionPortal>(); fb.data = data; fb.destination = gA.transform; fb.promptLabel = pB; fb.arrivalBanner = bToA;
        string sp = name.StartsWith("Vent") ? "Assets/Sprites/Floors/floor_metal_grate_01.png" : "Assets/Sprites/Floors/floor_stairs_concrete_01.png";
        PlaceDecal(gA.transform, "Icon", sp, a, new Vector2(2.0f, 2.0f), 0f);
        PlaceDecal(gB.transform, "Icon", sp, b, new Vector2(2.0f, 2.0f), 0f);
    }

    // ---------------- Props & 8 Mini-Stories ----------------

    static void BuildPropsAndStories()
    {
        Transform propRoot = Child(levelRoot, "PS_Props");
        Transform decalRoot = Child(levelRoot, "PS_Decals");

        // Van at West Entrance
        PlaceProp(propRoot, "Prop_PlayerVan", "Assets/Art/Exterior/Vehicles/ext_vehicle_van_white.png", P(F1, 6.5f, 18.5f), new Vector2(7.6f, 3.4f), 0f, true);

        // Mini-Story #1 & #2: Barricade of desks/cabinets at entrance + bullet-ridden Duty Station + shell casings
        PlaceProp(propRoot, "Story_EntryBarricade_Desk", "Assets/Art/Furniture/Police/prop_police_duty_desk.png", P(F1, 17.5f, 23.0f), new Vector2(3.0f, 1.6f), 14f, true);
        PlaceProp(propRoot, "Story_EntryBarricade_Cab", "Assets/Sprites/Containers/container_locker_metal_open.png", P(F1, 17.5f, 16.2f), new Vector2(1.4f, 1.4f), -18f, true);
        PlaceDecal(decalRoot, "Story_EntryCasings", "Assets/Art/Decals/Debris/decal_debris_shell_casings.png", P(F1, 19.5f, 20.0f), new Vector2(1.4f, 1.2f), 0f);
        PlaceDecal(decalRoot, "Story_EntryBullets", "Assets/Art/Decals/Damage/decal_damage_bullet_holes.png", P(F1, 16.0f, 20.0f), new Vector2(1.3f, 1.3f), 0f);

        // Mini-Story #3 & #4: Officer body with radio in Duty Station + Police desks in Bullpen
        PlaceProp(propRoot, "Duty_RadioConsole", "Assets/Art/Furniture/Police/prop_police_radio_console.png", P(F1, 25.0f, 24.5f), new Vector2(2.4f, 1.6f), 0f, true);
        PlaceDecal(decalRoot, "Story_OfficerBody", "Assets/Art/Bodies/body_jacket_facedown.png", P(F1, 27.5f, 22.0f), new Vector2(1.6f, 1.8f), 25f, "Floor", 3);
        PlaceDecal(decalRoot, "Story_OfficerBlood", "Assets/Art/Decals/Blood/decal_blood_pool_large.png", P(F1, 27.5f, 21.8f), new Vector2(1.8f, 1.6f), 0f);
        PlaceDecal(decalRoot, "Story_OfficerRadio", "Assets/Sprites/Furniture/furniture_radio_old.png", P(F1, 28.8f, 22.5f), new Vector2(0.75f, 0.75f), -15f, "Props", 3);

        PlaceProp(propRoot, "Bullpen_Desk_1", "Assets/Sprites/Furniture/furniture_desk_police.png", P(F1, 38.0f, 22.0f), new Vector2(2.6f, 1.4f), 0f, true);
        PlaceProp(propRoot, "Bullpen_Desk_2", "Assets/Sprites/Furniture/furniture_desk_police.png", P(F1, 46.0f, 22.0f), new Vector2(2.6f, 1.4f), 0f, true);
        PlaceProp(propRoot, "Bullpen_Desk_3", "Assets/Sprites/Furniture/furniture_desk_office.png", P(F1, 42.0f, 17.0f), new Vector2(2.6f, 1.4f), 0f, true);

        // Mini-Story #5: Interrogation Room (table, overturned chair)
        PlaceProp(propRoot, "Story_InterrogationTable", "Assets/Art/Furniture/Police/prop_police_interrogation_table.png", P(F1, 37.5f, 32.0f), new Vector2(2.8f, 2.2f), 0f, true);
        PlaceProp(propRoot, "Story_OverturnedChair", "Assets/Sprites/Furniture/furniture_chair_wooden.png", P(F1, 34.5f, 30.0f), new Vector2(1.0f, 1.0f), 62f, false);

        // Armory Props (Bonus Zone 1)
        PlaceProp(propRoot, "Armory_Shields", "Assets/Art/Furniture/Police/prop_police_riot_shields_rack.png", P(F1, 52.0f, 35.2f), new Vector2(2.2f, 1.6f), 0f, true);
        PlaceProp(propRoot, "Armory_GunLocker", "Assets/Art/Furniture/Police/prop_police_gun_locker.png", P(F1, 58.0f, 35.0f), new Vector2(1.8f, 2.0f), 0f, true);

        // Courtyard & Garage: Police Cars
        PlaceProp(propRoot, "Garage_PoliceCar_1", "Assets/Art/Exterior/Vehicles/ext_vehicle_police_car.png", P(F1, 25.0f, 7.0f), new Vector2(4.8f, 2.6f), 0f, true);
        PlaceProp(propRoot, "Garage_PoliceCar_2", "Assets/Art/Exterior/Vehicles/ext_vehicle_police_car.png", P(F1, 44.0f, 7.0f), new Vector2(4.8f, 2.6f), -6f, true);
        PlaceProp(propRoot, "Garage_Barriers", "Assets/Art/Exterior/Barricades/prop_roadblock_concrete_barrier.png", P(F1, 16.5f, 4.0f), new Vector2(2.6f, 1.3f), 0f, true);

        // Floor 2: Chief's Office (Bonus Zone 2 + Mini-Story #8 abandoned dinner), Archive, Lockers & Gym
        PlaceProp(propRoot, "Chief_Desk", "Assets/Sprites/Furniture/furniture_desk_office.png", P(F2, 48.0f, 30.0f), new Vector2(3.2f, 1.6f), 0f, true);
        PlaceDecal(decalRoot, "Story_ChiefDinner", "Assets/Sprites/Items/item_canned_food.png", P(F2, 47.5f, 30.1f), new Vector2(0.6f, 0.6f), 10f, "Props", 3);
        PlaceDecal(decalRoot, "Story_ChiefKettle", "Assets/Sprites/Van/van_gas_stove_kettle.png", P(F2, 49.0f, 30.1f), new Vector2(0.8f, 0.8f), 0f, "Props", 3);
        PlaceProp(propRoot, "Archive_Cabinet_1", "Assets/Sprites/Containers/container_cabinet_wooden.png", P(F2, 12.0f, 32.0f), new Vector2(2.0f, 1.4f), 0f, true);
        PlaceProp(propRoot, "Archive_Cabinet_2", "Assets/Sprites/Containers/container_cabinet_wooden.png", P(F2, 24.0f, 32.0f), new Vector2(2.0f, 1.4f), 0f, true);
        PlaceDecal(decalRoot, "Archive_Papers", "Assets/Art/Decals/Debris/decal_debris_papers.png", P(F2, 18.0f, 27.0f), new Vector2(1.8f, 1.6f), 15f);
        PlaceProp(propRoot, "Locker_Row", "Assets/Sprites/Containers/container_lockers_mesh_police.png", P(F2, 18.0f, 4.0f), new Vector2(4.0f, 1.6f), 0f, true);
        PlaceProp(propRoot, "Gym_Bench_1", "Assets/Art/Furniture/Police/prop_police_bench.png", P(F2, 42.0f, 8.0f), new Vector2(2.6f, 1.2f), 0f, true);
        PlaceProp(propRoot, "Gym_Bench_2", "Assets/Art/Furniture/Police/prop_police_bench.png", P(F2, 48.0f, 8.0f), new Vector2(2.6f, 1.2f), 0f, true);

        // Basement: Mini-Story #6 & #7 Cells with bars + detainees list + Evidence Room racks
        PlaceProp(propRoot, "Evidence_Rack_1", "Assets/Art/Furniture/Police/prop_police_evidence_rack.png", P(B0, 50.0f, 23.0f), new Vector2(2.8f, 1.8f), 0f, true);
        PlaceProp(propRoot, "Evidence_Rack_2", "Assets/Art/Furniture/Police/prop_police_evidence_rack.png", P(B0, 58.0f, 23.0f), new Vector2(2.8f, 1.8f), 0f, true);
        PlaceDecal(decalRoot, "Basement_BloodTrail", "Assets/Art/Decals/Blood/decal_blood_drag_trail.png", P(B0, 22.0f, 14.0f), new Vector2(2.2f, 1.4f), 0f);
    }

    // ---------------- Atmosphere: Lights (<= 8 active), 5 Notes, 4 Ambient, 3 Scripted Events ----------------

    static void BuildAtmosphere()
    {
        Transform atmoRoot = Child(levelRoot, "PS_Atmosphere");

        var globalGo = new GameObject("PS_GlobalAmbient"); globalGo.transform.SetParent(atmoRoot, false);
        var gl = globalGo.AddComponent<Light2D>(); gl.lightType = Light2D.LightType.Global;
        gl.color = new Color(0.28f, 0.40f, 0.62f, 1f); gl.intensity = 0.12f;

        var budgetCfg = LoadOrCreate<LightBudgetConfig>(AtmoDir + "LightBudgetConfig_PoliceStation.asset");
        budgetCfg.maxActiveLights = 8; budgetCfg.defaultCullDistance = 24f; budgetCfg.viewportPadding = 0.35f; budgetCfg.updateInterval = 0.12f;
        EditorUtility.SetDirty(budgetCfg);
        var bmGo = new GameObject("LightBudgetManager"); bmGo.transform.SetParent(atmoRoot, false);
        bmGo.AddComponent<LightBudgetManager>().config = budgetCfg;

        var lColdDuty = MakeLightData("Light_PS_ColdDuty", LightFlickerPattern.Stable, new Color(0.76f, 0.90f, 1.0f, 1f), 0.46f, 0.54f, 9.0f, 0.05f, 0f, 2);
        var lEmergency = MakeLightData("Light_PS_EmergencyRed", LightFlickerPattern.EmergencyRedPulse, new Color(1.0f, 0.16f, 0.12f, 1f), 0.12f, 0.80f, 8.5f, 0.05f, 0f, 3, freq: 1.7f, shadows: false);
        var lArmorySpark = MakeLightData("Light_PS_ArmoryCrackle", LightFlickerPattern.SparkingBurnout, new Color(0.82f, 0.94f, 1.0f, 1f), 0.08f, 0.65f, 7.5f, 0.08f, 0.22f, 3, freq: 8f, glitch: 0.28f);
        var lInterrog = MakeLightData("Light_PS_InterrogationLamp", LightFlickerPattern.ChaoticFlicker, new Color(1.0f, 0.94f, 0.78f, 1f), 0.35f, 0.60f, 6.5f, 0.06f, 0f, 2, freq: 4f, glitch: 0.15f);
        var lChiefWarm = MakeLightData("Light_PS_ChiefWarmLamp", LightFlickerPattern.Stable, new Color(1.0f, 0.80f, 0.44f, 1f), 0.58f, 0.64f, 8.5f, 0.03f, 0f, 3);
        var lBaseSensor = MakeLightData("Light_PS_BasementSensor", LightFlickerPattern.DyingLamp, new Color(0.74f, 0.88f, 1.0f, 1f), 0.04f, 0.56f, 8.0f, 0.07f, 0.18f, 2, freq: 5.5f, glitch: 0.25f);

        Transform lightsRoot = Child(atmoRoot, "Lights");
        // Floor 1 lights (registered in f1Lights so PowerPanel #1 can shut them off!)
        f1Lights.Add(AddLight(lightsRoot, "Light_F1_DutyStation", P(F1, 24.0f, 20.0f), lColdDuty, 0f));
        f1Lights.Add(AddLight(lightsRoot, "Light_F1_DutyEmergency", P(F1, 28.0f, 23.0f), lEmergency, 0.3f));
        f1Lights.Add(AddLight(lightsRoot, "Light_F1_Bullpen", P(F1, 44.0f, 20.0f), lColdDuty, 0.5f));
        f1Lights.Add(AddLight(lightsRoot, "Light_F1_Interrogation", P(F1, 37.5f, 32.0f), lInterrog, 0.2f));
        f1Lights.Add(AddLight(lightsRoot, "Light_F1_Armory", P(F1, 53.0f, 32.0f), lArmorySpark, 0.4f));
        AddLight(lightsRoot, "Light_F1_Garage", P(F1, 35.0f, 7.5f), lEmergency, 0.8f);

        // Floor 2 lights
        AddLight(lightsRoot, "Light_F2_Corridor", P(F2, 30.0f, 17.5f), lColdDuty, 0f);
        AddLight(lightsRoot, "Light_F2_ChiefWarm", P(F2, 48.0f, 29.0f), lChiefWarm, 0f);
        AddLight(lightsRoot, "Light_F2_Gym", P(F2, 44.0f, 8.0f), lEmergency, 0.6f);

        // Basement lights (registered in b0Lights so PowerPanel #2 can shut them off!)
        b0Lights.Add(AddLight(lightsRoot, "Light_B0_CellsSensorW", P(B0, 15.0f, 14.0f), lBaseSensor, 0.1f));
        b0Lights.Add(AddLight(lightsRoot, "Light_B0_CellsEmergency", P(B0, 30.0f, 14.0f), lEmergency, 0.5f));
        b0Lights.Add(AddLight(lightsRoot, "Light_B0_Evidence", P(B0, 52.0f, 14.0f), lColdDuty, 0.2f));

        // 5 Readable Notes (NoteData)
        var n1 = MakeNote("Note_PS_01_DutyLog", "Журнал дежурной части",
            "03:15 — прорвали ворота гаража. Щиток отключает электрозамки оружейной, но гасит свет на этаже. Сигнализации снимаются на панели рядом с пультом.");
        var n2 = MakeNote("Note_PS_02_DetaineesList", "Список задержанных (подвал)",
            "Камеры 1 и 2 не открывать! Внутри двое «крикунов» — их крик поднимет весь спецназ на этаже. В обход камер ведёт вентиляция из раздевалки на 2-м этаже.");
        var n3 = MakeNote("Note_PS_03_Interrogation", "Протокол допросной",
            "Замок допросной клинит и захлопывается сам. В оружейной включена защитная решётка — при срабатывании держит проход закрытым 10 секунд.");
        var n4 = MakeNote("Note_PS_04_ChiefOffice", "Записка начальника участка",
            "Ключ-карта от комнаты вещдоков и шипованных покрышек лежит у меня на столе. Если не найдёте карту — рубите питание в подвале и вскрывайте дверь отмычкой.");
        var n5 = MakeNote("Note_PS_05_EvidenceCode", "Опись комнаты вещдоков",
            "Конфискат №44: шипованные покрышки и ключ-карта от ворот шоссе 66. Последний шанс прорваться через блокпост.");

        Transform notesRoot = Child(atmoRoot, "Notes");
        PlaceNote(notesRoot, "Note_01_DutyLog", n1, P(F1, 22.0f, 22.5f));
        PlaceNote(notesRoot, "Note_02_Detainees", n2, P(B0, 10.0f, 14.5f));
        PlaceNote(notesRoot, "Note_03_Interrogation", n3, P(F1, 37.5f, 30.5f));
        PlaceNote(notesRoot, "Note_04_Chief", n4, P(F2, 46.5f, 28.0f));
        PlaceNote(notesRoot, "Note_05_Evidence", n5, P(B0, 48.0f, 16.0f));

        // 4 Ambient Zones + 3 Scripted Sound Events
        PlaceAmbient(Child(atmoRoot, "AmbientZones"), "Amb_Vent", MakeAmbient("Ambient_PS_Vent", "Гул вентиляции и часы", AmbientSoundKind.VentilationHum, 0.14f, 34f, true), P(F1, 35f, 20f));
        PlaceAmbient(atmoRoot.Find("AmbientZones"), "Amb_Radio", MakeAmbient("Ambient_PS_Radio", "Треск полицейской рации", AmbientSoundKind.MetalCreak, 0.12f, 22f, false, 6f, 14f), P(F1, 25f, 24f));
        PlaceAmbient(atmoRoot.Find("AmbientZones"), "Amb_BasementDrip", MakeAmbient("Ambient_PS_Drip", "Капанье в подвале", AmbientSoundKind.DrippingWater, 0.15f, 28f, false, 3.5f, 8f), P(B0, 26f, 14f));
        PlaceAmbient(atmoRoot.Find("AmbientZones"), "Amb_Siren", MakeAmbient("Ambient_PS_Siren", "Далёкий вой сирены", AmbientSoundKind.WindOutside, 0.15f, 32f, true), P(F1, 32f, 7f));

        Transform evRoot = Child(atmoRoot, "ScriptedEvents");
        PlaceScriptedEvent(evRoot, "Event_DoorSlam_Bullpen", MakeEvent("Event_PS_DoorSlam", "Хлопок двери в участке", 13f, 5.5f, 0.4f, 0.45f, "hit_wood", "В коридоре участка гулко хлопнула дверь!"), P(F1, 36f, 19f), P(F1, 42f, 25f));
        PlaceScriptedEvent(evRoot, "Event_CellClang_Basement", MakeEvent("Event_PS_CellClang", "Удар по решётке камеры", 14f, 5.5f, 0.5f, 0.45f, "hit_metal", "В подвале кто-то с силой ударил по тюремной решётке..."), P(B0, 18f, 14f), P(B0, 26f, 18f));
        PlaceScriptedEvent(evRoot, "Event_RadioBurst_F2", MakeEvent("Event_PS_RadioBurst", "Вспышка помех рации", 12f, 5.0f, 0.3f, 0.40f, "trap_electric_sparks", "Рация в коридоре внезапно зашипела на всю громкость!"), P(F2, 28f, 17.5f), P(F2, 34f, 17.5f));
    }

    // ---------------- Traps (7 types) + 2 PowerPanels + AlarmPanel ----------------

    static void BuildTraps(GameObject alarmPrefab, GameObject elecArmoryPrefab, GameObject elecEvidencePrefab,
        GameObject lockedCellPrefab, GameObject tripwirePrefab, GameObject spikesPrefab, GameObject slamPrefab,
        GameObject panelPrefab, TrapData armoryGateData, TrapData powerData, TutorialHintData hintData)
    {
        Transform trapRoot = Child(levelRoot, "PS_Traps");

        // 5 Locked / Electric Doors
        doorArmory = PlaceLockedDoor(trapRoot, elecArmoryPrefab, "ElectricDoor_Armory", P(F1, 44.5f, 31.5f), new Vector2(1.0f, 3.0f), true);
        doorEvidence = PlaceLockedDoor(trapRoot, elecEvidencePrefab, "ElectricDoor_EvidenceRoom", P(B0, 41.5f, 13.5f), new Vector2(1.0f, 3.0f), false); // Needs keycard OR power cut + lockpick!
        doorCell1 = PlaceLockedDoor(trapRoot, lockedCellPrefab, "LockedCell_Screamer1", P(B0, 10.5f, 17.5f), new Vector2(2.8f, 1.0f), false);
        doorCell2 = PlaceLockedDoor(trapRoot, lockedCellPrefab, "LockedCell_Screamer2", P(B0, 26.5f, 17.5f), new Vector2(2.8f, 1.0f), false);
        doorArchive = PlaceLockedDoor(trapRoot, lockedCellPrefab, "LockedDoor_Archive", P(F2, 15.5f, 20.5f), new Vector2(2.8f, 1.0f), true);

        // 3 Security Alarms (35m): Bullpen-to-Armory, Chief's Office, Evidence Room — ALL disabled by Duty Station AlarmPanel!
        Trap a1 = PlaceZoneTrap(trapRoot, alarmPrefab, "Alarm_Armory", P(F1, 45.8f, 31.5f), 0f, new Vector2(1.8f, 3.0f));
        Trap a2 = PlaceZoneTrap(trapRoot, alarmPrefab, "Alarm_ChiefOffice", P(F2, 43.5f, 21.8f), 0f, new Vector2(2.8f, 1.8f));
        Trap a3 = PlaceZoneTrap(trapRoot, alarmPrefab, "Alarm_EvidenceRoom", P(B0, 42.8f, 13.5f), 0f, new Vector2(1.8f, 3.0f));

        GameObject apGo = panelPrefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(panelPrefab) : new GameObject("Duty_AlarmPanel");
        apGo.name = "Duty_AlarmPanel"; apGo.transform.SetParent(trapRoot, false); apGo.transform.position = P(F1, 22.5f, 25.4f);
        var ap = apGo.GetComponent<AlarmPanel>() ?? apGo.AddComponent<AlarmPanel>();
        ap.targetAlarm = a1; ap.extraTargetAlarms.Clear(); ap.extraTargetAlarms.Add(a2); ap.extraTargetAlarms.Add(a3); ap.data = a1.data;

        // 2 Toggleable Power Panels (Floor 1 & Basement)
        PlacePowerPanel(trapRoot, "PowerPanel_Floor1", P(F1, 28.5f, 25.4f), powerData, new[] { doorArmory }, f1Lights);
        PlacePowerPanel(trapRoot, "PowerPanel_Basement", P(B0, 34.5f, 16.4f), powerData, new[] { doorEvidence }, b0Lights);

        // Tutorial hint near Floor 1 Power Panel
        var hintGo = new GameObject("PS_TutorialHint_PowerPanel");
        hintGo.transform.SetParent(levelRoot, false); hintGo.transform.position = P(F1, 28.5f, 23.0f);
        var hz = hintGo.AddComponent<TutorialHintZone>(); hz.data = hintData; hz.hintId = "ps_power_panel"; hz.radius = 5.0f;

        // Armory Gate Trap (closes bars for 10s, 15m noise) + Ammo Crate Tripwire (12m)
        var gateGo = new GameObject("Armory_ClosingGateTrap");
        gateGo.transform.SetParent(trapRoot, false); gateGo.transform.position = P(F1, 51.5f, 31.5f);
        var bars = new GameObject("Armory_ClosingBars"); bars.transform.SetParent(gateGo.transform, false);
        bars.transform.position = P(F1, 44.5f, 31.5f); bars.layer = ObstacleLayer;
        var bsr = bars.AddComponent<SpriteRenderer>();
        bsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Walls/wall_prison_bars.png") ?? square;
        bsr.sortingLayerName = "Props"; bsr.sortingOrder = 5; if (lit != null) bsr.sharedMaterial = lit;
        Vector2 bb = bsr.sprite != null ? (Vector2)bsr.sprite.bounds.size : Vector2.one;
        bars.transform.localScale = new Vector3(1.1f / bb.x, 3.0f / bb.y, 1f);
        bars.AddComponent<BoxCollider2D>().size = bb;
        var agt = gateGo.AddComponent<ArmoryGateTrap>(); agt.data = armoryGateData; agt.barsObject = bars;

        PlaceZoneTrap(trapRoot, tripwirePrefab, "Tripwire_ArmoryAmmo", P(F1, 55.0f, 30.5f), 0f, new Vector2(2.4f, 1.0f));
        PlaceZoneTrap(trapRoot, tripwirePrefab, "Tripwire_BullpenCorr", P(F1, 33.5f, 19.5f), 90f, new Vector2(2.4f, 0.9f));
        PlaceZoneTrap(trapRoot, tripwirePrefab, "Tripwire_F2Corr", P(F2, 26.0f, 17.5f), 90f, new Vector2(2.4f, 0.9f));

        // Garage Retractable Spike Strips (24 dmg, 15m noise)
        PlaceZoneTrap(trapRoot, spikesPrefab, "GarageSpikes_West", P(F1, 19.0f, 8.0f), 90f, new Vector2(3.4f, 1.4f));
        PlaceZoneTrap(trapRoot, spikesPrefab, "GarageSpikes_East", P(F1, 36.5f, 7.5f), 90f, new Vector2(3.4f, 1.4f));

        // Interrogation Room Slamming Trap Door (10m noise)
        var slamGo = (GameObject)PrefabUtility.InstantiatePrefab(slamPrefab);
        slamGo.name = "SlammingDoor_Interrogation"; slamGo.transform.SetParent(trapRoot, false); slamGo.transform.position = P(F1, 36.5f, 26.5f);
    }

    // ---------------- Loot (Key Part 2x2, 9mm Pistol, Silencer, Ammo + 2 variants) ----------------

    static void BuildLoot(ItemData spikedTires, ItemData chiefKeycard, ItemData pistol9mm, ItemData ammo9mm,
        ItemData silencer, ItemData belt, ItemData hose, ItemData bandage, ItemData repairKit, ItemData cutters,
        ItemData lockpick, ItemData bottle)
    {
        Transform lootRoot = Child(levelRoot, "PS_Loot");

        LootTable tMainGoal = MakeLootTable("PS_SpikedTires_Keycard", spikedTires);
        LootTable tChiefCard = MakeLootTable("PS_ChiefKeycard", chiefKeycard, bandage);
        LootTable tArmoryPistol = MakeLootTable("PS_Armory_Pistol9mm", pistol9mm, ammo9mm, ammo9mm);
        LootTable tArmorySilencer = MakeLootTable("PS_Armory_Silencer", silencer, ammo9mm);
        LootTable tStart = MakeLootTable("PS_Start", bottle, bottle, lockpick, cutters);
        LootTable tSmall1 = MakeLootTable("PS_Parts_BeltsHoses", belt, belt, hose, hose);
        LootTable tSmall2 = MakeLootTable("PS_MedTools", bandage, bandage, lockpick, repairKit);
        LootTable tAmmoExtra = MakeLootTable("PS_AmmoExtra", ammo9mm, bandage);

        // Main Goal in Basement Evidence Room
        PlaceLootContainer(lootRoot, "Crate_MainGoal_SpikedTires", P(B0, 56.0f, 14.0f), new Vector2(1.8f, 1.4f), tMainGoal, "Assets/Sprites/Containers/container_crate_wooden_boarded.png", true);
        // Chief's Keycard on Floor 2
        PlaceLootContainer(lootRoot, "Safe_Chief_Keycard", P(F2, 53.5f, 30.0f), new Vector2(1.2f, 1.1f), tChiefCard, "Assets/Sprites/Containers/container_safe_small.png", true);
        // Armory: 9mm Pistol + Ammo + Rare Silencer
        PlaceLootContainer(lootRoot, "GunRack_Armory_Pistol9mm", P(F1, 56.5f, 30.0f), new Vector2(1.4f, 1.2f), tArmoryPistol, "Assets/Sprites/Containers/container_gun_rack_01.png", true);
        PlaceLootContainer(lootRoot, "AmmoBox_Armory_Silencer", P(F1, 59.0f, 31.5f), new Vector2(1.1f, 1.0f), tArmorySilencer, "Assets/Sprites/Containers/container_ammo_box_military.png", true);
        // Start kit near Van
        PlaceLootContainer(lootRoot, "Crate_Start_Van", P(F1, 11.0f, 15.0f), new Vector2(1.1f, 1.1f), tStart, "Assets/Sprites/Containers/container_crate_wooden.png", false);

        // 2-variant small loot groups
        PlaceLootVariants(lootRoot, "Variants_BeltsHoses_Garage", tSmall1, "Assets/Sprites/Containers/container_toolbox_red.png", P(F1, 31.0f, 4.0f), P(F1, 52.0f, 4.5f));
        PlaceLootVariants(lootRoot, "Variants_MedTools_F1", tSmall2, "Assets/Sprites/Containers/container_cabinet_medicine.png", P(F1, 20.0f, 32.0f), P(F1, 50.0f, 17.0f));
        PlaceLootVariants(lootRoot, "Variants_Ammo_F2", tAmmoExtra, "Assets/Sprites/Containers/container_ammo_box_military.png", P(F2, 8.0f, 28.0f), P(F2, 24.0f, 5.0f));
        PlaceLootVariants(lootRoot, "Variants_Tools_Basement", tSmall2, "Assets/Sprites/Containers/container_chest_metal_rusty.png", P(B0, 15.0f, 6.0f), P(B0, 54.0f, 6.0f));
    }

    // ---------------- 25 Enemies (4 SWAT, 16 Police, 3 Screamers, 2 Runners) ----------------

    static void BuildEnemies(EnemyData swatData, EnemyData screamerData, EnemyData runnerData)
    {
        Transform zRoot = Child(levelRoot, "PS_Zombies");
        Transform wpAll = Child(levelRoot, "PS_PatrolRoutes");
        var zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie.prefab");

        // 4 Armored SWAT Zombies (high HP, helmet frontal armor, flashlight, slow, heavy footsteps)
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "SWAT_Bullpen", swatData, new[] { P(F1, 34f, 20f), P(F1, 52f, 20f), P(F1, 52f, 16f), P(F1, 34f, 16f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "SWAT_Garage", swatData, new[] { P(F1, 20f, 10.5f), P(F1, 48f, 10.5f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "SWAT_Floor2", swatData, new[] { P(F2, 20f, 17.5f), P(F2, 46f, 17.5f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "SWAT_EvidenceGuard", swatData, new[] { P(B0, 46f, 14f), P(B0, 56f, 14f), P(B0, 56f, 8f), P(B0, 46f, 8f) });

        // 3 Captive / Tier Screamers (2 inside locked basement cells, 1 on F2 archive)
        PlaceZombie(zRoot, zombiePrefab, "Screamer_Cell1", P(B0, 10.5f, 22.0f), Vector2.down, null, screamerData);
        PlaceZombie(zRoot, zombiePrefab, "Screamer_Cell2", P(B0, 26.5f, 22.0f), Vector2.down, null, screamerData);
        PlaceZombie(zRoot, zombiePrefab, "Screamer_F2_Archive", P(F2, 18.0f, 26.0f), Vector2.down, null, screamerData);

        // 2 Runners (Garage & F2 Gym)
        PlaceZombie(zRoot, zombiePrefab, "Runner_Garage", P(F1, 52.0f, 9.0f), Vector2.left, null, runnerData);
        PlaceZombie(zRoot, zombiePrefab, "Runner_F2_Gym", P(F2, 46.0f, 10.0f), Vector2.left, null, runnerData);

        // 5 Sleeping Police Zombies
        PlaceZombie(zRoot, zombiePrefab, "Police_Sleep_Duty", P(F1, 24.0f, 18.0f), Vector2.left, null, null);
        PlaceZombie(zRoot, zombiePrefab, "Police_Sleep_Detectives", P(F1, 22.0f, 32.0f), Vector2.down, null, null);
        PlaceZombie(zRoot, zombiePrefab, "Police_Sleep_Armory", P(F1, 54.0f, 32.0f), Vector2.left, null, null);
        PlaceZombie(zRoot, zombiePrefab, "Police_Sleep_Chief", P(F2, 46.0f, 26.0f), Vector2.down, null, null);
        PlaceZombie(zRoot, zombiePrefab, "Police_Sleep_Cell3", P(B0, 13.0f, 5.5f), Vector2.up, null, null);

        // 11 Patrolling Police Zombies
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Police_Patrol_Reception", null, new[] { P(F1, 18f, 19f), P(F1, 30f, 19f), P(F1, 30f, 15.5f), P(F1, 18f, 15.5f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Police_Patrol_BullpenN", null, new[] { P(F1, 36f, 24.5f), P(F1, 56f, 24.5f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Police_Patrol_BullpenS", null, new[] { P(F1, 38f, 15.5f), P(F1, 56f, 15.5f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Police_Patrol_Detectives", null, new[] { P(F1, 16f, 30f), P(F1, 28f, 30f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Police_Patrol_GarageW", null, new[] { P(F1, 18f, 4.5f), P(F1, 34f, 4.5f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Police_Patrol_GarageE", null, new[] { P(F1, 40f, 4.5f), P(F1, 56f, 4.5f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Police_Patrol_F2_West", null, new[] { P(F2, 8f, 17.5f), P(F2, 28f, 17.5f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Police_Patrol_F2_Lockers", null, new[] { P(F2, 10f, 10f), P(F2, 28f, 10f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Police_Patrol_F2_Gym", null, new[] { P(F2, 36f, 11f), P(F2, 54f, 11f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Police_Patrol_BasementW", null, new[] { P(B0, 8f, 14f), P(B0, 24f, 14f) });
        PlacePatrolZombie(zRoot, wpAll, zombiePrefab, "Police_Patrol_BasementE", null, new[] { P(B0, 24f, 14f), P(B0, 39f, 14f) });
    }

    // ---------------- Helpers ----------------

    static EnemyData MakeArmoredSwatEnemyData()
    {
        var ed = LoadOrCreate<EnemyData>(DataDir + "EnemyData_ArmoredSWAT.asset");
        var so = new SerializedObject(ed);
        so.FindProperty("moveSpeedPatrol").floatValue = 1.25f;
        so.FindProperty("moveSpeedChase").floatValue = 2.55f;
        so.FindProperty("visionConeAngle").floatValue = 85f;
        so.FindProperty("visionRange").floatValue = 9.0f;
        so.FindProperty("loudSoundThreshold").floatValue = 10f;
        so.FindProperty("screamRadius").floatValue = 8f;
        so.FindProperty("maxHealth").floatValue = 300f;
        so.FindProperty("attackDamage").floatValue = 36f;
        so.FindProperty("attackCooldown").floatValue = 1.25f;
        so.FindProperty("footstepNoiseRadius").floatValue = 4.5f;
        so.FindProperty("footstepInterval").floatValue = 0.85f;
        so.FindProperty("visualScale").floatValue = 1.32f;
        so.FindProperty("tintColor").colorValue = new Color(0.32f, 0.44f, 0.65f, 1f);
        so.FindProperty("hasFlashlight").boolValue = true;
        so.FindProperty("flashlightRange").floatValue = 11.5f;
        so.FindProperty("flashlightAngle").floatValue = 48f;
        so.FindProperty("flashlightColor").colorValue = new Color(0.90f, 0.96f, 1.0f, 1f);
        so.FindProperty("flashlightIntensity").floatValue = 1.35f;
        so.FindProperty("frontalArmorDamageMultiplier").floatValue = 0.55f; // Helmet & vest absorb 45% frontal dmg!
        so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(ed);
        return ed;
    }

    static void UpdateVanWheelSprite()
    {
        var vanCfg = AssetDatabase.LoadAssetAtPath<VanInteriorConfig>("Assets/Data/Van/VanInteriorConfig.asset");
        if (vanCfg == null) return;
        vanCfg.spikedWheelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Van/van_wheel_spiked.png");
        EditorUtility.SetDirty(vanCfg);
    }

    static void PlacePowerPanel(Transform parent, string name, Vector2 pos, TrapData data, LockedDoor[] doors, List<GameObject> lights)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Furniture/furniture_breaker_box.png") ?? square;
        sr.sortingLayerName = "Props"; sr.sortingOrder = 4; if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
        go.transform.localScale = new Vector3(1.2f / b.x, 1.2f / b.y, 1f);
        var pp = go.AddComponent<PowerPanel>(); pp.data = data; pp.indicatorRenderer = sr;
        pp.electricDoors.AddRange(doors); pp.floorLightObjects.AddRange(lights);
    }

    static LockedDoor PlaceLockedDoor(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 size, bool openOnPowerCut)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name; go.transform.SetParent(parent, false); go.transform.position = pos;
        var d = go.GetComponent<LockedDoor>(); d.doorSize = size; d.openDirectlyOnPowerCut = openOnPowerCut;
        var bc = go.GetComponent<BoxCollider2D>(); if (bc != null) bc.size = size;
        var sc = go.GetComponent<ShadowCaster2D>(); if (sc != null) ConfigureShadowBox(sc, size);
        return d;
    }

    static void BuildVanDoorAndController(RaidSiteData site)
    {
        var door = new GameObject("PS_VanDoor"); door.transform.SetParent(levelRoot, false); door.transform.position = P(F1, 6.5f, 16.2f);
        door.AddComponent<RaidExitZone>().site = site;
        var ctrl = new GameObject("PS_SiteController"); ctrl.transform.SetParent(levelRoot, false);
        ctrl.AddComponent<RaidSiteController>().site = site;
    }

    static void SetupPlayerAndCamera(Vector2 spawn)
    {
        var player = GameObject.Find("Player"); if (player == null) return;
        player.transform.position = spawn; player.transform.rotation = Quaternion.identity;
        foreach (var sr in player.GetComponentsInChildren<SpriteRenderer>(true)) { sr.sortingLayerName = "Characters"; if (lit != null) sr.sharedMaterial = lit; EditorUtility.SetDirty(sr); }
        var cam = GameObject.FindWithTag("MainCamera");
        if (cam != null)
        {
            cam.transform.position = new Vector3(spawn.x, spawn.y, cam.transform.position.z);
            var follow = cam.GetComponent<CameraFollow>();
            var cfg = AssetDatabase.LoadAssetAtPath<CameraSettings>("Assets/Data/Camera/CameraSettings_Raid.asset");
            if (follow != null && cfg != null) { var so = new SerializedObject(follow); so.FindProperty("settings").objectReferenceValue = cfg; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
    }

    static void SetupPathfinding()
    {
        var grid = Object.FindFirstObjectByType<PathfindingGrid>();
        if (grid == null) { var go = new GameObject("PathfindingGrid"); grid = go.AddComponent<PathfindingGrid>(); }
        var so = new SerializedObject(grid);
        so.FindProperty("gridCenter").vector2Value = new Vector2(68f, 38f);
        so.FindProperty("gridSize").vector2Value = new Vector2(140f, 80f);
        so.FindProperty("autoDetectBounds").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static GameObject BuildZoneTrapPrefab(string name, TrapData data, string spPath, Vector2 size)
    {
        string path = PrefabDir + name + ".prefab"; var root = new GameObject(name);
        var vis = new GameObject("Visual"); vis.transform.SetParent(root.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>(); sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spPath) ?? square;
        sr.sortingLayerName = "Floor"; sr.sortingOrder = 3; if (lit != null) sr.sharedMaterial = lit;
        var t = root.AddComponent<Trap>(); t.data = data; t.size = size; t.visual = vis.transform;
        var p = PrefabUtility.SaveAsPrefabAsset(root, path); Object.DestroyImmediate(root); return p;
    }

    static GameObject BuildLockedDoorPrefab(string name, TrapData data, string spPath, Vector2 size)
    {
        string path = PrefabDir + name + ".prefab"; var root = new GameObject(name); root.layer = ObstacleLayer;
        root.AddComponent<BoxCollider2D>().size = size; ConfigureShadowBox(root.AddComponent<ShadowCaster2D>(), size);
        var vis = new GameObject("Visual"); vis.transform.SetParent(root.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>(); sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spPath) ?? square;
        sr.sortingLayerName = "Props"; sr.sortingOrder = 4; if (lit != null) sr.sharedMaterial = lit;
        var d = root.AddComponent<LockedDoor>(); d.data = data; d.doorSize = size; d.visual = vis.transform;
        var p = PrefabUtility.SaveAsPrefabAsset(root, path); Object.DestroyImmediate(root); return p;
    }

    static GameObject BuildSlammingDoorPrefab(TrapData data)
    {
        string path = PrefabDir + "Trap_PS_SlammingDoor.prefab"; var root = new GameObject("Trap_PS_SlammingDoor"); root.layer = ObstacleLayer;
        var bc = root.AddComponent<BoxCollider2D>(); bc.size = new Vector2(2.2f, 1.0f); bc.enabled = false;
        var vis = new GameObject("Visual"); vis.transform.SetParent(root.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>(); sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Doors/door_metal_open_01.png") ?? square;
        sr.sortingLayerName = "Props"; sr.sortingOrder = 3; if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
        vis.transform.localScale = new Vector3(2.2f / b.x, 1.0f / b.y, 1f);
        var sd = root.AddComponent<SlammingDoorTrap>(); sd.data = data; sd.visual = vis.transform;
        var p = PrefabUtility.SaveAsPrefabAsset(root, path); Object.DestroyImmediate(root); return p;
    }

    static Trap PlaceZoneTrap(Transform parent, GameObject prefab, string name, Vector2 pos, float angle, Vector2 size)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name; go.transform.SetParent(parent, false); go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        var t = go.GetComponent<Trap>(); var so = new SerializedObject(t); so.FindProperty("size").vector2Value = size; so.ApplyModifiedPropertiesWithoutUndo(); return t;
    }

    static void PlaceProp(Transform parent, string name, string spPath, Vector2 pos, Vector2 size, float rotDeg, bool solid)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath);
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp != null ? sp : square; sr.sortingLayerName = "Props"; sr.sortingOrder = 2; if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one; go.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1f);
        if (solid) { go.layer = ObstacleLayer; go.AddComponent<BoxCollider2D>().size = b; }
    }

    static void PlaceDecal(Transform parent, string name, string spPath, Vector2 pos, Vector2 size, float rotDeg, string layer = "Floor", int order = 2)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath); if (sp == null) return;
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingLayerName = layer; sr.sortingOrder = order; if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sp.bounds.size; go.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1f);
    }

    static GameObject PlaceLootContainer(Transform parent, string name, Vector2 pos, Vector2 size, LootTable table, string spPath, bool addHalo)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath) ?? square;
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos; go.layer = ObstacleLayer;
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingLayerName = "Items"; sr.sortingOrder = 2; if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sp.bounds.size; go.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1f);
        go.AddComponent<BoxCollider2D>().size = b; go.AddComponent<LootContainer>().table = table;
        if (addHalo && circle != null && visualCfg != null)
        {
            var h = new GameObject("InteractiveHalo"); h.transform.SetParent(go.transform, false);
            var hsr = h.AddComponent<SpriteRenderer>(); hsr.sprite = circle; hsr.color = visualCfg.interactiveHaloColor; hsr.sortingLayerName = "Items"; hsr.sortingOrder = 0; if (lit != null) hsr.sharedMaterial = lit;
            Vector2 cb = circle.bounds.size; h.transform.localScale = new Vector3((b.x * 1.45f) / cb.x, (b.y * 1.45f) / cb.y, 1f);
        }
        return go;
    }

    static void PlaceLootVariants(Transform parent, string name, LootTable table, string spPath, params Vector2[] positions)
    {
        var group = Child(parent, name); var g = group.gameObject.AddComponent<LootVariantGroup>(); g.activeCount = 1;
        for (int i = 0; i < positions.Length; i++) g.variants.Add(PlaceLootContainer(group, name + "_" + (char)('A' + i), positions[i], new Vector2(1.0f, 1.0f), table, spPath, false));
    }

    static void PlacePatrolZombie(Transform zRoot, Transform wpAll, GameObject prefab, string name, ZombieConfig cfg, Vector2[] pts)
    {
        var wpRoot = Child(wpAll, "Route_" + name); var route = new List<Transform>();
        for (int i = 0; i < pts.Length; i++) { var wp = new GameObject("WP_" + i).transform; wp.SetParent(wpRoot, false); wp.position = pts[i]; route.Add(wp); }
        PlaceZombie(zRoot, prefab, name, pts[0], pts.Length > 1 ? (pts[1] - pts[0]).normalized : Vector2.right, route, cfg);
    }

    static void PlaceZombie(Transform parent, GameObject prefab, string name, Vector2 pos, Vector2 facing, List<Transform> route, ZombieConfig cfg)
    {
        if (prefab == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab); go.name = name; go.transform.SetParent(parent, false); go.transform.position = pos;
        var so = new SerializedObject(go.GetComponent<ZombieController>());
        if (cfg != null) so.FindProperty("config").objectReferenceValue = cfg;
        so.FindProperty("startInPatrol").boolValue = route != null && route.Count > 0;
        so.FindProperty("initialFacingDirection").vector2Value = facing;
        var wp = so.FindProperty("waypoints"); wp.arraySize = route != null ? route.Count : 0;
        for (int i = 0; route != null && i < route.Count; i++) wp.GetArrayElementAtIndex(i).objectReferenceValue = route[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        if (cfg != null)
        {
            var zh = go.GetComponent<ZombieHealth>(); if (zh != null) { var hso = new SerializedObject(zh); hso.FindProperty("config").objectReferenceValue = cfg; hso.ApplyModifiedPropertiesWithoutUndo(); }
            if (cfg is EnemyData ed && ed.HasFlashlight)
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
            sr.sortingLayerName = isIcon ? "Effects" : "Characters"; if (!isIcon && lit != null) sr.sharedMaterial = lit;
        }
    }

    static LightFlickerData MakeLightData(string name, LightFlickerPattern pat, Color col, float minI, float maxI, float rad, float humV, float crkV, int prio, float freq = 6f, float glitch = 0.25f, bool shadows = true)
    {
        var d = LoadOrCreate<LightFlickerData>(AtmoDir + "Lights/" + name + ".asset");
        d.pattern = pat; d.lightColor = col; d.minIntensity = minI; d.maxIntensity = maxI; d.outerRadius = rad; d.innerRadius = 0.45f;
        d.shadowsEnabled = shadows; d.shadowIntensity = 0.78f; d.frequency = freq; d.glitchChance = glitch; d.humVolume = humV; d.crackleVolume = crkV;
        d.priority = prio; d.cullDistance = 24f; d.sparkVfxId = "trap_electric_sparks"; EditorUtility.SetDirty(d); return d;
    }

    static GameObject AddLight(Transform parent, string name, Vector2 pos, LightFlickerData data, float phase)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
        var l = go.AddComponent<Light2D>(); l.lightType = Light2D.LightType.Point; l.color = data.lightColor; l.intensity = data.maxIntensity;
        l.pointLightOuterRadius = data.outerRadius; l.pointLightInnerRadius = data.innerRadius; l.shadowsEnabled = data.shadowsEnabled; l.shadowIntensity = data.shadowIntensity;
        var lf = go.AddComponent<LightFlicker>(); lf.data = data; lf.phaseOffset = phase; return go;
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
        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Decals/Debris/decal_debris_papers.png") ?? square;
        sr.color = new Color(1f, 0.95f, 0.80f, 1f); sr.sortingLayerName = "Items"; sr.sortingOrder = 3; if (lit != null) sr.sharedMaterial = lit;
        Vector2 b = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one; go.transform.localScale = new Vector3(0.70f / b.x, 0.55f / b.y, 1f);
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
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos; go.AddComponent<AmbientZone>().data = data;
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
        var o = new GameObject(name + "_Origin"); o.transform.SetParent(go.transform, false); o.transform.position = soundPos;
        var t = go.AddComponent<ScriptedSoundEventTrigger>(); t.data = data; t.soundOrigin = o.transform;
    }

    static void CleanScene(Scene scene)
    {
        var drop = new HashSet<string> { "ExtractionZone", "Walls", "LootContainers", "Environment", "SoundDummies", "Zombies", "Waypoints_Patrol", "Floor", "Global Light 2D" };
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            string n = root.name;
            if (drop.Contains(n) || n.StartsWith("PS_") || n.StartsWith("WH_") || n.StartsWith("AB_") || n.StartsWith("CS_") || n.StartsWith("AS_") || n.StartsWith("SM_") || n.StartsWith("GS_")
                || n.StartsWith("Wall") || n.StartsWith("Box_") || n.StartsWith("Crate") || n.StartsWith("Cabinet") || root.layer == ObstacleLayer)
                Object.DestroyImmediate(root);
        }
    }

    static Tilemap NewTilemap(Transform parent, string name, string sortingLayer, int order)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        var tm = go.AddComponent<Tilemap>(); var tr = go.AddComponent<TilemapRenderer>(); tr.mode = TilemapRenderer.Mode.Chunk; tr.sortingLayerName = sortingLayer; tr.sortingOrder = order;
        if (lit != null) tr.sharedMaterial = lit; return tm;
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
        var t = LoadOrCreate<Tile>(FloorDir + "Tile_PS_" + name + ".asset");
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

    static void AddShadow(Transform parent, Rect r) { var go = new GameObject("Shadow"); go.transform.SetParent(parent, false); go.transform.position = r.center; ConfigureShadowBox(go.AddComponent<ShadowCaster2D>(), r.size); }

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

    static TrapData MakeTrap(string name, System.Action<TrapData> configure) { var t = LoadOrCreate<TrapData>(TrapDir + name + ".asset"); configure(t); EditorUtility.SetDirty(t); return t; }

    static LootTable MakeLootTable(string name, params ItemData[] items)
    {
        var t = LoadOrCreate<LootTable>(LootDir + "Loot_" + name + ".asset");
        t.interactRange = 1.6f; t.searchTime = 1.5f; t.searchNoiseRadius = 3f; t.noiseInterval = 0.75f;
        t.items.Clear(); foreach (var i in items) if (i != null) t.items.Add(i); EditorUtility.SetDirty(t); return t;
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
