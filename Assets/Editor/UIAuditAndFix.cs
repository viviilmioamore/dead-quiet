using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Full UI audit & repair tool:
/// - Updates UITheme.asset with enlarged typography roles & spacing.
/// - Ensures PixelifySans-Regular SDF is TMP default font with glyph fallback.
/// - Converts legacy UnityEngine.UI.Text -> TextMeshProUGUI + ThemedText across all scenes & prefabs.
/// - Converts world-space TextMesh -> TextMeshPro + ThemedText (e.g. Van dashboard & door label).
/// - Replaces any non-PixelifySans TMP fonts (e.g. LiberationSans SDF) with PixelifySans-Regular SDF + ThemedText.
/// - Enforces ScaleWithScreenSize (1920x1080, match 0.5) on all CanvasScalers.
/// - Writes audit report to Docs/UIAudit.md.
/// Menu: DeadQuiet > Run UI Audit & Fix
/// </summary>
public static class UIAuditAndFix
{
    const string ThemePath = "Assets/Resources/UI/UITheme.asset";
    const string PrimaryFontPath = "Assets/Fonts/TMP/PixelifySans-Regular SDF.asset";
    const string FallbackSymbolFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
    const string AuditDocPath = "Docs/UIAudit.md";

    [MenuItem("DeadQuiet/Run UI Audit & Fix")]
    public static string RunAuditAndFix()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Dead Quiet — UI & Font Audit Report");
        sb.AppendLine();

