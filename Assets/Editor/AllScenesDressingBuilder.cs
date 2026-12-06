using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Unified atmospheric dressing pass for Van, GasStation (exterior upgrade), Supermarket, and AutoService.
// Does NOT modify AI, SoundWave logic, trap/loot behavior, patrol routes, enemy placements, or post-processing.
// Menu: DeadQuiet > Dress All Scenes (Van, GasStation, Supermarket, AutoService)
public static class AllScenesDressingBuilder
{
    const string LitMaterialGuid = "8302a079eb1a6da4d8aeb352f26b971d";

    static Material litMat;
    static Sprite squareSprite;
    static Sprite circleSprite;
    static VisualDressingConfig visualCfg;

    [MenuItem("DeadQuiet/Dress All Scenes (Van, GasStation, Supermarket, AutoService)")]
    public static void BuildAll()
    {
        litMat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(LitMaterialGuid));
        squareSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Square.png");
        circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Circle.png");
        visualCfg = LoadOrCreate<VisualDressingConfig>("Assets/Data/GasStation/Atmosphere/VisualDressingConfig_GasStation.asset");

        DressVan();
        UpgradeGasStationExterior();
        DressSupermarket();
        DressAutoService();

        if (System.IO.File.Exists("Assets/Scenes/GasStation.unity"))
            EditorSceneManager.OpenScene("Assets/Scenes/GasStation.unity", OpenSceneMode.Single);

