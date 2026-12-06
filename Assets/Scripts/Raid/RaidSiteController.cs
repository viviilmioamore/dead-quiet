using UnityEngine;

// Scene-level setup of a raid site. When the scene is started directly (not from the van map),
// the building of this site is treated as the active raid so the whole loop can be tested.
public class RaidSiteController : MonoBehaviour
{
    public RaidSiteData site;

    /// <summary>Active building difficulty multipliers for the current raid scene (null = 1.0x defaults).</summary>
    public static BuildingDifficultyData ActiveDifficulty { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { ActiveDifficulty = null; }

    void Awake()
    {
        Time.timeScale = 1f;
        PlayerController.InputLocked = false;
        ActiveDifficulty = site != null ? site.difficulty : null;
        if (MapState.ActiveRaid == null && site != null && site.building != null)
        {
            MapState.ActiveRaid = site.building;
            MapState.ResetRaidGoal();
        }
    }

    void OnDestroy()
    {
        if (site != null && ActiveDifficulty == site.difficulty)
            ActiveDifficulty = null;
    }
}
