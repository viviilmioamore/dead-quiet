using System.Collections.Generic;
using UnityEngine;

// What is inside a container. Create via:
// Right click in Project > Create > DeadQuiet > Loot Table
[CreateAssetMenu(menuName = "DeadQuiet/Loot Table", fileName = "NewLootTable")]
public class LootTable : ScriptableObject
{
    [Header("Search settings (tunable)")]
    public float interactRange = 1.5f;     // distance from container center to player center
    public float searchTime = 1.5f;        // seconds of holding E
    public float searchNoiseRadius = 3f;   // meters, GDD 3.2: every action makes a SoundWave
    public float noiseInterval = 0.75f;    // noise repeats while searching

    [Header("Contents")]
    public List<ItemData> items = new List<ItemData>();
}