        AssetDatabase.SaveAssets();
        Debug.Log("[AllScenesDressingBuilder] Completed dressing for Van, GasStation, Supermarket, and AutoService.");
    }

    // =========================================================================
    // 1. VAN (Warm, cozy, safe home — no scary scripted events, no SoundWave)
    // =========================================================================
    static void DressVan()
    {
        const string scenePath = "Assets/Scenes/Van.unity";
        const string dir = "Assets/Data/Van/Atmosphere/";
        EnsureDirs(dir, dir + "Lights/", dir + "Notes/", dir + "Ambient/");

        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        DestroyIfExists("Van_Dressing");

        var budgetCfg = MakeBudget(dir + "LightBudgetConfig_Van.asset", 8);
        var lAmber = MakeLight(dir + "Lights/Light_VanAmberCozy.asset", LightFlickerPattern.Stable, new Color(1.0f, 0.74f, 0.36f, 1f), 0.55f, 0.62f, 5.5f, 0.04f, 0f, 3);
        var lWorkFlicker = MakeLight(dir + "Lights/Light_VanWorkLampGentle.asset", LightFlickerPattern.ChaoticFlicker, new Color(1.0f, 0.78f, 0.42f, 1f), 0.38f, 0.56f, 5.2f, 0.06f, 0.08f, 3, freq: 3.5f, glitch: 0.14f);
        var lDoorCold = MakeLight(dir + "Lights/Light_VanDoorColdCrack.asset", LightFlickerPattern.Stable, new Color(0.55f, 0.76f, 1.0f, 1f), 0.25f, 0.28f, 3.0f, 0f, 0f, 2, shadows: false);
        var lDashDim = MakeLight(dir + "Lights/Light_VanDashboardDim.asset", LightFlickerPattern.Stable, new Color(0.45f, 0.85f, 0.62f, 1f), 0.22f, 0.26f, 2.4f, 0.02f, 0f, 2, shadows: false);

        var noteDiary = MakeNote(dir + "Notes/Note_Van_Diary.asset", "Заметки на стене",
            "День 14. Фургон ещё на ходу, но без аккумулятора навигатор слеп.\nСначала проверю АЗС и супермаркет — там должны быть топливо и электрика.");

        var ambWind = MakeAmbient(dir + "Ambient/Ambient_Van_Wind.asset", "Ветер за бортом", AmbientSoundKind.WindOutside, 0.14f, 18f, true);
        var ambKnocks = MakeAmbient(dir + "Ambient/Ambient_Van_HullKnocks.asset", "Стуки по обшивке", AmbientSoundKind.DistantKnocks, 0.12f, 14f, false, 10f, 22f);
        var ambCreak = MakeAmbient(dir + "Ambient/Ambient_Van_MetalCreak.asset", "Скрип металла", AmbientSoundKind.MetalCreak, 0.10f, 14f, false, 8f, 18f);

        var root = new GameObject("Van_Dressing").transform;
        var bm = new GameObject("LightBudgetManager"); bm.transform.SetParent(root, false);
        bm.AddComponent<LightBudgetManager>().config = budgetCfg;

        var lightsRoot = Child(root, "Lights");
        AddLight(lightsRoot, "Light_VanBunkWarm", new Vector2(1.2f, 1.0f), lAmber, 0.2f);
        AddLight(lightsRoot, "Light_VanWorkLampFlicker", new Vector2(-0.8f, -0.4f), lWorkFlicker, 1.5f);
        AddLight(lightsRoot, "Light_VanDoorColdCrack", new Vector2(0.0f, -2.1f), lDoorCold, 0f);
        AddLight(lightsRoot, "Light_VanDashboardDim", new Vector2(-4.8f, 0.4f), lDashDim, 0f);

        var notesRoot = Child(root, "Notes");
        PlaceNote(notesRoot, "Note_Van_Diary", noteDiary, new Vector2(0.6f, 1.3f));

        var ambRoot = Child(root, "AmbientZones");
        PlaceAmbient(ambRoot, "Ambient_Van_Wind", ambWind, Vector2.zero);
        PlaceAmbient(ambRoot, "Ambient_Van_HullKnocks", ambKnocks, new Vector2(2.5f, 0f));
        PlaceAmbient(ambRoot, "Ambient_Van_MetalCreak", ambCreak, new Vector2(-2.5f, 0f));

        FixCharacterSorting("Player", null);
        FixAllLightsAndShadowsTargetLayers();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Van] Dressing applied (warm amber lamps, door cold crack, 3 safe ambient zones, 1 diary note, all Light2D layers fixed).");
    }

    // =========================================================================
    // 2. GAS STATION (Upgrade outdoor forecourt with Assets/Art/Exterior)
    // =========================================================================
    static void UpgradeGasStationExterior()
    {
        const string scenePath = "Assets/Scenes/GasStation.unity";
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        var dressing = GameObject.Find("GS_Dressing");
        if (dressing == null)
        {
            GasStationDressingBuilder.Build();
            dressing = GameObject.Find("GS_Dressing");
        }
        if (dressing == null) return;

        var oldExt = dressing.transform.Find("Exterior_Props");
        if (oldExt != null) Object.DestroyImmediate(oldExt.gameObject);

        // Replace Van body overlay with dedicated exterior white van sprite
        var overlays = dressing.transform.Find("PropSpriteOverlays");
        if (overlays != null)
        {
            foreach (string oldVan in new[] { "Vis_Van_BodyA", "Vis_Van_BodyB", "Vis_Van_RearDoor" })
            {
                var t = overlays.Find(oldVan);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            PlaceSprite(overlays, "Vis_Van_Exterior", "Assets/Art/Exterior/Vehicles/ext_vehicle_van_white.png", new Vector2(5.0f, 19.5f), new Vector2(7.6f, 3.2f), 0f, "Props", 2);
        }

        var extRoot = Child(dressing.transform, "Exterior_Props");
        // Exterior vegetation, street furniture & debris along fences and forecourt edges (walkways >= 2 tiles clear!)
        PlaceSprite(extRoot, "Ext_Grass_1", "Assets/Art/Exterior/Vegetation/ext_grass_tuft_dry.png", new Vector2(1.2f, 22.8f), new Vector2(1.1f, 1.1f), 10f, "Floor", 2);
        PlaceSprite(extRoot, "Ext_Grass_2", "Assets/Art/Exterior/Vegetation/ext_grass_tuft_dry.png", new Vector2(10.8f, 22.9f), new Vector2(1.1f, 1.1f), -15f, "Floor", 2);
        PlaceSprite(extRoot, "Ext_BushDead_1", "Assets/Art/Exterior/Vegetation/ext_bush_dead.png", new Vector2(1.4f, 10.5f), new Vector2(1.3f, 1.2f), 0f, "Props", 1);
        PlaceSprite(extRoot, "Ext_BushDead_2", "Assets/Art/Exterior/Vegetation/ext_bush_dead.png", new Vector2(13.8f, 1.2f), new Vector2(1.3f, 1.2f), 20f, "Props", 1);
        PlaceSprite(extRoot, "Ext_StreetLampBroken", "Assets/Art/Exterior/StreetFurniture/ext_street_lamp_broken.png", new Vector2(2.6f, 8.8f), new Vector2(1.6f, 2.0f), 0f, "Props", 2);
        PlaceSprite(extRoot, "Ext_RoadSign", "Assets/Art/Exterior/StreetFurniture/ext_road_sign_arrow.png", new Vector2(1.2f, 14.0f), new Vector2(0.8f, 1.6f), 0f, "Props", 2);
        PlaceSprite(extRoot, "Ext_TrashBin", "Assets/Art/Exterior/StreetFurniture/ext_trash_bin.png", new Vector2(14.0f, 12.6f), new Vector2(0.9f, 1.1f), 0f, "Props", 2);
        PlaceSprite(extRoot, "Ext_Newspapers_1", "Assets/Art/Exterior/Debris/ext_debris_newspapers.png", new Vector2(12.2f, 16.5f), new Vector2(1.2f, 0.9f), 18f, "Floor", 2);
        PlaceSprite(extRoot, "Ext_Newspapers_2", "Assets/Art/Exterior/Debris/ext_debris_newspapers.png", new Vector2(6.0f, 13.8f), new Vector2(1.1f, 0.85f), -25f, "Floor", 2);
        PlaceSprite(extRoot, "Ext_BarricadeRoad", "Assets/Art/Exterior/Barricades/ext_barricade_road_striped.png", new Vector2(5.8f, 1.3f), new Vector2(2.2f, 1.1f), 0f, "Props", 1);

        FixAllLightsAndShadowsTargetLayers();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[GasStation] Upgraded outdoor forecourt with Assets/Art/Exterior sprites.");
    }

    // =========================================================================
    // 3. SUPERMARKET (Fluorescent horror: cold green-white, red backroom, aisles)
    // =========================================================================
    static void DressSupermarket()
    {
        const string scenePath = "Assets/Scenes/Supermarket.unity";
        const string dir = "Assets/Data/Supermarket/Atmosphere/";
        const string ftDir = "Assets/Data/Supermarket/FloorTiles/";
        EnsureDirs(dir, dir + "Lights/", dir + "Notes/", dir + "Ambient/", dir + "Events/", ftDir);

        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        DestroyIfExists("SM_Dressing");

        // Data assets
        var budgetCfg = MakeBudget(dir + "LightBudgetConfig_Supermarket.asset", 8);
        var lCheckoutBright = MakeLight(dir + "Lights/Light_SM_CheckoutIsland.asset", LightFlickerPattern.Stable, new Color(0.92f, 0.98f, 0.94f, 1f), 0.55f, 0.62f, 7.5f, 0.08f, 0f, 3);
        var lAisleFlicker = MakeLight(dir + "Lights/Light_SM_AisleFluorescent.asset", LightFlickerPattern.ChaoticFlicker, new Color(0.74f, 0.98f, 0.84f, 1f), 0.08f, 0.50f, 7.5f, 0.14f, 0.24f, 3, freq: 9f, glitch: 0.34f);
        var lAisleDying = MakeLight(dir + "Lights/Light_SM_AisleDying.asset", LightFlickerPattern.DyingLamp, new Color(0.68f, 0.94f, 0.80f, 1f), 0.02f, 0.44f, 7.0f, 0.12f, 0.26f, 2, freq: 10f, glitch: 0.32f);
        var lFreezerCold = MakeLight(dir + "Lights/Light_SM_FreezerSign.asset", LightFlickerPattern.ChaoticFlicker, new Color(0.45f, 0.82f, 1.0f, 1f), 0.18f, 0.48f, 6.8f, 0.10f, 0.16f, 2, freq: 6f, glitch: 0.22f);
        var lRedBackroom = MakeLight(dir + "Lights/Light_SM_EmergencyRed.asset", LightFlickerPattern.EmergencyRedPulse, new Color(1.0f, 0.14f, 0.12f, 1f), 0.08f, 0.60f, 7.2f, 0.08f, 0f, 3, freq: 0.55f);
        var lLoadingSpark = MakeLight(dir + "Lights/Light_SM_LoadingSpark.asset", LightFlickerPattern.SparkingBurnout, new Color(0.80f, 0.94f, 1.0f, 1f), 0.02f, 0.68f, 7.5f, 0.06f, 0.30f, 3, freq: 14f, glitch: 0.72f);
        var lStaffWarm = MakeLight(dir + "Lights/Light_SM_StaffBreather.asset", LightFlickerPattern.Stable, new Color(1.0f, 0.76f, 0.42f, 1f), 0.46f, 0.54f, 5.8f, 0.05f, 0f, 3);
        var lDead = MakeLight(dir + "Lights/Light_SM_Dead.asset", LightFlickerPattern.Dead, Color.black, 0f, 0f, 4f, 0f, 0f, 0);

        var note1 = MakeNote(dir + "Notes/Note_SM_01_Cashier.asset", "Записка кассира",
            "Мы пытались забаррикадировать вход тележками, но витрины не выдержали.\nВ центральных рядах пролита газировка и шатаются стеллажи — смотри под ноги.");
        var note2 = MakeNote(dir + "Notes/Note_SM_02_Freezer.asset", "Журнал холодильной камеры",
            "Морозилки гудят на резерве, в проходе холодно и скользко.\nЧерез служебную дверь на востоке можно обойти сигнализацию склада.");
        var note3 = MakeNote(dir + "Notes/Note_SM_03_Admin.asset", "Записка администратора",
            "Щиток отключения сигнализации склада стоит прямо у служебной двери.\nБез отключения дверь в погрузочную поднимет тревогу на весь магазин.");
        var note4 = MakeNote(dir + "Notes/Note_SM_04_Loading.asset", "Накладная склада",
            "Аккумулятор повышенной ёмкости (2×2) оставлен в глубине погрузочной зоны.\nБудь готов нести его медленно — расчисти путь заранее.");

        var ambOut = MakeAmbient(dir + "Ambient/Ambient_SM_Parking.asset", "Парковка", AmbientSoundKind.WindOutside, 0.16f, 15f, true);
        var ambFreezer = MakeAmbient(dir + "Ambient/Ambient_SM_Freezers.asset", "Гудение холодильников", AmbientSoundKind.VentilationHum, 0.20f, 13f, true);
        var ambAisles = MakeAmbient(dir + "Ambient/Ambient_SM_Aisles.asset", "Треск и скрип в рядах", AmbientSoundKind.MetalCreak, 0.16f, 14f, false, 6f, 13f);
        var ambLoading = MakeAmbient(dir + "Ambient/Ambient_SM_Loading.asset", "Гул и стуки склада", AmbientSoundKind.DistantKnocks, 0.20f, 12f, false, 6f, 14f);

        var evAisleFall = MakeEvent(dir + "Events/Event_SM_GoodsFall.asset", "Падение товаров со стеллажа в дальнем ряду",
            12f, 2.8f, 0.6f, 0.50f, "trap_debris_dust", "В глубине торговых рядов посыпались банки...");
        var evFreezerSlam = MakeEvent(dir + "Events/Event_SM_FreezerSlam.asset", "Хлопок двери холодильной камеры",
            13f, 2.6f, 0.5f, 0.52f, "trap_debris_dust", "В холодильном отделе гулко хлопнула дверь...");
        var evLoadingCrash = MakeEvent(dir + "Events/Event_SM_LoadingCrash.asset", "Грохот паллеты на складе",
            14f, 2.8f, 0.6f, 0.55f, "trap_debris_dust", "На складе с грохотом рухнули коробки...");

        // Weighted sprite floors + wall/door sprites
        var gridGo = GameObject.Find("SM_Grid");
        if (gridGo != null)
        {
            var floorTm = gridGo.transform.Find("Floor")?.GetComponent<Tilemap>();
            var doorsTm = gridGo.transform.Find("Doors")?.GetComponent<Tilemap>();
            var wallsTm = gridGo.transform.Find("Walls")?.GetComponent<Tilemap>();
            if (floorTm != null)
            {
                ConfigureTilemapRenderer(floorTm, "Floor", 0);
                var wtAsph = MakeWeightedTile(ftDir + "WF_SM_Asphalt.asset", 301,
                    ("Assets/Sprites/Floors/floor_asphalt_cracked.png", 65f, new Color(0.72f, 0.74f, 0.78f, 1f), true),
                    ("Assets/Sprites/Floors/floor_concrete_stained.png", 25f, new Color(0.42f, 0.44f, 0.48f, 1f), true),
                    ("Assets/Art/Exterior/Ground/ext_floor_gravel.png", 10f, new Color(0.55f, 0.57f, 0.60f, 1f), true));
                var wtCross = MakeWeightedTile(ftDir + "WF_SM_Crosswalk.asset", 307,
                    ("Assets/Art/Exterior/Ground/ext_floor_asphalt_crosswalk.png", 100f, new Color(0.76f, 0.78f, 0.82f, 1f), false));
                var wtSidewalk = MakeWeightedTile(ftDir + "WF_SM_Sidewalk.asset", 311,
                    ("Assets/Art/Exterior/Ground/ext_floor_sidewalk_tiles.png", 60f, new Color(0.84f, 0.85f, 0.86f, 1f), false),
                    ("Assets/Art/Exterior/Ground/ext_floor_sidewalk_cracked.png", 40f, new Color(0.80f, 0.82f, 0.82f, 1f), false));
                var wtSales = MakeWeightedTile(ftDir + "WF_SM_Sales.asset", 317,
                    ("Assets/Sprites/Floors/floor_tile_checkered_dirty.png", 70f, new Color(0.90f, 0.94f, 0.92f, 1f), false),
                    ("Assets/Sprites/Floors/floor_tile_hospital_mint.png", 15f, new Color(0.78f, 0.84f, 0.82f, 1f), false),
                    ("Assets/Sprites/Floors/floor_concrete_stained.png", 15f, new Color(0.76f, 0.80f, 0.78f, 1f), true));
                var wtFreezer = MakeWeightedTile(ftDir + "WF_SM_Freezer.asset", 331,
                    ("Assets/Sprites/Floors/floor_tile_hospital_mint.png", 70f, new Color(0.72f, 0.86f, 0.94f, 1f), false),
                    ("Assets/Sprites/Floors/floor_concrete_stained.png", 30f, new Color(0.64f, 0.76f, 0.84f, 1f), true));
                var wtBack = MakeWeightedTile(ftDir + "WF_SM_Backroom.asset", 337,
                    ("Assets/Sprites/Floors/floor_linoleum_dirty.png", 60f, new Color(0.82f, 0.80f, 0.76f, 1f), false),
                    ("Assets/Sprites/Floors/floor_concrete_cracked.png", 40f, new Color(0.74f, 0.72f, 0.68f, 1f), true));
                var wtLoading = MakeWeightedTile(ftDir + "WF_SM_Loading.asset", 347,
                    ("Assets/Sprites/Floors/floor_concrete_smooth.png", 45f, new Color(0.72f, 0.73f, 0.75f, 1f), true),
                    ("Assets/Sprites/Floors/floor_concrete_cracked.png", 30f, new Color(0.70f, 0.71f, 0.73f, 1f), true),
                    ("Assets/Sprites/Floors/floor_concrete_stained.png", 25f, new Color(0.62f, 0.62f, 0.64f, 1f), true));

                FillRect(floorTm, wtAsph, 0, 0, 51, 31);
                FillRect(floorTm, wtSidewalk, 9, 2, 10, 29);
                FillRect(floorTm, wtCross, 8, 12, 9, 15);
                FillRect(floorTm, wtSales, 11, 2, 37, 23);
                FillRect(floorTm, wtFreezer, 11, 24, 37, 29);
                FillRect(floorTm, wtBack, 38, 21, 49, 29);
                FillRect(floorTm, wtLoading, 38, 2, 49, 20);
                floorTm.RefreshAllTiles();
                EditorUtility.SetDirty(floorTm);

                BuildEdgeGrimeTilemap(gridGo.transform, wallsTm, ftDir + "WF_SM_EdgeGrime.asset", 11, 2, 49, 29);
            }
            if (doorsTm != null) ConfigureTilemapRenderer(doorsTm, "Walls", 0);
            if (wallsTm != null) ConfigureTilemapRenderer(wallsTm, "Walls", 1);

            UpgradeSimpleTile("Assets/Data/Supermarket/Tiles/Tile_Wall.asset", "Assets/Sprites/Walls/wall_concrete_straight_01.png", 260f, new Color(0.76f, 0.80f, 0.82f, 1f));
            UpgradeSimpleTile("Assets/Data/Supermarket/Tiles/Tile_Window.asset", "Assets/Sprites/Walls/wall_concrete_window_01.png", 260f, new Color(0.82f, 0.94f, 1.0f, 1f));
            UpgradeSimpleTile("Assets/Data/Supermarket/Tiles/Tile_Door.asset", "Assets/Sprites/Doors/door_metal_closed_01.png", 200f, visualCfg.interactiveTint);
            if (wallsTm != null) wallsTm.RefreshAllTiles();
            if (doorsTm != null) doorsTm.RefreshAllTiles();
        }

        // Replace colored-square placeholders on SM_Props, SM_Loot, SM_Traps
        var root = new GameObject("SM_Dressing").transform;
        var overlayRoot = Child(root, "PropSpriteOverlays");
        ReplacePropsWithSprites("SM_Props", overlayRoot, (name, pos, size) =>
        {
            if (name == "Van") return ("Assets/Art/Exterior/Vehicles/ext_vehicle_van_white.png", size, 0f);
            if (name.StartsWith("Checkout")) return ("Assets/Sprites/Furniture/furniture_checkout_counter.png", new Vector2(size.y, size.x), 90f);
            if (name.StartsWith("Shelf_R"))
            {
                bool empty = name.EndsWith("_E");
                string sp = empty ? "Assets/Sprites/Furniture/furniture_shelf_supermarket_empty.png" : "Assets/Sprites/Furniture/furniture_shelf_supermarket_full.png";
                return (sp, size, 0f);
            }
            if (name.StartsWith("Freezer_Rack")) return ("Assets/Sprites/Furniture/furniture_freezer_supermarket.png", size, 0f);
            if (name == "Staff_Desk") return ("Assets/Sprites/Furniture/furniture_desk_office.png", size, 0f);
            if (name.StartsWith("Loading_Pallet")) return ("Assets/Sprites/Containers/container_pallet_boxes_wrapped.png", size, 0f);
            if (name == "Loading_Dock_Rollup") return ("Assets/Sprites/Van/van_wall_corrugated_metal.png", size, 0f);
            return (null, size, 0f);
        });

        ReplaceLootInRoot("SM_Loot");
        ReplaceSupermarketTraps();

        // Budgeted Lights
        var bm = new GameObject("LightBudgetManager"); bm.transform.SetParent(root, false);
        bm.AddComponent<LightBudgetManager>().config = budgetCfg;

        // Upgrade any existing SM_Lamps with LightFlicker
        UpgradeLampsInRoot("SM_Lamps", lAisleFlicker);

        var lightsRoot = Child(root, "Lights");
        AddLight(lightsRoot, "Light_SM_Checkout", new Vector2(15.2f, 12.5f), lCheckoutBright, 0.2f);
        AddLight(lightsRoot, "Light_SM_Aisle_NW", new Vector2(22.0f, 18.5f), lAisleFlicker, 1.3f);
        AddLight(lightsRoot, "Light_SM_Aisle_SE", new Vector2(31.5f, 7.0f), lAisleDying, 2.7f);
        AddLight(lightsRoot, "Light_SM_Aisle_Dead", new Vector2(22.0f, 7.0f), lDead, 0f);
        AddLight(lightsRoot, "Light_SM_FreezerSign", new Vector2(20.0f, 26.5f), lFreezerCold, 0.9f);
        AddLight(lightsRoot, "Light_SM_StaffWarm", new Vector2(44.0f, 26.0f), lStaffWarm, 0.4f);
        AddLight(lightsRoot, "Light_SM_BackroomRed", new Vector2(41.5f, 22.5f), lRedBackroom, 1.8f);
        AddLight(lightsRoot, "Light_SM_LoadingRed", new Vector2(39.2f, 13.0f), lRedBackroom, 0.5f);
        AddLight(lightsRoot, "Light_SM_LoadingSpark", new Vector2(45.5f, 10.0f), lLoadingSpark, 3.1f);

        // 6 Mini-Stories + Outdoor Exterior
        var propsRoot = Child(root, "Props_Stories");
        var decalsRoot = Child(root, "Effects_Decals");

        // Story 1: Outdoor parking (Exterior assets)
        PlaceSprite(propsRoot, "Ext_PoliceCar", "Assets/Art/Exterior/Vehicles/ext_vehicle_police_car.png", new Vector2(4.2f, 5.2f), new Vector2(4.2f, 2.4f), -12f, "Props", 1);
        PlaceSprite(propsRoot, "Ext_StreetLamp", "Assets/Art/Exterior/StreetFurniture/ext_street_lamp.png", new Vector2(8.6f, 22.5f), new Vector2(0.7f, 2.0f), 0f, "Props", 2);
        PlaceSprite(propsRoot, "Ext_TrashBin", "Assets/Art/Exterior/StreetFurniture/ext_trash_bin.png", new Vector2(9.2f, 10.5f), new Vector2(0.9f, 1.1f), 0f, "Props", 2);
        PlaceSprite(propsRoot, "Ext_BushDead", "Assets/Art/Exterior/Vegetation/ext_bush_dead.png", new Vector2(1.6f, 26.5f), new Vector2(1.4f, 1.3f), 0f, "Props", 1);
        PlaceSprite(decalsRoot, "Ext_Newspapers", "Assets/Art/Exterior/Debris/ext_debris_newspapers.png", new Vector2(7.5f, 14.2f), new Vector2(1.3f, 1.0f), 14f, "Floor", 2);

        // Story 2: Checkout Barricade
        PlaceSprite(propsRoot, "Story2_Cart_1", "Assets/Sprites/Furniture/furniture_shopping_cart.png", new Vector2(12.2f, 8.8f), new Vector2(1.2f, 1.2f), 42f, "Props", 1);
        PlaceSprite(propsRoot, "Story2_Cart_2", "Assets/Sprites/Furniture/furniture_shopping_cart.png", new Vector2(12.4f, 17.2f), new Vector2(1.2f, 1.2f), -35f, "Props", 1);
        PlaceSprite(propsRoot, "Story2_Vending", "Assets/Sprites/Furniture/furniture_vending_machine.png", new Vector2(11.8f, 21.8f), new Vector2(1.0f, 1.4f), 0f, "Props", 1);
        PlaceSprite(decalsRoot, "Story2_Blood_1", "Assets/Sprites/Floors/floor_blood_puddle_01.png", new Vector2(13.2f, 13.5f), new Vector2(1.5f, 1.2f), 20f, "Floor", 3);

        // Story 3: Dark Aisles spilled goods & blood trail
        PlaceSprite(propsRoot, "Story3_CartKnocked", "Assets/Sprites/Furniture/furniture_shopping_cart.png", new Vector2(27.0f, 18.8f), new Vector2(1.2f, 1.2f), 78f, "Props", 1);
        PlaceSprite(decalsRoot, "Story3_Can_1", "Assets/Sprites/Items/item_canned_food.png", new Vector2(21.5f, 11.0f), new Vector2(0.4f, 0.5f), 30f, "Floor", 3);
        PlaceSprite(decalsRoot, "Story3_Bottles", "Assets/Sprites/Items/item_plastic_bottles.png", new Vector2(29.8f, 15.0f), new Vector2(0.45f, 0.55f), -20f, "Floor", 3);
        PlaceSprite(decalsRoot, "Story3_Glass_1", "Assets/Sprites/Traps/trap_glass_shard_02.png", new Vector2(26.5f, 11.2f), new Vector2(0.45f, 0.45f), 15f, "Floor", 3);
        for (int i = 0; i < 5; i++)
            PlaceSprite(decalsRoot, "Story3_Trail_" + i, "Assets/Sprites/Floors/floor_blood_drop_small.png",
                new Vector2(28.5f + i * 1.6f, 13.8f - (i % 2) * 0.5f), new Vector2(0.45f, 0.45f), i * 48f, "Floor", 3);

        // Story 4: Cold Storage bloodied freezers
        PlaceSprite(propsRoot, "Story4_FreezerExtra", "Assets/Sprites/Furniture/furniture_freezer_supermarket.png", new Vector2(19.5f, 28.0f), new Vector2(2.6f, 1.1f), 0f, "Props", 1);
        PlaceSprite(decalsRoot, "Story4_FreezerBlood", "Assets/Sprites/Floors/floor_blood_puddle_02.png", new Vector2(22.5f, 26.8f), new Vector2(1.8f, 1.3f), -18f, "Floor", 3);

        // Story 5: Staff Backroom "Last Stand"
        PlaceSprite(propsRoot, "Story5_Computer", "Assets/Sprites/Furniture/furniture_computer_retro.png", new Vector2(43.2f, 27.3f), new Vector2(0.85f, 0.9f), 0f, "Props", 3);
        PlaceSprite(propsRoot, "Story5_Locker", "Assets/Sprites/Containers/container_locker_metal_open.png", new Vector2(48.1f, 27.2f), new Vector2(0.9f, 1.6f), 0f, "Props", 1);
        PlaceSprite(decalsRoot, "Story5_Blood", "Assets/Sprites/Floors/floor_blood_puddle_01.png", new Vector2(45.8f, 24.5f), new Vector2(1.7f, 1.3f), 12f, "Floor", 3);
        PlaceSprite(propsRoot, "Story5_Body", "Assets/Sprites/player/zombie.png", new Vector2(45.7f, 24.6f), new Vector2(0.95f, 0.65f), -65f, "Props", 1, new Color(0.54f, 0.48f, 0.48f, 1f));
        PlaceSprite(decalsRoot, "Story5_DroppedPistol", "Assets/Sprites/Items/item_pistol_9mm.png", new Vector2(46.5f, 24.3f), new Vector2(0.5f, 0.42f), 25f, "Items", 2);

        // Story 6: Loading Bay
        PlaceSprite(propsRoot, "Story6_Forklift", "Assets/Sprites/Furniture/furniture_forklift_yellow.png", new Vector2(46.2f, 4.2f), new Vector2(2.4f, 1.9f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Story6_Pallets", "Assets/Sprites/Furniture/furniture_pallets_stack.png", new Vector2(47.2f, 17.8f), new Vector2(1.8f, 1.2f), 6f, "Props", 1);
        PlaceSprite(propsRoot, "Story6_Barrel", "Assets/Sprites/Containers/container_barrel_metal_blue.png", new Vector2(39.4f, 3.2f), new Vector2(0.9f, 1.1f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Story6_FireExt", "Assets/Sprites/Furniture/furniture_fire_extinguisher_01.png", new Vector2(38.8f, 18.8f), new Vector2(0.6f, 0.9f), 0f, "Props", 1);

        // Notes (4)
        var notesRoot = Child(root, "Notes");
        PlaceNote(notesRoot, "Note_SM_Cashier", note1, new Vector2(16.6f, 12.5f));
        PlaceNote(notesRoot, "Note_SM_Freezer", note2, new Vector2(26.0f, 27.6f));
        PlaceNote(notesRoot, "Note_SM_Admin", note3, new Vector2(42.5f, 25.6f));
        PlaceNote(notesRoot, "Note_SM_Loading", note4, new Vector2(41.5f, 14.8f));

        // Ambient Zones (4)
        var ambRoot = Child(root, "AmbientZones");
        PlaceAmbient(ambRoot, "Ambient_SM_Parking", ambOut, new Vector2(5f, 15f));
        PlaceAmbient(ambRoot, "Ambient_SM_Freezers", ambFreezer, new Vector2(24f, 26.5f));
        PlaceAmbient(ambRoot, "Ambient_SM_Aisles", ambAisles, new Vector2(25f, 12f));
        PlaceAmbient(ambRoot, "Ambient_SM_Loading", ambLoading, new Vector2(44f, 11f));

        // Scripted Sound Events (3)
        var evRoot = Child(root, "ScriptedEvents");
        PlaceScriptedEvent(evRoot, "Event_SM_GoodsFall", evAisleFall, new Vector2(18.0f, 13.5f), new Vector2(31.0f, 7.0f));
        PlaceScriptedEvent(evRoot, "Event_SM_FreezerSlam", evFreezerSlam, new Vector2(15.5f, 25.0f), new Vector2(32.0f, 26.5f));
        PlaceScriptedEvent(evRoot, "Event_SM_LoadingCrash", evLoadingCrash, new Vector2(39.5f, 13.0f), new Vector2(46.0f, 5.5f));

        FixCharacterSorting("Player", "SM_Zombies");
        FixAllLightsAndShadowsTargetLayers();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Supermarket] Dressing complete: weighted floors, sprite props/loot/traps, 9 budgeted lights, 6 stories, 4 notes, 4 ambient zones, 3 events.");
    }

    // =========================================================================
    // 4. AUTOSERVICE (Industrial, warm swaying work lamps, dangerous pit & oil)
    // =========================================================================
    static void DressAutoService()
    {
        const string scenePath = "Assets/Scenes/AutoService.unity";
        const string dir = "Assets/Data/AutoService/Atmosphere/";
        const string ftDir = "Assets/Data/AutoService/FloorTiles/";
        EnsureDirs(dir, dir + "Lights/", dir + "Notes/", dir + "Ambient/", dir + "Events/", ftDir);

        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        DestroyIfExists("AS_Dressing");

        // Data assets
        var budgetCfg = MakeBudget(dir + "LightBudgetConfig_AutoService.asset", 8);
        var swayCfg = LoadOrCreate<SwayingLightData>(dir + "SwayingLightData_Workshop.asset");
        EditorUtility.SetDirty(swayCfg);

        var lOrangeWork = MakeLight(dir + "Lights/Light_AS_OrangeWorkLamp.asset", LightFlickerPattern.Stable, new Color(1.0f, 0.68f, 0.30f, 1f), 0.55f, 0.65f, 8.2f, 0.10f, 0f, 3);
        var lOilRed = MakeLight(dir + "Lights/Light_AS_OilStorageRed.asset", LightFlickerPattern.EmergencyRedPulse, new Color(1.0f, 0.14f, 0.10f, 1f), 0.08f, 0.62f, 7.5f, 0.08f, 0f, 3, freq: 0.55f);
        var lPitSpark = MakeLight(dir + "Lights/Light_AS_PitSparking.asset", LightFlickerPattern.SparkingBurnout, new Color(0.80f, 0.94f, 1.0f, 1f), 0.02f, 0.72f, 7.2f, 0.06f, 0.32f, 3, freq: 14f, glitch: 0.75f);
        var lFireBarrel = MakeLight(dir + "Lights/Light_AS_FireBarrel.asset", LightFlickerPattern.ChaoticFlicker, new Color(1.0f, 0.48f, 0.12f, 1f), 0.38f, 0.68f, 6.5f, 0.10f, 0.12f, 2, freq: 7f, glitch: 0.35f);
        var lCarWashCold = MakeLight(dir + "Lights/Light_AS_CarWashCold.asset", LightFlickerPattern.DyingLamp, new Color(0.65f, 0.88f, 0.96f, 1f), 0.05f, 0.45f, 7.2f, 0.10f, 0.20f, 2, freq: 8f, glitch: 0.25f);
        var lOfficeWarm = MakeLight(dir + "Lights/Light_AS_OfficeBreather.asset", LightFlickerPattern.Stable, new Color(1.0f, 0.78f, 0.44f, 1f), 0.48f, 0.56f, 6.2f, 0.05f, 0f, 3);

        var note1 = MakeNote(dir + "Notes/Note_AS_01_CarWash.asset", "Инструкция мойки",
            "Насос подтекает, пол скользкий — зомби в цеху слышат каждый всплеск.\nЧерез мойку можно тихо пройти в офис без шума.");
        var note2 = MakeNote(dir + "Notes/Note_AS_02_OfficeKey.asset", "Записка механика (офис)",
            "Ключ от склада масла оставил здесь, в шкафу офиса.\nВнутри склада лежит турбокомпрессор, но дверь на замке — бери ключ или отмычку.");
        var note3 = MakeNote(dir + "Notes/Note_AS_03_OilStorage.asset", "Опись склада масла",
            "Осторожно с красными канистрами у стеллажей — пары бензина вспыхивают от искры.\nВ южном углу держим турбокомпрессор и запасные свечи.");
        var note4 = MakeNote(dir + "Notes/Note_AS_04_PitNote.asset", "Записка у смотровой ямы",
            "Под машинами можно проползти в яму и обойти патрули между подъёмниками.\nОсторожно: в глубине ямы застрял здоровяк, не шуми рядом с ним.");

        var ambOut = MakeAmbient(dir + "Ambient/Ambient_AS_Yard.asset", "Двор автосервиса", AmbientSoundKind.WindOutside, 0.16f, 15f, true);
        var ambGen = MakeAmbient(dir + "Ambient/Ambient_AS_Generator.asset", "Гул генератора и цеха", AmbientSoundKind.VentilationHum, 0.20f, 15f, true);
        var ambWash = MakeAmbient(dir + "Ambient/Ambient_AS_CarWashDrip.asset", "Капание воды и масла", AmbientSoundKind.DrippingWater, 0.24f, 11f, false, 3.0f, 7.5f);
        var ambLift = MakeAmbient(dir + "Ambient/Ambient_AS_LiftCreak.asset", "Скрип подъёмника", AmbientSoundKind.MetalCreak, 0.18f, 13f, false, 6.0f, 13.0f);

        var evWrench = MakeEvent(dir + "Events/Event_AS_WrenchDrop.asset", "Звон упавшего ключа в цеху",
            12f, 2.8f, 0.5f, 0.50f, "trap_debris_dust", "В глубине цеха звякнул упавший инструмент...");
        var evWashPipe = MakeEvent(dir + "Events/Event_AS_WashPipe.asset", "Срыв шланга на автомойке",
            11f, 2.6f, 0.6f, 0.48f, "trap_debris_dust", "На автомойке с шипением сорвало шланг...");
        var evOilBarrel = MakeEvent(dir + "Events/Event_AS_BarrelRoll.asset", "Перекат бочки в складе масла",
            14f, 2.8f, 0.6f, 0.55f, "trap_debris_dust", "На складе масла загремела металлическая бочка...");

        // Weighted sprite floors + wall/door sprites
        var gridGo = GameObject.Find("AS_Grid");
        if (gridGo != null)
        {
            var floorTm = gridGo.transform.Find("Floor")?.GetComponent<Tilemap>();
            var doorsTm = gridGo.transform.Find("Doors")?.GetComponent<Tilemap>();
            var wallsTm = gridGo.transform.Find("Walls")?.GetComponent<Tilemap>();
            if (floorTm != null)
            {
                ConfigureTilemapRenderer(floorTm, "Floor", 0);
                var wtAsph = MakeWeightedTile(ftDir + "WF_AS_Asphalt.asset", 401,
                    ("Assets/Sprites/Floors/floor_asphalt_cracked.png", 60f, new Color(0.70f, 0.72f, 0.76f, 1f), true),
                    ("Assets/Art/Exterior/Ground/ext_floor_gravel.png", 25f, new Color(0.55f, 0.56f, 0.58f, 1f), true),
                    ("Assets/Art/Exterior/Ground/ext_floor_mud_puddles.png", 15f, new Color(0.52f, 0.50f, 0.48f, 1f), true));
                var wtWork = MakeWeightedTile(ftDir + "WF_AS_Workshop.asset", 409,
                    ("Assets/Sprites/Floors/floor_concrete_smooth.png", 45f, new Color(0.76f, 0.76f, 0.78f, 1f), true),
                    ("Assets/Sprites/Floors/floor_concrete_cracked.png", 30f, new Color(0.72f, 0.72f, 0.74f, 1f), true),
                    ("Assets/Sprites/Floors/floor_concrete_stained.png", 25f, new Color(0.64f, 0.63f, 0.62f, 1f), true));
                var wtWash = MakeWeightedTile(ftDir + "WF_AS_CarWash.asset", 419,
                    ("Assets/Sprites/Floors/floor_tile_hospital_mint.png", 65f, new Color(0.68f, 0.84f, 0.92f, 1f), false),
                    ("Assets/Sprites/Floors/floor_metal_grate_01.png", 20f, new Color(0.64f, 0.74f, 0.80f, 1f), false),
                    ("Assets/Sprites/Floors/floor_concrete_stained.png", 15f, new Color(0.60f, 0.72f, 0.78f, 1f), true));
                var wtOffice = MakeWeightedTile(ftDir + "WF_AS_Office.asset", 431,
                    ("Assets/Sprites/Floors/floor_linoleum_dirty.png", 60f, new Color(0.86f, 0.82f, 0.76f, 1f), false),
                    ("Assets/Sprites/Floors/floor_wooden_planks.png", 40f, new Color(0.80f, 0.74f, 0.66f, 1f), false));
                var wtOil = MakeWeightedTile(ftDir + "WF_AS_OilStorage.asset", 439,
                    ("Assets/Sprites/Floors/floor_concrete_stained.png", 55f, new Color(0.56f, 0.55f, 0.52f, 1f), true),
                    ("Assets/Sprites/Floors/floor_concrete_cracked.png", 45f, new Color(0.58f, 0.58f, 0.56f, 1f), true));
                var wtPit = MakeWeightedTile(ftDir + "WF_AS_Pit.asset", 449,
                    ("Assets/Sprites/Floors/floor_metal_grate_01.png", 50f, new Color(0.50f, 0.52f, 0.55f, 1f), false),
                    ("Assets/Sprites/Floors/floor_metal_grate_02.png", 50f, new Color(0.50f, 0.52f, 0.55f, 1f), false));

                FillRect(floorTm, wtAsph, 0, 0, 53, 33);
                FillRect(floorTm, wtWork, 11, 2, 38, 22);
                FillRect(floorTm, wtWash, 11, 23, 30, 31);
                FillRect(floorTm, wtOffice, 31, 21, 51, 31);
                FillRect(floorTm, wtOil, 39, 2, 51, 20);
                FillRect(floorTm, wtPit, 14, 2, 32, 7);
                floorTm.RefreshAllTiles();
                EditorUtility.SetDirty(floorTm);

                BuildEdgeGrimeTilemap(gridGo.transform, wallsTm, ftDir + "WF_AS_EdgeGrime.asset", 11, 2, 51, 31);
            }
            if (doorsTm != null) ConfigureTilemapRenderer(doorsTm, "Walls", 0);
            if (wallsTm != null) ConfigureTilemapRenderer(wallsTm, "Walls", 1);

            UpgradeSimpleTile("Assets/Data/AutoService/Tiles/Tile_Wall.asset", "Assets/Sprites/Walls/wall_concrete_straight_01.png", 260f, new Color(0.74f, 0.76f, 0.78f, 1f));
            UpgradeSimpleTile("Assets/Data/AutoService/Tiles/Tile_Window.asset", "Assets/Sprites/Walls/wall_concrete_window_01.png", 260f, new Color(0.84f, 0.92f, 0.98f, 1f));
            UpgradeSimpleTile("Assets/Data/AutoService/Tiles/Tile_Door.asset", "Assets/Sprites/Doors/door_metal_closed_01.png", 200f, visualCfg.interactiveTint);
            if (wallsTm != null) wallsTm.RefreshAllTiles();
            if (doorsTm != null) doorsTm.RefreshAllTiles();
        }

        // Replace colored-square placeholders on AS_Props, AS_Loot, AS_Traps
        var root = new GameObject("AS_Dressing").transform;
        var overlayRoot = Child(root, "PropSpriteOverlays");
        ReplacePropsWithSprites("AS_Props", overlayRoot, (name, pos, size) =>
        {
            if (name == "Van") return ("Assets/Art/Exterior/Vehicles/ext_vehicle_van_white.png", size, 0f);
            if (name == "Pit_Car_West") return ("Assets/Art/Exterior/Vehicles/ext_vehicle_sedan_rusty.png", new Vector2(size.x, size.y * 1.4f), 0f);
            if (name == "Pit_Car_East") return ("Assets/Art/Exterior/Vehicles/ext_vehicle_pickup_brown.png", new Vector2(size.x, size.y * 1.4f), 0f);
            if (name == "Pit_Divider_Beam") return ("Assets/Sprites/Walls/wall_steel_beams_stack.png", size, 0f);
            if (name.StartsWith("Pit_Pillar")) return ("Assets/Sprites/Walls/wall_concrete_cracked_block.png", size, 0f);
            if (name == "Workshop_ToolIsland") return ("Assets/Sprites/Furniture/furniture_workbench_garage.png", size, 0f);
            if (name == "Workshop_TireRack") return ("Assets/Sprites/Furniture/furniture_tire_rack.png", new Vector2(size.y, size.x), 90f);
            if (name.StartsWith("CarWash_Arch")) return ("Assets/Sprites/Furniture/furniture_scaffolding_01.png", size, 0f);
            if (name == "CarWash_Pump") return ("Assets/Sprites/Furniture/furniture_generator_industrial.png", size, 0f);
            if (name == "Office_Desk") return ("Assets/Sprites/Furniture/furniture_desk_office.png", size, 0f);
            if (name == "Office_Cabinet_Row") return ("Assets/Sprites/Containers/container_lockers_mesh_police.png", new Vector2(size.y, size.x), 90f);
            if (name == "Office_Table") return ("Assets/Sprites/Furniture/furniture_table_wooden_01.png", size, 0f);
            if (name.StartsWith("OilStorage_Rack")) return ("Assets/Sprites/Furniture/furniture_shelf_supermarket_empty.png", new Vector2(size.y, size.x), 90f);
            if (name == "OilStorage_Barrels") return ("Assets/Sprites/Containers/container_barrel_metal_blue.png", size, 0f);
            return (null, size, 0f);
        });

        ReplaceLootInRoot("AS_Loot");
        ReplaceAutoServiceTraps();

        // Budgeted Lights (including swaying orange workshop lamps!)
        var bm = new GameObject("LightBudgetManager"); bm.transform.SetParent(root, false);
        bm.AddComponent<LightBudgetManager>().config = budgetCfg;

        UpgradeLampsInRoot("AS_Lamps", lOrangeWork);

        var lightsRoot = Child(root, "Lights");
        AddLight(lightsRoot, "Light_AS_WorkSway_W", new Vector2(18.5f, 15.5f), lOrangeWork, 0.4f, swayCfg);
        AddLight(lightsRoot, "Light_AS_WorkSway_E", new Vector2(30.0f, 15.5f), lOrangeWork, 2.2f, swayCfg);
        AddLight(lightsRoot, "Light_AS_PitSpark", new Vector2(23.5f, 4.5f), lPitSpark, 1.1f);
        AddLight(lightsRoot, "Light_AS_FireBarrel", new Vector2(6.5f, 9.0f), lFireBarrel, 0.7f);
        AddLight(lightsRoot, "Light_AS_CarWashCold", new Vector2(19.5f, 27.0f), lCarWashCold, 1.9f);
        AddLight(lightsRoot, "Light_AS_OfficeWarm", new Vector2(41.5f, 26.5f), lOfficeWarm, 0.3f);
        AddLight(lightsRoot, "Light_AS_OilStorageRed", new Vector2(45.5f, 11.5f), lOilRed, 1.4f);

        // 6 Mini-Stories + Outdoor Exterior
        var propsRoot = Child(root, "Props_Stories");
        var decalsRoot = Child(root, "Effects_Decals");

        // Story 1: Outdoor yard + burning barrel spot
        PlaceSprite(propsRoot, "Ext_BurnedCar", "Assets/Art/Exterior/Vehicles/ext_vehicle_sedan_burned.png", new Vector2(3.8f, 4.5f), new Vector2(4.2f, 2.4f), 16f, "Props", 1);
        PlaceSprite(propsRoot, "Ext_FireBarrel", "Assets/Art/Exterior/Debris/ext_campfire.png", new Vector2(6.5f, 9.0f), new Vector2(1.2f, 1.2f), 0f, "Props", 2);
        PlaceSprite(propsRoot, "Ext_Barricade", "Assets/Art/Exterior/Barricades/ext_barricade_road_striped.png", new Vector2(8.2f, 22.5f), new Vector2(2.2f, 1.1f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Ext_StreetLampBroken", "Assets/Art/Exterior/StreetFurniture/ext_street_lamp_broken.png", new Vector2(2.2f, 24.5f), new Vector2(1.6f, 2.0f), 0f, "Props", 2);
        PlaceSprite(propsRoot, "Ext_Rocks", "Assets/Art/Exterior/Debris/ext_rocks_cluster.png", new Vector2(1.8f, 10.2f), new Vector2(1.6f, 1.2f), 0f, "Props", 1);

        // Story 2: Workshop unfinished car & tool panels
        PlaceSprite(propsRoot, "Story2_EngineStand", "Assets/Sprites/Van/van_engine_repair_stand.png", new Vector2(12.2f, 10.5f), new Vector2(1.3f, 1.6f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Story2_WeldingKit", "Assets/Sprites/Van/van_welding_kit.png", new Vector2(36.8f, 17.5f), new Vector2(1.1f, 1.3f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Story2_TiresStack", "Assets/Sprites/Furniture/furniture_tires_stack_01.png", new Vector2(36.8f, 4.2f), new Vector2(1.1f, 1.2f), 0f, "Props", 1);
        PlaceSprite(decalsRoot, "Story2_OilStain", "Assets/Sprites/Floors/floor_concrete_stained.png", new Vector2(24.5f, 14.5f), new Vector2(2.6f, 2.2f), 20f, "Floor", 2, new Color(0.5f, 0.5f, 0.5f, 0.5f));

        // Story 3: Inspection Pit incident (Corpse + wrench/cutters + sparking wires)
        PlaceSprite(decalsRoot, "Story3_SparkWires", "Assets/Sprites/Traps/trap_live_wires_sparking.png", new Vector2(23.5f, 4.5f), new Vector2(1.2f, 0.9f), 12f, "Floor", 3);
        PlaceSprite(decalsRoot, "Story3_PitBlood", "Assets/Sprites/Floors/floor_blood_puddle_01.png", new Vector2(16.0f, 5.2f), new Vector2(1.7f, 1.3f), 30f, "Floor", 3);
        PlaceSprite(propsRoot, "Story3_Body", "Assets/Sprites/player/zombie.png", new Vector2(15.9f, 5.1f), new Vector2(0.95f, 0.65f), 72f, "Props", 1, new Color(0.52f, 0.46f, 0.46f, 1f));
        PlaceSprite(decalsRoot, "Story3_DroppedTools", "Assets/Sprites/Items/item_wire_cutters.png", new Vector2(16.8f, 5.4f), new Vector2(0.48f, 0.48f), -35f, "Items", 2);

        // Story 4: Car Wash wet zone
        PlaceSprite(decalsRoot, "Story4_Manhole", "Assets/Sprites/Floors/floor_manhole_grate_01.png", new Vector2(20.0f, 26.8f), new Vector2(1.3f, 1.2f), 0f, "Floor", 2);
        PlaceSprite(propsRoot, "Story4_FireExt", "Assets/Sprites/Furniture/furniture_fire_extinguisher_01.png", new Vector2(11.8f, 23.8f), new Vector2(0.6f, 0.9f), 0f, "Props", 1);

        // Story 5: Office breather
        PlaceSprite(decalsRoot, "Story5_Rug", "Assets/Sprites/Floors/floor_rug_brown_dirty.png", new Vector2(41.5f, 26.0f), new Vector2(2.6f, 2.0f), 0f, "Floor", 2);
        PlaceSprite(propsRoot, "Story5_Computer", "Assets/Sprites/Furniture/furniture_computer_retro.png", new Vector2(40.2f, 28.2f), new Vector2(0.85f, 0.9f), 0f, "Props", 3);
        PlaceSprite(propsRoot, "Story5_Radio", "Assets/Sprites/Furniture/furniture_radio_old.png", new Vector2(42.8f, 28.2f), new Vector2(0.7f, 0.6f), 0f, "Props", 3);

        // Story 6: Locked Oil Storage
        PlaceSprite(propsRoot, "Story6_Breaker", "Assets/Sprites/Furniture/furniture_breaker_box.png", new Vector2(40.2f, 18.8f), new Vector2(0.9f, 1.0f), 0f, "Props", 2, visualCfg.interactiveTint);
        PlaceSprite(propsRoot, "Story6_Jerrycans", "Assets/Sprites/Van/van_jerrycans_pair.png", new Vector2(49.4f, 4.0f), new Vector2(1.2f, 0.9f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Story6_Barrel", "Assets/Sprites/Containers/container_barrel_metal_blue.png", new Vector2(40.2f, 3.2f), new Vector2(0.9f, 1.1f), 0f, "Props", 1);

        // Notes (4)
        var notesRoot = Child(root, "Notes");
        PlaceNote(notesRoot, "Note_AS_CarWash", note1, new Vector2(24.5f, 27.5f));
        PlaceNote(notesRoot, "Note_AS_OfficeKey", note2, new Vector2(41.5f, 26.8f));
        PlaceNote(notesRoot, "Note_AS_OilStorage", note3, new Vector2(45.5f, 14.5f));
        PlaceNote(notesRoot, "Note_AS_PitNote", note4, new Vector2(14.5f, 9.2f));

        // Ambient Zones (4)
        var ambRoot = Child(root, "AmbientZones");
        PlaceAmbient(ambRoot, "Ambient_AS_Yard", ambOut, new Vector2(5f, 16f));
        PlaceAmbient(ambRoot, "Ambient_AS_Generator", ambGen, new Vector2(25f, 14f));
        PlaceAmbient(ambRoot, "Ambient_AS_CarWash", ambWash, new Vector2(20f, 27f));
        PlaceAmbient(ambRoot, "Ambient_AS_LiftCreak", ambLift, new Vector2(28f, 16f));

        // Scripted Sound Events (3)
        var evRoot = Child(root, "ScriptedEvents");
        PlaceScriptedEvent(evRoot, "Event_AS_WrenchDrop", evWrench, new Vector2(14.0f, 13.5f), new Vector2(28.0f, 11.5f));
        PlaceScriptedEvent(evRoot, "Event_AS_WashPipe", evWashPipe, new Vector2(13.5f, 26.5f), new Vector2(26.0f, 25.0f));
        PlaceScriptedEvent(evRoot, "Event_AS_BarrelRoll", evOilBarrel, new Vector2(39.5f, 11.0f), new Vector2(48.0f, 6.0f));

        FixCharacterSorting("Player", "AS_Zombies");
        FixAllLightsAndShadowsTargetLayers();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[AutoService] Dressing complete: weighted floors, sprite props/loot/traps, swaying work lamps + 7 budgeted lights, 6 stories, 4 notes, 4 ambient zones, 3 events.");
    }

    // =========================================================================
    // Shared Helpers
    // =========================================================================

    static void ReplacePropsWithSprites(string rootName, Transform overlayRoot,
        System.Func<string, Vector2, Vector2, (string path, Vector2 size, float rot)> resolver)
    {
        var propsRoot = GameObject.Find(rootName);
        if (propsRoot == null) return;

        foreach (var sr in propsRoot.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr == null) continue;
            string n = sr.gameObject.name;
            Vector2 pos = sr.transform.position;
            Vector2 worldSize = sr.bounds.size;

            if (n.Contains("VanDoor_Marker"))
            {
                sr.enabled = false;
                EditorUtility.SetDirty(sr);
                continue;
            }

            var res = resolver(n, pos, worldSize);
            if (!string.IsNullOrEmpty(res.path))
            {
                sr.enabled = false;
                EditorUtility.SetDirty(sr);
                PlaceSprite(overlayRoot, "Vis_" + n, res.path, pos, res.size, res.rot, "Props", 2);
            }
        }
    }

    static void ReplaceLootInRoot(string rootName)
    {
        var lootRoot = GameObject.Find(rootName);
        if (lootRoot == null) return;

        foreach (var lc in lootRoot.GetComponentsInChildren<LootContainer>(true))
        {
            string n = lc.gameObject.name.ToLowerInvariant();
            string spPath = "Assets/Sprites/Containers/container_crate_wooden.png";
            Vector2 sz = new Vector2(1.0f, 1.0f);

            if (n.Contains("cash") || n.Contains("safe")) { spPath = "Assets/Sprites/Containers/container_safe_small.png"; sz = new Vector2(0.95f, 0.8f); }
            else if (n.Contains("locker") || n.Contains("cabinet") || n.Contains("key")) { spPath = "Assets/Sprites/Containers/container_cabinet_wooden.png"; sz = new Vector2(0.95f, 1.05f); }
            else if (n.Contains("tool") || n.Contains("plug") || n.Contains("filter")) { spPath = "Assets/Sprites/Containers/container_toolbox_red.png"; sz = new Vector2(0.95f, 0.85f); }
            else if (n.Contains("battery") || n.Contains("turbo")) { spPath = "Assets/Sprites/Containers/container_chest_metal_rusty.png"; sz = new Vector2(1.25f, 1.05f); }
            else if (n.Contains("oil") || n.Contains("fuel")) { spPath = "Assets/Sprites/Containers/container_crate_wooden_boarded.png"; sz = new Vector2(1.05f, 0.95f); }

            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath);
            var sr = lc.GetComponent<SpriteRenderer>();
            if (sp != null && sr != null)
            {
                sr.sprite = sp;
                sr.color = visualCfg.interactiveTint;
                sr.sortingLayerName = "Items";
                sr.sortingOrder = 2;
                if (litMat != null) sr.sharedMaterial = litMat;

                Vector2 b = sp.bounds.size;
                if (b.x > 0.001f && b.y > 0.001f)
                    lc.transform.localScale = new Vector3(sz.x / b.x, sz.y / b.y, 1f);

                var bc = lc.GetComponent<BoxCollider2D>();
                if (bc != null) { bc.size = b; EditorUtility.SetDirty(bc); }

                EnsureInteractiveHalo(lc.transform, b);
                EditorUtility.SetDirty(sr);
                EditorUtility.SetDirty(lc.transform);
            }
        }
    }

    static void ReplaceSupermarketTraps()
    {
        var trapsRoot = GameObject.Find("SM_Traps");
        if (trapsRoot == null) return;

        foreach (var trap in trapsRoot.GetComponentsInChildren<Trap>(true))
        {
            if (trap.visual == null || trap.data == null) continue;
            var sr = trap.visual.GetComponent<SpriteRenderer>();
            if (sr == null) continue;
            string n = trap.gameObject.name.ToLowerInvariant();
            if (n.Contains("soda"))
                ApplyTrapSprite(sr, trap.data, "Assets/Sprites/Traps/trap_water_puddle.png", new Color(0.65f, 0.24f, 0.16f, 0.90f));
            else if (n.Contains("alarm"))
                ApplyTrapSprite(sr, trap.data, "Assets/Sprites/Traps/trap_alarm_sensor.png", new Color(1.0f, 0.72f, 0.70f, 0.95f));
        }
        foreach (var fs in trapsRoot.GetComponentsInChildren<FallingShelfTrap>(true))
        {
            var sr = fs.GetComponentInChildren<SpriteRenderer>(true);
            if (sr != null) ApplySpriteKeepWorldSize(sr, "Assets/Sprites/Furniture/furniture_shelf_supermarket_full.png", "Props", 2, visualCfg.interactiveTint);
        }
        foreach (var ap in trapsRoot.GetComponentsInChildren<AlarmPanel>(true))
        {
            var sr = ap.GetComponentInChildren<SpriteRenderer>(true);
            if (sr != null) ApplySpriteKeepWorldSize(sr, "Assets/Sprites/Traps/trap_alarm_panel.png", "Items", 2, visualCfg.interactiveTint);
        }
    }

    static void ReplaceAutoServiceTraps()
    {
        var trapsRoot = GameObject.Find("AS_Traps");
        if (trapsRoot == null) return;

        foreach (var trap in trapsRoot.GetComponentsInChildren<Trap>(true))
        {
            if (trap.visual == null || trap.data == null) continue;
            var sr = trap.visual.GetComponent<SpriteRenderer>();
            if (sr != null && trap.gameObject.name.ToLowerInvariant().Contains("oil"))
                ApplyTrapSprite(sr, trap.data, "Assets/Sprites/Traps/trap_water_puddle.png", new Color(0.20f, 0.18f, 0.16f, 0.92f));
        }
        foreach (var cl in trapsRoot.GetComponentsInChildren<CarLiftTrap>(true))
        {
            foreach (var sr in cl.GetComponentsInChildren<SpriteRenderer>(true))
            {
                string n = sr.gameObject.name.ToLowerInvariant();
                if (n.Contains("car")) ApplySpriteKeepWorldSize(sr, "Assets/Sprites/Furniture/furniture_car_lift.png", "Props", 2, Color.white);
                else if (n.Contains("lever")) ApplySpriteKeepWorldSize(sr, "Assets/Sprites/Furniture/furniture_breaker_box.png", "Items", 2, visualCfg.interactiveTint);
                else if (n.Contains("frame")) { sr.sortingLayerName = "Floor"; sr.sortingOrder = 2; EditorUtility.SetDirty(sr); }
            }
        }
        foreach (var ec in trapsRoot.GetComponentsInChildren<ExplosiveCanisterTrap>(true))
        {
            var sr = ec.GetComponentInChildren<SpriteRenderer>(true);
            if (sr != null) ApplySpriteKeepWorldSize(sr, "Assets/Sprites/Items/item_fuel_canister_orange.png", "Items", 2, visualCfg.interactiveTint);
        }
        foreach (var ld in trapsRoot.GetComponentsInChildren<LockedDoor>(true))
        {
            var sr = ld.GetComponentInChildren<SpriteRenderer>(true);
            if (sr != null) ApplySpriteKeepWorldSize(sr, "Assets/Sprites/Doors/door_metal_closed_01.png", "Items", 2, visualCfg.interactiveTint);
        }
    }

    static void ApplyTrapSprite(SpriteRenderer sr, TrapData data, string spPath, Color idleCol)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath);
        if (sp == null) return;
        sr.sprite = sp;
        sr.sortingLayerName = "Items";
        sr.sortingOrder = 1;
        sr.color = idleCol;
        if (litMat != null) sr.sharedMaterial = litMat;
        data.idleColor = idleCol;
        EditorUtility.SetDirty(data);
        EditorUtility.SetDirty(sr);
    }

    static void ApplySpriteKeepWorldSize(SpriteRenderer sr, string spPath, string layer, int order, Color tint)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath);
        if (sp == null) return;
        Vector2 worldSz = sr.bounds.size;
        sr.sprite = sp;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        sr.color = tint;
        if (litMat != null) sr.sharedMaterial = litMat;
        Vector2 b = sp.bounds.size;
        if (b.x > 0.001f && b.y > 0.001f && worldSz.x > 0.01f && worldSz.y > 0.01f)
            sr.transform.localScale = new Vector3(worldSz.x / b.x, worldSz.y / b.y, 1f);
        EditorUtility.SetDirty(sr);
    }

    static void UpgradeLampsInRoot(string rootName, LightFlickerData fallback)
    {
        var r = GameObject.Find(rootName);
        if (r == null) return;
        int idx = 0;
        foreach (var l in r.GetComponentsInChildren<Light2D>(true))
        {
            var lf = l.GetComponent<LightFlicker>();
            if (lf == null) lf = l.gameObject.AddComponent<LightFlicker>();
            lf.data = fallback;
            lf.phaseOffset = idx++ * 1.3f;
            EditorUtility.SetDirty(l.gameObject);
        }
    }

    static void BuildEdgeGrimeTilemap(Transform gridTransform, Tilemap wallsTm, string assetPath, int x0, int y0, int x1, int y1)
    {
        if (wallsTm == null) return;
        var wtEdge = MakeWeightedTile(assetPath, 91, ("Assets/Sprites/Floors/floor_concrete_stained.png", 100f, visualCfg.edgeGrimeTint, true));
        var edgeTrans = gridTransform.Find("FloorEdges");
        Tilemap edgeTm;
        if (edgeTrans == null)
        {
            var go = new GameObject("FloorEdges");
            go.transform.SetParent(gridTransform, false);
            edgeTm = go.AddComponent<Tilemap>();
            go.AddComponent<TilemapRenderer>();
        }
        else
        {
            edgeTm = edgeTrans.GetComponent<Tilemap>();
            edgeTm.ClearAllTiles();
        }
        ConfigureTilemapRenderer(edgeTm, "Floor", 1);

        for (int x = x0; x < x1; x++)
        {
            for (int y = y0; y < y1; y++)
            {
                if (wallsTm.HasTile(new Vector3Int(x, y, 0))) continue;
                if (wallsTm.HasTile(new Vector3Int(x + 1, y, 0)) || wallsTm.HasTile(new Vector3Int(x - 1, y, 0)) ||
                    wallsTm.HasTile(new Vector3Int(x, y + 1, 0)) || wallsTm.HasTile(new Vector3Int(x, y - 1, 0)))
                    edgeTm.SetTile(new Vector3Int(x, y, 0), wtEdge);
            }
        }
        edgeTm.RefreshAllTiles();
        EditorUtility.SetDirty(edgeTm);
    }

    static void FixCharacterSorting(string playerName, string zombieRootName)
    {
        var p = GameObject.Find(playerName);
        if (p != null)
        {
            foreach (var sr in p.GetComponentsInChildren<SpriteRenderer>(true))
            {
                sr.sortingLayerName = "Characters";
                if (litMat != null) sr.sharedMaterial = litMat;
                EditorUtility.SetDirty(sr);
            }
        }
        if (!string.IsNullOrEmpty(zombieRootName))
        {
            var zr = GameObject.Find(zombieRootName);
            if (zr != null)
            {
                foreach (var sr in zr.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    bool isIcon = sr.gameObject.name.Contains("Alert") || sr.gameObject.name.Contains("Icon") || sr.gameObject.name.Contains("Mark");
                    sr.sortingLayerName = isIcon ? "Effects" : "Characters";
                    if (!isIcon && litMat != null) sr.sharedMaterial = litMat;
                    EditorUtility.SetDirty(sr);
                }
            }
        }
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

    static void AddLight(Transform parent, string name, Vector2 pos, LightFlickerData data, float phase, SwayingLightData sway = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        var l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = data.lightColor;
        l.intensity = data.pattern == LightFlickerPattern.Dead ? 0f : data.maxIntensity;
        l.pointLightOuterRadius = data.outerRadius;
        l.pointLightInnerRadius = data.innerRadius;
        l.shadowsEnabled = data.shadowsEnabled;
        l.shadowIntensity = data.shadowIntensity;
        l.enabled = data.pattern != LightFlickerPattern.Dead;

        var lf = go.AddComponent<LightFlicker>();
        lf.data = data;
        lf.phaseOffset = phase;

        if (sway != null)
        {
            var sw = go.AddComponent<SwayingLight>();
            sw.data = sway;
            sw.phaseOffset = phase;
        }
    }

    static void PlaceSprite(Transform parent, string name, string spPath, Vector2 pos, Vector2 worldSize, float rotDeg,
        string sortingLayer, int order, Color? tint = null)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath);
        if (sp == null) { Debug.LogWarning("Missing sprite: " + spPath); return; }
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = order;
        sr.color = tint ?? Color.white;
        if (litMat != null) sr.sharedMaterial = litMat;
        Vector2 b = sp.bounds.size;
        if (b.x > 0.001f && b.y > 0.001f)
            go.transform.localScale = new Vector3(worldSize.x / b.x, worldSize.y / b.y, 1f);
    }

    static void PlaceNote(Transform parent, string name, NoteData data, Vector2 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = squareSprite;
        sr.color = new Color(0.98f, 0.93f, 0.76f, 1f);
        sr.sortingLayerName = "Items";
        sr.sortingOrder = 3;
        if (litMat != null) sr.sharedMaterial = litMat;
        Vector2 b = squareSprite != null ? (Vector2)squareSprite.bounds.size : Vector2.one;
        go.transform.localScale = new Vector3(0.42f / b.x, 0.30f / b.y, 1f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-14f, 14f));
        EnsureInteractiveHalo(go.transform, b * 1.15f);
        go.AddComponent<ReadableNote>().data = data;
    }

    static void EnsureInteractiveHalo(Transform parent, Vector2 spriteBounds)
    {
        var existing = parent.Find("InteractiveHalo");
        GameObject halo = existing != null ? existing.gameObject : new GameObject("InteractiveHalo");
        halo.transform.SetParent(parent, false);
        halo.transform.localPosition = Vector3.zero;
        var sr = halo.GetComponent<SpriteRenderer>();
        if (sr == null) sr = halo.AddComponent<SpriteRenderer>();
        sr.sprite = circleSprite;
        sr.color = visualCfg.interactiveHaloColor;
        sr.sortingLayerName = "Items";
        sr.sortingOrder = 0;
        if (litMat != null) sr.sharedMaterial = litMat;
        Vector2 cb = circleSprite != null ? (Vector2)circleSprite.bounds.size : Vector2.one;
        float k = visualCfg.interactiveHaloScale;
        halo.transform.localScale = new Vector3((spriteBounds.x * k) / cb.x, (spriteBounds.y * k) / cb.y, 1f);
    }

    static void PlaceAmbient(Transform parent, string name, AmbientZoneData data, Vector2 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        go.AddComponent<AmbientZone>().data = data;
    }

    static void PlaceScriptedEvent(Transform parent, string name, ScriptedSoundEventData data, Vector2 triggerPos, Vector2 soundPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(triggerPos.x, triggerPos.y, 0f);
        var origin = new GameObject(name + "_Origin");
        origin.transform.SetParent(go.transform, false);
        origin.transform.position = new Vector3(soundPos.x, soundPos.y, 0f);
        var trig = go.AddComponent<ScriptedSoundEventTrigger>();
        trig.data = data;
        trig.soundOrigin = origin.transform;
    }

    static void ConfigureTilemapRenderer(Tilemap tm, string layer, int order)
    {
        var tr = tm.GetComponent<TilemapRenderer>();
        if (tr == null) return;
        tr.mode = TilemapRenderer.Mode.Chunk;
        tr.sortingLayerName = layer;
        tr.sortingOrder = order;
        if (litMat != null) tr.sharedMaterial = litMat;
        EditorUtility.SetDirty(tr);
    }

    static void UpgradeSimpleTile(string tilePath, string spPath, float ppu, Color col)
    {
        var t = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
        if (t == null) return;
        var imp = AssetImporter.GetAtPath(spPath) as TextureImporter;
        if (imp != null && Mathf.Abs(imp.spritePixelsPerUnit - ppu) > 0.5f) { imp.spritePixelsPerUnit = ppu; imp.SaveAndReimport(); }
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spPath);
        if (sp == null) return;
        t.sprite = sp; t.color = col;
        EditorUtility.SetDirty(t);
    }

    static WeightedFloorTile MakeWeightedTile(string assetPath, int seed, params (string path, float w, Color tint, bool rot)[] entries)
    {
        var wt = LoadOrCreate<WeightedFloorTile>(assetPath);
        wt.seed = seed; wt.colliderType = Tile.ColliderType.None;
        wt.variants.Clear();
        foreach (var e in entries)
        {
            var imp = AssetImporter.GetAtPath(e.path) as TextureImporter;
            if (imp != null && Mathf.Abs(imp.spritePixelsPerUnit - visualCfg.tilemapSpritePpu) > 0.5f)
            { imp.spritePixelsPerUnit = visualCfg.tilemapSpritePpu; imp.SaveAndReimport(); }
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(e.path);
            if (sp != null) wt.variants.Add(new WeightedFloorTile.Variant { sprite = sp, weight = e.w, tint = e.tint, allowRandom90Rotation = e.rot });
        }
        EditorUtility.SetDirty(wt);
        return wt;
    }

    static void FillRect(Tilemap tm, TileBase tile, int x0, int y0, int x1, int y1)
    {
        for (int x = x0; x < x1; x++)
            for (int y = y0; y < y1; y++)
                tm.SetTile(new Vector3Int(x, y, 0), tile);
    }

    static LightBudgetConfig MakeBudget(string path, int maxLights)
    {
        var b = LoadOrCreate<LightBudgetConfig>(path);
        b.maxActiveLights = maxLights; b.defaultCullDistance = 24f; b.viewportPadding = 0.35f; b.updateInterval = 0.12f;
        EditorUtility.SetDirty(b);
        return b;
    }

    static LightFlickerData MakeLight(string path, LightFlickerPattern pat, Color col, float minI, float maxI, float rad,
        float humV, float crkV, int prio, float freq = 6f, float glitch = 0.25f, bool shadows = true)
    {
        var d = LoadOrCreate<LightFlickerData>(path);
        d.pattern = pat; d.lightColor = col; d.minIntensity = minI; d.maxIntensity = maxI;
        d.outerRadius = rad; d.innerRadius = 0.45f; d.shadowsEnabled = shadows; d.shadowIntensity = 0.8f;
        d.frequency = freq; d.glitchChance = glitch; d.humVolume = humV; d.crackleVolume = crkV;
        d.priority = prio; d.cullDistance = 24f; d.sparkVfxId = "trap_electric_sparks";
        EditorUtility.SetDirty(d);
        return d;
    }

    static NoteData MakeNote(string path, string title, string body)
    {
        var n = LoadOrCreate<NoteData>(path);
        n.noteId = System.IO.Path.GetFileNameWithoutExtension(path);
        n.title = title; n.body = body; n.interactRange = 1.7f; n.promptText = "Нажмите E — прочитать записку";
        EditorUtility.SetDirty(n);
        return n;
    }

    static AmbientZoneData MakeAmbient(string path, string zone, AmbientSoundKind kind, float vol, float rad, bool loop, float minI = 4f, float maxI = 10f)
    {
        var a = LoadOrCreate<AmbientZoneData>(path);
        a.zoneName = zone; a.soundKind = kind; a.volume = vol; a.radius = rad; a.looping = loop;
        a.oneShotIntervalMin = minI; a.oneShotIntervalMax = maxI;
        EditorUtility.SetDirty(a);
        return a;
    }

    static ScriptedSoundEventData MakeEvent(string path, string desc, float soundR, float trigR, float delay, float vol, string vfxId, string hint)
    {
        var e = LoadOrCreate<ScriptedSoundEventData>(path);
        e.eventId = System.IO.Path.GetFileNameWithoutExtension(path);
        e.description = desc; e.soundRadius = soundR; e.triggerRadius = trigR; e.delaySeconds = delay;
        e.audioVolume = vol; e.vfxId = vfxId; e.subtitleHint = hint;
        EditorUtility.SetDirty(e);
        return e;
    }

    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null) { a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, path); }
        return a;
    }

    static void EnsureDirs(params string[] dirs) { foreach (var d in dirs) System.IO.Directory.CreateDirectory(d.TrimEnd('/')); }
    static void DestroyIfExists(string name) { var g = GameObject.Find(name); if (g != null) Object.DestroyImmediate(g); }
    static Transform Child(Transform p, string name) { var g = new GameObject(name); g.transform.SetParent(p, false); return g.transform; }
}
