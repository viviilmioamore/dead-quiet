using System;
using System.Collections.Generic;
using UnityEngine;

// Van repair data (GDD 5.1.1): 4 systems, each with requirements (item, count, purpose, where to look).
// Everything tunable is here: lists, counts, percents, install time, UI colors and sizes.
// Create via: Right click in Project > Create > DeadQuiet > Van System Data
[CreateAssetMenu(menuName = "DeadQuiet/Van System Data", fileName = "VanSystemData")]
public class VanSystemData : ScriptableObject
{
    [Serializable]
    public class Requirement
    {
        public ItemData item;
        public int count = 1;
        [Tooltip("Key part: gives the non-minor share of the system. Otherwise a small part.")]
        public bool isKey;
        [Tooltip("Why the player needs it")]
        public string purpose = "";
        [Tooltip("Building name, or ? while unknown")]
        public string whereHint = "?";
    }

    [Serializable]
    public class SystemDef
    {
        public string displayName = "System";
        [Tooltip("How many percent of the whole van this system gives when fully repaired")]
        public float contributionPercent = 25f;
        [Range(0f, 1f), Tooltip("Share of the system given by small parts; the key part gives the rest")]
        public float minorShare = 0.5f;
        public List<Requirement> requirements = new List<Requirement>();
    }

    public List<SystemDef> systems = new List<SystemDef>();

    [Header("Install")]
    public float installHoldTime = 1.5f;     // seconds to hold E per installed part

    [Header("Panel sizes (pixels)")]
    public float standPanelWidth = 780f;
    public float standPanelHeight = 470f;
    [Header("Repair board (uGUI, reference resolution 1920x1080)")]
    public int boardHeaderFontSize = 36;
    public int boardBodyFontSize = 26;
    public int boardSmallFontSize = 21;
    public float boardHeaderHeight = 76f;
    public float boardTotalRowHeight = 56f;
    public float boardSpacing = 12f;
    public float boardCloseButtonSize = 56f;
    public float boardHintWidth = 520f;
    public float padding = 14f;
    public float closeExtraDistance = 0.6f;

    [Header("Panel colors")]
    public Color panelColor = new Color(0.10f, 0.08f, 0.07f, 0.96f);
    public Color columnColor = new Color(0.17f, 0.14f, 0.12f, 1f);
    public Color rowColor = new Color(0.24f, 0.19f, 0.15f, 1f);
    public Color rowHoverColor = new Color(0.45f, 0.30f, 0.12f, 1f);
    public Color selectedColor = new Color(0.50f, 0.34f, 0.14f, 1f);
    public Color textColor = new Color(0.92f, 0.85f, 0.72f, 1f);
    public Color dimTextColor = new Color(0.62f, 0.55f, 0.46f, 1f);
    public Color accentColor = new Color(1f, 0.70f, 0.25f, 1f);
    public Color inStockColor = new Color(0.40f, 0.90f, 0.40f, 1f);     // item is on the shelves
    public Color barBackground = new Color(0.05f, 0.04f, 0.03f, 1f);
    public Color barFill = new Color(1f, 0.65f, 0.20f, 1f);
    public Color barDone = new Color(0.45f, 0.85f, 0.40f, 1f);

    [Header("Dashboard gauge (cabin)")]
    public Vector2 gaugeSize = new Vector2(3.2f, 0.45f);
    public float gaugeBorder = 0.06f;
    public Color gaugeFrame = new Color(0.10f, 0.09f, 0.08f, 1f);

    // ---------- calculation helpers ----------

    public int MinorUnits(SystemDef s)
    {
        int n = 0;
        foreach (var r in s.requirements) if (r.item != null && !r.isKey) n += Mathf.Max(0, r.count);
        return n;
    }

    public int KeyUnits(SystemDef s)
    {
        int n = 0;
        foreach (var r in s.requirements) if (r.item != null && r.isKey) n += Mathf.Max(0, r.count);
        return n;
    }

    /// <summary>Percent of the WHOLE van that one installed unit of this requirement gives.</summary>
    public float UnitPercent(int systemIndex, int reqIndex)
    {
        SystemDef s = systems[systemIndex];
        Requirement r = s.requirements[reqIndex];
        if (r.item == null) return 0f;
        int minor = MinorUnits(s), key = KeyUnits(s);
        float minorShare = key == 0 ? 1f : (minor == 0 ? 0f : s.minorShare);
        float share = r.isKey ? (1f - minorShare) / Mathf.Max(1, key) : minorShare / Mathf.Max(1, minor);
        return s.contributionPercent * share;
    }
}
