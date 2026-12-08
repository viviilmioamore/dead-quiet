using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Builds Assets/Scenes/Highway66Blockpost.unity (~70x40 tiles, 3-4 min finale)
/// with full URP 2D lighting (all sorting layers, player flashlight, van headlights,
/// <=8 active Light2D budget), Objective HUD & waypoint markers, SceneBoundary perimeter
/// + dressed borders, and 100% real sprites (zero placeholder squares/cubes).
/// Menu: DeadQuiet > Build Highway66Blockpost Scene
/// </summary>
public static class Highway66BlockpostBuilder
{
    const string ScenePath = "Assets/Scenes/Highway66Blockpost.unity";
    const string ProtoPath = "Assets/Scenes/Prototype.unity";
    const string DataDir = "Assets/Data/Highway66Blockpost/";
    const string PrefabDir = "Assets/Data/Highway66Blockpost/Prefabs/";
    const string TileDir = "Assets/Data/Highway66Blockpost/Tiles/";
    const string LitMaterialGuid = "8302a079eb1a6da4d8aeb352f26b971d";
    const int ObstacleLayer = 6;

    const int MapW = 70;
    const int MapH = 40;

    static Material litMat;
    static Transform levelRoot;
    static Tilemap floorMap;
    static Tilemap wallMap;

    [MenuItem("DeadQuiet/Build Highway66Blockpost Scene")]
    public static void Build()
    {
        foreach (string d in new[] { DataDir, PrefabDir, TileDir })
            Directory.CreateDirectory(d.TrimEnd('/'));

        if (!File.Exists(ScenePath))
            AssetDatabase.CopyAsset(ProtoPath, ScenePath);

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        CleanScene(scene);

        litMat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(LitMaterialGuid));

        // 1. Update Building_blockpost.asset & Build Settings
        BuildingData building = AssetDatabase.LoadAssetAtPath<BuildingData>("Assets/Data/Map/Buildings/Building_blockpost.asset");
        if (building != null)
        {
            building.raidSceneName = "Highway66Blockpost";
            EditorUtility.SetDirty(building);
        }
        EnsureInBuildSettings(ScenePath);

        // 2. Create ScriptableObjects (all tunable values in SOs)
        BuildingDifficultyData difficulty = CreateDifficultyAsset();
        RaidSiteData siteData = CreateRaidSiteAsset(building, difficulty);
        EnemyData runnerData = CreateRunnerEnemyData();
        EnemyData armoredData = CreateArmoredEnemyData();

        GameObject normalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie.prefab");
        GameObject runnerPrefab = CreateVariantZombiePrefab(normalPrefab, runnerData, PrefabDir + "Zombie_BP_Runner.prefab");
        GameObject armoredPrefab = CreateVariantZombiePrefab(normalPrefab, armoredData, PrefabDir + "Zombie_BP_Armored.prefab");

        ItemData keycard = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Item_HighwayKeycard.asset");
        BlockpostWaveData waveData = CreateWaveDataAsset(normalPrefab, runnerPrefab, armoredPrefab, keycard);
        BlockpostObjectiveData objectiveData = CreateObjectiveDataAsset();
        VisionConfig visionCfg = CreateVisionConfigAsset();
        SceneBoundaryConfig boundaryCfg = CreateBoundaryConfigAsset();
        LightBudgetConfig lightBudgetCfg = CreateLightBudgetConfig();
        DistanceCullingConfig cullingCfg = CreateDistanceCullingConfig();
        TrapData doorAlarmData = CreateDoorAlarmTrapData();

        // 3. Build Tilemaps (70x40 highway + shoulders + grass + perimeter & booth concrete walls)
        BuildTilemaps();

        // 4. Configure Core Managers, SceneBoundary, Player + Flashlight, Camera, PathfindingGrid
        SetupCoreManagers(siteData, lightBudgetCfg, cullingCfg, boundaryCfg);
        ConfigurePlayerAndCamera(visionCfg);

        // 5. Build Environment: Vehicles, Blockpost Barricades, Booths, Watchtower, Sandbags, Dressed Borders
        var refs = BuildBlockpostEnvironment(waveData, doorAlarmData);

        // 6. Place Traps (5 types)
        PlaceTraps(waveData, doorAlarmData);

        // 7. Place Decals, Bodies, Mini-Stories, Soldier Note
        PlaceDressingAndStories();

        // 8. Place Initial ~10 Enemies
        PlaceInitialEnemies(normalPrefab, armoredPrefab);

        // 9. Lighting & Atmosphere (cold night global + van headlights + sodium lamps + fires + booth flicker + beacons + spotlight)
        BuildLightingAndAudio(refs, waveData, visionCfg);

        // 10. Wire BlockpostController
        BuildBlockpostController(waveData, objectiveData, refs);

        // 11. CRITICAL: Ensure EVERY Light2D in the scene targets ALL Sorting Layers (Floor, Walls, Props, Items, Characters, Effects)
        ApplyAllSortingLayersToAllLights();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.Refresh();

