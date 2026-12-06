using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Creates CameraSettings (Raid, Van, Map) and UISettings ScriptableObjects,
// applies CameraSettings to Main Camera in all gameplay scenes, configures CanvasScaler (1920x1080, Match 0.5)
// + UIScaleApplier, converts legacy UnityEngine.UI.Text to TextMeshProUGUI with Outline & dark backing,
// and enlarges HUD bars for readability across 16:9, 16:10, and 21:9.
// Menu: DeadQuiet > Apply Camera & UI Scale Settings
public static class ScaleAndUIBuilder
{
    const string CamDir = "Assets/Data/Camera/";
    const string UiResDir = "Assets/Resources/UI/";

    static readonly string[] Scenes =
    {
        "Assets/Scenes/Van.unity",
        "Assets/Scenes/GasStation.unity",
        "Assets/Scenes/Supermarket.unity",
        "Assets/Scenes/AutoService.unity",
        "Assets/Scenes/Prototype.unity",
    };

    [MenuItem("DeadQuiet/Apply Camera & UI Scale Settings")]
    public static void Build()
    {
        System.IO.Directory.CreateDirectory(CamDir.TrimEnd('/'));
        System.IO.Directory.CreateDirectory(UiResDir.TrimEnd('/'));

        // 1. CameraSettings ScriptableObjects
        var camRaid = MakeCam("CameraSettings_Raid", CameraSceneType.Raid, 6f, 5f, 8f, true, 0.75f, 10f, 10f);
        var camVan = MakeCam("CameraSettings_Van", CameraSceneType.Van, 4f, 4f, 4f, false, 0f, 10f, 10f);
        var camMap = MakeCam("CameraSettings_Map", CameraSceneType.Map, 8f, 6f, 11f, true, 1.0f, 10f, 10f);

        // 2. UISettings ScriptableObject
        var uiCfg = LoadOrCreate<UISettings>(UiResDir + "UISettings.asset");
        uiCfg.uiScale = 1.0f;
        uiCfg.referenceResolution = new Vector2(1920f, 1080f);
        uiCfg.matchWidthOrHeight = 0.5f;
        uiCfg.bodyFontSize = 28;
        uiCfg.captionFontSize = 24;
        uiCfg.titleFontSize = 42;
        uiCfg.hudIconSize = 64f;
        uiCfg.inventorySlotSize = 96f;
        uiCfg.tmpOutlineWidth = 0.2f;
        EditorUtility.SetDirty(uiCfg);

        // 3. Ensure TMP Essential Resources + sans-serif TMP_FontAsset exist
        if (!System.IO.File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"))
        {
            string pkg = System.IO.Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
            if (System.IO.File.Exists(pkg))
            {
                AssetDatabase.ImportPackage(pkg, false);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
        }
        TMP_FontAsset tmpFont = EnsureTmpFont();

        AssetDatabase.SaveAssets();

        // 4. Process all gameplay scenes
        foreach (string scenePath in Scenes)
        {
            if (!System.IO.File.Exists(scenePath)) continue;
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            bool isVan = scenePath.EndsWith("Van.unity");
            CameraSettings targetCamSettings = isVan ? camVan : camRaid;

            // Camera + CameraFollow
            Camera mainCam = Camera.main;
            if (mainCam == null) mainCam = Object.FindFirstObjectByType<Camera>();
            if (mainCam != null)
            {
                mainCam.orthographic = true;
                mainCam.orthographicSize = targetCamSettings.defaultOrthographicSize;

                // Disable PixelPerfectCamera if present
                foreach (var comp in mainCam.GetComponents<Behaviour>())
                {
                    if (comp != null && comp.GetType().Name.Contains("PixelPerfectCamera"))
                    {
                        comp.enabled = false;
                        EditorUtility.SetDirty(comp);
                    }
                }

                var cf = mainCam.GetComponent<CameraFollow>();
                if (cf == null) cf = mainCam.gameObject.AddComponent<CameraFollow>();
                var cfSo = new SerializedObject(cf);
                cfSo.FindProperty("settings").objectReferenceValue = targetCamSettings;
                if (isVan)
                {
                    var player = GameObject.Find("Player");
                    if (player != null && cfSo.FindProperty("target").objectReferenceValue == null)
                        cfSo.FindProperty("target").objectReferenceValue = player.transform;
                }
                cfSo.ApplyModifiedPropertiesWithoutUndo();
                cf.ApplySettings();
                EditorUtility.SetDirty(mainCam);
                EditorUtility.SetDirty(cf);
            }

            // CanvasScalers
            foreach (var scaler in Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = uiCfg.referenceResolution;
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = uiCfg.matchWidthOrHeight;
                var applier = scaler.GetComponent<UIScaleApplier>();
                if (applier == null) applier = scaler.gameObject.AddComponent<UIScaleApplier>();
                applier.settingsOverride = uiCfg;
                applier.Apply();
                EditorUtility.SetDirty(scaler);
                EditorUtility.SetDirty(applier);
            }

            // Convert legacy UnityEngine.UI.Text to TextMeshProUGUI and enlarge HUD bars
            UpgradeLegacyTextsAndHud(uiCfg, tmpFont);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[ScaleAndUIBuilder] Updated {scenePath} (OrthoSize={targetCamSettings.defaultOrthographicSize}, Zoom={targetCamSettings.allowMouseWheelZoom}).");
        }

        // Re-open GasStation as active scene
        if (System.IO.File.Exists("Assets/Scenes/GasStation.unity"))
            EditorSceneManager.OpenScene("Assets/Scenes/GasStation.unity", OpenSceneMode.Single);

        AssetDatabase.SaveAssets();
        Debug.Log("[ScaleAndUIBuilder] All scenes updated with CameraSettings, UISettings, CanvasScaler (1920x1080, Match 0.5), and TMP HUD.");
    }

    static void UpgradeLegacyTextsAndHud(UISettings uiCfg, TMP_FontAsset tmpFont)
    {
        var playerUi = Object.FindFirstObjectByType<PlayerUI>();
        Text[] legacyTexts = Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (var lt in legacyTexts)
        {
            if (lt == null) continue;
            GameObject go = lt.gameObject;
            string initialText = lt.text;
            Color color = lt.color;
            RectTransform rt = lt.GetComponent<RectTransform>();
            Vector2 anchoredPos = rt != null ? rt.anchoredPosition : Vector2.zero;
            Vector2 sizeDelta = rt != null ? rt.sizeDelta : new Vector2(360f, 64f);
            Vector2 anchorMin = rt != null ? rt.anchorMin : new Vector2(0f, 1f);
            Vector2 anchorMax = rt != null ? rt.anchorMax : new Vector2(0f, 1f);
            Vector2 pivot = rt != null ? rt.pivot : new Vector2(0f, 1f);

            bool wasWeaponStatus = false;
            if (playerUi != null)
            {
                var pSo = new SerializedObject(playerUi);
                if (pSo.FindProperty("weaponStatusText").objectReferenceValue == lt)
                    wasWeaponStatus = true;
            }

            Object.DestroyImmediate(lt);

            // Add subtle dark backing on a child or container if weapon status
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (tmp == null) tmp = go.AddComponent<TextMeshProUGUI>();
            if (tmpFont != null)
            {
                tmp.font = tmpFont;
                if (tmpFont.material != null)
                {
                    tmp.fontSharedMaterial = tmpFont.material;
                    if (tmpFont.material.HasProperty(ShaderUtilities.ID_OutlineWidth))
                        tmpFont.material.SetFloat(ShaderUtilities.ID_OutlineWidth, uiCfg.tmpOutlineWidth);
                    if (tmpFont.material.HasProperty(ShaderUtilities.ID_OutlineColor))
                        tmpFont.material.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(10, 10, 14, 240));
                }
            }

            tmp.text = initialText;
            tmp.fontSize = Mathf.Max(uiCfg.bodyFontSize, 32);
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color.a > 0.1f ? color : new Color(1f, 0.96f, 0.86f, 1f);
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;

            if (rt != null)
            {
                rt.anchorMin = anchorMin;
                rt.anchorMax = anchorMax;
                rt.pivot = pivot;
                rt.anchoredPosition = anchoredPos;
                rt.sizeDelta = new Vector2(Mathf.Max(sizeDelta.x, 420f), Mathf.Max(sizeDelta.y, uiCfg.hudIconSize));
            }

            if (wasWeaponStatus && playerUi != null)
            {
                var pSo = new SerializedObject(playerUi);
                pSo.FindProperty("weaponStatusTmp").objectReferenceValue = tmp;
                pSo.FindProperty("weaponStatusText").objectReferenceValue = null;
                pSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(playerUi);
            }
            EditorUtility.SetDirty(go);
        }

        // Ensure HUD HP/Stamina bars are readable (>= 28px height each, >= 280px width at 1080p)
        if (playerUi != null)
        {
            var pSo = new SerializedObject(playerUi);
            EnlargeBar(pSo.FindProperty("healthBarFill").objectReferenceValue as RectTransform, 280f, 30f);
            EnlargeBar(pSo.FindProperty("staminaBarFill").objectReferenceValue as RectTransform, 280f, 24f);
            EditorUtility.SetDirty(playerUi);
        }
    }

    static void EnlargeBar(RectTransform fill, float minWidth, float minHeight)
    {
        if (fill == null) return;
        float w = Mathf.Max(fill.sizeDelta.x, minWidth);
        float h = Mathf.Max(fill.sizeDelta.y, minHeight);
        fill.sizeDelta = new Vector2(w, h);
        EditorUtility.SetDirty(fill);

        if (fill.parent is RectTransform bg && bg.name.ToLowerInvariant().Contains("bar"))
        {
            bg.sizeDelta = new Vector2(Mathf.Max(bg.sizeDelta.x, w + 8f), Mathf.Max(bg.sizeDelta.y, h + 8f));
            EditorUtility.SetDirty(bg);
        }
    }

    static TMP_FontAsset EnsureTmpFont()
    {
        string path = UiResDir + "Font_Main_TMP.asset";
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (existing != null) return existing;

        // Check if any TMP_FontAsset already exists in project
        string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset");
        foreach (string g in guids)
        {
            var f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(g));
            if (f != null) return f;
        }

        Font srcFont = AssetDatabase.LoadAssetAtPath<Font>(UiResDir + "Roboto-Bold.ttf");
        if (srcFont == null) srcFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (srcFont == null) return null;

        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(srcFont);
        if (fontAsset == null) return null;
        fontAsset.name = "Font_Main_TMP";
        if (fontAsset.material == null)
        {
            Shader sh = Shader.Find("TextMeshPro/Mobile/Distance Field") ?? Shader.Find("TextMeshPro/Distance Field");
            if (sh != null)
            {
                var mat = new Material(sh) { name = "Font_Main_TMP Material" };
                if (fontAsset.atlasTexture != null) mat.SetTexture(ShaderUtilities.ID_MainTex, fontAsset.atlasTexture);
                fontAsset.material = mat;
            }
        }
        AssetDatabase.CreateAsset(fontAsset, path);
        if (fontAsset.material != null)
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
        if (fontAsset.atlasTextures != null)
        {
            foreach (var tex in fontAsset.atlasTextures)
                if (tex != null) AssetDatabase.AddObjectToAsset(tex, fontAsset);
        }
        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        return fontAsset;
    }

    static CameraSettings MakeCam(string file, CameraSceneType type, float defSize, float minSize, float maxSize,
        bool allowZoom, float step, float zoomSmooth, float followSmooth)
    {
        var c = LoadOrCreate<CameraSettings>(CamDir + file + ".asset");
        c.sceneType = type;
        c.defaultOrthographicSize = defSize;
        c.minOrthographicSize = minSize;
        c.maxOrthographicSize = maxSize;
        c.allowMouseWheelZoom = allowZoom;
        c.zoomStep = step;
        c.zoomSmoothSpeed = zoomSmooth;
        c.followSmoothSpeed = followSmooth;
        c.zOffset = -10f;
        EditorUtility.SetDirty(c);
        return c;
    }

    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null)
        {
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
        }
        return a;
    }
}
