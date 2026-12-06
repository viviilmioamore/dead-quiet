using UnityEngine;

// Backpack settings. Create via:
// Right click in Project > Create > DeadQuiet > Inventory Config
[CreateAssetMenu(menuName = "DeadQuiet/Inventory Config", fileName = "InventoryConfig")]
public class InventoryConfig : ScriptableObject
{
    public int slotCount = 6;               // GDD 3.4: 6 at start, 12 after upgrade
    public float messageTime = 2f;          // how long on-screen messages stay

    [Header("Extraction")]
    public float extractRadius = 1.5f;      // how close to the extraction point the player must be
    public float extractHoldTime = 1.5f;    // seconds to hold E to extract
}
