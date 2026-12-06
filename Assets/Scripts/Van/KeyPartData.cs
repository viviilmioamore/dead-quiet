using UnityEngine;

// A van key part (GDD 5.2). Found as loot (via its ItemData), installed in the van for readiness %.
// Create via: Right click in Project > Create > DeadQuiet > Key Part
[CreateAssetMenu(menuName = "DeadQuiet/Key Part", fileName = "NewKeyPart")]
public class KeyPartData : ScriptableObject
{
    public string displayName = "Key Part";
    [Tooltip("How much van readiness (0-100) this part adds when installed")]
    public float readinessPercent = 25f;
    [Tooltip("The inventory item that represents this part in loot, backpack and stash")]
    public ItemData item;
}
