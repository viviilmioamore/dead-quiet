using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ending stub screen shown after the Highway 66 Blockpost fade-out (until Timeline cutscene is added).
/// Uses UITheme, ThemedText (>=28px at 1080p), UIPanelAnimator, real CreditsData SO, and existing save stats.
/// </summary>
public class EndingScreen : MonoBehaviour
{
    static EndingScreen instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { instance = null; }

    Canvas canvas;

    public static void Show(CreditsData credits)
    {
        if (instance != null)
        {
            Destroy(instance.gameObject);
            instance = null;
        }

        var go = new GameObject("EndingScreen");
        instance = go.AddComponent<EndingScreen>();
        instance.Build(credits);
    }

    void Build(CreditsData credits)
    {
        UITheme t = UITheme.Current;
        canvas = UIKit.CreateAdaptiveCanvas("EndingScreenCanvas", 220);
        canvas.transform.SetParent(transform, false);

        Color bgCol = t != null ? t.dimOverlayColor : new Color(0.03f, 0.04f, 0.05f, 0.96f);
        Color panelCol = t != null ? t.panelColor : new Color(0.08f, 0.09f, 0.11f, 0.96f);
        Color amber = t != null ? t.highlightAmber : new Color(0.95f, 0.72f, 0.25f, 1f);
        Color light = t != null ? t.textLight : Color.white;
        Color sage = t != null ? t.secondarySage : new Color(0.65f, 0.78f, 0.70f, 1f);

        Sprite panelSpr = t != null && t.buttonPlateSprite != null ? t.buttonPlateSprite : (t != null ? t.woodPlateSprite : null);

        // Fullscreen dark backdrop (uses UITheme sprite so zero untextured Image)
        var bg = UIKit.NewRect("EndingBackdrop", canvas.transform);
        UIKit.Stretch(bg);
        UIKit.AddPanel(bg, new Color(bgCol.r, bgCol.g, bgCol.b, 0.97f), panelSpr);

        // Centered content panel
        var panel = UIKit.NewRect("EndingPanel", canvas.transform);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(920f, 880f);
        UIKit.AddPanel(panel, panelCol, panelSpr);
        UIKit.AddBorder(panel.gameObject, t, t != null ? t.accentRust : (Color?)null);

        var vlg = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(48, 48, 40, 36);
        vlg.spacing = 16f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        string titleStr = credits != null ? credits.gameTitle : "DEAD QUIET";
        string thanksStr = credits != null ? credits.thanksLine : "Thanks for playing!";
        string soonStr = credits != null ? credits.cutsceneNotice : "Cutscene coming soon.";

        var title = UIKit.AddText("Title", panel, titleStr, UITextRole.Heading, amber, TextAlignmentOptions.Center, true, t);
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 76f;

        var thanks = UIKit.AddText("Thanks", panel, thanksStr, UITextRole.Subheading, light, TextAlignmentOptions.Center, true, t);
        thanks.gameObject.AddComponent<LayoutElement>().preferredHeight = 52f;

        var soon = UIKit.AddText("CutsceneSoon", panel, soonStr, UITextRole.Small, sage, TextAlignmentOptions.Center, false, t);
        soon.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

        // Run Statistics (only real stats present in existing save; skip untracked fields)
        var statsBox = UIKit.NewRect("StatsBox", panel);
        statsBox.gameObject.AddComponent<LayoutElement>().preferredHeight = 140f;
        UIKit.AddPanel(statsBox, t != null ? t.panelSecondaryColor : new Color(0.11f, 0.13f, 0.16f, 0.94f), panelSpr);
        var statsVlg = statsBox.gameObject.AddComponent<VerticalLayoutGroup>();
        statsVlg.padding = new RectOffset(24, 24, 14, 14);
        statsVlg.spacing = 6f;
        statsVlg.childControlWidth = true;
        statsVlg.childControlHeight = true;
        statsVlg.childForceExpandWidth = true;
        statsVlg.childForceExpandHeight = false;

        string statsTitle = credits != null ? credits.statsHeader : "Run Summary";
        var statsHdr = UIKit.AddText("StatsHeader", statsBox, statsTitle, UITextRole.Label, amber, TextAlignmentOptions.Center, true, t);
        statsHdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

        var bldRow = UIKit.AddText("StatBuildings", statsBox, $"Buildings cleared: {MapState.VisitedCount}", UITextRole.Small, light, TextAlignmentOptions.Center, false, t);
        bldRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;

        if (MapState.DeathCount >= 0)
        {
            var deathRow = UIKit.AddText("StatDeaths", statsBox, $"Deaths: {MapState.DeathCount}", UITextRole.Small, light, TextAlignmentOptions.Center, false, t);
            deathRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
        }

        // Credits block from CreditsData SO
        var credBox = UIKit.NewRect("CreditsBox", panel);
        credBox.gameObject.AddComponent<LayoutElement>().preferredHeight = 200f;
        UIKit.AddPanel(credBox, t != null ? t.panelSecondaryColor : new Color(0.11f, 0.13f, 0.16f, 0.94f), panelSpr);
        var credVlg = credBox.gameObject.AddComponent<VerticalLayoutGroup>();
        credVlg.padding = new RectOffset(24, 24, 14, 14);
        credVlg.spacing = 8f;
        credVlg.childControlWidth = true;
        credVlg.childControlHeight = true;
        credVlg.childForceExpandWidth = true;
        credVlg.childForceExpandHeight = false;

        string credTitle = credits != null ? credits.creditsHeader : "Credits";
        var credHdr = UIKit.AddText("CreditsHeader", credBox, credTitle, UITextRole.Label, amber, TextAlignmentOptions.Center, true, t);
        credHdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

        if (credits != null && credits.entries != null && credits.entries.Count > 0)
        {
            foreach (var e in credits.entries)
            {
                var line = UIKit.AddText("Credit_" + e.role, credBox, $"{e.role}: {e.personName}", UITextRole.Small, light, TextAlignmentOptions.Center, false, t);
                line.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            }
        }
        else
        {
            UIKit.AddText("CreditFallback1", credBox, "Design & Development: Arina ViviDev", UITextRole.Small, light, TextAlignmentOptions.Center, false, t)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            UIKit.AddText("CreditFallback2", credBox, "Art: Arina ViviDev", UITextRole.Small, light, TextAlignmentOptions.Center, false, t)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            UIKit.AddText("CreditFallback3", credBox, "Music & SFX: [Placeholder]", UITextRole.Small, light, TextAlignmentOptions.Center, false, t)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
        }

        // Buttons row: Main Menu + Quit
        var btnRow = UIKit.NewRect("ButtonRow", panel);
        btnRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 96f;
        var hlg = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 24f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        string menuLbl = credits != null ? credits.mainMenuButtonLabel : "Main Menu";
        string quitLbl = credits != null ? credits.quitButtonLabel : "Quit";

        UIKit.AddButton("BtnMainMenu", btnRow, menuLbl, () =>
        {
            Destroy(gameObject);
            instance = null;
            GameMenuUI.ReturnToMainMenu();
        }, t, true, 90f);

        UIKit.AddButton("BtnQuit", btnRow, quitLbl, QuitGame, t, false, 90f);

        var anim = UIKit.AttachPanelAnimator(panel.gameObject, t);
        if (anim != null) anim.PlayOpen();
    }

    static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
