using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Unified uGUI + TMP end-of-raid screen (Building Cleared / Extraction or Death).
/// Uses UITheme palette, 9-slice metallic buttons, and 0.2s fade+slide animation.
/// </summary>
public class RaidEndScreen : MonoBehaviour
{
    static RaidEndScreen instance;

    Canvas canvas;
    UIPanelAnimator panelAnim;

    public static void ShowExtracted(List<string> movedItems)
    {
        Create().Open(false, movedItems);
    }

    public static void ShowDeath()
    {
        Create().Open(true, null);
    }

    static RaidEndScreen Create()
    {
        if (instance == null)
            instance = new GameObject("RaidEndScreen").AddComponent<RaidEndScreen>();
        return instance;
    }

    void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
        if (instance == this) instance = null;
    }

    void Open(bool death, List<string> items)
    {
        Time.timeScale = 0f;
        PlayerController.InputLocked = true;

        if (canvas != null) Destroy(canvas.gameObject);
        UITheme t = UITheme.Current;
        canvas = UIKit.CreateAdaptiveCanvas("RaidEndCanvas", 220);

        var dim = UIKit.NewRect("Dim", canvas.transform);
        UIKit.Stretch(dim);
        UIKit.AddPanel(dim, t != null ? t.dimOverlayColor : new Color(0f, 0f, 0f, 0.8f));

        var panel = UIKit.NewRect("Panel", canvas.transform);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(980f, 680f);
        UIKit.AddPanel(panel, t != null ? t.panelColor : new Color(0.08f, 0.09f, 0.11f, 0.94f));
        UIKit.AddBorder(panel.gameObject, t, death && t != null ? t.dangerRed : (t != null ? t.accentRust : (Color?)null));

        var vlg = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(40, 40, 36, 36);
        vlg.spacing = 20f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        string titleStr = death ? "YOU DIED" : "BUILDING CLEARED";
        Color titleCol = death
            ? (t != null ? t.dangerRed : Color.red)
            : (t != null ? t.highlightAmber : Color.yellow);
        var title = UIKit.AddText("Title", panel, titleStr, UITextRole.Heading, titleCol, TextAlignmentOptions.Center, true, t);
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 80f;

        Color bodyCol = t != null ? t.textLight : Color.white;
        Color mutedCol = t != null ? t.secondarySage : Color.gray;
        int bodySize = t != null ? t.bodyFontSize : 28;
        int capSize = t != null ? t.captionFontSize : 24;

        if (death)
        {
            var msg = UIKit.AddText("DeathMsg", panel, "All loot gathered during this raid was lost.\nYour van stash remains safe.", bodySize, bodyCol, TextAlignmentOptions.Center, false, t);
            msg.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
        }
        else
        {
            var sub = UIKit.AddText("Sub", panel, "Transferred to Van Stash:", bodySize, mutedCol, TextAlignmentOptions.MidlineLeft, true, t);
            sub.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

            var listBox = UIKit.NewRect("LootList", panel);
            UIKit.AddPanel(listBox, t != null ? t.panelSecondaryColor : new Color(0.11f, 0.14f, 0.16f, 0.95f));
            listBox.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            string bodyText = (items == null || items.Count == 0) ? "(empty)" : "";
            if (items != null && items.Count > 0)
            {
                var sb = new System.Text.StringBuilder();
                int shown = Mathf.Min(items.Count, 8);
                for (int i = 0; i < shown; i++) sb.AppendLine("• " + items[i]);
                if (items.Count > shown) sb.Append("• +" + (items.Count - shown) + " more...");
                bodyText = sb.ToString();
            }
            var listTxt = UIKit.AddText("LootText", listBox, bodyText, capSize, bodyCol, TextAlignmentOptions.TopLeft, false, t);
            UIKit.Stretch(listTxt.rectTransform, 16f);
        }

        string btnLabel = death ? "Wake Up in Van" : "Return to Van";
        var btn = UIKit.AddButton("ReturnBtn", panel, btnLabel, () =>
        {
            PlayerController.InputLocked = false;
            RaidFlow.LoadVan();
        }, t, !death, 92f);
        btn.gameObject.AddComponent<LayoutElement>().preferredHeight = 92f;

        panelAnim = UIKit.AttachPanelAnimator(panel.gameObject, t);
        panelAnim.PlayOpen();
    }
}
