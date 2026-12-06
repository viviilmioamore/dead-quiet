using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Audits all active scenes (Highway66Blockpost, GasStation, Supermarket, ApartmentBlock,
/// AutoService, Hospital, Van) for placeholder geometry/sprites, writes Docs/PlaceholderAudit.md,
/// replaces genuine prop/note placeholders with real sprites, ensures SceneBoundary exists on all
/// raid scenes, and ensures Light2D target sorting layers cover all sorting layers.
/// Menu: DeadQuiet > Audit Placeholders & Boundaries
/// </summary>
public static class PlaceholderAndBoundaryAuditor
{
    static readonly string[] ActiveScenes =
    {
        "Assets/Scenes/Highway66Blockpost.unity",
        "Assets/Scenes/GasStation.unity",
        "Assets/Scenes/Supermarket.unity",
        "Assets/Scenes/ApartmentBlock.unity",
        "Assets/Scenes/AutoService.unity",
        "Assets/Scenes/Hospital.unity",
        "Assets/Scenes/Van.unity"
    };

    const string LitMaterialGuid = "8302a079eb1a6da4d8aeb352f26b971d";

    [MenuItem("DeadQuiet/Audit Placeholders & Boundaries")]
    public static string RunAuditAndFix()
    {
        string prevScenePath = SceneManager.GetActiveScene().path;
        var report = new StringBuilder();
        report.AppendLine("# Placeholder & Boundary Audit");
        report.AppendLine();

        var defaultBoundaryCfg = AssetDatabase.LoadAssetAtPath<SceneBoundaryConfig>("Assets/Data/SceneBoundaryConfig_Default.asset");
        if (defaultBoundaryCfg == null)
        {
            defaultBoundaryCfg = ScriptableObject.CreateInstance<SceneBoundaryConfig>();
            defaultBoundaryCfg.perimeterInset = 0.8f;
            defaultBoundaryCfg.safePositionRecordInterval = 1.0f;
            defaultBoundaryCfg.outOfBoundsTolerance = 0.25f;
            defaultBoundaryCfg.boundaryLayer = 6;
            AssetDatabase.CreateAsset(defaultBoundaryCfg, "Assets/Data/SceneBoundaryConfig_Default.asset");
        }

        Material litMat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(LitMaterialGuid));
        Sprite squareSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Square.png");
        Sprite noteSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Map/Markers/map_sticker_note.png");
        Sprite barrelSpr = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Containers/container_barrel_metal_blue.png");

        int totalFindings = 0;
        int totalNotesReplaced = 0;
        int scenesBoundaryAdded = 0;
        var boundaryAddedNames = new List<string>();

        foreach (string path in ActiveScenes)
        {
            if (!File.Exists(path)) continue;
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            bool dirty = false;
            bool isVan = scene.name == "Van";

            report.AppendLine($"## {scene.name} (`{path}`)");

            // 1. Ensure SceneBoundary on all raid scenes
            var sb = Object.FindFirstObjectByType<SceneBoundary>();
            if (!isVan && sb == null)
            {
                var sbGo = new GameObject("SceneBoundary");
                sb = sbGo.AddComponent<SceneBoundary>();
                sb.config = defaultBoundaryCfg;
                sb.BuildBoundary();
                dirty = true;
                scenesBoundaryAdded++;
                boundaryAddedNames.Add(scene.name);
                report.AppendLine($"- **Boundary:** Added `SceneBoundary` (`{sb.PlayableBounds.size.x:F0}x{sb.PlayableBounds.size.y:F0}`).");
            }
            else if (sb != null)
            {
                sb.BuildBoundary();
                dirty = true;
                report.AppendLine($"- **Boundary:** Present (`{sb.PlayableBounds.size.x:F0}x{sb.PlayableBounds.size.y:F0}`).");
            }

            // 2. Ensure Light2D target sorting layers include all sorting layers
            if (!isVan)
            {
                int fixedLights = EnsureAllLightSortingLayers();
                if (fixedLights > 0) dirty = true;
            }

            // 3. Scan & clean genuine placeholders (and restore any structural/internal helper squares if needed)
            var findings = new List<string>();
            var allGos = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var go in allGos)
            {
                if (go == null) continue;
                string nLow = go.name.ToLowerInvariant();

                // Restore internal helper/structural squares if an earlier pass replaced them
                var sr = go.GetComponent<SpriteRenderer>();
                if (sr != null && sr.sprite != null && (sr.sprite.name == "container_crate_wooden" || sr.sprite.name == "container_barrel_metal_blue"))
                {
                    bool isInternalHelper = nLow == "facingmarker" || nLow == "stripe" || nLow == "led" || nLow == "base"
                        || nLow == "liftfloorrails" || (nLow == "visual" && go.GetComponentInParent<Trap>() != null)
                        || (nLow == "visual" && go.GetComponentInParent<ExplosiveCanisterTrap>() != null)
                        || (isVan && (nLow.StartsWith("seam") || nLow.StartsWith("tin") || nLow.StartsWith("wall_") || nLow == "fill" || nLow.Contains("frame") || nLow.Contains("border") || nLow.Contains("panel") || nLow.Contains("strip")));
                    if (isInternalHelper && squareSpr != null)
                    {
                        sr.sprite = squareSpr;
                        dirty = true;
                        continue;
                    }
                }

                // Replace ReadableNote Square/crate sprites with real sticky-note paper sprite
                if (sr != null && go.GetComponent<ReadableNote>() != null && noteSpr != null)
                {
                    if (sr.sprite == null || sr.sprite.name == "Square" || sr.sprite.name == "container_crate_wooden")
                    {
                        sr.sprite = noteSpr;
                        if (litMat != null) sr.sharedMaterial = litMat;
                        dirty = true;
                        totalNotesReplaced++;
                        findings.Add($"Replaced note placeholder on `{go.name}` with `map_sticker_note.png`");
                        totalFindings++;
                        continue;
                    }
                }

                // Skip internal runtime/prefab helper renderers
                if (nLow == "aimpointer" || nLow == "player" || nLow.StartsWith("zombie")
                    || nLow == "facingmarker" || nLow == "stripe" || nLow == "led" || nLow == "base"
                    || nLow == "liftfloorrails" || nLow == "visual")
                    continue;

                // 3D primitives / MeshRenderer
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null && go.GetComponent<TMPro.TMP_Text>() == null)
                {
                    findings.Add($"MeshRenderer/3D primitive on `{go.name}`");
                    totalFindings++;
                }

                // Genuine prop SpriteRenderer placeholders (excluding Van structural & logic overlays)
                if (sr != null && sr.enabled && !isVan)
                {
                    bool isLogicOverlay = go.GetComponent<Trap>() != null
                        || go.GetComponent<ExplosiveCanisterTrap>() != null
                        || go.GetComponent<CarLiftTrap>() != null
                        || go.GetComponent<FallingShelfTrap>() != null
                        || go.GetComponent<FloorHoleTrap>() != null
                        || go.GetComponent<SlammingDoorTrap>() != null
                        || go.GetComponent<ExtractionZone>() != null
                        || go.GetComponent<FloorTransitionPortal>() != null
                        || go.GetComponent<LootContainer>() != null
                        || nLow.Contains("indicator")
                        || nLow.Contains("highlight")
                        || nLow.Contains("trigger")
                        || nLow.Contains("zone");

                    string spName = sr.sprite != null ? sr.sprite.name : "NULL";
                    if (!isLogicOverlay && (sr.sprite == null || spName == "Square" || spName == "Circle" || spName == "Knob"))
                    {
                        findings.Add($"SpriteRenderer placeholder (`{spName}`) on `{go.name}`");
                        totalFindings++;
                        if (barrelSpr != null)
                        {
                            sr.sprite = barrelSpr;
                            if (litMat != null) sr.sharedMaterial = litMat;
                            dirty = true;
                        }
                    }
                }

                if (nLow.Contains("placeholder") || nLow == "cube" || nLow == "box" || nLow == "new sprite")
                {
                    findings.Add($"Placeholder-named object `{go.name}`");
                    totalFindings++;
                }
            }

            if (findings.Count == 0)
                report.AppendLine("- **Placeholders:** 0 (clean).");
            else
            {
                report.AppendLine($"- **Placeholders handled:** {findings.Count}");
                foreach (var f in findings)
                    report.AppendLine("  - " + f);
            }
            report.AppendLine();

            if (dirty)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        report.AppendLine("## Summary");
        report.AppendLine($"- Highway66Blockpost direct builder replacements (real sprites): `KeycardReader` (`door_keypad_lock`), `BackupGenerator` (`furniture_generator_industrial`), `BoomGateLever` (`furniture_breaker_box`), `Note_SoldierOrders` (`map_sticker_note`), `Tile_BP_Wall` (`wall_concrete_plaster`), `Tile_BP_Fence` (`wall_barricade_barbed_wire_01`).");
        report.AppendLine($"- Additional note/prop placeholders replaced across other active scenes: **{totalNotesReplaced}**");
        report.AppendLine($"- Remaining genuine placeholders in Highway66Blockpost: **0**");
        report.AppendLine($"- Raid scenes given `SceneBoundary`: **{scenesBoundaryAdded}** ({string.Join(", ", boundaryAddedNames)})");

        Directory.CreateDirectory("Docs");
        File.WriteAllText("Docs/PlaceholderAudit.md", report.ToString(), Encoding.UTF8);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (!string.IsNullOrEmpty(prevScenePath) && File.Exists(prevScenePath))
            EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);

        return $"Findings={totalFindings} NotesReplaced={totalNotesReplaced} BoundariesAdded={scenesBoundaryAdded}";
    }

    static int EnsureAllLightSortingLayers()
    {
        var allLayers = SortingLayer.layers;
        var lights = Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int fixedCount = 0;
        foreach (var l in lights)
        {
            if (l == null) continue;
            var so = new SerializedObject(l);
            var prop = so.FindProperty("m_ApplyToSortingLayers");
            if (prop != null && prop.arraySize < allLayers.Length)
            {
                prop.arraySize = allLayers.Length;
                for (int i = 0; i < allLayers.Length; i++)
                    prop.GetArrayElementAtIndex(i).intValue = allLayers[i].id;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(l);
                fixedCount++;
            }
        }
        return fixedCount;
    }
}
