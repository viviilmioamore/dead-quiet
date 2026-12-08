using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tunable ScriptableObject for EndingScreen titles and Credits entries.
/// </summary>
[CreateAssetMenu(fileName = "CreditsData_DeadQuiet", menuName = "DeadQuiet/Credits Data")]
public class CreditsData : ScriptableObject
{
    [Serializable]
    public class CreditEntry
    {
        public string role;
        public string personName;
    }

    [Header("Ending Screen Texts")]
    public string gameTitle = "DEAD QUIET";
    public string thanksLine = "Thanks for playing";
    public string cutsceneNotice = "Cutscene coming soon.";
    public string statsHeader = "Run Summary";
    public string creditsHeader = "Credits";
    public string specialThanksLine = "";
    public string madeWithUnityLine = "Made with Unity";
    public string speedUpCreditsHint = "Press any key to skip credits";
    public string mainMenuButtonLabel = "Main Menu";
    public string quitButtonLabel = "Quit";

    [Header("Credits List")]
    public List<CreditEntry> entries = new List<CreditEntry>
    {
        new CreditEntry { role = "Design & Development", personName = "Arina ViviDev" },
        new CreditEntry { role = "Art", personName = "Arina ViviDev" },
        new CreditEntry { role = "Music & SFX", personName = "[Placeholder]" },
    };
}
