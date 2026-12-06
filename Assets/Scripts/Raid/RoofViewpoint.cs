using UnityEngine;

// Interactive rooftop viewpoint (binoculars / antenna).
// Marks sourceBuilding.revealsBuildingIds as pending in MapState; committed permanently on extraction to the van.
public class RoofViewpoint : MonoBehaviour
{
    public RoofViewpointData data;

    bool used;
    bool near;
    bool needRelease;
    float progress;

    void Update()
    {
        near = false;
        if (data == null || PlayerController.InputLocked) return;

        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null) return;

        near = Vector2.Distance(transform.position, inv.transform.position) <= data.interactRange;
        if (used) return;

        if (!KeyInput.InteractHeld())
        {
            needRelease = false;
            progress = 0f;
            return;
        }

        if (!near || needRelease)
        {
            progress = 0f;
            return;
        }

        progress += Time.deltaTime;
        if (progress >= Mathf.Max(0.1f, data.scoutHoldTime))
        {
            used = true;
            needRelease = true;
            progress = 0f;

            BuildingData b = data.sourceBuilding != null ? data.sourceBuilding : MapState.ActiveRaid;
            if (b != null && b.revealsBuildingIds != null && b.revealsBuildingIds.Count > 0)
            {
                MapState.MarkPendingRoofReveal(b.revealsBuildingIds);
            }

            if (!string.IsNullOrEmpty(data.completedMessage))
            {
                inv.Notify(data.completedMessage);
            }
        }
    }

    void OnGUI()
    {
        if (!near || data == null || PlayerController.InputLocked || Camera.main == null) return;

        if (used)
        {
            UIStyleHelper.DrawWorldPrompt(transform.position, data.alreadyUsedPrompt, 46f);
            return;
        }

        if (progress > 0f)
        {
            Vector3 sp = Camera.main.WorldToScreenPoint(transform.position);
            float s = UIStyleHelper.Scale;
            float bw = 160f * s, bh = 18f * s;
            float x = Mathf.Clamp(sp.x - bw * 0.5f, 12f, Screen.width - bw - 12f);
            float y = Mathf.Clamp(Screen.height - sp.y - 54f * s, 12f, Screen.height - bh - 12f);
            PlayerInventory.DrawProgressBar(new Rect(x, y, bw, bh), progress / Mathf.Max(0.1f, data.scoutHoldTime));
        }
        else
        {
            UIStyleHelper.DrawWorldPrompt(transform.position, data.promptText, 46f);
        }
    }
}
