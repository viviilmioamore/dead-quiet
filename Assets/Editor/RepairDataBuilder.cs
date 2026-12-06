using UnityEditor;
using UnityEngine;

// Creates the repair items and the default VanSystemData asset (GDD 5.1.1). Existing assets are never overwritten,
// except that key part items are made 2x2 (4 backpack slots).
public static class RepairDataBuilder
{
    const string DataPath = "Assets/Data/Van/VanSystemData.asset";
    const string ItemsDir = "Assets/Data/Items/";

    [MenuItem("DeadQuiet/Create Van Repair Data")]
    public static void Menu() { EnsureRepairData(); }

    public static VanSystemData EnsureRepairData()
    {
        System.IO.Directory.CreateDirectory("Assets/Data/Van");

        // key parts: 2x2 = 4 slots
        foreach (string name in new[] { "CarBattery", "Turbocharger", "SteelPlates", "SpikedTires" })
        {
            var key = AssetDatabase.LoadAssetAtPath<ItemData>(ItemsDir + "Item_" + name + ".asset");
            if (key != null && key.slotsTaken != 4) { key.slotsTaken = 4; EditorUtility.SetDirty(key); }
        }

        var existing = AssetDatabase.LoadAssetAtPath<VanSystemData>(DataPath);
        if (existing != null) return existing;

        var data = ScriptableObject.CreateInstance<VanSystemData>();

        var wire = Part("Wire", "Wire", new Color(0.85f, 0.45f, 0.20f), 5);
        var fuse = Part("Fuse", "Fuse", new Color(0.90f, 0.80f, 0.30f), 5);
        var plug = Part("SparkPlug", "Spark Plug", new Color(0.80f, 0.80f, 0.85f), 5);
        var oil = Part("Oil", "Motor Oil", new Color(0.20f, 0.18f, 0.12f), 5);
        var filter = Part("Filter", "Oil Filter", new Color(0.35f, 0.55f, 0.35f), 5);
        var bolt = Part("Bolt", "Bolt", new Color(0.60f, 0.60f, 0.60f), 10);
        var hose = Part("Hose", "Hose", new Color(0.15f, 0.15f, 0.18f), 5);
        var belt = Part("Belt", "Belt", new Color(0.25f, 0.20f, 0.15f), 5);

        var tin = Load("ScrapMetal");
        var battery = Load("CarBattery");
        var turbo = Load("Turbocharger");
        var steel = Load("SteelPlates");
        var tires = Load("SpikedTires");

        data.systems.Add(Sys("Электрика", new[]
        {
            Req(wire, 2, false, "Проводка: питание света и приборов", "Супермаркет, Жилой дом"),
            Req(fuse, 1, false, "Предохранитель защищает сеть фургона", "Супермаркет, Жилой дом"),
            Req(battery, 1, true, "Без аккумулятора навигатор не покажет новые районы", "Супермаркет «Март-24»"),
        }));
        data.systems.Add(Sys("Двигатель", new[]
        {
            Req(plug, 2, false, "Свечи: без них двигатель не заведётся", "Автосервис, Больница"),
            Req(oil, 1, false, "Масло для ровной работы мотора", "АЗС «Северная»"),
            Req(turbo, 1, true, "Тянет бронированный фургон в дальние районы", "Городской автосервис"),
        }));
        data.systems.Add(Sys("Кузов и броня", new[]
        {
            Req(tin, 2, false, "Листы жести закрывают дыры в обшивке", "Автосервис, Больница"),
            Req(bolt, 3, false, "Болты для креплений", "АЗС «Северная»"),
            Req(steel, 1, true, "Закалённая сталь и сварка: таран и решётки", "Больница (мастерская в подвале, заперто)"),
        }));
        data.systems.Add(Sys("Ходовая", new[]
        {
            Req(hose, 1, false, "Шланг системы охлаждения и тормозов", "АЗС «Северная», Больница"),
            Req(belt, 1, false, "Ремень для привода агрегатов", "Жилой дом, Автосервис"),
            Req(tires, 1, true, "Шипованные покрышки: проходимость и выезд на шоссе", "Автосервис (стеллаж с шинами в гараже)"),
        }));

        AssetDatabase.CreateAsset(data, DataPath);
        AssetDatabase.SaveAssets();
        return data;
    }

    static ItemData Load(string name) => AssetDatabase.LoadAssetAtPath<ItemData>(ItemsDir + "Item_" + name + ".asset");

    static ItemData Part(string file, string display, Color color, int stack)
    {
        var item = Load(file);
        if (item != null) return item;
        item = ScriptableObject.CreateInstance<ItemData>();
        item.displayName = display;
        item.color = color;
        item.slotsTaken = 1;
        item.category = ItemCategory.CraftingMaterial;
        item.stackable = true;
        item.maxStack = stack;
        AssetDatabase.CreateAsset(item, ItemsDir + "Item_" + file + ".asset");
        return item;
    }

    static VanSystemData.Requirement Req(ItemData item, int count, bool key, string purpose, string hint)
    {
        return new VanSystemData.Requirement { item = item, count = count, isKey = key, purpose = purpose, whereHint = hint };
    }

    static VanSystemData.SystemDef Sys(string name, VanSystemData.Requirement[] reqs)
    {
        var s = new VanSystemData.SystemDef { displayName = name, contributionPercent = 25f, minorShare = 0.5f };
        s.requirements.AddRange(reqs);
        return s;
    }
}
