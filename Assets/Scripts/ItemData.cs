using UnityEngine;

/// Item category — used for filtering, crafting recipes, and UI grouping.
public enum ItemCategory
{
    Misc,
    Ammo,
    Medical,
    CraftingMaterial
}

// One kind of item (bandage, ammo, scrap...). Create assets via:
// Right click in Project > Create > DeadQuiet > Item
[CreateAssetMenu(menuName = "DeadQuiet/Item", fileName = "NewItem")]
public class ItemData : ScriptableObject
{
    public string displayName = "Item";
    public Color color = Color.white;   // placeholder "icon" until we have real sprites
    public int slotsTaken = 1;          // the van part will take 4 later (2x2)

    [Header("Category")]
    public ItemCategory category = ItemCategory.Misc;

    [Header("Stacking")]
    [Tooltip("Can multiple copies share one inventory slot?")]
    public bool stackable = false;
    [Tooltip("Max items per stack (only used when stackable = true)")]
    public int maxStack = 1;

    [Header("Consumable")]
    public bool isConsumable = false;
    public float healAmount = 40f;
    public float useTime = 2f;          // seconds to use it
}
