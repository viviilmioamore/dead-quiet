using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Dresses and visually polishes Assets/Scenes/GasStation.unity:
// - Fixes Sorting Layers (Default < Floor < Walls < Props < Items < Characters < Effects) and applies ALL layers to every Light2D & ShadowCaster2D.
// - Replaces solid-color floors/walls/doors with WeightedFloorTile sprite tiles + wall-edge grime tilemap.
// - Replaces colored-square placeholders on GS_Props, GS_Loot, and GS_Traps with sprites from Docs/SpriteCatalog.md + warm interactive halos.
// - Builds 12 budgeted LightFlicker lamps (max 8 active via LightBudgetManager), 6 stories, 4 notes, 4 ambient zones, 3 scripted sound events.
// Does NOT modify AI, SoundWave logic, trap/loot behavior, patrol routes, enemy placements, or post-processing.
// Menu: DeadQuiet > Dress Gas Station Scene
public static class GasStationDressingBuilder
{
    const string ScenePath = "Assets/Scenes/GasStation.unity";
    const string AtmoDir = "Assets/Data/GasStation/Atmosphere/";
    const string LightsDir = AtmoDir + "Lights/";
    const string NotesDir = AtmoDir + "Notes/";
    const string AmbientDir = AtmoDir + "Ambient/";
    const string EventsDir = AtmoDir + "Events/";
    const string FloorTileDir = "Assets/Data/GasStation/FloorTiles/";
    const string LitMaterialGuid = "8302a079eb1a6da4d8aeb352f26b971d";

    static Material litMat;
    static Sprite squareSprite;
    static Sprite circleSprite;
    static VisualDressingConfig visualCfg;

    [MenuItem("DeadQuiet/Dress Gas Station Scene")]
    public static void Build()
    {
        foreach (string d in new[] { AtmoDir, LightsDir, NotesDir, AmbientDir, EventsDir, FloorTileDir })
            System.IO.Directory.CreateDirectory(d.TrimEnd('/'));

        EnsureOrderedSortingLayers();

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("Could not open scene: " + ScenePath);
            return;
        }

