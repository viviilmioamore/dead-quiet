using UnityEngine;

/// <summary>
/// Throwable distraction item (Bottle / Brick, GDD 4.2).
/// When thrown and lands, spawns a SoundWave that distracts zombies into Suspicious state.
/// </summary>
[CreateAssetMenu(menuName = "DeadQuiet/Item/Distraction Item", fileName = "NewDistractionItem")]
public class DistractionItemData : ItemData
{
    [Header("Throw")]
    [Tooltip("Prefab spawned as the flying projectile. If null, a simple debug object is used.")]
    public GameObject throwPrefab;

    [Tooltip("Maximum throw distance in world units.")]
    public float maxThrowDistance = 15f;

    [Tooltip("Speed of the thrown projectile (units per second).")]
    public float throwSpeed = 12f;

    [Header("Sound")]
    [Tooltip("Radius of the SoundWave spawned on landing (10 m per GDD 4.2). Tunable per item.")]
    public float soundRadius = 10f;

    public override bool IsQuickSlotOrWeapon => true;
}