        Debug.Log("[Highway66BlockpostBuilder] Built Assets/Scenes/Highway66Blockpost.unity successfully.");
    }

    // ---------------- Light2D Target Sorting Layers Fix ----------------

    public static int ApplyAllSortingLayersToAllLights()
    {
        var allLayers = SortingLayer.layers;
        var lights = Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int updated = 0;
        foreach (var l in lights)
        {
            if (l == null) continue;
            var so = new SerializedObject(l);
            var prop = so.FindProperty("m_ApplyToSortingLayers");
            if (prop != null)
            {
                prop.arraySize = allLayers.Length;
                for (int i = 0; i < allLayers.Length; i++)
                    prop.GetArrayElementAtIndex(i).intValue = allLayers[i].id;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(l);
                updated++;
            }
        }
        return updated;
    }

    // ---------------- Scene Cleanup ----------------

    static void CleanScene(Scene scene)
    {
        var keep = new HashSet<string> { "Main Camera", "Player", "SoundManager", "PathfindingGrid", "Global Light 2D" };
        var toDelete = new List<GameObject>();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (!keep.Contains(root.name))
                toDelete.Add(root);
        }
        foreach (var go in toDelete)
            Object.DestroyImmediate(go);

        levelRoot = new GameObject("Level_Highway66Blockpost").transform;
    }

    // ---------------- ScriptableObject Creators ----------------

    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
        }
        return asset;
    }

    static VisionConfig CreateVisionConfigAsset()
    {
        var vc = LoadOrCreate<VisionConfig>(DataDir + "VisionConfig_Blockpost.asset");
        var so = new SerializedObject(vc);
        so.FindProperty("coneOuterAngle").floatValue = 105f;
        so.FindProperty("coneInnerAngle").floatValue = 70f;
        so.FindProperty("coneRange").floatValue = 14.5f;
        so.FindProperty("flashlightIntensity").floatValue = 1.35f;
        so.FindProperty("flashlightColor").colorValue = new Color(1.0f, 0.96f, 0.88f, 1f);
        so.FindProperty("closeRangeRadius").floatValue = 2.6f;
        so.FindProperty("closeRangeIntensity").floatValue = 0.55f;
        so.FindProperty("closeRangeColor").colorValue = new Color(0.82f, 0.88f, 1.0f, 1f);
        so.FindProperty("ambientIntensity").floatValue = 0.18f;
        so.FindProperty("ambientColor").colorValue = new Color(0.32f, 0.44f, 0.70f, 1f);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(vc);
        return vc;
    }

    static BlockpostObjectiveData CreateObjectiveDataAsset()
    {
        var od = LoadOrCreate<BlockpostObjectiveData>(DataDir + "BlockpostObjectiveData_Highway66.asset");
        od.panelHeader = "Objective";
        od.reachBoothText = "Reach the control booth";
        od.insertKeycardText = "Insert the highway keycard";
        od.startGeneratorText = "Start the generator";
        od.raiseBarrierText = "Raise the barrier";
        od.runToVanText = "Run back to the van!";
        od.missingKeycardNotice = "You need the highway keycard";
        od.findKeycardObjective = "Find the highway keycard in Apartment Block";
        od.introBannerText = "Highway 66 Blockpost: Reach the booth, start the generator, raise the barrier, return to the van.";
        od.introBannerDuration = 4.0f;
        od.hideArrowDistance = 5.0f;
        od.edgeMarginPx = 64f;
        od.barrierDownHint = "The barrier is still down. Start the generator and raise it.";
        od.barrierDownHintCooldown = 10f;
        od.driveAwayPrompt = "[E] Drive away";
        od.finishFadeDuration = 1.5f;
        od.headlightShutoffDistance = 18f;
        EditorUtility.SetDirty(od);
        return od;
    }

    static CreditsData CreateCreditsDataAsset()
    {
        var cd = LoadOrCreate<CreditsData>(DataDir + "CreditsData_DeadQuiet.asset");
        cd.gameTitle = "DEAD QUIET";
        cd.thanksLine = "Thanks for playing!";
        cd.cutsceneNotice = "Cutscene coming soon.";
        cd.statsHeader = "Run Summary";
        cd.creditsHeader = "Credits";
        cd.mainMenuButtonLabel = "Main Menu";
        cd.quitButtonLabel = "Quit";
        if (cd.entries == null || cd.entries.Count == 0)
        {
            cd.entries = new List<CreditsData.CreditEntry>
            {
                new CreditsData.CreditEntry { role = "Design & Development", personName = "Arina ViviDev" },
                new CreditsData.CreditEntry { role = "Art", personName = "Arina ViviDev" },
                new CreditsData.CreditEntry { role = "Music & SFX", personName = "[Placeholder]" },
            };
        }
        EditorUtility.SetDirty(cd);
        return cd;
    }

    static SceneBoundaryConfig CreateBoundaryConfigAsset()
    {
        var bc = LoadOrCreate<SceneBoundaryConfig>(DataDir + "SceneBoundaryConfig_Blockpost.asset");
        bc.perimeterInset = 1.15f;
        bc.safePositionRecordInterval = 1.0f;
        bc.outOfBoundsTolerance = 0.25f;
        bc.boundaryLayer = ObstacleLayer;
        EditorUtility.SetDirty(bc);
        return bc;
    }

    static BuildingDifficultyData CreateDifficultyAsset()
    {
        var d = LoadOrCreate<BuildingDifficultyData>(DataDir + "BuildingDifficultyData_Blockpost.asset");
        d.buildingId = "blockpost";
        d.displayName = "Highway 66 Blockpost";
        d.areaTiles = new Vector2Int(MapW, MapH);
        d.targetEnemyCount = 10;
        d.trapTypesCount = 5;
        d.lockedDoorsCount = 0;
        d.alarmsCount = 1;
        d.routesToGoal = 3;
        d.enemyHealthMultiplier = 1.35f;
        d.enemyVisionRangeMultiplier = 1.25f;
        d.enemyHearingMultiplier = 1.25f;
        d.enemySpeedMultiplier = 1.10f;
        d.enemyDamageMultiplier = 1.25f;
        EditorUtility.SetDirty(d);
        return d;
    }

    static RaidSiteData CreateRaidSiteAsset(BuildingData building, BuildingDifficultyData diff)
    {
        var site = LoadOrCreate<RaidSiteData>(DataDir + "RaidSite_Highway66Blockpost.asset");
        site.building = building;
        site.difficulty = diff;
        EditorUtility.SetDirty(site);
        return site;
    }

    static EnemyData CreateRunnerEnemyData()
    {
        var ed = LoadOrCreate<EnemyData>(DataDir + "EnemyData_BP_Runner.asset");
        var so = new SerializedObject(ed);
        so.FindProperty("moveSpeedPatrol").floatValue = 2.4f;
        so.FindProperty("moveSpeedChase").floatValue = 5.4f;
        so.FindProperty("visionConeAngle").floatValue = 100f;
        so.FindProperty("visionRange").floatValue = 9.5f;
        so.FindProperty("loudSoundThreshold").floatValue = 10f;
        so.FindProperty("screamRadius").floatValue = 6f;
        so.FindProperty("maxHealth").floatValue = 75f;
        so.FindProperty("attackDamage").floatValue = 18f;
        so.FindProperty("attackRange").floatValue = 0.85f;
        so.FindProperty("attackCooldown").floatValue = 0.85f;
        so.FindProperty("visualScale").floatValue = 0.94f;
        so.FindProperty("tintColor").colorValue = new Color(0.95f, 0.72f, 0.65f, 1f);
        so.FindProperty("startsPerchedOnScaffolding").boolValue = false;
        so.FindProperty("hasFlashlight").boolValue = false;
        so.FindProperty("frontalArmorDamageMultiplier").floatValue = 1f;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ed);
        return ed;
    }

    static EnemyData CreateArmoredEnemyData()
    {
        var ed = LoadOrCreate<EnemyData>(DataDir + "EnemyData_BP_Armored.asset");
        var so = new SerializedObject(ed);
        so.FindProperty("moveSpeedPatrol").floatValue = 1.55f;
        so.FindProperty("moveSpeedChase").floatValue = 3.5f;
        so.FindProperty("visionConeAngle").floatValue = 85f;
        so.FindProperty("visionRange").floatValue = 10.5f;
        so.FindProperty("loudSoundThreshold").floatValue = 11f;
        so.FindProperty("screamRadius").floatValue = 7f;
        so.FindProperty("maxHealth").floatValue = 190f;
        so.FindProperty("attackDamage").floatValue = 28f;
        so.FindProperty("attackRange").floatValue = 0.95f;
        so.FindProperty("attackCooldown").floatValue = 1.1f;
        so.FindProperty("footstepNoiseRadius").floatValue = 4f;
        so.FindProperty("visualScale").floatValue = 1.18f;
        so.FindProperty("tintColor").colorValue = new Color(0.68f, 0.76f, 0.88f, 1f);
        so.FindProperty("startsPerchedOnScaffolding").boolValue = false;
        so.FindProperty("hasFlashlight").boolValue = true;
        so.FindProperty("flashlightRange").floatValue = 11f;
        so.FindProperty("flashlightAngle").floatValue = 44f;
        so.FindProperty("flashlightIntensity").floatValue = 1.2f;
        so.FindProperty("frontalArmorDamageMultiplier").floatValue = 0.55f;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ed);
        return ed;
    }

    static GameObject CreateVariantZombiePrefab(GameObject basePrefab, EnemyData data, string targetPath)
    {
        if (basePrefab == null) return null;
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
        var zc = inst.GetComponent<ZombieController>();
        if (zc != null)
        {
            var so = new SerializedObject(zc);
            so.FindProperty("config").objectReferenceValue = data;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        var zh = inst.GetComponent<ZombieHealth>();
        if (zh != null)
        {
            var so = new SerializedObject(zh);
            so.FindProperty("config").objectReferenceValue = data;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(inst, targetPath);
        Object.DestroyImmediate(inst);
        return saved;
    }

    static BlockpostWaveData CreateWaveDataAsset(GameObject normal, GameObject runner, GameObject armored, ItemData keycard)
    {
        var w = LoadOrCreate<BlockpostWaveData>(DataDir + "BlockpostWaveData_Highway66.asset");
        w.normalPrefab = normal;
        w.runnerPrefab = runner;
        w.armoredPrefab = armored;
        w.requiredKeycard = keycard;
        w.generatorNoiseRadius = 42f;
        w.sirenPulseRadius = 55f;
        w.sirenPulseInterval = 5.5f;
        w.generatorHoldDuration = 2.0f;
        w.spikeStripDamage = 38f;
        w.spikeStripHitCooldown = 0.85f;
        w.spikeStripSlowMultiplier = 0.42f;
        w.spikeStripNoiseRadius = 5f;
        w.spotlightSweepSpeed = 48f;
        w.spotlightSweepHalfAngle = 55f;
        w.beaconRotationSpeed = 160f;
        w.finishCameraPanDuration = 1.6f;
        w.finishFadeDuration = 1.4f;
        w.maxSimultaneousWaveZombies = 16;
        w.waves = new List<BlockpostWaveData.WaveEntry>
        {
            new BlockpostWaveData.WaveEntry { delaySeconds = 1.5f, normalCount = 4, runnerCount = 2, armoredCount = 0, spawnInterval = 0.75f },
            new BlockpostWaveData.WaveEntry { delaySeconds = 13f,  normalCount = 4, runnerCount = 3, armoredCount = 0, spawnInterval = 0.65f },
            new BlockpostWaveData.WaveEntry { delaySeconds = 15f,  normalCount = 4, runnerCount = 3, armoredCount = 1, spawnInterval = 0.60f },
        };
        EditorUtility.SetDirty(w);
        return w;
    }

    static LightBudgetConfig CreateLightBudgetConfig()
    {
        var cfg = LoadOrCreate<LightBudgetConfig>(DataDir + "LightBudgetConfig_Blockpost.asset");
        // 3 budgeted environmental lights + up to 3 siren lights + 2 flashlights <= 8 active Light 2D in frame
        cfg.maxActiveLights = 3;
        cfg.defaultCullDistance = 26f;
        cfg.viewportPadding = 0.35f;
        cfg.updateInterval = 0.12f;
        EditorUtility.SetDirty(cfg);
        return cfg;
    }

    static DistanceCullingConfig CreateDistanceCullingConfig()
    {
        var cfg = LoadOrCreate<DistanceCullingConfig>(DataDir + "DistanceCullingConfig_Blockpost.asset");
        cfg.aiActiveRadius = 40f;
        cfg.particleActiveRadius = 28f;
        cfg.checkInterval = 0.25f;
        EditorUtility.SetDirty(cfg);
        return cfg;
    }

    static TrapData CreateDoorAlarmTrapData()
    {
        var td = LoadOrCreate<TrapData>(DataDir + "TrapData_BP_DoorAlarm.asset");
        td.displayName = "Booth Door Alarm";
        td.noiseRadius = 35f;
        td.damage = 0f;
        td.firedMessage = "Control booth alarm triggered! (35m)";
        td.emitAtPlayer = false;
        td.crouchSafe = false;
        td.triggerOnce = true;
        td.canBeDisarmed = true;
        td.disarmItem = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/Item_WireCutters.asset");
        td.consumeDisarmItem = false;
        td.disarmHoldTime = 1.8f;
        td.disarmRange = 1.8f;
        td.idleColor = new Color(0.95f, 0.22f, 0.18f, 0.85f);
        td.firedColor = new Color(1f, 0.1f, 0.1f, 0.95f);
        td.disarmedColor = new Color(0.3f, 0.7f, 0.35f, 0.5f);
        EditorUtility.SetDirty(td);
        return td;
    }

    // ---------------- Tilemaps (70x40) ----------------

    static Tile MakeSpriteTile(string name, Sprite sprite, Color tint, Tile.ColliderType colType = Tile.ColliderType.None)
    {
        string path = TileDir + name + ".asset";
        Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (tile == null)
        {
            tile = ScriptableObject.CreateInstance<Tile>();
            AssetDatabase.CreateAsset(tile, path);
        }
        tile.sprite = sprite;
        tile.color = tint;
        tile.colliderType = colType;
        EditorUtility.SetDirty(tile);
        return tile;
    }

    static void BuildTilemaps()
    {
        var gridGo = new GameObject("Grid");
        gridGo.transform.SetParent(levelRoot, false);
        gridGo.AddComponent<Grid>();

        var floorGo = new GameObject("Floor");
        floorGo.transform.SetParent(gridGo.transform, false);
        floorMap = floorGo.AddComponent<Tilemap>();
        var floorRen = floorGo.AddComponent<TilemapRenderer>();
        floorRen.sortingLayerName = "Floor";
        floorRen.sortingOrder = 0;
        if (litMat != null) floorRen.sharedMaterial = litMat;

        var wallGo = new GameObject("Walls");
        wallGo.transform.SetParent(gridGo.transform, false);
        wallGo.layer = ObstacleLayer;
        wallMap = wallGo.AddComponent<Tilemap>();
        var wallRen = wallGo.AddComponent<TilemapRenderer>();
        wallRen.sortingLayerName = "Walls";
        wallRen.sortingOrder = 2;
        if (litMat != null) wallRen.sharedMaterial = litMat;
        var wallCol = wallGo.AddComponent<TilemapCollider2D>();
        wallCol.compositeOperation = Collider2D.CompositeOperation.Merge;
        var wallRb = wallGo.AddComponent<Rigidbody2D>();
        wallRb.bodyType = RigidbodyType2D.Static;
        wallGo.AddComponent<CompositeCollider2D>();

        // Real Exterior tiles & wall sprites (zero white squares!)
        TileBase grassTile = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Art/Exterior/Tiles/ExtTile_DeadGrass.asset");
        TileBase patchyGrass = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Art/Exterior/Tiles/ExtTile_PatchyGrass.asset");
        TileBase gravelTile = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Art/Exterior/Tiles/ExtTile_Gravel.asset");
        TileBase sidewalkTile = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Art/Exterior/Tiles/ExtTile_Sidewalk.asset");
        TileBase sidewalkCracked = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Art/Exterior/Tiles/ExtTile_SidewalkCracked.asset");

        Sprite asphaltSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Floors/floor_asphalt_cracked.png");
        Sprite dashedSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Floors/floor_road_asphalt_dashed.png");
        Sprite curbSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Floors/floor_sidewalk_curb.png");
        Sprite concreteWallSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Walls/wall_concrete_plaster.png");
        Sprite fenceWallSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Walls/wall_barricade_barbed_wire_01.png");

        Tile asphaltDark = MakeSpriteTile("Tile_BP_Asphalt", asphaltSpr, new Color(0.68f, 0.72f, 0.78f, 1f));
        Tile asphaltCracked = MakeSpriteTile("Tile_BP_AsphaltCracked", asphaltSpr, new Color(0.58f, 0.62f, 0.68f, 1f));
        Tile asphaltDashed = MakeSpriteTile("Tile_BP_AsphaltDashed", dashedSpr, new Color(0.84f, 0.86f, 0.90f, 1f));
        Tile dividerCurb = MakeSpriteTile("Tile_BP_Divider", curbSpr, new Color(0.74f, 0.76f, 0.80f, 1f));
        Tile boothWallTile = MakeSpriteTile("Tile_BP_Wall", concreteWallSpr, new Color(0.75f, 0.78f, 0.82f, 1f), Tile.ColliderType.Grid);
        Tile fenceTile = MakeSpriteTile("Tile_BP_Fence", fenceWallSpr != null ? fenceWallSpr : concreteWallSpr, Color.white, Tile.ColliderType.Grid);

        var rng = new System.Random(6601);
        for (int x = 0; x < MapW; x++)
        {
            for (int y = 0; y < MapH; y++)
            {
                TileBase t;
                if (y <= 4 || y >= 35)
                {
                    t = (rng.NextDouble() < 0.35 && patchyGrass != null) ? patchyGrass : (grassTile != null ? grassTile : asphaltDark);
                }
                else if (y == 5 || y == 34)
                {
                    t = gravelTile != null ? gravelTile : asphaltDark;
                }
                else if (y >= 6 && y <= 8 || y >= 31 && y <= 33)
                {
                    t = (rng.NextDouble() < 0.3 && sidewalkCracked != null) ? sidewalkCracked : (sidewalkTile != null ? sidewalkTile : gravelTile);
                }
                else if (y == 19 || y == 20)
                {
                    t = dividerCurb;
                }
                else if (y == 12 || y == 15 || y == 24 || y == 27)
                {
                    t = (x % 3 != 0) ? asphaltDashed : asphaltDark;
                }
                else
                {
                    t = rng.NextDouble() < 0.25 ? asphaltCracked : asphaltDark;
                }

                floorMap.SetTile(new Vector3Int(x, y, 0), t);
            }
        }

        // Solid perimeter border using real barbed-wire fence tiles (y=0, y=MapH-1, x=0, x=MapW-1)
        for (int x = 0; x < MapW; x++)
        {
            wallMap.SetTile(new Vector3Int(x, 0, 0), fenceTile);
            wallMap.SetTile(new Vector3Int(x, MapH - 1, 0), fenceTile);
        }
        for (int y = 0; y < MapH; y++)
        {
            wallMap.SetTile(new Vector3Int(0, y, 0), fenceTile);
            wallMap.SetTile(new Vector3Int(MapW - 1, y, 0), fenceTile);
        }

        // Control Booth (South) concrete walls: x=36..42, y=7..12 with West door (x=36, y=9) and North door (x=39, y=12)
        for (int x = 36; x <= 42; x++)
        {
            wallMap.SetTile(new Vector3Int(x, 7, 0), boothWallTile);
            if (x != 39) wallMap.SetTile(new Vector3Int(x, 12, 0), boothWallTile);
        }
        for (int y = 7; y <= 12; y++)
        {
            if (y != 9) wallMap.SetTile(new Vector3Int(36, y, 0), boothWallTile);
            wallMap.SetTile(new Vector3Int(42, y, 0), boothWallTile);
        }

        floorMap.CompressBounds();
        wallMap.CompressBounds();
    }

    // ---------------- Core Managers & Player/Camera ----------------

    static void SetupCoreManagers(RaidSiteData siteData, LightBudgetConfig lightCfg, DistanceCullingConfig cullCfg, SceneBoundaryConfig boundaryCfg)
    {
        var siteGo = new GameObject("RaidSiteController");
        siteGo.transform.SetParent(levelRoot, false);
        siteGo.AddComponent<RaidSiteController>().site = siteData;

        var lbGo = new GameObject("LightBudgetManager");
        lbGo.transform.SetParent(levelRoot, false);
        lbGo.AddComponent<LightBudgetManager>().config = lightCfg;

        var dcGo = new GameObject("DistanceCullingManager");
        dcGo.transform.SetParent(levelRoot, false);
        dcGo.AddComponent<DistanceCullingManager>().config = cullCfg;

        // Automatic Perimeter Boundary (EdgeCollider2D on Walls layer + safe position fallback)
        var sbGo = new GameObject("SceneBoundary");
        sbGo.transform.SetParent(levelRoot, false);
        var sb = sbGo.AddComponent<SceneBoundary>();
        sb.config = boundaryCfg;
        sb.tilemaps = new[] { floorMap, wallMap };
        sb.BuildBoundary();

        var boundsGo = new GameObject("CameraBounds");
        boundsGo.transform.SetParent(levelRoot, false);
        var cb = boundsGo.AddComponent<CameraBounds>();
        var cbSo = new SerializedObject(cb);
        var tmProp = cbSo.FindProperty("tilemaps");
        if (tmProp != null)
        {
            tmProp.arraySize = 2;
            tmProp.GetArrayElementAtIndex(0).objectReferenceValue = floorMap;
            tmProp.GetArrayElementAtIndex(1).objectReferenceValue = wallMap;
            cbSo.ApplyModifiedPropertiesWithoutUndo();
        }

        var pfGo = GameObject.Find("PathfindingGrid");
        if (pfGo != null)
        {
            pfGo.transform.position = new Vector3(MapW * 0.5f, MapH * 0.5f, 0f);
            var pf = pfGo.GetComponent<PathfindingGrid>();
            if (pf != null)
            {
                var pfSo = new SerializedObject(pf);
                var sizeProp = pfSo.FindProperty("gridWorldSize");
                if (sizeProp != null) sizeProp.vector2Value = new Vector2(MapW, MapH);
                var originProp = pfSo.FindProperty("gridOrigin");
                if (originProp != null) originProp.vector2Value = Vector2.zero;
                pfSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    static void ConfigurePlayerAndCamera(VisionConfig visionCfg)
    {
        var player = GameObject.Find("Player");
        if (player != null)
        {
            player.transform.position = new Vector3(9.5f, 10.5f, 0f);
            var pv = player.GetComponent<PlayerVision>();
            var globalLightGo = GameObject.Find("Global Light 2D");
            if (pv != null)
            {
                var so = new SerializedObject(pv);
                if (visionCfg != null) so.FindProperty("visionConfig").objectReferenceValue = visionCfg;
                if (globalLightGo != null)
                {
                    var gl = globalLightGo.GetComponent<Light2D>();
                    if (gl != null) so.FindProperty("globalLight").objectReferenceValue = gl;
                }
                so.FindProperty("flashlightOn").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                pv.ApplyConfig();
            }
        }

        var camGo = GameObject.Find("Main Camera");
        if (camGo != null)
        {
            camGo.transform.position = new Vector3(12f, 14f, -10f);
            var cf = camGo.GetComponent<CameraFollow>();
            if (cf != null)
            {
                var raidCam = AssetDatabase.LoadAssetAtPath<CameraSettings>("Assets/Configs/CameraSettings_Raid.asset");
                var so = new SerializedObject(cf);
                if (raidCam != null) so.FindProperty("settings").objectReferenceValue = raidCam;
                if (player != null) so.FindProperty("target").objectReferenceValue = player.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    // ---------------- Blockpost Props & Visually Dressed Borders ----------------

    class BlockpostRefs
    {
        public Transform checkpointPoint;
        public Transform boomGatePivot;
        public Collider2D boomGateCollider;
        public Transform vanCameraTarget;
        public Transform vanDoorTarget;
        public Transform controlBoothTarget;
        public Transform keycardReaderTarget;
        public Transform generatorPoint;
        public Transform boomGateLeverTarget;
        public List<Transform> westSpawns = new List<Transform>();
        public List<Transform> eastSpawns = new List<Transform>();
        public List<RotatingSpotlight2D> sirenLights = new List<RotatingSpotlight2D>();
        public List<Light2D> vanHeadlights = new List<Light2D>();
    }

    static GameObject PlacePrefab(string assetPath, Vector3 pos, float rotZ, Transform parent, string overrideName = null)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null)
        {
            Debug.LogWarning("[Highway66BlockpostBuilder] Missing prefab: " + assetPath);
            return null;
        }
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        inst.transform.position = pos;
        inst.transform.rotation = Quaternion.Euler(0f, 0f, rotZ);
        if (!string.IsNullOrEmpty(overrideName)) inst.name = overrideName;
        return inst;
    }

    static GameObject PlaceSpriteObj(string spritePath, Vector3 pos, float rotZ, Vector2 scale, Transform parent, string name, bool solidCollider, string sortingLayer = "Props", int sortingOrder = 4)
    {
        Sprite spr = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (spr == null)
        {
            Debug.LogWarning("[Highway66BlockpostBuilder] Missing sprite: " + spritePath);
            return new GameObject(name);
        }
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, 0f, rotZ);
        go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = spr;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = sortingOrder;
        if (litMat != null) sr.sharedMaterial = litMat;

        if (solidCollider)
        {
            go.layer = ObstacleLayer;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = spr.bounds.size * 0.82f;
        }
        return go;
    }

    static GameObject PlaceRoadblockSprite(string spriteFile, Vector3 pos, float rotZ, Vector2 scale, Transform parent, string name, bool solidCollider, string sortingLayer = "Walls", int sortingOrder = 4)
    {
        return PlaceSpriteObj("Assets/Art/Exterior/Barricades/" + spriteFile, pos, rotZ, scale, parent, name, solidCollider, sortingLayer, sortingOrder);
    }

    static BlockpostRefs BuildBlockpostEnvironment(BlockpostWaveData waveData, TrapData doorAlarmData)
    {
        var refs = new BlockpostRefs();
        var envRoot = new GameObject("Environment").transform;
        envRoot.SetParent(levelRoot, false);

        // --- Start Van on West Shoulder (x=5.5, y=10.5) ---
        var van = PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_van_white.prefab", new Vector3(5.5f, 10.5f, 0f), 0f, envRoot, "PlayerVan");
        refs.vanCameraTarget = van != null ? van.transform : envRoot;

        // Finish trigger at van rear door (with BoxCollider2D isTrigger=true!)
        var finishGo = new GameObject("VanFinishZone");
        finishGo.transform.SetParent(envRoot, false);
        finishGo.transform.position = new Vector3(8.8f, 10.5f, 0f);
        var finishCol = finishGo.AddComponent<BoxCollider2D>();
        finishCol.isTrigger = true;
        finishCol.size = new Vector2(3.6f, 3.6f);
        var finishInter = finishGo.AddComponent<BlockpostInteractable>();
        finishInter.kind = BlockpostInteractable.Kind.VanFinishZone;
        finishInter.interactRange = 2.8f;
        refs.vanDoorTarget = finishGo.transform;

        // --- Abandoned & Burning Vehicles along West & East Highway (forming cover for 3 routes) ---
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_sedan_rusty.prefab", new Vector3(16.5f, 14.0f, 0f), 12f, envRoot, "Car_West_1");
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_pickup_brown.prefab", new Vector3(22.5f, 9.5f, 0f), -8f, envRoot, "Car_West_SouthCover");
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_police_car.prefab", new Vector3(26.0f, 22.5f, 0f), 18f, envRoot, "Car_West_Police");
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_sedan_burned.prefab", new Vector3(28.5f, 16.5f, 0f), -22f, envRoot, "Car_West_Burned");
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_motorcycle.prefab", new Vector3(19.0f, 29.0f, 0f), 35f, envRoot, "Moto_West_North");
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_ambulance.prefab", new Vector3(23.0f, 27.5f, 0f), 5f, envRoot, "Ambulance_West_North");

        // East highway cars (x=45..62)
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_bus_city.prefab", new Vector3(50.5f, 22.5f, 0f), -6f, envRoot, "Bus_East");
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_sedan_burned.prefab", new Vector3(47.5f, 11.5f, 0f), 15f, envRoot, "Car_East_Burned");
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_police_car.prefab", new Vector3(55.5f, 16.5f, 0f), -14f, envRoot, "Police_East");
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_pickup_brown.prefab", new Vector3(59.0f, 28.0f, 0f), 8f, envRoot, "Pickup_East");

        // --- Visually Dressed Outer Edges (guardrails, barbed-wire fences, trees, rocks, far-end car pileups) ---
        BuildNaturalBorders(envRoot);

        // --- Central Blockpost Concrete Barriers (x=34) with 3 clear navigable routes ---
        float[] barrierYs = { 10.5f, 13.0f, 16.5f, 22.5f, 25.5f, 28.5f };
        for (int i = 0; i < barrierYs.Length; i++)
        {
            PlaceRoadblockSprite("prop_roadblock_concrete_barrier.png", new Vector3(34.0f, barrierYs[i], 0f), 90f, Vector2.one, envRoot, $"ConcreteBarrier_{i + 1}", true);
        }

        // East side concrete flank barriers
        PlaceRoadblockSprite("prop_roadblock_concrete_barrier.png", new Vector3(44.0f, 17.5f, 0f), 90f, Vector2.one, envRoot, "ConcreteBarrier_East1", true);
        PlaceRoadblockSprite("prop_roadblock_concrete_barrier.png", new Vector3(44.0f, 21.5f, 0f), 90f, Vector2.one, envRoot, "ConcreteBarrier_East2", true);

        // Traffic cones & barrels
        PlaceRoadblockSprite("prop_roadblock_traffic_cones.png", new Vector3(31.5f, 14.5f, 0f), 0f, Vector2.one, envRoot, "Cones_West1", false, "Floor", 3);
        PlaceRoadblockSprite("prop_roadblock_traffic_cones.png", new Vector3(31.5f, 25.0f, 0f), 0f, Vector2.one, envRoot, "Cones_West2", false, "Floor", 3);
        PlaceRoadblockSprite("prop_roadblock_traffic_cones.png", new Vector3(45.5f, 14.5f, 0f), 0f, Vector2.one, envRoot, "Cones_East1", false, "Floor", 3);
        PlaceSpriteObj("Assets/Sprites/Containers/container_barrel_metal_blue.png", new Vector3(35.3f, 8.2f, 0f), 0f, new Vector2(0.85f, 0.85f), envRoot, "Barrel_BoothSouth", true);
        PlaceSpriteObj("Assets/Sprites/Containers/container_ammo_box_military.png", new Vector3(37.4f, 17.2f, 0f), 10f, new Vector2(0.85f, 0.85f), envRoot, "AmmoBox_FiringPos", false, "Props", 4);

        // --- Two Sandbag Firing Positions ---
        PlaceRoadblockSprite("prop_roadblock_sandbags.png", new Vector3(36.5f, 17.8f, 0f), 90f, Vector2.one, envRoot, "FiringPos_South_Sandbags", true);
        PlaceRoadblockSprite("prop_roadblock_sandbags.png", new Vector3(36.5f, 29.8f, 0f), 90f, Vector2.one, envRoot, "FiringPos_North_Sandbags", true);
        PlaceRoadblockSprite("prop_roadblock_sandbags.png", new Vector3(31.0f, 6.2f, 0f), 0f, Vector2.one, envRoot, "Sandbags_SouthShoulder", true);

        // --- Guard Booths ---
        PlaceRoadblockSprite("prop_roadblock_guard_booth.png", new Vector3(39.0f, 9.5f, 0f), 0f, new Vector2(1.4f, 1.4f), envRoot, "ControlBooth_Visual", false, "Floor", 2);
        PlaceRoadblockSprite("prop_roadblock_guard_booth.png", new Vector3(39.0f, 29.0f, 0f), 0f, new Vector2(1.3f, 1.3f), envRoot, "NorthGuardBooth", true, "Walls", 3);

        // --- Watchtower (North, x=38, y=36.0) ---
        PlaceRoadblockSprite("prop_roadblock_watchtower.png", new Vector3(38.0f, 36.0f, 0f), 0f, new Vector2(1.35f, 1.35f), envRoot, "Watchtower", true, "Walls", 5);
        PlaceRoadblockSprite("prop_roadblock_floodlight.png", new Vector3(38.0f, 34.6f, 0f), 180f, Vector2.one, envRoot, "Watchtower_FloodlightProp", false, "Walls", 6);

        // --- Boom Gate ---
        var gatePivot = new GameObject("BoomGate_Pivot");
        gatePivot.transform.SetParent(envRoot, false);
        gatePivot.transform.position = new Vector3(38.0f, 13.0f, 0f);
        var gateBar = PlaceRoadblockSprite("prop_roadblock_boom_gate.png", new Vector3(38.0f, 15.0f, 0f), 90f, new Vector2(1.35f, 1.15f), gatePivot.transform, "BoomGate_Bar", true, "Walls", 5);
        refs.boomGatePivot = gatePivot.transform;
        refs.boomGateCollider = gateBar.GetComponent<Collider2D>();

        // --- Control Booth Interactables (100% Real Sprites!) ---
        var boothZone = new GameObject("ControlBoothZone");
        boothZone.transform.SetParent(envRoot, false);
        boothZone.transform.position = new Vector3(39.0f, 9.5f, 0f);
        var bzInter = boothZone.AddComponent<BlockpostInteractable>();
        bzInter.kind = BlockpostInteractable.Kind.ControlBoothZone;
        bzInter.interactRange = 3.8f;
        refs.controlBoothTarget = boothZone.transform;

        var keyReader = PlaceSpriteObj("Assets/Sprites/Doors/door_keypad_lock.png", new Vector3(37.6f, 10.6f, 0f), 0f, new Vector2(0.75f, 0.75f), envRoot, "KeycardReader", false, "Props", 6);
        var krInter = keyReader.AddComponent<BlockpostInteractable>();
        krInter.kind = BlockpostInteractable.Kind.KeycardReader;
        krInter.interactRange = 2.1f;
        refs.keycardReaderTarget = keyReader.transform;

        var genGo = PlaceSpriteObj("Assets/Sprites/Furniture/furniture_generator_industrial.png", new Vector3(40.8f, 9.5f, 0f), 0f, new Vector2(0.95f, 0.95f), envRoot, "BackupGenerator", true, "Props", 5);
        var genInter = genGo.AddComponent<BlockpostInteractable>();
        genInter.kind = BlockpostInteractable.Kind.Generator;
        genInter.interactRange = 2.2f;
        refs.generatorPoint = genGo.transform;

        var leverGo = PlaceSpriteObj("Assets/Sprites/Furniture/furniture_breaker_box.png", new Vector3(39.2f, 11.3f, 0f), 0f, new Vector2(0.75f, 0.75f), envRoot, "BoomGateLever", false, "Props", 6);
        var levInter = leverGo.AddComponent<BlockpostInteractable>();
        levInter.kind = BlockpostInteractable.Kind.BoomGateLever;
        levInter.interactRange = 2.1f;
        refs.boomGateLeverTarget = leverGo.transform;

        var cpGo = new GameObject("CheckpointRespawn");
        cpGo.transform.SetParent(envRoot, false);
        cpGo.transform.position = new Vector3(39.0f, 9.5f, 0f);
        refs.checkpointPoint = cpGo.transform;

        // --- Street Lamps, Tent, Campfires ---
        float[] lampXs = { 10f, 24f, 38f, 52f, 62f };
        for (int i = 0; i < lampXs.Length; i++)
        {
            PlacePrefab("Assets/Prefabs/Exterior/StreetFurniture/ext_street_lamp.prefab", new Vector3(lampXs[i], 33.8f, 0f), 0f, envRoot, $"StreetLamp_N_{i}");
            if (i % 2 == 0)
                PlacePrefab("Assets/Prefabs/Exterior/StreetFurniture/ext_street_lamp_broken.prefab", new Vector3(lampXs[i], 5.6f, 0f), 180f, envRoot, $"StreetLamp_S_{i}");
        }

        PlacePrefab("Assets/Prefabs/Exterior/Debris/ext_camp_tent.prefab", new Vector3(47.0f, 35.8f, 0f), 0f, envRoot, "SoldierTent");
        PlacePrefab("Assets/Prefabs/Exterior/Debris/ext_campfire.prefab", new Vector3(49.5f, 34.5f, 0f), 0f, envRoot, "Campfire_North");
        PlacePrefab("Assets/Prefabs/Exterior/Debris/ext_campfire.prefab", new Vector3(24.5f, 4.5f, 0f), 0f, envRoot, "Campfire_South");

        // --- Wave Spawn Points (strictly inside SceneBoundary!) ---
        Vector3[] westPts = { new Vector3(4.5f, 16.0f, 0f), new Vector3(4.5f, 25.0f, 0f) };
        Vector3[] eastPts = { new Vector3(64.5f, 13.5f, 0f), new Vector3(64.5f, 25.5f, 0f) };
        for (int i = 0; i < westPts.Length; i++)
        {
            var sp = new GameObject($"WaveSpawn_West_{i + 1}");
            sp.transform.SetParent(envRoot, false);
            sp.transform.position = westPts[i];
            refs.westSpawns.Add(sp.transform);
        }
        for (int i = 0; i < eastPts.Length; i++)
        {
            var sp = new GameObject($"WaveSpawn_East_{i + 1}");
            sp.transform.SetParent(envRoot, false);
            sp.transform.position = eastPts[i];
            refs.eastSpawns.Add(sp.transform);
        }

        return refs;
    }

    static void BuildNaturalBorders(Transform parent)
    {
        var borderRoot = new GameObject("NaturalBorders").transform;
        borderRoot.SetParent(parent, false);

        string[] trees =
        {
            "Assets/Prefabs/Exterior/Vegetation/ext_tree_pine.prefab",
            "Assets/Prefabs/Exterior/Vegetation/ext_tree_deciduous.prefab",
            "Assets/Prefabs/Exterior/Vegetation/ext_tree_dead.prefab"
        };
        string[] bushes =
        {
            "Assets/Prefabs/Exterior/Vegetation/ext_bush_dead.prefab",
            "Assets/Prefabs/Exterior/Vegetation/ext_bush_green.prefab"
        };

        var rng = new System.Random(6699);
        // South & North tree/rock/guardrail lines
        for (int x = 3; x <= 66; x += 4)
        {
            // South outer edge (y=1.8..3.4)
            PlacePrefab(trees[rng.Next(trees.Length)], new Vector3(x + (float)(rng.NextDouble() * 1.4 - 0.7), 2.3f, 0f), 0f, borderRoot, $"BorderTree_S_{x}");
            if (x % 8 == 3)
                PlacePrefab("Assets/Prefabs/Exterior/Debris/ext_boulder_large.prefab", new Vector3(x + 1.5f, 3.2f, 0f), 0f, borderRoot, $"BorderRock_S_{x}");
            else
                PlacePrefab(bushes[rng.Next(bushes.Length)], new Vector3(x + 1.8f, 3.6f, 0f), 0f, borderRoot, $"BorderBush_S_{x}");

            // North outer edge (y=36.5..38.0), skipping watchtower (x=36..41) and tent (x=45..50)
            if ((x < 35 || x > 42) && (x < 45 || x > 51))
            {
                PlacePrefab(trees[rng.Next(trees.Length)], new Vector3(x + (float)(rng.NextDouble() * 1.4 - 0.7), 37.6f, 0f), 0f, borderRoot, $"BorderTree_N_{x}");
                if (x % 8 == 7)
                    PlacePrefab("Assets/Prefabs/Exterior/Debris/ext_rocks_cluster.prefab", new Vector3(x + 1.4f, 36.2f, 0f), 0f, borderRoot, $"BorderRock_N_{x}");
            }

            // Roadside concrete guardrails along highway shoulders
            if (x % 8 == 3 && (x < 30 || x > 45))
            {
                PlaceRoadblockSprite("prop_roadblock_concrete_barrier.png", new Vector3(x, 5.2f, 0f), 0f, new Vector2(1.1f, 0.9f), borderRoot, $"Guardrail_S_{x}", false, "Props", 3);
                PlaceRoadblockSprite("prop_roadblock_concrete_barrier.png", new Vector3(x, 34.4f, 0f), 0f, new Vector2(1.1f, 0.9f), borderRoot, $"Guardrail_N_{x}", false, "Props", 3);
            }
        }

        // Far West highway pileup (x=1.8..2.6) blocking off-map road naturally
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_bus_city.prefab", new Vector3(2.2f, 20.5f, 0f), 82f, borderRoot, "WestEnd_Pileup_Bus");
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_sedan_burned.prefab", new Vector3(2.3f, 29.0f, 0f), -65f, borderRoot, "WestEnd_Pileup_Car");
        PlaceRoadblockSprite("ext_barricade_road_striped.png", new Vector3(2.2f, 13.5f, 0f), 90f, Vector2.one, borderRoot, "WestEnd_Barricade", true);

        // Far East highway pileup (x=67.0..68.0) framing open highway horizon
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_bus_city.prefab", new Vector3(67.6f, 19.5f, 0f), 95f, borderRoot, "EastEnd_Pileup_Bus");
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_pickup_brown.prefab", new Vector3(67.4f, 29.5f, 0f), 45f, borderRoot, "EastEnd_Pileup_Pickup");
        PlacePrefab("Assets/Prefabs/Exterior/Vehicles/ext_vehicle_sedan_burned.prefab", new Vector3(67.4f, 9.5f, 0f), -40f, borderRoot, "EastEnd_Pileup_Sedan");
    }

    // ---------------- Traps (5 types) ----------------

    static void PlaceTraps(BlockpostWaveData waveData, TrapData doorAlarmData)
    {
        var trapRoot = new GameObject("Traps").transform;
        trapRoot.SetParent(levelRoot, false);

        // 1. Can Tripwires (3)
        PlacePrefab("Assets/Prefabs/Traps/Trap_Tripwire.prefab", new Vector3(29.0f, 7.0f, 0f), 90f, trapRoot, "Tripwire_SouthShoulder");
        PlacePrefab("Assets/Prefabs/Traps/Trap_Tripwire.prefab", new Vector3(32.5f, 19.5f, 0f), 90f, trapRoot, "Tripwire_Divider");
        PlacePrefab("Assets/Prefabs/Traps/Trap_Tripwire.prefab", new Vector3(32.0f, 32.0f, 0f), 90f, trapRoot, "Tripwire_North");

        // 2. Road Spike Strips (2)
        CreateSpikeStrip(new Vector3(35.5f, 14.5f, 0f), 90f, waveData, trapRoot, "SpikeStrip_WestLane");
        CreateSpikeStrip(new Vector3(43.5f, 24.5f, 0f), 90f, waveData, trapRoot, "SpikeStrip_EastLane");

        // 3. Explosive Fuel Canisters (3)
        PlacePrefab("Assets/Prefabs/Traps/Trap_FuelCanister.prefab", new Vector3(29.8f, 15.2f, 0f), 0f, trapRoot, "ExplosiveCanister_WestBurnedCar");
        PlacePrefab("Assets/Prefabs/Traps/Trap_FuelCanister.prefab", new Vector3(46.0f, 13.0f, 0f), 0f, trapRoot, "ExplosiveCanister_EastBurnedCar");
        PlacePrefab("Assets/Prefabs/Traps/Trap_FuelCanister.prefab", new Vector3(36.0f, 23.5f, 0f), 0f, trapRoot, "ExplosiveCanister_Blockpost");

        // 4. Control Booth Door Alarm (35m noise)
        var alarm = PlacePrefab("Assets/Prefabs/Traps/Trap_DoorAlarm.prefab", new Vector3(36.2f, 9.5f, 0f), 0f, trapRoot, "ControlBooth_DoorAlarm_35m");
        if (alarm != null)
        {
            var trap = alarm.GetComponent<Trap>();
            if (trap != null) trap.data = doorAlarmData;
        }

        // 5. Oil Puddles (2)
        PlacePrefab("Assets/Prefabs/Traps/Trap_OilPuddle.prefab", new Vector3(20.5f, 13.5f, 0f), 0f, trapRoot, "OilPuddle_West");
        PlacePrefab("Assets/Prefabs/Traps/Trap_OilPuddle.prefab", new Vector3(48.5f, 20.0f, 0f), 0f, trapRoot, "OilPuddle_East");
    }

    static void CreateSpikeStrip(Vector3 pos, float rotZ, BlockpostWaveData waveData, Transform parent, string name)
    {
        var go = PlaceRoadblockSprite("prop_roadblock_spike_strip.png", pos, rotZ, new Vector2(1.25f, 1.25f), parent, name, false, "Floor", 4);
        var col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(2.6f, 0.85f);
        var strip = go.AddComponent<SpikeStripTrap>();
        strip.config = waveData;
    }

    // ---------------- Decals, Bodies & Mini-Stories ----------------

    static void PlaceDressingAndStories()
    {
        var dressRoot = new GameObject("Dressing").transform;
        dressRoot.SetParent(levelRoot, false);

        PlaceDecal("Assets/Art/Decals/Liquids/decal_liquid_tire_tracks.png", new Vector3(14f, 13f, 0f), 0f, 1.4f, dressRoot);
        PlaceDecal("Assets/Art/Decals/Liquids/decal_liquid_tire_tracks.png", new Vector3(46f, 25f, 0f), 12f, 1.4f, dressRoot);
        PlaceDecal("Assets/Art/Decals/Debris/decal_debris_shell_casings.png", new Vector3(37.2f, 17.5f, 0f), 0f, 1.2f, dressRoot);
        PlaceDecal("Assets/Art/Decals/Debris/decal_debris_shell_casings.png", new Vector3(37.2f, 29.5f, 0f), 45f, 1.2f, dressRoot);
        PlaceDecal("Assets/Art/Decals/Damage/decal_damage_bullet_holes.png", new Vector3(35.0f, 17.5f, 0f), 0f, 1.1f, dressRoot);
        PlaceDecal("Assets/Art/Decals/Damage/decal_damage_burn_mark.png", new Vector3(28.5f, 16.5f, 0f), 0f, 1.8f, dressRoot);
        PlaceDecal("Assets/Art/Decals/Damage/decal_damage_burn_mark.png", new Vector3(47.5f, 11.5f, 0f), 25f, 1.8f, dressRoot);
        PlaceDecal("Assets/Art/Decals/Blood/decal_blood_pool_large.png", new Vector3(36.8f, 18.2f, 0f), 0f, 1.1f, dressRoot);
        PlaceDecal("Assets/Art/Decals/Blood/decal_blood_drag_trail.png", new Vector3(38.5f, 28.0f, 0f), 30f, 1.2f, dressRoot);
        PlaceDecal("Assets/Art/Decals/Liquids/decal_liquid_oil_puddle.png", new Vector3(26.5f, 22.0f, 0f), 0f, 1.2f, dressRoot);
        PlaceDecal("Assets/Art/Decals/Liquids/decal_liquid_fuel_rainbow.png", new Vector3(48.5f, 12.2f, 0f), 0f, 1.2f, dressRoot);

        PlaceDecal("Assets/Art/Bodies/body_jacket_facedown.png", new Vector3(37.5f, 18.4f, 0f), 20f, 1.0f, dressRoot, 3);
        PlaceDecal("Assets/Art/Bodies/body_bag_black.png", new Vector3(45.5f, 35.0f, 0f), -10f, 1.0f, dressRoot, 3);
        PlaceDecal("Assets/Art/Bodies/body_tarp_two.png", new Vector3(44.2f, 35.4f, 0f), 5f, 1.0f, dressRoot, 3);
        PlaceDecal("Assets/Art/Bodies/body_skeleton.png", new Vector3(23.5f, 26.2f, 0f), 75f, 0.95f, dressRoot, 3);

        // Soldier Note with real paper sprite!
        NoteData noteData = LoadOrCreate<NoteData>(DataDir + "Note_BP_Soldier.asset");
        noteData.noteId = "bp_soldier_orders";
        noteData.title = "Checkpoint 66 - Final Orders";
        noteData.body = "Evacuation collapsed at 03:00. The boom gate stays locked until the keycard is verified and the backup generator is online.\n\nWARNING: Starting the generator trips the perimeter siren. Do not pull the switch unless your escape vehicle is fueled and ready.";
        noteData.interactRange = 2.0f;
        noteData.promptText = "Press [E] - Read Soldier Note";
        EditorUtility.SetDirty(noteData);

        var noteGo = PlaceSpriteObj("Assets/Art/Map/Markers/map_sticker_note.png", new Vector3(37.5f, 29.6f, 0f), -8f, new Vector2(0.55f, 0.55f), dressRoot, "Note_SoldierOrders", false, "Items", 5);
        noteGo.AddComponent<ReadableNote>().data = noteData;
    }

    static void PlaceDecal(string path, Vector3 pos, float rotZ, float scale, Transform parent, int sortingOrder = 2)
    {
        Sprite spr = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (spr == null) return;
        var go = new GameObject(Path.GetFileNameWithoutExtension(path));
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, 0f, rotZ);
        go.transform.localScale = new Vector3(scale, scale, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = spr;
        sr.sortingLayerName = "Floor";
        sr.sortingOrder = sortingOrder;
        if (litMat != null) sr.sharedMaterial = litMat;
    }

    // ---------------- Initial ~10 Enemies ----------------

    static void PlaceInitialEnemies(GameObject normalPrefab, GameObject armoredPrefab)
    {
        if (normalPrefab == null) return;
        var enemyRoot = new GameObject("InitialEnemies").transform;
        enemyRoot.SetParent(levelRoot, false);

        SpawnPatrolZombie(normalPrefab, "Zombie_Patrol_South", new Vector3(20f, 12.5f, 0f), new[] { new Vector3(18f, 12.5f, 0f), new Vector3(30f, 12.5f, 0f) }, enemyRoot);
        SpawnPatrolZombie(normalPrefab, "Zombie_Patrol_North", new Vector3(24f, 25.0f, 0f), new[] { new Vector3(18f, 25.0f, 0f), new Vector3(31f, 25.0f, 0f) }, enemyRoot);
        SpawnPatrolZombie(normalPrefab, "Zombie_Patrol_East", new Vector3(49f, 17.0f, 0f), new[] { new Vector3(45f, 15.0f, 0f), new Vector3(54f, 18.5f, 0f) }, enemyRoot);

        SpawnIdleZombie(normalPrefab, "Zombie_Sleeper_SouthCamp", new Vector3(26.0f, 5.2f, 0f), Vector2.left, enemyRoot);
        SpawnIdleZombie(normalPrefab, "Zombie_Sleeper_NorthCamp1", new Vector3(50.5f, 34.0f, 0f), Vector2.down, enemyRoot);
        SpawnIdleZombie(normalPrefab, "Zombie_Sleeper_NorthCamp2", new Vector3(48.0f, 33.5f, 0f), Vector2.left, enemyRoot);

        SpawnIdleZombie(normalPrefab, "Zombie_Guard_Divider", new Vector3(31.5f, 19.5f, 0f), Vector2.left, enemyRoot);
        SpawnIdleZombie(normalPrefab, "Zombie_Guard_NorthBooth", new Vector3(37.5f, 31.5f, 0f), Vector2.left, enemyRoot);
        SpawnIdleZombie(normalPrefab, "Zombie_Guard_SouthBooth", new Vector3(41.5f, 6.2f, 0f), Vector2.left, enemyRoot);

        GameObject armorPref = armoredPrefab != null ? armoredPrefab : normalPrefab;
        SpawnPatrolZombie(armorPref, "Zombie_Armored_BoomGate", new Vector3(39.5f, 15.5f, 0f), new[] { new Vector3(39.5f, 14.0f, 0f), new Vector3(39.5f, 18.0f, 0f) }, enemyRoot);
    }

    static void SpawnIdleZombie(GameObject prefab, string name, Vector3 pos, Vector2 facing, Transform parent)
    {
        var z = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        z.name = name;
        z.transform.position = pos;
        var zc = z.GetComponent<ZombieController>();
        if (zc != null)
        {
            var so = new SerializedObject(zc);
            so.FindProperty("startInPatrol").boolValue = false;
            so.FindProperty("initialFacingDirection").vector2Value = facing;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void SpawnPatrolZombie(GameObject prefab, string name, Vector3 pos, Vector3[] waypoints, Transform parent)
    {
        var z = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        z.name = name;
        z.transform.position = pos;
        var zc = z.GetComponent<ZombieController>();
        if (zc != null)
        {
            var so = new SerializedObject(zc);
            so.FindProperty("startInPatrol").boolValue = true;
            var wpProp = so.FindProperty("waypoints");
            wpProp.arraySize = waypoints.Length;
            for (int i = 0; i < waypoints.Length; i++)
            {
                var wp = new GameObject($"{name}_WP_{i}");
                wp.transform.SetParent(parent, false);
                wp.transform.position = waypoints[i];
                wpProp.GetArrayElementAtIndex(i).objectReferenceValue = wp.transform;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // ---------------- Lighting & Audio ----------------

    static void BuildLightingAndAudio(BlockpostRefs refs, BlockpostWaveData waveData, VisionConfig visionCfg)
    {
        var globalLightGo = GameObject.Find("Global Light 2D");
        if (globalLightGo != null)
        {
            var gl = globalLightGo.GetComponent<Light2D>();
            if (gl != null && visionCfg != null)
            {
                gl.lightType = Light2D.LightType.Global;
                gl.color = visionCfg.AmbientColor;
                gl.intensity = visionCfg.AmbientIntensity;
            }
        }

        var lightRoot = new GameObject("Lighting").transform;
        lightRoot.SetParent(levelRoot, false);

        LightFlickerData sodiumData = MakeFlickerData("LightData_BP_SodiumLamp", LightFlickerPattern.Stable, new Color(1.0f, 0.72f, 0.34f, 1f), 0.90f, 1.05f, 12.5f, 1);
        LightFlickerData fireData = MakeFlickerData("LightData_BP_CarFire", LightFlickerPattern.ChaoticFlicker, new Color(1.0f, 0.44f, 0.16f, 1f), 0.80f, 1.30f, 9.5f, 2);
        LightFlickerData boothData = MakeFlickerData("LightData_BP_BoothFlicker", LightFlickerPattern.DyingLamp, new Color(0.80f, 0.94f, 1.0f, 1f), 0.25f, 0.95f, 8.5f, 2);

        // Two warm Van Headlight cones at start (pointing east, shut off when player leaves van area)
        refs.vanHeadlights.Add(CreateVanHeadlight("VanHeadlight_Left", new Vector3(7.4f, 11.2f, 0f), lightRoot));
        refs.vanHeadlights.Add(CreateVanHeadlight("VanHeadlight_Right", new Vector3(7.4f, 9.8f, 0f), lightRoot));

        // Sodium street lamps (managed by LightBudgetManager -> max active budget)
        AddBudgetLight("Lamp_Sodium_Start", new Vector3(10f, 32.5f, 0f), sodiumData, lightRoot);
        AddBudgetLight("Lamp_Sodium_West", new Vector3(24f, 32.5f, 0f), sodiumData, lightRoot);
        AddBudgetLight("Lamp_Sodium_Blockpost", new Vector3(38f, 32.5f, 0f), sodiumData, lightRoot);
        AddBudgetLight("Lamp_Sodium_East", new Vector3(52f, 32.5f, 0f), sodiumData, lightRoot);

        // Burning cars & campfire warm pools
        AddBudgetLight("Fire_WestBurnedCar", new Vector3(28.5f, 16.5f, 0f), fireData, lightRoot);
        AddBudgetLight("Fire_EastBurnedCar", new Vector3(47.5f, 11.5f, 0f), fireData, lightRoot);
        AddBudgetLight("Fire_NorthCamp", new Vector3(49.5f, 34.5f, 0f), fireData, lightRoot);

        // Flickering booth lamps
        AddBudgetLight("Lamp_ControlBooth", new Vector3(39.0f, 9.5f, 0f), boothData, lightRoot);
        AddBudgetLight("Lamp_NorthBooth", new Vector3(39.0f, 29.0f, 0f), boothData, lightRoot);

        // Watchtower rotating spotlight (active ON at start for atmosphere, speeds up / sweeps)
        var spotGo = new GameObject("Watchtower_Spotlight");
        spotGo.transform.SetParent(lightRoot, false);
        spotGo.transform.position = new Vector3(38.0f, 34.6f, 0f);
        spotGo.transform.rotation = Quaternion.Euler(0f, 0f, 180f);
        var spotLight = spotGo.AddComponent<Light2D>();
        spotLight.lightType = Light2D.LightType.Point;
        spotLight.color = new Color(0.95f, 0.98f, 1.0f, 1f);
        spotLight.intensity = 1.45f;
        spotLight.pointLightOuterRadius = 18f;
        spotLight.pointLightInnerRadius = 2f;
        spotLight.pointLightInnerAngle = 22f;
        spotLight.pointLightOuterAngle = 42f;
        spotLight.enabled = true;
        var spotRot = spotGo.AddComponent<RotatingSpotlight2D>();
        spotRot.mode = RotatingSpotlight2D.MotionMode.BackAndForthSweep;
        spotRot.speedDegPerSec = waveData.spotlightSweepSpeed;
        spotRot.sweepHalfAngle = waveData.spotlightSweepHalfAngle;
        spotRot.startActive = true;
        refs.sirenLights.Add(spotRot);

        // Siren-activated Red Emergency Beacons (2, start OFF until generator starts)
        refs.sirenLights.Add(CreateRedBeacon("RedBeacon_ControlBooth", new Vector3(39.0f, 12.2f, 0f), waveData.beaconRotationSpeed, lightRoot));
        refs.sirenLights.Add(CreateRedBeacon("RedBeacon_BoomGate", new Vector3(38.0f, 18.2f, 0f), -waveData.beaconRotationSpeed, lightRoot));

        // Ambient Wind Zone
        var windData = LoadOrCreate<AmbientZoneData>(DataDir + "Ambient_BP_Wind.asset");
        windData.zoneName = "Highway Night Wind";
        windData.soundKind = AmbientSoundKind.WindOutside;
        windData.volume = 0.22f;
        windData.radius = 60f;
        windData.looping = true;
        EditorUtility.SetDirty(windData);

        var windGo = new GameObject("AmbientZone_HighwayWind");
        windGo.transform.SetParent(lightRoot, false);
        windGo.transform.position = new Vector3(35f, 20f, 0f);
        windGo.AddComponent<AmbientZone>().data = windData;

        // Scripted Distant Explosion Event
        var expData = LoadOrCreate<ScriptedSoundEventData>(DataDir + "Event_BP_DistantExplosion.asset");
        expData.eventId = "bp_distant_explosion";
        expData.description = "Distant explosion down Highway 66";
        expData.soundRadius = 14f;
        expData.triggerRadius = 5.5f;
        expData.delaySeconds = 0.4f;
        expData.audioVolume = 0.55f;
        expData.vfxId = "trap_debris_dust";
        expData.subtitleHint = "A distant explosion echoes down Highway 66...";
        EditorUtility.SetDirty(expData);

        var expTrig = new GameObject("EventTrigger_DistantExplosion");
        expTrig.transform.SetParent(lightRoot, false);
        expTrig.transform.position = new Vector3(24f, 16f, 0f);
        var expOrigin = new GameObject("ExplosionOrigin");
        expOrigin.transform.SetParent(expTrig.transform, false);
        expOrigin.transform.position = new Vector3(52f, 14f, 0f);
        var sse = expTrig.AddComponent<ScriptedSoundEventTrigger>();
        sse.data = expData;
        sse.soundOrigin = expOrigin.transform;
    }

    static Light2D CreateVanHeadlight(string name, Vector3 pos, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, 0f, -90f); // faces +X (east)
        var l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = new Color(1.0f, 0.90f, 0.68f, 1f);
        l.intensity = 1.15f;
        l.pointLightOuterRadius = 11.5f;
        l.pointLightInnerRadius = 1.0f;
        l.pointLightInnerAngle = 24f;
        l.pointLightOuterAngle = 48f;
        l.enabled = true;
        return l;
    }

    static LightFlickerData MakeFlickerData(string name, LightFlickerPattern pattern, Color col, float minInt, float maxInt, float radius, int priority)
    {
        var d = LoadOrCreate<LightFlickerData>(DataDir + name + ".asset");
        d.pattern = pattern;
        d.lightColor = col;
        d.minIntensity = minInt;
        d.maxIntensity = maxInt;
        d.outerRadius = radius;
        d.innerRadius = radius * 0.15f;
        d.shadowsEnabled = false;
        d.priority = priority;
        d.cullDistance = 26f;
        d.humVolume = 0f;
        d.crackleVolume = 0f;
        EditorUtility.SetDirty(d);
        return d;
    }

    static void AddBudgetLight(string name, Vector3 pos, LightFlickerData data, Transform parent)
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
        var lf = go.AddComponent<LightFlicker>();
        lf.data = data;
    }

    static RotatingSpotlight2D CreateRedBeacon(string name, Vector3 pos, float speed, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = new Color(1.0f, 0.14f, 0.12f, 1f);
        l.intensity = 1.4f;
        l.pointLightOuterRadius = 11f;
        l.pointLightInnerRadius = 0.8f;
        l.pointLightInnerAngle = 30f;
        l.pointLightOuterAngle = 65f;
        l.enabled = false;
        var rot = go.AddComponent<RotatingSpotlight2D>();
        rot.mode = RotatingSpotlight2D.MotionMode.ContinuousSpin;
        rot.speedDegPerSec = speed;
        rot.startActive = false;
        rot.pulseIntensity = true;
        rot.minIntensity = 0.5f;
        rot.maxIntensity = 1.6f;
        return rot;
    }

    // ---------------- BlockpostController ----------------

    static void BuildBlockpostController(BlockpostWaveData waveData, BlockpostObjectiveData objData, BlockpostRefs refs)
    {
        var go = new GameObject("BlockpostController");
        go.transform.SetParent(levelRoot, false);
        var ctrl = go.AddComponent<BlockpostController>();
        ctrl.waveData = waveData;
        ctrl.objectiveData = objData;
        ctrl.checkpointRespawnPoint = refs.checkpointPoint;
        ctrl.boomGatePivot = refs.boomGatePivot;
        ctrl.boomGateCollider = refs.boomGateCollider;
        ctrl.vanCameraTarget = refs.vanCameraTarget;
        ctrl.vanDoorTarget = refs.vanDoorTarget;
        ctrl.controlBoothTarget = refs.controlBoothTarget;
        ctrl.keycardReaderTarget = refs.keycardReaderTarget;
        ctrl.generatorPosition = refs.generatorPoint;
        ctrl.boomGateLeverTarget = refs.boomGateLeverTarget;
        ctrl.westSpawnPoints = refs.westSpawns;
        ctrl.eastSpawnPoints = refs.eastSpawns;
        ctrl.sirenLights = refs.sirenLights;
        ctrl.vanHeadlights = refs.vanHeadlights;

        // Wire controller reference onto all BlockpostInteractables in scene
        foreach (var bi in Object.FindObjectsByType<BlockpostInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            bi.controller = ctrl;

        // Cutscene hook subscribing to OnBlockpostCompleted -> plays full 4-shot ending cutscene + credits
        var cutsceneGo = new GameObject("EndingCutsceneController");
        cutsceneGo.transform.SetParent(levelRoot, false);
        var cutscene = cutsceneGo.AddComponent<EndingCutsceneController>();
        cutscene.cutsceneData = AssetDatabase.LoadAssetAtPath<CutsceneData>("Assets/Resources/Cutscene/CutsceneData_Ending.asset");
        cutscene.creditsData = AssetDatabase.LoadAssetAtPath<CreditsData>("Assets/Resources/Cutscene/CreditsData_DeadQuiet.asset") ?? CreateCreditsDataAsset();
    }

    // ---------------- Build Settings ----------------

    static void EnsureInBuildSettings(string scenePath)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (var s in scenes)
        {
            if (s.path == scenePath)
            {
                s.enabled = true;
                EditorBuildSettings.scenes = scenes.ToArray();
                return;
            }
        }
        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
