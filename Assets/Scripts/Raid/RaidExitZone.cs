using System.Text;
using UnityEngine;

// The van door inside a raid scene = the extraction point.
// Entering the zone with the main goal picked up opens a confirmation; confirming puts the loot into the stash,
// counts the building (MapState) and loads the van scene. E inside the zone also opens it (without the goal it warns).
public class RaidExitZone : MonoBehaviour
{
    public RaidSiteData site;

    bool wasInside, inside, dialogOpen;
    GUIStyle titleStyle, textStyle, hintStyle;

    float Radius => site != null ? site.exitRadius : 1.8f;

    void Update()
    {
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null || site == null) return;

        inside = Vector2.Distance(transform.position, inv.transform.position) <= Radius;

        if (dialogOpen)
        {
            if (KeyInput.CancelPressed()) CloseDialog();
            return;
        }

        if (inside && ((!wasInside && MapState.GoalPicked) || KeyInput.InteractPressed())) OpenDialog();
        wasInside = inside;
    }

    void OpenDialog()
    {
        dialogOpen = true;
        wasInside = true;               // staying inside must not reopen it
        Time.timeScale = 0f;
        PlayerController.InputLocked = true;
    }

    void CloseDialog()
    {
        dialogOpen = false;
        Time.timeScale = 1f;
        PlayerController.InputLocked = false;
    }

    void Confirm()
    {
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv != null) PlayerStash.SaveBackpackForTransition(inv);
        MapState.OnExtracted();                 // counts the building if the goal was picked up
        PlayerController.InputLocked = false;
        RaidFlow.LoadVan();
    }

    void OnGUI()
    {
        if (site == null) return;
        float sc = UIStyleHelper.Scale;

        if (!dialogOpen)
        {
            if (!inside || Camera.main == null) return;
            string hint = MapState.GoalPicked ? site.exitHintGoal : site.exitHintNoGoal;
            UIStyleHelper.DrawWorldPrompt(transform.position, hint, 64f);
            return;
        }

        float w = Mathf.Min(720f * sc, Screen.width - 48f), h = Mathf.Min(500f * sc, Screen.height - 48f);
        Rect box = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
        GUI.Box(box, GUIContent.none, UIStyleHelper.PromptStyle);
        float pad = 26f * sc;
        float titleH = 54f * sc;
        GUI.Label(new Rect(box.x + pad, box.y + 14f * sc, w - pad * 2f, titleH), site.dialogTitle, UIStyleHelper.TitleStyle);

        var sb = new StringBuilder();
        sb.AppendLine(MapState.GoalPicked ? site.dialogGoalDone : site.dialogGoalMissing);
        sb.AppendLine();
        sb.AppendLine("In Backpack:");
        PlayerInventory inv = PlayerInventory.Instance;
        int lines = 0;
        if (inv != null)
            foreach (var s in inv.Slots)
            {
                if (lines++ >= 8) { sb.AppendLine("..."); break; }
                sb.AppendLine("  " + s.item.displayName + " ×" + s.count);
            }
        if (lines == 0) sb.AppendLine("  (empty)");
        GUI.Label(new Rect(box.x + pad, box.y + titleH + 22f * sc, w - pad * 2f, h - titleH - 110f * sc), sb.ToString(), UIStyleHelper.BodyStyle);

        float btnH = 54f * sc;
        float bw = (w - pad * 3f) * 0.5f;
        if (GUI.Button(new Rect(box.x + pad, box.yMax - btnH - 18f * sc, bw, btnH), site.confirmLabel, UIStyleHelper.ButtonStyle)) Confirm();
        if (GUI.Button(new Rect(box.x + pad * 2f + bw, box.yMax - btnH - 18f * sc, bw, btnH), site.cancelLabel, UIStyleHelper.ButtonStyle)) CloseDialog();
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, Radius);
    }
}
