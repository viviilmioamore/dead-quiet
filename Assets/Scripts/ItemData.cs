using UnityEngine;

/// Item category — used for filtering, crafting recipes, and UI grouping.
public enum ItemCategory
{
    Misc,
    Ammo,
    Medical,
    CraftingMaterial,
    KeyPart,
    Weapon
}

// One kind of item (bandage, ammo, scrap...). Create assets via:
// Right click in Project > Create > DeadQuiet > Item
[CreateAssetMenu(menuName = "DeadQuiet/Item", fileName = "NewItem")]
public class ItemData : ScriptableObject
{
    public string displayName = "Item";
    [Tooltip("Sprite icon shown in inventory, storage, daily supplies, and tooltips")]
    public Sprite icon;
    [TextArea(1, 3), Tooltip("Short English description shown in tooltips")]
    public string description = "";
    public Color color = Color.white;   // legacy fallback tint
    public int slotsTaken = 1;          // the van part takes 4 (2x2)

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

    /// <summary>True for weapons and quick-slot consumables that stay in the backpack on "Unload All".</summary>
    public virtual bool IsQuickSlotOrWeapon =>
        category == ItemCategory.Weapon || isConsumable;
}
