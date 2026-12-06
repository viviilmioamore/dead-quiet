using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Creates the city map assets (GDD 5.2 / 5.3): 9 BuildingData, MapVisibilityData, the fuel canister item.
// Existing assets are never overwritten. Menu: DeadQuiet > Create Map Data
public static class MapDataBuilder
{
    const string Dir = "Assets/Data/Map/";
    const string BuildingsDir = "Assets/Data/Map/Buildings/";
    const string VisibilityPath = "Assets/Data/Map/MapVisibilityData.asset";
    const string ItemsDir = "Assets/Data/Items/";
    const string RaidStub = "Prototype";

    [MenuItem("DeadQuiet/Create Map Data")]
    public static void Menu() { EnsureMapData(); }

    [MenuItem("DeadQuiet/Reset Map Progress")]
    public static void ResetProgress()
    {
        MapState.ResetProgress();
        TutorialHints.ResetAll();
        Debug.Log("Map progress and tutorial hints reset.");
    }

    public static MapVisibilityData EnsureMapData()
    {
        System.IO.Directory.CreateDirectory(BuildingsDir);

        var fuel = Fuel();

        // Portfolio Scope table: id, name, difficulty, district, icon pos, fuel, main goal item file, unlock level, intel
        var azs = Building("azs", "АЗС «Северная»", "Обучающая", "Район стоянки", new Vector2(0.15f, 0.28f), 0, "FuelCanister", 0,
            "Тихое место для первого выхода.\nУ входа возможна растяжка с банками.");
        var market = Building("market", "Супермаркет «Март-24»", "Низкая", "Район стоянки", new Vector2(0.33f, 0.15f), 0, "CarBattery", 0,
            "Узкие ряды и много укрытий.\nНа складской двери сигнализация.");
        var panel = Building("panelka", "Жилой дом «Панелька»", "Низкая–Средняя", "Жилой квартал", new Vector2(0.62f, 0.30f), 1, "HighwayKeycard", 1,
            "Много этажей, сломанные ступени, запертые двери.\nНа крыше замечен военный пост.");
        var service = Building("autoservice", "Городской автосервис", "Средняя", "Жилой квартал", new Vector2(0.86f, 0.15f), 1, "Turbocharger", 1,
            "Масляные пятна скользкие.\nУ подъёмников патрулируют механики.");
        var hospital = Building("hospital", "Городская больница", "Средняя", "Центр", new Vector2(0.15f, 0.64f), 1, "SteelPlates", 2,
            "Длинные коридоры, мало укрытий.\nВ подвале запертая ремонтная мастерская.");
        var blockpost = Building("blockpost", "Шоссе 66: Блокпост", "Финал", "Шоссе 66", new Vector2(0.50f, 0.90f), 1, null, 3,
            "Открытая трасса и волны зомби.\nНужны 100% ремонта, ключ-карта шоссе и канистра топлива.");

        var existing = AssetDatabase.LoadAssetAtPath<MapVisibilityData>(VisibilityPath);
        if (existing != null) return existing;

        var data = ScriptableObject.CreateInstance<MapVisibilityData>();
        data.fuelItem = fuel;
        data.maxLevelWithoutFinal = 2;
        data.finalRequiredCanisters = 1;
        data.finalRequiredKeycard = AssetDatabase.LoadAssetAtPath<ItemData>(ItemsDir + "Item_HighwayKeycard.asset");
        data.buildings.AddRange(new[] { azs, market, panel, service, hospital, blockpost });

        data.levels.Add(Level("Уровень 0: район стоянки", 0, false, azs, market));
        data.levels.Add(Level("Уровень 1: 1–2 пройдено", 1, false, panel, service));
        data.levels.Add(Level("Уровень 2: 3–4 пройдено", 3, false, hospital));
        data.levels.Add(Level("Уровень 3: финал", 0, true, blockpost));

        data.districts.Add(new MapVisibilityData.DistrictDef { name = "Район стоянки", area = new Rect(0f, 0f, 0.45f, 0.5f), revealLevel = 0 });
        data.districts.Add(new MapVisibilityData.DistrictDef { name = "Жилой квартал", area = new Rect(0.45f, 0f, 0.55f, 0.5f), revealLevel = 1 });
        data.districts.Add(new MapVisibilityData.DistrictDef { name = "Центр", area = new Rect(0.25f, 0.5f, 0.5f, 0.3f), revealLevel = 2 });
        data.districts.Add(new MapVisibilityData.DistrictDef { name = "Шоссе 66", area = new Rect(0f, 0.8f, 1f, 0.2f), revealLevel = 3 });

        AssetDatabase.CreateAsset(data, VisibilityPath);
        AssetDatabase.SaveAssets();
        return data;
    }

    static MapVisibilityData.LevelDef Level(string label, int minVisited, bool full, params BuildingData[] buildings)
    {
        var l = new MapVisibilityData.LevelDef { label = label, minVisited = minVisited, requiresFullVan = full };
        l.newBuildings.AddRange(buildings);
        return l;
    }

    static ItemData Fuel()
    {
        string path = ItemsDir + "Item_FuelCanister.asset";
        var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
        if (item != null) return item;
        item = ScriptableObject.CreateInstance<ItemData>();
        item.displayName = "Fuel Canister";
        item.color = new Color(0.75f, 0.20f, 0.12f);
        item.slotsTaken = 1;
        item.category = ItemCategory.Misc;
        item.stackable = true;
        item.maxStack = 3;
        AssetDatabase.CreateAsset(item, path);
        return item;
    }

    static BuildingData Building(string id, string name, string difficulty, string district, Vector2 pos, int fuelCost, string goalItem, int unlock, string intel)
    {
        string path = BuildingsDir + "Building_" + id + ".asset";
        var b = AssetDatabase.LoadAssetAtPath<BuildingData>(path);
        if (b != null) return b;

        b = ScriptableObject.CreateInstance<BuildingData>();
        b.id = id;
        b.displayName = name;
        b.difficulty = difficulty;
        b.district = district;
        b.mapPosition = pos;
        b.fuelCost = fuelCost;
        b.unlockVisibilityLevel = unlock;
        b.raidSceneName = id == "azs" ? "GasStation" : (id == "market" ? "Supermarket" : (id == "panelka" ? "ApartmentBlock" : (id == "autoservice" ? "AutoService" : (id == "monolit" ? "ConstructionSite" : (id == "warehouse" ? "WarehouseTerminal" : (id == "police" ? "PoliceStation" : RaidStub))))));
        b.intel = intel;
        if (goalItem != null) b.mainGoal = AssetDatabase.LoadAssetAtPath<ItemData>(ItemsDir + "Item_" + goalItem + ".asset");
        AssetDatabase.CreateAsset(b, path);
        return b;
    }
}
