using UnityEngine;

// Settings of one raid site (a hand-built building scene): exit zone and confirmation texts.
// Create via: Right click in Project > Create > DeadQuiet > Raid Site Data
[CreateAssetMenu(menuName = "DeadQuiet/Raid Site Data", fileName = "RaidSiteData")]
public class RaidSiteData : ScriptableObject
{
    [Tooltip("Building of the map this scene belongs to (its main goal decides if the raid counts)")]
    public BuildingData building;

    [Tooltip("Optional per-building difficulty scaling (enemy HP, vision, hearing, speed, damage)")]
    public BuildingDifficultyData difficulty;

    [Header("Exit (the van door)")]
    public float exitRadius = 1.8f;

    [Header("Texts")]
    public string exitHintGoal = "[E] Return to Van";
    public string exitHintNoGoal = "Main objective missing. [E] Leave anyway";
    public string dialogTitle = "Return to Van?";
    public string dialogGoalDone = "Main objective secured: building will be cleared.";
    public string dialogGoalMissing = "Main objective missing: building will NOT be cleared.";
    public string confirmLabel = "Return to Van";
    public string cancelLabel = "Stay";
}