        litMat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(LitMaterialGuid));
        squareSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Square.png");
        circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Circle.png");

        // Remove previous dressing root (idempotent)
        var oldRoot = GameObject.Find("GS_Dressing");
        if (oldRoot != null) Object.DestroyImmediate(oldRoot);

        // ---- 1. Visual & Lighting ScriptableObjects ----
        visualCfg = LoadOrCreate<VisualDressingConfig>(AtmoDir + "VisualDressingConfig_GasStation.asset");
        EditorUtility.SetDirty(visualCfg);

        FixVisionConfigAmbient();

        var budgetCfg = LoadOrCreate<LightBudgetConfig>(AtmoDir + "LightBudgetConfig_GasStation.asset");
        budgetCfg.maxActiveLights = 8;
        budgetCfg.defaultCullDistance = 24f;
        budgetCfg.viewportPadding = 0.35f;
        budgetCfg.updateInterval = 0.12f;
        EditorUtility.SetDirty(budgetCfg);

        var lWarmBreather = MakeLight("Light_WarmBreather", d =>
        {
            d.pattern = LightFlickerPattern.Stable;
            d.lightColor = new Color(1.0f, 0.76f, 0.42f, 1f);
            d.minIntensity = 0.55f; d.maxIntensity = 0.65f;
            d.outerRadius = 6.8f; d.innerRadius = 0.6f;
            d.humVolume = 0.06f; d.crackleVolume = 0f; d.audioMaxDistance = 6f;
            d.priority = 3; d.cullDistance = 22f;
        });

        var lCanopy = MakeLight("Light_CanopySodium", d =>
        {
            d.pattern = LightFlickerPattern.ChaoticFlicker;
            d.lightColor = new Color(1.0f, 0.84f, 0.52f, 1f);
            d.minIntensity = 0.24f; d.maxIntensity = 0.62f;
            d.outerRadius = 9.0f; d.innerRadius = 0.8f;
            d.frequency = 5.5f; d.glitchChance = 0.22f;
            d.humVolume = 0.12f; d.crackleVolume = 0.18f; d.audioMaxDistance = 10f;
            d.priority = 2; d.cullDistance = 24f;
        });

        var lColdShop = MakeLight("Light_ColdShopFlicker", d =>
        {
            d.pattern = LightFlickerPattern.ChaoticFlicker;
            d.lightColor = new Color(0.78f, 0.96f, 0.88f, 1f);
            d.minIntensity = 0.14f; d.maxIntensity = 0.55f;
            d.outerRadius = 8.0f; d.innerRadius = 0.5f;
            d.frequency = 8.0f; d.glitchChance = 0.30f;
            d.humVolume = 0.14f; d.crackleVolume = 0.24f; d.audioMaxDistance = 9f;
            d.priority = 3; d.cullDistance = 22f;
        });

        var lDying = MakeLight("Light_DyingStoreroom", d =>
        {
            d.pattern = LightFlickerPattern.DyingLamp;
            d.lightColor = new Color(0.70f, 0.90f, 0.84f, 1f);
            d.minIntensity = 0.05f; d.maxIntensity = 0.48f;
            d.outerRadius = 7.5f; d.innerRadius = 0.4f;
            d.frequency = 9.0f; d.glitchChance = 0.28f;
            d.minStableDuration = 2.5f; d.maxStableDuration = 5.5f;
            d.minOutageDuration = 1.8f; d.maxOutageDuration = 4.0f;
            d.humVolume = 0.12f; d.crackleVolume = 0.25f; d.audioMaxDistance = 8f;
            d.priority = 2; d.cullDistance = 22f;
        });

        var lEmergencyRed = MakeLight("Light_EmergencyRed", d =>
        {
            d.pattern = LightFlickerPattern.EmergencyRedPulse;
            d.lightColor = new Color(1.0f, 0.18f, 0.14f, 1f);
            d.minIntensity = 0.10f; d.maxIntensity = 0.65f;
            d.outerRadius = 6.8f; d.innerRadius = 0.4f;
            d.frequency = 0.55f;
            d.humVolume = 0.08f; d.crackleVolume = 0f; d.audioMaxDistance = 8f;
            d.priority = 3; d.cullDistance = 22f;
        });

        var lSparking = MakeLight("Light_SparkingBurnout", d =>
        {
            d.pattern = LightFlickerPattern.SparkingBurnout;
            d.lightColor = new Color(0.82f, 0.94f, 1.0f, 1f);
            d.minIntensity = 0.04f; d.maxIntensity = 0.72f;
            d.outerRadius = 8.0f; d.innerRadius = 0.4f;
            d.frequency = 14f; d.glitchChance = 0.70f;
            d.minOutageDuration = 2.0f; d.maxOutageDuration = 4.5f;
            d.sparkVfxId = "trap_electric_sparks"; d.sparkCooldown = 2.0f;
            d.humVolume = 0.06f; d.crackleVolume = 0.32f; d.audioMaxDistance = 10f;
            d.priority = 3; d.cullDistance = 22f;
        });

        var lDead = MakeLight("Light_DeadFixture", d =>
        {
            d.pattern = LightFlickerPattern.Dead;
            d.lightColor = Color.black;
            d.minIntensity = 0f; d.maxIntensity = 0f;
            d.outerRadius = 4f; d.humVolume = 0f; d.crackleVolume = 0f;
            d.priority = 0; d.cullDistance = 16f;
        });

        var lWindowCold = MakeLight("Light_WindowMoonlight", d =>
        {
            d.pattern = LightFlickerPattern.Stable;
            d.lightColor = new Color(0.58f, 0.78f, 0.98f, 1f);
            d.minIntensity = 0.30f; d.maxIntensity = 0.30f;
            d.outerRadius = 4.5f; d.innerRadius = 0.5f;
            d.shadowsEnabled = false;
            d.humVolume = 0f; d.crackleVolume = 0f;
            d.priority = 1; d.cullDistance = 18f;
        });

        var lScreenBlue = MakeLight("Light_ScreenBlueGlow", d =>
        {
            d.pattern = LightFlickerPattern.Stable;
            d.lightColor = new Color(0.35f, 0.72f, 1.0f, 1f);
            d.minIntensity = 0.38f; d.maxIntensity = 0.38f;
            d.outerRadius = 2.6f; d.innerRadius = 0.2f;
            d.shadowsEnabled = false;
            d.humVolume = 0.03f; d.crackleVolume = 0f; d.audioMaxDistance = 4f;
            d.priority = 1; d.cullDistance = 16f;
        });

        // Notes (4)
        var note1 = MakeNote("Note_01_Attendant", "Записка заправщика",
            "Колонки обесточены, но в гараже оставили две полные канистры в дальнем шкафу.\nНе заходи через ворота гаража — у въезда разлили бензин, скользко и шумно.");
        var note2 = MakeNote("Note_02_CashierLog", "Журнал смены (касса)",
            "Поставил растяжку с банками в проходе на склад — тварь бродит между полками.\nКусачки спрятал в кассе. Если идёшь тихо, в присяде можно перешагнуть.");
        var note3 = MakeNote("Note_03_Storekeeper", "Записка кладовщика",
            "Свет в подсобке почти умер, зато в этом углу ещё держится старая лампа.\nПоследняя канистра в ящике у северной стены. Не шуми — в углу кто-то спит.");
        var note4 = MakeNote("Note_04_Mechanic", "Записка механика",
            "Проводка над ямой искрит, держись правее. Запчасти и топливо в шкафу у стены.\nЕсли услышишь грохот у ворот — они стянутся туда, будет шанс уйти через склад.");

        // Ambient zones (4)
        var ambForecourt = MakeAmbient("Ambient_Forecourt", "Двор АЗС", AmbientSoundKind.WindOutside, 0.16f, 16f, true);
        var ambShop = MakeAmbient("Ambient_Shop", "Торговый зал", AmbientSoundKind.VentilationHum, 0.14f, 11f, true);
        var ambStore = MakeAmbient("Ambient_Storeroom", "Подсобка", AmbientSoundKind.DrippingWater, 0.24f, 10f, false, 3.5f, 8.5f);
        var ambGarage = MakeAmbient("Ambient_Garage", "Гараж и яма", AmbientSoundKind.DistantKnocks, 0.22f, 13f, false, 5.5f, 12.0f);

        // Scripted sound events (3)
        var evCanopy = MakeEvent("Event_ForecourtClatter", "Падение банки/инструмента у въезда в гараж",
            10f, 2.8f, 0.5f, 0.45f, "trap_debris_dust", "Где-то у ворот гаража что-то загремело...");
        var evStore = MakeEvent("Event_StoreroomShelfCrash", "Обвал коробки в подсобке",
            13f, 2.6f, 0.7f, 0.52f, "trap_debris_dust", "В подсобке с грохотом упал ящик...");
        var evGarage = MakeEvent("Event_GarageDoorSlam", "Хлопок металлических ворот гаража",
            14f, 2.8f, 0.6f, 0.58f, "trap_debris_dust", "У ворот гаража гулко хлопнул металл...");

        // ---- 2. Problem B: Sprite-based Weighted Floors + Walls + Doors ----
        RebuildFloorsWallsDoorsWithSprites();

        // ---- 3. Problem C: Replace ALL colored-square placeholders on Props, Loot, Traps ----
        ReplaceExistingPropPlaceholders();
        ReplaceLootContainerPlaceholders();
        ReplaceTrapPlaceholders();
        FixCharacterSortingLayers();

        // ---- 4. Scene dressing hierarchy ----
        var root = new GameObject("GS_Dressing").transform;

        var budgetGo = new GameObject("LightBudgetManager");
        budgetGo.transform.SetParent(root, false);
        budgetGo.AddComponent<LightBudgetManager>().config = budgetCfg;

        // Upgrade existing GS_Lamps
        UpgradeExistingLamp("Lamp_Van", lWarmBreather, 0.2f);
        UpgradeExistingLamp("Lamp_Canopy", lCanopy, 1.1f);
        UpgradeExistingLamp("Lamp_Shop", lColdShop, 2.3f);
        UpgradeExistingLamp("Lamp_Store", lDying, 3.7f);
        UpgradeExistingLamp("Lamp_Garage", lSparking, 4.9f);

        var lightsRoot = Child(root, "Lights");
        AddLight(lightsRoot, "Light_WindowMoon_North", new Vector2(16.6f, 19.6f), lWindowCold, 0f);
        AddLight(lightsRoot, "Light_WindowMoon_South", new Vector2(16.6f, 17.6f), lWindowCold, 0.5f);
        AddLight(lightsRoot, "Light_CounterMonitorBlue", new Vector2(22.8f, 18.7f), lScreenBlue, 0f);
        AddLight(lightsRoot, "Light_StoreroomBreather", new Vector2(31.2f, 20.6f), lWarmBreather, 1.4f);
        AddLight(lightsRoot, "Light_StoreroomDead", new Vector2(40.5f, 17.5f), lDead, 0f);
        AddLight(lightsRoot, "Light_GarageEmergencyRed", new Vector2(16.5f, 4.5f), lEmergencyRed, 0.8f);
        AddLight(lightsRoot, "Light_GarageWorkbenchWarm", new Vector2(38.4f, 7.6f), lWarmBreather, 2.6f, radiusOverride: 4.5f);

        // Visual sprite overlays for existing GS_Props (wide multi-part shelves, van body, pumps, cars, boxes)
        var overlayRoot = Child(root, "PropSpriteOverlays");
        PlaceSprite(overlayRoot, "Vis_Pump_1", "Assets/Sprites/Furniture/furniture_gas_pump.png", new Vector2(8f, 6.75f), new Vector2(1.4f, 1.7f), 0f, "Props", 2);
        PlaceSprite(overlayRoot, "Vis_Pump_2", "Assets/Sprites/Furniture/furniture_gas_pump.png", new Vector2(8f, 10.75f), new Vector2(1.4f, 1.7f), 0f, "Props", 2);
        // Van exterior body composed from corrugated metal & rear doors (no dedicated exterior van roof sprite in catalog)
        PlaceSprite(overlayRoot, "Vis_Van_BodyA", "Assets/Sprites/Van/van_wall_corrugated_metal.png", new Vector2(3.0f, 19.5f), new Vector2(4.0f, 3.0f), 0f, "Props", 2, new Color(0.68f, 0.72f, 0.76f, 1f));
        PlaceSprite(overlayRoot, "Vis_Van_BodyB", "Assets/Sprites/Van/van_armor_plate.png", new Vector2(6.8f, 19.5f), new Vector2(3.8f, 3.0f), 0f, "Props", 2, new Color(0.74f, 0.78f, 0.82f, 1f));
        PlaceSprite(overlayRoot, "Vis_Van_RearDoor", "Assets/Sprites/Van/van_rear_doors.png", new Vector2(5.0f, 17.85f), new Vector2(2.0f, 0.7f), 0f, "Props", 3, visualCfg.interactiveTint);
        PlaceSprite(overlayRoot, "Vis_Shelf_Shop_1A", "Assets/Sprites/Furniture/furniture_shelf_supermarket_full.png", new Vector2(21.5f, 12.5f), new Vector2(3.0f, 1.15f), 0f, "Props", 2);
        PlaceSprite(overlayRoot, "Vis_Shelf_Shop_1B", "Assets/Sprites/Furniture/furniture_shelf_supermarket_full.png", new Vector2(24.5f, 12.5f), new Vector2(3.0f, 1.15f), 0f, "Props", 2);
        PlaceSprite(overlayRoot, "Vis_Shelf_Shop_2A", "Assets/Sprites/Furniture/furniture_shelf_supermarket_full.png", new Vector2(21.5f, 15.5f), new Vector2(3.0f, 1.15f), 0f, "Props", 2);
        PlaceSprite(overlayRoot, "Vis_Shelf_Shop_2B", "Assets/Sprites/Furniture/furniture_shelf_supermarket_empty.png", new Vector2(24.5f, 15.5f), new Vector2(3.0f, 1.15f), 0f, "Props", 2);
        PlaceSprite(overlayRoot, "Vis_Counter", "Assets/Sprites/Furniture/furniture_checkout_counter.png", new Vector2(24.5f, 18.5f), new Vector2(5.0f, 1.25f), 0f, "Props", 2);
        PlaceSprite(overlayRoot, "Vis_Shelf_Store_1A", "Assets/Sprites/Furniture/furniture_shelf_supermarket_empty.png", new Vector2(32.8f, 13.5f), new Vector2(3.4f, 1.15f), 0f, "Props", 2);
        PlaceSprite(overlayRoot, "Vis_Shelf_Store_1B", "Assets/Sprites/Furniture/furniture_shelf_supermarket_full.png", new Vector2(36.2f, 13.5f), new Vector2(3.4f, 1.15f), 0f, "Props", 2);
        PlaceSprite(overlayRoot, "Vis_Shelf_Store_2A", "Assets/Sprites/Furniture/furniture_shelf_supermarket_full.png", new Vector2(32.8f, 17.5f), new Vector2(3.4f, 1.15f), 0f, "Props", 2);
        PlaceSprite(overlayRoot, "Vis_Shelf_Store_2B", "Assets/Sprites/Furniture/furniture_shelf_supermarket_empty.png", new Vector2(36.2f, 17.5f), new Vector2(3.4f, 1.15f), 0f, "Props", 2);
        PlaceSprite(overlayRoot, "Vis_Boxes_Store", "Assets/Sprites/Containers/container_cardboard_boxes_pile.png", new Vector2(40.75f, 12.0f), new Vector2(1.7f, 1.8f), 0f, "Props", 2);
        PlaceSprite(overlayRoot, "Vis_Car_1", "Assets/Sprites/Furniture/furniture_car_sedan_01.png", new Vector2(20f, 7f), new Vector2(3.9f, 2.1f), 0f, "Props", 2);
        PlaceSprite(overlayRoot, "Vis_Car_2", "Assets/Sprites/Furniture/furniture_car_wrecked.png", new Vector2(32.5f, 7f), new Vector2(4.5f, 2.1f), 0f, "Props", 2);

        // 6 Environmental Storytelling Mini-Scenes
        var propsRoot = Child(root, "Props_Stories");
        var decalsRoot = Child(root, "Effects_Decals");

        // Story 1: Forecourt SW
        PlaceSprite(propsRoot, "Story1_WreckedCar", "Assets/Sprites/Furniture/furniture_car_wrecked.png", new Vector2(3.2f, 2.4f), new Vector2(3.4f, 2.2f), 14f, "Props", 1);
        PlaceSprite(propsRoot, "Story1_Tires", "Assets/Sprites/Furniture/furniture_tires_stack_01.png", new Vector2(1.2f, 4.2f), new Vector2(1.1f, 1.2f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Story1_Barrel", "Assets/Sprites/Containers/container_barrel_metal_blue.png", new Vector2(1.4f, 1.4f), new Vector2(0.85f, 1.1f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Story1_WarnSign", "Assets/Sprites/Traps/trap_warning_sign.png", new Vector2(10.6f, 6.2f), new Vector2(0.75f, 0.9f), -8f, "Props", 1);
        PlaceSprite(propsRoot, "Story1_ConcreteBarrier", "Assets/Sprites/Walls/wall_concrete_barrier.png", new Vector2(13.2f, 22.4f), new Vector2(2.2f, 1.1f), 0f, "Props", 1);
        PlaceSprite(decalsRoot, "Story1_OilStain", "Assets/Sprites/Floors/floor_concrete_stained.png", new Vector2(8.8f, 8.6f), new Vector2(2.2f, 2.2f), 25f, "Floor", 2, new Color(0.55f, 0.55f, 0.55f, 0.45f));

        // Story 2: Shop West Window + Escape Trail
        PlaceLightPool(decalsRoot, "Story2_WindowBeam_1", new Vector2(17.1f, 19.6f), new Vector2(2.6f, 1.4f), new Color(0.55f, 0.78f, 1f, 0.16f));
        PlaceLightPool(decalsRoot, "Story2_WindowBeam_2", new Vector2(17.1f, 17.8f), new Vector2(2.6f, 1.4f), new Color(0.55f, 0.78f, 1f, 0.14f));
        PlaceSprite(propsRoot, "Story2_ShoppingCart", "Assets/Sprites/Furniture/furniture_shopping_cart.png", new Vector2(17.2f, 11.1f), new Vector2(1.2f, 1.2f), 32f, "Props", 1);
        PlaceSprite(propsRoot, "Story2_VendingMachine", "Assets/Sprites/Furniture/furniture_vending_machine.png", new Vector2(16.9f, 12.6f), new Vector2(1.0f, 1.4f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Story2_Freezer", "Assets/Sprites/Furniture/furniture_freezer_supermarket.png", new Vector2(19.6f, 21.1f), new Vector2(2.4f, 1.1f), 0f, "Props", 1);
        Vector2[] shopBloodTrail =
        {
            new Vector2(16.8f, 15.1f), new Vector2(18.0f, 15.6f), new Vector2(19.4f, 16.4f),
            new Vector2(21.0f, 17.1f), new Vector2(25.8f, 16.7f), new Vector2(27.6f, 16.2f)
        };
        for (int i = 0; i < shopBloodTrail.Length; i++)
            PlaceSprite(decalsRoot, "Story2_BloodDrop_" + i, "Assets/Sprites/Floors/floor_blood_drop_small.png",
                shopBloodTrail[i], new Vector2(0.45f, 0.45f), i * 53f, "Floor", 3, new Color(0.85f, 0.85f, 0.85f, 0.85f));

        // Story 3: Shop Counter "Last Stand"
        PlaceSprite(propsRoot, "Story3_Computer", "Assets/Sprites/Furniture/furniture_computer_retro.png", new Vector2(22.8f, 18.6f), new Vector2(0.85f, 0.9f), 0f, "Props", 3);
        PlaceSprite(propsRoot, "Story3_FireExt", "Assets/Sprites/Furniture/furniture_fire_extinguisher_01.png", new Vector2(28.3f, 18.8f), new Vector2(0.6f, 0.9f), 0f, "Props", 1);
        PlaceSprite(decalsRoot, "Story3_BloodPuddle", "Assets/Sprites/Floors/floor_blood_puddle_01.png", new Vector2(24.6f, 20.6f), new Vector2(1.7f, 1.3f), 12f, "Floor", 3, new Color(0.85f, 0.85f, 0.85f, 0.9f));
        PlaceSprite(decalsRoot, "Story3_FallenBody_1", "Assets/Sprites/player/zombie.png", new Vector2(24.4f, 20.8f), new Vector2(0.95f, 0.65f), -78f, "Props", 1, new Color(0.55f, 0.50f, 0.50f, 1f));
        PlaceSprite(decalsRoot, "Story3_DroppedKnife", "Assets/Sprites/Items/item_knife_hunting.png", new Vector2(25.3f, 20.4f), new Vector2(0.48f, 0.48f), 40f, "Items", 2);
        PlaceSprite(decalsRoot, "Story3_DroppedFlashlight", "Assets/Sprites/Items/item_flashlight.png", new Vector2(23.7f, 20.3f), new Vector2(0.48f, 0.48f), -25f, "Items", 2);
        PlaceSprite(decalsRoot, "Story3_Bandage", "Assets/Sprites/Items/item_bandage.png", new Vector2(25.0f, 21.1f), new Vector2(0.45f, 0.38f), 15f, "Items", 2);

        // Story 4: Storeroom NW Breather Nook
        PlaceSprite(decalsRoot, "Story4_Rug", "Assets/Sprites/Floors/floor_rug_brown_dirty.png", new Vector2(31.4f, 20.5f), new Vector2(2.2f, 1.8f), 0f, "Floor", 2, Color.white);
        PlaceSprite(propsRoot, "Story4_Desk", "Assets/Sprites/Furniture/furniture_desk_office.png", new Vector2(31.2f, 21.1f), new Vector2(1.8f, 1.1f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Story4_Chair", "Assets/Sprites/Furniture/furniture_chair_wooden.png", new Vector2(31.2f, 19.9f), new Vector2(0.65f, 0.85f), 180f, "Props", 1);
        PlaceSprite(propsRoot, "Story4_Radio", "Assets/Sprites/Furniture/furniture_radio_old.png", new Vector2(30.7f, 21.2f), new Vector2(0.65f, 0.55f), 0f, "Props", 2);
        PlaceSprite(propsRoot, "Story4_CannedFood", "Assets/Sprites/Items/item_canned_food.png", new Vector2(31.8f, 21.1f), new Vector2(0.38f, 0.48f), 0f, "Props", 2);
        PlaceSprite(propsRoot, "Story4_HangingLamp", "Assets/Sprites/Van/van_work_lamp.png", new Vector2(31.2f, 20.8f), new Vector2(0.45f, 0.8f), 0f, "Props", 3);

        // Story 5: Storeroom NE Barricade
        PlaceSprite(propsRoot, "Story5_Pallets", "Assets/Sprites/Furniture/furniture_pallets_stack.png", new Vector2(38.2f, 21.2f), new Vector2(1.6f, 1.1f), 8f, "Props", 1);
        PlaceSprite(propsRoot, "Story5_BoardedCrate", "Assets/Sprites/Containers/container_crate_wooden_boarded.png", new Vector2(40.9f, 21.0f), new Vector2(1.1f, 1.2f), -6f, "Props", 1);
        PlaceSprite(propsRoot, "Story5_OpenLocker", "Assets/Sprites/Containers/container_locker_metal_open.png", new Vector2(41.1f, 16.5f), new Vector2(0.8f, 1.5f), 0f, "Props", 1);
        PlaceSprite(decalsRoot, "Story5_BloodPuddle", "Assets/Sprites/Floors/floor_blood_puddle_02.png", new Vector2(37.6f, 20.3f), new Vector2(1.4f, 1.1f), -20f, "Floor", 3, new Color(0.85f, 0.85f, 0.85f, 0.85f));
        PlaceLightPool(decalsRoot, "Story5_LampRipple", new Vector2(36.0f, 15.5f), new Vector2(1.9f, 1.9f), new Color(0.75f, 0.95f, 0.88f, 0.14f));

        // Story 6: Garage & Inspection Pit
        PlaceSprite(propsRoot, "Story6_Workbench", "Assets/Sprites/Furniture/furniture_workbench_garage.png", new Vector2(38.8f, 8.2f), new Vector2(2.2f, 1.3f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Story6_TireRack", "Assets/Sprites/Furniture/furniture_tire_rack.png", new Vector2(41.0f, 6.1f), new Vector2(1.4f, 1.5f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Story6_Generator", "Assets/Sprites/Furniture/furniture_generator_industrial.png", new Vector2(17.4f, 1.9f), new Vector2(1.8f, 1.3f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Story6_Toolbox", "Assets/Sprites/Containers/container_toolbox_red.png", new Vector2(36.8f, 8.1f), new Vector2(0.85f, 0.75f), -12f, "Props", 2);
        PlaceSprite(propsRoot, "Story6_Barrel_1", "Assets/Sprites/Containers/container_barrel_metal_blue.png", new Vector2(41.0f, 4.2f), new Vector2(0.85f, 1.1f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Story6_BreakerBox", "Assets/Sprites/Furniture/furniture_breaker_box.png", new Vector2(28.0f, 8.6f), new Vector2(0.85f, 1.0f), 0f, "Props", 2, visualCfg.interactiveTint);
        PlaceSprite(propsRoot, "Story6_SparkWires", "Assets/Sprites/Traps/trap_live_wires_sparking.png", new Vector2(28.0f, 3.0f), new Vector2(1.1f, 0.8f), 10f, "Floor", 3);
        PlaceSprite(propsRoot, "Story6_FireExt", "Assets/Sprites/Furniture/furniture_fire_extinguisher_02.png", new Vector2(16.7f, 6.2f), new Vector2(0.6f, 0.9f), 0f, "Props", 1);
        PlaceSprite(propsRoot, "Story6_Manhole", "Assets/Sprites/Floors/floor_manhole_grate_01.png", new Vector2(33.5f, 2.2f), new Vector2(1.2f, 1.1f), 0f, "Floor", 2);
        PlaceSprite(decalsRoot, "Story6_OilStain", "Assets/Sprites/Floors/floor_concrete_stained.png", new Vector2(20.5f, 5.2f), new Vector2(2.4f, 1.8f), 10f, "Floor", 2, new Color(0.55f, 0.55f, 0.55f, 0.55f));
        PlaceSprite(decalsRoot, "Story6_PitBlood", "Assets/Sprites/Floors/floor_blood_puddle_01.png", new Vector2(23.2f, 3.8f), new Vector2(1.8f, 1.3f), 45f, "Floor", 3, new Color(0.85f, 0.85f, 0.85f, 0.9f));
        PlaceSprite(decalsRoot, "Story6_FallenBody_2", "Assets/Sprites/player/zombie.png", new Vector2(23.1f, 3.7f), new Vector2(0.95f, 0.65f), 68f, "Props", 1, new Color(0.52f, 0.48f, 0.48f, 1f));
        PlaceSprite(decalsRoot, "Story6_GlassShard_1", "Assets/Sprites/Traps/trap_glass_shard_02.png", new Vector2(27.6f, 2.6f), new Vector2(0.45f, 0.45f), 20f, "Floor", 3);
        PlaceSprite(decalsRoot, "Story6_GlassShard_2", "Assets/Sprites/Traps/trap_glass_shard_04.png", new Vector2(28.4f, 3.3f), new Vector2(0.45f, 0.45f), -35f, "Floor", 3);
        PlaceLightPool(decalsRoot, "Story6_BrokenLampRipple", new Vector2(28.0f, 3.0f), new Vector2(2.2f, 2.2f), new Color(0.80f, 0.94f, 1f, 0.16f));
        Vector2[] pitBloodTrail = { new Vector2(20.8f, 5.6f), new Vector2(21.6f, 5.0f), new Vector2(22.4f, 4.4f) };
        for (int i = 0; i < pitBloodTrail.Length; i++)
            PlaceSprite(decalsRoot, "Story6_BloodDrop_" + i, "Assets/Sprites/Floors/floor_blood_drop_small.png",
                pitBloodTrail[i], new Vector2(0.45f, 0.45f), i * 67f, "Floor", 3);

        // Readable Notes (4)
        var notesRoot = Child(root, "Notes");
        PlaceNote(notesRoot, "Note_Attendant", note1, new Vector2(10.2f, 8.8f));
        PlaceNote(notesRoot, "Note_CashierLog", note2, new Vector2(23.2f, 19.6f));
        PlaceNote(notesRoot, "Note_Storekeeper", note3, new Vector2(31.6f, 19.8f));
        PlaceNote(notesRoot, "Note_Mechanic", note4, new Vector2(37.4f, 7.6f));

        // Ambient Sound Zones (4)
        var ambRoot = Child(root, "AmbientZones");
        PlaceAmbient(ambRoot, "Ambient_Forecourt", ambForecourt, new Vector2(8.0f, 12.0f));
        PlaceAmbient(ambRoot, "Ambient_Shop", ambShop, new Vector2(22.5f, 16.0f));
        PlaceAmbient(ambRoot, "Ambient_Storeroom", ambStore, new Vector2(36.0f, 16.0f));
        PlaceAmbient(ambRoot, "Ambient_Garage", ambGarage, new Vector2(29.0f, 5.0f));

        // Scripted Sound Events (3)
        var evRoot = Child(root, "ScriptedEvents");
        PlaceScriptedEvent(evRoot, "Event_ForecourtClatter", evCanopy, new Vector2(13.5f, 15.0f), new Vector2(10.5f, 4.5f));
        PlaceScriptedEvent(evRoot, "Event_StoreroomShelfCrash", evStore, new Vector2(24.5f, 15.0f), new Vector2(34.5f, 15.5f));
        PlaceScriptedEvent(evRoot, "Event_GarageDoorSlam", evGarage, new Vector2(36.0f, 7.5f), new Vector2(17.0f, 4.5f));

        // ---- 5. CRITICAL DIAGNOSTIC FIX: Target ALL Sorting Layers on EVERY Light2D & ShadowCaster2D ----
        FixAllLightsAndShadowsTargetLayers();

        // ---- 6. Validate ----
        ValidateDressing(root);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("GasStation visual polish & dressing complete.");
    }

    // ---------------- Problem A: Sorting layers, Light2D targets, VisionConfig ----------------

    static void EnsureOrderedSortingLayers()
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets == null || assets.Length == 0) return;
        var so = new SerializedObject(assets[0]);
        var layersProp = so.FindProperty("m_SortingLayers");
        if (layersProp == null) return;

        // Preserve existing uniqueIDs so existing references never break
        var existingIds = new Dictionary<string, int>();
        for (int i = 0; i < layersProp.arraySize; i++)
        {
            var e = layersProp.GetArrayElementAtIndex(i);
            string n = e.FindPropertyRelative("name").stringValue;
            int id = e.FindPropertyRelative("uniqueID").intValue;
            if (!existingIds.ContainsKey(n)) existingIds[n] = id;
        }

        string[] desired = { "Default", "Floor", "Walls", "Props", "Items", "Characters", "Effects" };
        layersProp.arraySize = desired.Length;
        for (int i = 0; i < desired.Length; i++)
        {
            string n = desired[i];
            var e = layersProp.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("name").stringValue = n;
            int uid = n == "Default" ? 0 : (existingIds.TryGetValue(n, out int oldId) ? oldId : (Mathf.Abs(n.GetHashCode()) | 1));
            e.FindPropertyRelative("uniqueID").intValue = uid;
            e.FindPropertyRelative("locked").boolValue = false;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void FixVisionConfigAmbient()
    {
        var vc = AssetDatabase.LoadAssetAtPath<VisionConfig>("Assets/Configs/VisionConfig.asset");
        if (vc != null)
        {
            var so = new SerializedObject(vc);
            var ambI = so.FindProperty("ambientIntensity");
            var ambC = so.FindProperty("ambientColor");
            if (ambI != null) ambI.floatValue = visualCfg.minAmbientIntensity;
            if (ambC != null) ambC.colorValue = visualCfg.ambientColor;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(vc);
        }

        var pv = Object.FindFirstObjectByType<PlayerVision>();
        if (pv != null)
        {
            pv.ApplyConfig();
            EditorUtility.SetDirty(pv);
        }
    }

    static void FixAllLightsAndShadowsTargetLayers()
    {
        var allLayers = SortingLayer.layers;
        int lightCount = 0;
        foreach (var l in Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(l);
            var prop = so.FindProperty("m_ApplyToSortingLayers");
            if (prop != null)
            {
                prop.arraySize = allLayers.Length;
                for (int i = 0; i < allLayers.Length; i++)
                    prop.GetArrayElementAtIndex(i).intValue = allLayers[i].id;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(l);
                lightCount++;
            }
        }

        int shadowCount = 0;
        foreach (var sc in Object.FindObjectsByType<ShadowCaster2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(sc);
            var prop = so.FindProperty("m_ApplyToSortingLayers");
            if (prop != null)
            {
                prop.arraySize = allLayers.Length;
                for (int i = 0; i < allLayers.Length; i++)
                    prop.GetArrayElementAtIndex(i).intValue = allLayers[i].id;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(sc);
                shadowCount++;
            }
        }

        Debug.Log($"[Light2D Fix] Updated Target Sorting Layers ({allLayers.Length} layers) on {lightCount} Light2D and {shadowCount} ShadowCaster2D components.");
    }

    static void FixCharacterSortingLayers()
    {
        var player = GameObject.Find("Player");
        if (player != null)
        {
            foreach (var sr in player.GetComponentsInChildren<SpriteRenderer>(true))
            {
                sr.sortingLayerName = "Characters";
                if (litMat != null) sr.sharedMaterial = litMat;
                EditorUtility.SetDirty(sr);
            }
        }

        var zRoot = GameObject.Find("GS_Zombies");
        if (zRoot != null)
        {
            foreach (var sr in zRoot.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr.gameObject.name.Contains("Alert") || sr.gameObject.name.Contains("Icon") || sr.gameObject.name.Contains("Mark"))
                    sr.sortingLayerName = "Effects";
                else
                    sr.sortingLayerName = "Characters";
                if (litMat != null && sr.sortingLayerName == "Characters") sr.sharedMaterial = litMat;
                EditorUtility.SetDirty(sr);
            }
        }
    }

    // ---------------- Problem B: Weighted Sprite Floors + Edge Grime + Sprite Walls/Doors ----------------

    static void EnsureTilePpu(string spritePath, float ppu)
    {
        var imp = AssetImporter.GetAtPath(spritePath) as TextureImporter;
        if (imp == null) return;
        if (Mathf.Abs(imp.spritePixelsPerUnit - ppu) > 0.5f)
        {
            imp.spritePixelsPerUnit = ppu;
            imp.SaveAndReimport();
        }
    }

    static Sprite LoadTileSprite(string path, float ppu = 288f)
    {
        EnsureTilePpu(path, ppu);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static WeightedFloorTile MakeWeightedTile(string name, int seed, params (string path, float weight, Color tint, bool rot90)[] entries)
    {
        var asset = LoadOrCreate<WeightedFloorTile>(FloorTileDir + name + ".asset");
        asset.seed = seed;
        asset.colliderType = Tile.ColliderType.None;
        asset.variants.Clear();
        foreach (var e in entries)
        {
            var sp = LoadTileSprite(e.path, visualCfg.tilemapSpritePpu);
            if (sp == null) continue;
            asset.variants.Add(new WeightedFloorTile.Variant
            {
                sprite = sp,
                weight = e.weight,
                tint = e.tint,
                allowRandom90Rotation = e.rot90
            });
        }
        EditorUtility.SetDirty(asset);
        return asset;
    }

    static void RebuildFloorsWallsDoorsWithSprites()
    {
        var gridGo = GameObject.Find("GS_Grid");
        if (gridGo == null) { Debug.LogError("GS_Grid not found"); return; }

        var floorTm = gridGo.transform.Find("Floor")?.GetComponent<Tilemap>();
        var doorsTm = gridGo.transform.Find("Doors")?.GetComponent<Tilemap>();
        var wallsTm = gridGo.transform.Find("Walls")?.GetComponent<Tilemap>();
        if (floorTm == null) { Debug.LogError("GS_Grid/Floor Tilemap not found"); return; }

        // Configure TilemapRenderers
        ConfigureTilemapRenderer(floorTm, "Floor", 0);
        if (doorsTm != null) ConfigureTilemapRenderer(doorsTm, "Walls", 0);
        if (wallsTm != null) ConfigureTilemapRenderer(wallsTm, "Walls", 1);

        // Weighted floor tiles
        var wtAsphalt = MakeWeightedTile("WeightedFloor_Asphalt", 11,
            ("Assets/Sprites/Floors/floor_asphalt_cracked.png", 65f, visualCfg.asphaltBaseTint, true),
            ("Assets/Sprites/Floors/floor_concrete_stained.png", 20f, new Color(0.42f, 0.44f, 0.48f, 1f), true),
            ("Assets/Sprites/Floors/floor_concrete_cracked.png", 10f, new Color(0.45f, 0.47f, 0.50f, 1f), true),
            ("Assets/Sprites/Floors/floor_dirt_grass.png", 5f, new Color(0.58f, 0.58f, 0.55f, 1f), true));

        var wtRoadLine = MakeWeightedTile("WeightedFloor_RoadLine", 19,
            ("Assets/Sprites/Floors/floor_road_asphalt_dashed.png", 100f, visualCfg.asphaltBaseTint, false));

        var wtCanopy = MakeWeightedTile("WeightedFloor_Canopy", 23,
            ("Assets/Sprites/Floors/floor_concrete_smooth.png", 55f, visualCfg.canopyBaseTint, true),
            ("Assets/Sprites/Floors/floor_concrete_cracked.png", 25f, visualCfg.canopyBaseTint, true),
            ("Assets/Sprites/Floors/floor_concrete_stained.png", 20f, new Color(0.80f, 0.80f, 0.78f, 1f), true));

        var wtShop = MakeWeightedTile("WeightedFloor_Shop", 31,
            ("Assets/Sprites/Floors/floor_tile_checkered_dirty.png", 72f, visualCfg.shopFloorTint, false),
            ("Assets/Sprites/Floors/floor_tile_hospital_mint.png", 14f, new Color(0.76f, 0.80f, 0.78f, 1f), false),
            ("Assets/Sprites/Floors/floor_concrete_stained.png", 14f, new Color(0.78f, 0.80f, 0.78f, 1f), true));

        var wtStore = MakeWeightedTile("WeightedFloor_Storeroom", 47,
            ("Assets/Sprites/Floors/floor_linoleum_dirty.png", 55f, visualCfg.storeroomFloorTint, false),
            ("Assets/Sprites/Floors/floor_concrete_cracked.png", 25f, new Color(0.76f, 0.74f, 0.70f, 1f), true),
            ("Assets/Sprites/Floors/floor_concrete_stained.png", 20f, new Color(0.72f, 0.70f, 0.66f, 1f), true));

        var wtGarage = MakeWeightedTile("WeightedFloor_Garage", 59,
            ("Assets/Sprites/Floors/floor_concrete_smooth.png", 45f, visualCfg.garageFloorTint, true),
            ("Assets/Sprites/Floors/floor_concrete_cracked.png", 30f, visualCfg.garageFloorTint, true),
            ("Assets/Sprites/Floors/floor_concrete_stained.png", 25f, new Color(0.64f, 0.64f, 0.65f, 1f), true));

        var wtPit = MakeWeightedTile("WeightedFloor_Pit", 71,
            ("Assets/Sprites/Floors/floor_metal_grate_01.png", 50f, visualCfg.pitGrateTint, false),
            ("Assets/Sprites/Floors/floor_metal_grate_02.png", 50f, visualCfg.pitGrateTint, false));

        var wtEdgeGrime = MakeWeightedTile("WeightedFloor_EdgeGrime", 83,
            ("Assets/Sprites/Floors/floor_concrete_stained.png", 100f, visualCfg.edgeGrimeTint, true));

        // Paint floor tilemap with sprite-based weighted tiles (no solid-color fills left!)
        FillRect(floorTm, wtAsphalt, 0, 0, 44, 24);
        FillRect(floorTm, wtRoadLine, 1, 0, 2, 24);
        FillRect(floorTm, wtCanopy, 4, 4, 14, 13);
        FillRect(floorTm, wtShop, 16, 10, 29, 22);
        FillRect(floorTm, wtStore, 30, 10, 42, 22);
        FillRect(floorTm, wtGarage, 16, 1, 42, 9);
        FillRect(floorTm, wtPit, 22, 3, 30, 5);
        floorTm.RefreshAllTiles();
        EditorUtility.SetDirty(floorTm);

        // Edge grime tilemap along interior wall bases
        var edgeTrans = gridGo.transform.Find("FloorEdges");
        Tilemap edgeTm;
        if (edgeTrans == null)
        {
            var go = new GameObject("FloorEdges");
            go.transform.SetParent(gridGo.transform, false);
            edgeTm = go.AddComponent<Tilemap>();
            go.AddComponent<TilemapRenderer>();
        }
        else
        {
            edgeTm = edgeTrans.GetComponent<Tilemap>();
            edgeTm.ClearAllTiles();
        }
        ConfigureTilemapRenderer(edgeTm, "Floor", 1);

        if (wallsTm != null)
        {
            // Place subtle edge grime on walkable interior floor cells adjacent to walls
            for (int x = 16; x < 42; x++)
            {
                for (int y = 1; y < 22; y++)
                {
                    if (wallsTm.HasTile(new Vector3Int(x, y, 0))) continue;
                    bool nearWall = wallsTm.HasTile(new Vector3Int(x + 1, y, 0)) ||
                                    wallsTm.HasTile(new Vector3Int(x - 1, y, 0)) ||
                                    wallsTm.HasTile(new Vector3Int(x, y + 1, 0)) ||
                                    wallsTm.HasTile(new Vector3Int(x, y - 1, 0));
                    if (nearWall)
                        edgeTm.SetTile(new Vector3Int(x, y, 0), wtEdgeGrime);
                }
            }
            edgeTm.RefreshAllTiles();
            EditorUtility.SetDirty(edgeTm);
        }

        // Upgrade Wall, Window, Door tile assets from Square.png to real sprites
        UpgradeSimpleTile("Assets/Data/GasStation/Tiles/Tile_Wall.asset", "Assets/Sprites/Walls/wall_concrete_straight_01.png", 260f, new Color(0.78f, 0.80f, 0.84f, 1f));
        UpgradeSimpleTile("Assets/Data/GasStation/Tiles/Tile_Window.asset", "Assets/Sprites/Walls/wall_concrete_window_01.png", 260f, new Color(0.85f, 0.94f, 1.0f, 1f));
        UpgradeSimpleTile("Assets/Data/GasStation/Tiles/Tile_Door.asset", "Assets/Sprites/Doors/door_metal_closed_01.png", 200f, visualCfg.interactiveTint);
        if (wallsTm != null) wallsTm.RefreshAllTiles();
        if (doorsTm != null) doorsTm.RefreshAllTiles();
    }

    static void ConfigureTilemapRenderer(Tilemap tm, string sortingLayer, int order)
    {
        var tr = tm.GetComponent<TilemapRenderer>();
        if (tr == null) return;
        tr.mode = TilemapRenderer.Mode.Chunk;
        tr.sortingLayerName = sortingLayer;
        tr.sortingOrder = order;
        if (litMat != null) tr.sharedMaterial = litMat;
        EditorUtility.SetDirty(tr);
    }

    static void UpgradeSimpleTile(string tileAssetPath, string spritePath, float ppu, Color color)
    {
        var t = AssetDatabase.LoadAssetAtPath<Tile>(tileAssetPath);
        if (t == null) return;
        var sp = LoadTileSprite(spritePath, ppu);
        if (sp == null) return;
        t.sprite = sp;
        t.color = color;
        EditorUtility.SetDirty(t);
    }

    static void FillRect(Tilemap tm, TileBase tile, int x0, int y0, int x1, int y1)
    {
        for (int x = x0; x < x1; x++)
            for (int y = y0; y < y1; y++)
                tm.SetTile(new Vector3Int(x, y, 0), tile);
    }

    // ---------------- Problem C: Replace colored squares on Props, Loot, Traps ----------------

    static void ReplaceExistingPropPlaceholders()
    {
        var propsRoot = GameObject.Find("GS_Props");
        if (propsRoot == null) return;

        // Disable colored-square SpriteRenderers on GS_Props (colliders & ShadowCaster2D remain 100% intact;
        // crisp sprite visuals are rendered in GS_Dressing/PropSpriteOverlays on Props layer).
        foreach (var sr in propsRoot.GetComponentsInChildren<SpriteRenderer>(true))
        {
            sr.enabled = false;
            EditorUtility.SetDirty(sr);
        }
    }

    static void ReplaceLootContainerPlaceholders()
    {
        var lootRoot = GameObject.Find("GS_Loot");
        if (lootRoot == null) return;

        foreach (var lc in lootRoot.GetComponentsInChildren<LootContainer>(true))
        {
            string n = lc.gameObject.name;
            string spritePath = "Assets/Sprites/Containers/container_crate_wooden.png";
            Vector2 targetSize = new Vector2(1.0f, 1.0f);

            if (n.Contains("Cash_Drawer"))
            {
                spritePath = "Assets/Sprites/Containers/container_safe_small.png";
                targetSize = new Vector2(0.95f, 0.75f);
            }
            else if (n.Contains("Locker"))
            {
                spritePath = "Assets/Sprites/Containers/container_locker_metal_open.png";
                targetSize = new Vector2(1.1f, 1.25f);
            }
            else if (n.Contains("WireFuse"))
            {
                spritePath = "Assets/Sprites/Containers/container_cabinet_wooden.png";
                targetSize = new Vector2(0.95f, 1.05f);
            }
            else if (n.Contains("PlugFilter"))
            {
                spritePath = "Assets/Sprites/Containers/container_toolbox_red.png";
                targetSize = new Vector2(0.95f, 0.85f);
            }
            else if (n.Contains("BoltOil"))
            {
                spritePath = "Assets/Sprites/Containers/container_chest_metal_rusty.png";
                targetSize = new Vector2(1.0f, 0.85f);
            }
            else if (n.Contains("BeltHose"))
            {
                spritePath = "Assets/Sprites/Containers/container_crate_wooden_boarded.png";
                targetSize = new Vector2(0.95f, 0.95f);
            }
            else if (n.Contains("Store_Fuel"))
            {
                spritePath = "Assets/Sprites/Containers/container_crate_wooden.png";
                targetSize = new Vector2(1.15f, 0.95f);
            }

            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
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
                    lc.transform.localScale = new Vector3(targetSize.x / b.x, targetSize.y / b.y, 1f);

                var bc = lc.GetComponent<BoxCollider2D>();
                if (bc != null)
                {
                    bc.size = b;
                    EditorUtility.SetDirty(bc);
                }

                // Add subtle warm interactive floor halo (no extra Light2D!)
                EnsureInteractiveHalo(lc.transform, b);
                EditorUtility.SetDirty(sr);
                EditorUtility.SetDirty(lc.transform);
            }
        }
    }

    static void EnsureInteractiveHalo(Transform parent, Vector2 spriteBounds)
    {
        var existing = parent.Find("InteractiveHalo");
        GameObject haloGo = existing != null ? existing.gameObject : new GameObject("InteractiveHalo");
        haloGo.transform.SetParent(parent, false);
        haloGo.transform.localPosition = Vector3.zero;
        haloGo.transform.localRotation = Quaternion.identity;

        var sr = haloGo.GetComponent<SpriteRenderer>();
        if (sr == null) sr = haloGo.AddComponent<SpriteRenderer>();
        sr.sprite = circleSprite;
        sr.color = visualCfg.interactiveHaloColor;
        sr.sortingLayerName = "Items";
        sr.sortingOrder = 0;
        if (litMat != null) sr.sharedMaterial = litMat;

        Vector2 cb = circleSprite != null ? (Vector2)circleSprite.bounds.size : Vector2.one;
        float k = visualCfg.interactiveHaloScale;
        haloGo.transform.localScale = new Vector3((spriteBounds.x * k) / cb.x, (spriteBounds.y * k) / cb.y, 1f);
        EditorUtility.SetDirty(haloGo);
    }

    static void ReplaceTrapPlaceholders()
    {
        var trapsRoot = GameObject.Find("GS_Traps");
        if (trapsRoot == null) return;

        foreach (var trap in trapsRoot.GetComponentsInChildren<Trap>(true))
        {
            if (trap.visual == null || trap.data == null) continue;
            var sr = trap.visual.GetComponent<SpriteRenderer>();
            if (sr == null) continue;

            string n = trap.gameObject.name;
            string spritePath = null;
            Color idleCol = trap.data.idleColor;

            if (n.Contains("BrokenGlass"))
            {
                spritePath = "Assets/Sprites/Traps/trap_broken_glass_scatter.png";
                idleCol = new Color(0.92f, 0.96f, 1.0f, 0.92f);
            }
            else if (n.Contains("FuelPuddle"))
            {
                spritePath = "Assets/Sprites/Traps/trap_water_puddle.png";
                idleCol = new Color(0.45f, 0.36f, 0.22f, 0.92f);
            }
            else if (n.Contains("Tripwire"))
            {
                spritePath = "Assets/Sprites/Traps/trap_barbed_wire_coil_01.png";
                idleCol = new Color(1.0f, 0.95f, 0.85f, 0.95f);
            }

            if (spritePath != null)
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                if (sp != null)
                {
                    sr.sprite = sp;
                    sr.sortingLayerName = "Items";
                    sr.sortingOrder = 1;
                    sr.color = idleCol;
                    if (litMat != null) sr.sharedMaterial = litMat;

                    trap.data.idleColor = idleCol;
                    EditorUtility.SetDirty(trap.data);
                    EditorUtility.SetDirty(sr);
                }
            }
        }
    }

    // ---------------- Lamps, Props, Notes, Ambient, Events ----------------

    static void UpgradeExistingLamp(string lampName, LightFlickerData data, float phase)
    {
        var go = GameObject.Find(lampName);
        if (go == null) return;
        var lf = go.GetComponent<LightFlicker>();
        if (lf == null) lf = go.AddComponent<LightFlicker>();
        lf.data = data;
        lf.phaseOffset = phase;
        EditorUtility.SetDirty(go);
    }

    static void AddLight(Transform parent, string name, Vector2 pos, LightFlickerData data, float phase, float radiusOverride = 0f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = data.lightColor;
        l.intensity = data.pattern == LightFlickerPattern.Dead ? 0f : data.maxIntensity;
        l.pointLightOuterRadius = radiusOverride > 0.1f ? radiusOverride : data.outerRadius;
        l.pointLightInnerRadius = data.innerRadius;
        l.shadowsEnabled = data.shadowsEnabled;
        l.shadowIntensity = data.shadowIntensity;
        l.enabled = data.pattern != LightFlickerPattern.Dead;

        var lf = go.AddComponent<LightFlicker>();
        lf.data = data;
        lf.phaseOffset = phase;
        lf.radiusOverride = radiusOverride;
    }

    static void PlaceSprite(Transform parent, string name, string spritePath, Vector2 pos, Vector2 worldSize, float rotDeg,
        string sortingLayer, int sortingOrder, Color? tint = null)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (sp == null)
        {
            Debug.LogWarning("Sprite not found for dressing: " + spritePath);
            return;
        }
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = sortingOrder;
        sr.color = tint ?? Color.white;
        if (litMat != null) sr.sharedMaterial = litMat;

        Vector2 b = sp.bounds.size;
        if (b.x > 0.001f && b.y > 0.001f)
            go.transform.localScale = new Vector3(worldSize.x / b.x, worldSize.y / b.y, 1f);
    }

    static void PlaceLightPool(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = circleSprite != null ? circleSprite : squareSprite;
        sr.sortingLayerName = "Effects";
        sr.sortingOrder = 0;
        sr.color = color;
        if (litMat != null) sr.sharedMaterial = litMat;
        Vector2 b = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
        go.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1f);
    }

    static void PlaceNote(Transform parent, string name, NoteData data, Vector2 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);

        // No dedicated paper-note sprite in catalog; use small warm paper card + warm halo so it is readable and distinct.
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = squareSprite;
        sr.color = new Color(0.98f, 0.93f, 0.76f, 1f);
        sr.sortingLayerName = "Items";
        sr.sortingOrder = 3;
        if (litMat != null) sr.sharedMaterial = litMat;
        Vector2 b = squareSprite != null ? (Vector2)squareSprite.bounds.size : Vector2.one;
        go.transform.localScale = new Vector3(0.42f / b.x, 0.30f / b.y, 1f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-15f, 15f));

        EnsureInteractiveHalo(go.transform, b * 1.15f);

        var note = go.AddComponent<ReadableNote>();
        note.data = data;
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

    static void ValidateDressing(Transform root)
    {
        int badMat = 0, squareLeft = 0;
        var squareNames = new List<string>();
        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!sr.enabled) continue;
            if (sr.sharedMaterial == null || sr.sharedMaterial.name == "Sprites-Default") badMat++;
            if (sr.sprite == squareSprite)
            {
                squareLeft++;
                squareNames.Add(sr.gameObject.name);
            }
        }
        Debug.Log($"[Visual Validation] Enabled SpriteRenderers with Sprites-Default/null material: {badMat}. Remaining Square.png renderers: {squareLeft} ({string.Join(", ", squareNames)}).");
    }

    // ---- helpers ----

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

    static LightFlickerData MakeLight(string file, System.Action<LightFlickerData> setup)
    {
        var d = LoadOrCreate<LightFlickerData>(LightsDir + file + ".asset");
        setup(d);
        EditorUtility.SetDirty(d);
        return d;
    }

    static NoteData MakeNote(string file, string title, string body)
    {
        var n = LoadOrCreate<NoteData>(NotesDir + file + ".asset");
        n.noteId = file;
        n.title = title;
        n.body = body;
        n.interactRange = 1.7f;
        n.promptText = "Нажмите E — прочитать записку";
        EditorUtility.SetDirty(n);
        return n;
    }

    static AmbientZoneData MakeAmbient(string file, string zoneName, AmbientSoundKind kind, float vol, float radius,
        bool looping, float minInt = 4f, float maxInt = 10f)
    {
        var a = LoadOrCreate<AmbientZoneData>(AmbientDir + file + ".asset");
        a.zoneName = zoneName;
        a.soundKind = kind;
        a.volume = vol;
        a.radius = radius;
        a.looping = looping;
        a.oneShotIntervalMin = minInt;
        a.oneShotIntervalMax = maxInt;
        EditorUtility.SetDirty(a);
        return a;
    }

    static ScriptedSoundEventData MakeEvent(string file, string desc, float soundRadius, float triggerRadius,
        float delay, float volume, string vfxId, string hint)
    {
        var e = LoadOrCreate<ScriptedSoundEventData>(EventsDir + file + ".asset");
        e.eventId = file;
        e.description = desc;
        e.soundRadius = soundRadius;
        e.triggerRadius = triggerRadius;
        e.delaySeconds = delay;
        e.audioVolume = volume;
        e.vfxId = vfxId;
        e.subtitleHint = hint;
        EditorUtility.SetDirty(e);
        return e;
    }

    static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }
}
