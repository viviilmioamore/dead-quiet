using UnityEngine;

// Manual crane control lever in the Dispatch Room.
// Pressing E moves the linked BridgeCraneTrap over its drop zone and drops a heavy container (25m noise + crush).
public class CraneLever : MonoBehaviour
{
    public BridgeCraneTrap targetCrane;
    public float interactRange = 1.9f;

    bool near;

    void Update()
    {
        near = false;
        if (targetCrane == null || targetCrane.HasDroppedContainer) return;
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null) return;

        near = Vector2.Distance(transform.position, inv.transform.position) <= interactRange;
        if (near && KeyInput.InteractPressed())
        {
            targetCrane.TriggerManualContainerDrop();
        }
    }

    void OnGUI()
    {
        if (!near || targetCrane == null || targetCrane.HasDroppedContainer || Camera.main == null) return;
        UIStyleHelper.DrawWorldPrompt(transform.position, "[E] Crane Console — Drop Container (25m)", 46f);
    }
}
