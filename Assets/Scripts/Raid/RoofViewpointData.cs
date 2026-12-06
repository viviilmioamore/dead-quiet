using UnityEngine;

// Tunable parameters for a rooftop panoramic scouting point (GDD 5.2 bonus map reveal).
[CreateAssetMenu(fileName = "RoofViewpointData_New", menuName = "DeadQuiet/Roof Viewpoint Data")]
public class RoofViewpointData : ScriptableObject
{
    [Tooltip("BuildingData whose revealsBuildingIds list will be unlocked on map after returning to the van")]
    public BuildingData sourceBuilding;
    public float interactRange = 2.0f;
    public float scoutHoldTime = 1.4f;
    public string promptText = "Hold [E] — Scout City from Roof";
    public string completedMessage = "New sites spotted from the roof! Return to the van to update your map.";
    public string alreadyUsedPrompt = "Area already scouted";
}
