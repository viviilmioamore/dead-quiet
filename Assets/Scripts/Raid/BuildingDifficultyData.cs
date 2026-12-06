using UnityEngine;

// Per-building difficulty scaling and layout metrics (ScriptableObject).
// Applied automatically to enemies when a raid scene starts via RaidSiteController.
[CreateAssetMenu(fileName = "BuildingDifficultyData_New", menuName = "DeadQuiet/Building Difficulty Data")]
public class BuildingDifficultyData : ScriptableObject
{
    [Header("Identity")]
    public string buildingId = "monolit";
    public string displayName = "Raid Location";

    [Header("Design Targets")]
    public Vector2Int areaTiles = new Vector2Int(100, 65);
    public int targetEnemyCount = 18;
    public int trapTypesCount = 6;
    public int lockedDoorsCount = 2;
    public int alarmsCount = 1;
    public int routesToGoal = 4;

    [Header("Enemy Multipliers")]
    [Tooltip("Multiplies enemy max HP")]
    [Min(0.1f)] public float enemyHealthMultiplier = 1.35f;

    [Tooltip("Multiplies enemy sight range")]
    [Min(0.1f)] public float enemyVisionRangeMultiplier = 1.25f;

    [Tooltip("Multiplies enemy hearing sensitivity (effective perceived sound radius)")]
    [Min(0.1f)] public float enemyHearingMultiplier = 1.20f;

    [Tooltip("Multiplies enemy patrol and chase movement speeds")]
    [Min(0.1f)] public float enemySpeedMultiplier = 1.08f;

    [Tooltip("Multiplies enemy melee attack damage")]
    [Min(0.1f)] public float enemyDamageMultiplier = 1.20f;
}