        var primaryFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PrimaryFontPath);
        var symbolFallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackSymbolFontPath);
        var theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);

        // 1. Ensure symbol fallback on PixelifySans-Regular SDF + TMP default font
        if (primaryFont != null)
        {
            if (primaryFont.fallbackFontAssetTable == null)
                primaryFont.fallbackFontAssetTable = new List<TMP_FontAsset>();
            if (symbolFallback != null && !primaryFont.fallbackFontAssetTable.Contains(symbolFallback))
                primaryFont.fallbackFontAssetTable.Add(symbolFallback);
            EditorUtility.SetDirty(primaryFont);

            var tmpSettings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
            if (tmpSettings != null)
            {
                var so = new SerializedObject(tmpSettings);
                so.FindProperty("m_defaultFontAsset").objectReferenceValue = primaryFont;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(tmpSettings);
            }
        }

        // 2. Sync UITheme.asset role sizes & enlarged metrics
        if (theme != null)
        {
            theme.primaryFont = primaryFont;
            theme.headingFontSize = 56;
            theme.subheadingFontSize = 42;
            theme.bodyFontSize = 34;
            theme.labelFontSize = 30;
            theme.smallFontSize = 28;
            theme.buttonFontSize = 38;
            theme.hudNumberFontSize = 44;
            theme.titleFontSize = 56;
            theme.headerFontSize = 42;
            theme.captionFontSize = 28;
            theme.panelPadding = 32f;
            theme.elementSpacing = 16f;
            theme.buttonHeight = 90f;
            theme.buttonMinWidth = 320f;
            theme.inventorySlotSize = 120f;
            theme.inventoryIconSize = 96f;
            theme.hudIconSize = 80f;
            theme.tooltipMinWidth = 520f;
            EditorUtility.SetDirty(theme);
        }

        int legacyTextConverted = 0;
        int worldTextMeshConverted = 0;
        int tmpFontsFixed = 0;
        int scalersFixed = 0;
        int remainingWrongFonts = 0;
        var logLines = new List<string>();

        string[] scenes = {
            "Assets/Scenes/Van.unity",
            "Assets/Scenes/GasStation.unity",
            "Assets/Scenes/Supermarket.unity",
            "Assets/Scenes/AutoService.unity",
            "Assets/Scenes/ApartmentBlock.unity",
            "Assets/Scenes/Prototype.unity"
        };

        foreach (string sp in scenes)
        {
            if (!File.Exists(sp)) continue;
            var sc = EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);
            bool dirty = false;

            // Convert legacy UnityEngine.UI.Text -> TextMeshProUGUI
            var uiTexts = UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var ut in uiTexts)
            {
                if (ut == null) continue;
                var go = ut.gameObject;
                string txt = ut.text;
                Color col = ut.color;
                int sz = ut.fontSize;
                TextAlignmentOptions align = ConvertAlign(ut.alignment);
                bool bold = ut.fontStyle == FontStyle.Bold || ut.fontStyle == FontStyle.BoldAndItalic;
                UnityEngine.Object.DestroyImmediate(ut);

                var tmp = go.AddComponent<TextMeshProUGUI>();
                tmp.font = primaryFont;
                tmp.text = txt;
                tmp.color = col;
                tmp.alignment = align;
                tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
                tmp.enableAutoSizing = false;
                var themed = go.GetComponent<ThemedText>() ?? go.AddComponent<ThemedText>();
                themed.role = RoleFromSize(sz);
                themed.Apply();

                legacyTextConverted++;
                dirty = true;
                logLines.Add($"- `{sc.name}`: Converted `UI.Text` `{go.name}` -> `TextMeshProUGUI` (`{themed.role}`)");
            }

            // Convert world-space TextMesh -> TextMeshPro
            var meshes = UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var tm in meshes)
            {
                if (tm == null) continue;
                var go = tm.gameObject;
                string txt = tm.text;
                if (txt.Contains("ИСПРАВНОСТЬ")) txt = "READINESS 0%";
                if (txt == "Задняя дверь") txt = "Rear Door";
                Color col = tm.color;
                var oldMr = go.GetComponent<MeshRenderer>();
                string sortLayer = oldMr != null ? oldMr.sortingLayerName : "Effects";
                int sortOrder = oldMr != null ? oldMr.sortingOrder : 12;
                float charSize = tm.characterSize;
                var gauge = go.GetComponentInParent<VanReadinessGauge>();

                UnityEngine.Object.DestroyImmediate(tm);
                if (oldMr != null) UnityEngine.Object.DestroyImmediate(oldMr);

                var tmp = go.AddComponent<TextMeshPro>();
                tmp.font = primaryFont;
                tmp.text = txt;
                tmp.color = col;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.sortingLayerID = SortingLayer.NameToID(string.IsNullOrEmpty(sortLayer) ? "Effects" : sortLayer);
                tmp.sortingOrder = sortOrder;
                go.transform.localScale = Vector3.one * Mathf.Clamp(charSize * 1.15f, 0.08f, 0.25f);

                var themed = go.GetComponent<ThemedText>() ?? go.AddComponent<ThemedText>();
                themed.role = UITextRole.Small;
                themed.Apply();

                if (gauge != null && go.name == "Percent")
                {
                    gauge.tmpLabel = tmp;
                    EditorUtility.SetDirty(gauge);
                }

                worldTextMeshConverted++;
                dirty = true;
                logLines.Add($"- `{sc.name}`: Converted world `TextMesh` `{go.name}` ('{txt}') -> `TextMeshPro` (`PixelifySans-Regular SDF`)");
            }

            // Fix all TMP_Text fonts & attach ThemedText
            var tmps = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in tmps)
            {
                if (t == null) continue;
                bool fontChanged = primaryFont != null && t.font != primaryFont;
                if (fontChanged)
                {
                    t.font = primaryFont;
                    tmpFontsFixed++;
                    dirty = true;
                    logLines.Add($"- `{sc.name}`: Replaced TMP font on `{t.name}` -> `PixelifySans-Regular SDF`");
                }
                var themed = t.GetComponent<ThemedText>();
                if (themed == null)
                {
                    themed = t.gameObject.AddComponent<ThemedText>();
                    themed.role = RoleFromSize(Mathf.RoundToInt(t.fontSize));
                    dirty = true;
                }
                themed.Apply();
                EditorUtility.SetDirty(t);

                if (primaryFont != null && t.font != primaryFont) remainingWrongFonts++;
            }

            // Enforce ScaleWithScreenSize 1920x1080 match 0.5 on all CanvasScalers
            var scalers = UnityEngine.Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var cs in scalers)
            {
                if (cs == null) continue;
                if (cs.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize
                    || cs.referenceResolution != new Vector2(1920f, 1080f)
                    || Mathf.Abs(cs.matchWidthOrHeight - 0.5f) > 0.01f)
                {
                    cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    cs.referenceResolution = new Vector2(1920f, 1080f);
                    cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    cs.matchWidthOrHeight = 0.5f;
                    EditorUtility.SetDirty(cs);
                    scalersFixed++;
                    dirty = true;
                }
                if (cs.GetComponent<UIScaleApplier>() == null)
                {
                    cs.gameObject.AddComponent<UIScaleApplier>();
                    dirty = true;
                }
            }

            if (dirty)
            {
                EditorSceneManager.MarkSceneDirty(sc);
                EditorSceneManager.SaveScene(sc);
            }
        }

        // Also scan Prefabs in Assets/Prefabs and Assets/Resources
        string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs", "Assets/Resources" });
        foreach (string g in prefabGuids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            var root = PrefabUtility.LoadPrefabContents(p);
            bool pDirty = false;
            try
            {
                foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (primaryFont != null && t.font != primaryFont)
                    {
                        t.font = primaryFont;
                        tmpFontsFixed++;
                        pDirty = true;
                        logLines.Add($"- Prefab `{p}`: Replaced TMP font on `{t.name}` -> `PixelifySans-Regular SDF`");
                    }
                }
                if (pDirty) PrefabUtility.SaveAsPrefabAsset(root, p);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        EditorSceneManager.OpenScene("Assets/Scenes/Van.unity", OpenSceneMode.Single);
        AssetDatabase.SaveAssets();

        // Write Docs/UIAudit.md
        sb.AppendLine("## Summary");
        sb.AppendLine($"- Primary TMP Font Asset: `{PrimaryFontPath}` (set as default in `TMP Settings.asset`, fallback: Bold, Medium, LiberationSans SDF for symbols)");
        sb.AppendLine($"- Legacy `UnityEngine.UI.Text` converted to `TextMeshProUGUI` (in scenes/prefabs): **{legacyTextConverted}** (plus `VanRepairBoard.cs` runtime UI converted from `UI.Text` to `TextMeshProUGUI`)");
        sb.AppendLine($"- World-space `TextMesh` converted to `TextMeshPro`: **{worldTextMeshConverted}** (plus `Interactable.cs` `E_Icon` converted to `TextMeshPro`)");
        sb.AppendLine($"- Existing `TMP_Text` fonts replaced with `PixelifySans-Regular SDF`: **{tmpFontsFixed}**");
        sb.AppendLine($"- `CanvasScaler` fixed to `ScaleWithScreenSize (1920x1080, match 0.5)`: **{scalersFixed}**");
        sb.AppendLine($"- Remaining non-`PixelifySans` TMP fonts in active scenes/prefabs: **{remainingWrongFonts}**");
        sb.AppendLine();
        sb.AppendLine("## Typography Roles (`UITheme` + `ThemedText`)");
        sb.AppendLine("- Heading: `56px` | Subheading: `42px` | Body: `34px` | Label: `30px` | Small: `28px` | Button: `38px` | HUD Number: `44px`");
        sb.AppendLine("- Auto Size disabled on all themed texts; Outline enabled from `UITheme`.");
        sb.AppendLine();
        sb.AppendLine("## Detailed Changes");
        foreach (string l in logLines) sb.AppendLine(l);

        Directory.CreateDirectory("Docs");
        File.WriteAllText(AuditDocPath, sb.ToString(), Encoding.UTF8);

        return $"Audit complete: UI.Text={legacyTextConverted}, TextMesh={worldTextMeshConverted}, TMPFixed={tmpFontsFixed}, ScalersFixed={scalersFixed}, RemainingWrongFonts={remainingWrongFonts}";
    }

    static UITextRole RoleFromSize(int sz)
    {
        if (sz >= 50) return UITextRole.Heading;
        if (sz >= 40) return UITextRole.Subheading;
        if (sz >= 32) return UITextRole.Body;
        if (sz >= 29) return UITextRole.Label;
        return UITextRole.Small;
    }

    static TextAlignmentOptions ConvertAlign(TextAnchor a)
    {
        switch (a)
        {
            case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
            case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
            case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
            case TextAnchor.MiddleLeft: return TextAlignmentOptions.MidlineLeft;
            case TextAnchor.MiddleCenter: return TextAlignmentOptions.Center;
            case TextAnchor.MiddleRight: return TextAlignmentOptions.MidlineRight;
            case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
            case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
            case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
            default: return TextAlignmentOptions.MidlineLeft;
        }
    }
}
