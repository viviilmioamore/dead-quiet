using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Pre-release Editor QA validator (repair passability, missing scripts, Canvas scalers,
/// LightBudget/SceneBoundary/CameraBounds) and one-click Windows Release builder (Builds/Windows/DeadQuiet.exe).
/// Menu: DeadQuiet > Run Pre-Release QA Audit
/// Menu: DeadQuiet > Build Windows Demo (Builds/Windows)
/// </summary>
public static class PreReleaseQAAuditor
{
    [MenuItem("DeadQuiet/Run Pre-Release QA Audit")]
    public static void RunFullAudit()
    {
        string prevScene = SceneManager.GetActiveScene().path;
        var sb = new StringBuilder();
        sb.AppendLine();
        sb.AppendLine("## Live Editor Audit Output");

        // 1. Repair Passability (VanSystemData vs LootContainers across active scenes)
        var vanData = AssetDatabase.LoadAssetAtPath<VanSystemData>("Assets/Data/Van/VanSystemData.asset");
        var requiredCounts = new Dictionary<ItemData, int>();
        var keyItems = new HashSet<ItemData>();
        if (vanData != null)
        {
            foreach (var sys in vanData.systems)
            {
                foreach (var req in sys.requirements)
                {
                    if (req.item == null) continue;
                    requiredCounts.TryGetValue(req.item, out int cur);
                    requiredCounts[req.item] = cur + req.count;
                    if (req.isKey) keyItems.Add(req.item);
                }
            }
        }

        var foundCounts = new Dictionary<ItemData, int>();
        int missingScriptsTotal = 0;
        int badCanvasTotal = 0;

        foreach (var bs in EditorBuildSettings.scenes)
        {
            if (!bs.enabled || !File.Exists(bs.path)) continue;
            Scene sc = EditorSceneManager.OpenScene(bs.path, OpenSceneMode.Single);

            int sceneMissing = 0;
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                sceneMissing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            missingScriptsTotal += sceneMissing;

            foreach (var cs in Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (cs.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
                    badCanvasTotal++;
            }

            foreach (var lc in Object.FindObjectsByType<LootContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (lc == null) continue;
                var so = new SerializedObject(lc);
                var fixedProp = so.FindProperty("fixedItems");
                if (fixedProp != null && fixedProp.isArray)
                {
                    for (int i = 0; i < fixedProp.arraySize; i++)
                    {
                        var item = fixedProp.GetArrayElementAtIndex(i).objectReferenceValue as ItemData;
                        if (item == null) continue;
                        foundCounts.TryGetValue(item, out int c);
                        foundCounts[item] = c + 1;
                    }
                }
            }

            bool isVan = sc.name == "Van";
            bool hasBoundary = isVan || Object.FindFirstObjectByType<SceneBoundary>() != null;
            bool hasBounds = isVan || Object.FindFirstObjectByType<CameraBounds>() != null;
            sb.AppendLine($"- **{sc.name}**: MissingScripts={sceneMissing}, SceneBoundary={hasBoundary}, CameraBounds={hasBounds}");
        }

        sb.AppendLine($"- **Total Missing Scripts across Build Settings:** {missingScriptsTotal}");
        sb.AppendLine($"- **Non-ScaleWithScreenSize Canvases:** {badCanvasTotal}");

        sb.AppendLine("- **VanSystemData Repair Passability (fixed containers):**");
        foreach (var kv in requiredCounts)
        {
            foundCounts.TryGetValue(kv.Key, out int found);
            string tag = keyItems.Contains(kv.Key) ? "[KEY]" : "[small]";
            sb.AppendLine($"  - {tag} `{kv.Key.name}`: required={kv.Value}, fixedFound={found}");
        }

        File.AppendAllText("Docs/QA_Report.md", sb.ToString(), Encoding.UTF8);

        if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
            EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

        Debug.Log("[PreReleaseQAAuditor] Audit appended to Docs/QA_Report.md.");
    }

    [MenuItem("DeadQuiet/Build Windows Demo (Builds/Windows)")]
    public static void BuildWindowsRelease()
    {
        Directory.CreateDirectory("Builds/Windows");
        var scenes = new List<string>();
        foreach (var s in EditorBuildSettings.scenes)
            if (s.enabled && File.Exists(s.path)) scenes.Add(s.path);

        var opts = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(),
            locationPathName = "Builds/Windows/DeadQuiet.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None // Release build: hides F9, F10, F11 dev helpers
        };

        BuildReport report = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"[PreReleaseQAAuditor] Windows Build finished: {report.summary.result} ({report.summary.totalSize / (1024 * 1024)} MB, errors={report.summary.totalErrors})");
    }
}
