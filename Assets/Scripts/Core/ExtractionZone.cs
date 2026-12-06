using System.Collections.Generic;
using UnityEngine;

// Extraction point. Hold E near it to leave the raid; backpack items are moved into the stash.
// Radius and hold time come from the InventoryConfig asset.
public class ExtractionZone : MonoBehaviour
{
    float progress;
    bool done;

    InventoryConfig Config => PlayerInventory.Instance != null ? PlayerInventory.Instance.config : null;
    float Radius => Config != null ? Config.extractRadius : 1.5f;
    float HoldTime => Config != null ? Config.extractHoldTime : 1.5f;

    bool PlayerInRange()
    {
        PlayerInventory inv = PlayerInventory.Instance;
        return inv != null && Vector2.Distance(transform.position, inv.transform.position) <= Radius;
    }

    void Update()
    {
        if (done) return;

        if (PlayerInRange() && KeyInput.InteractHeld())
        {
            progress += Time.deltaTime;
            if (progress >= HoldTime) Extract();
        }
        else
        {
            progress = 0f;
        }
    }

    void Extract()
    {
        done = true;
        PlayerInventory inv = PlayerInventory.Instance;

        var moved = new List<string>();
        foreach (var s in inv.Slots)
            moved.Add(s.item.displayName + " x" + s.count);

        PlayerStash.DepositBackpack(inv);
        MapState.OnExtracted();
        RaidEndScreen.ShowExtracted(moved);
    }

    void OnGUI()
    {
        if (done || Camera.main == null || !PlayerInRange()) return;

        Vector3 sp = Camera.main.WorldToScreenPoint(transform.position);
        float x = sp.x;
        float y = Screen.height - sp.y - 50f;

        if (progress > 0f) PlayerInventory.DrawProgressBar(new Rect(x - 50f, y, 100f, 12f), progress / HoldTime);
        else GUI.Label(new Rect(x - 80f, y, 160f, 24f), "Hold E to extract");
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, Radius);
    }
}
