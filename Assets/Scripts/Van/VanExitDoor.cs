using UnityEngine;

// Back door of the van = exit. For now it works like the old "Start raid" button:
// the backpack is kept as the loadout, then the raid scene is loaded.
[RequireComponent(typeof(Interactable))]
public class VanExitDoor : MonoBehaviour
{
    Interactable interactable;

    void OnEnable()
    {
        interactable = GetComponent<Interactable>();
        interactable.Interacted += OnInteracted;
    }

    void OnDisable()
    {
        if (interactable != null) interactable.Interacted -= OnInteracted;
    }

    void OnInteracted(Interactable _)
    {
        // With a city map in the van, a building must be chosen first (fuel is paid there).
        MapVisibilityData map = MapState.Data;
        if (map != null && map.requireSelectionToExit && MapState.Selected == null)
        {
            VanToast.Show("Select a destination on the city map first (Driver Seat).");
            return;
        }

        PlayerInventory inv = PlayerInventory.Instance;
        if (inv != null)
        {
            // Carried items become the loadout (delivered to the backpack when the raid starts).
            PlayerStash.SaveBackpackForTransition(inv);
        }
        if (map != null) RaidFlow.LoadRaid(MapState.BeginRaid());
        else RaidFlow.LoadRaid();
    }
}
