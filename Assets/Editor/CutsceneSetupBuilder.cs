using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

/// <summary>
/// Configures cutscene sprite imports (Bilinear, Compression None, Full Rect, Max Size 4096, Clamp),
/// adds pooled cutscene VFXData to VFXSettings, creates the 45s TimelineAsset with SignalTrack cues,
/// creates CutsceneData_Ending & CreditsData_DeadQuiet in Resources/Cutscene, and wires Highway66Blockpost.
/// Menu: DeadQuiet > Setup Ending Cutscene Assets
/// </summary>
[InitializeOnLoad]
public static class CutsceneSetupBuilder
{
    const string CutsceneResDir = "Assets/Resources/Cutscene/";
    const string DataDir = "Assets/Data/Highway66Blockpost/";
    const string VfxDir = "Assets/Data/Highway66Blockpost/VFX/";
    const string PrefabDir = "Assets/Data/Highway66Blockpost/Prefabs/";
    const string SignalDir = "Assets/Data/Highway66Blockpost/TimelineSignals/";

    static CutsceneSetupBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(CutsceneResDir + "CutsceneData_Ending.asset"))
            {
                string res = SetupAll();
                Debug.Log("[CutsceneSetupBuilder] Auto-initialized ending cutscene assets: " + res);
            }
        };
    }

    public static void SetupAllBatch()
    {
        string res = SetupAll();
        Debug.Log("[CutsceneSetupBuilder] " + res);
    }

    [MenuItem("DeadQuiet/Setup Ending Cutscene Assets")]
    public static string SetupAll()
    {
        foreach (string d in new[] { CutsceneResDir, DataDir, VfxDir, PrefabDir, SignalDir })
            Directory.CreateDirectory(d.TrimEnd('/'));

        // 1. Configure all sprites in Assets/Sprites/Cutscene
        int reimported = ConfigureCutsceneSpriteImports();

        // 2. Register pooled cutscene VFXData in Resources/VFX/VFXSettings.asset
        int vfxAdded = SetupCutsceneVFX();

        // 3. Create Light2D template prefab with ALL 7 sorting layers baked in
        GameObject lightPrefab = CreateLight2DTemplatePrefab();

        // 4. Create 45-second TimelineAsset with SignalTrack & shot markers
        TimelineAsset timeline = CreateTimelineAsset();

        // 5. Create CreditsData & CutsceneData in Resources/Cutscene/
        CreditsData credits = CreateOrUpdateCreditsData();
        CutsceneData cutscene = CreateOrUpdateCutsceneData(timeline, lightPrefab);

        // 6. Wire onto EndingCutsceneController in Highway66Blockpost.unity
        string prevScene = SceneManager.GetActiveScene().path;
        if (File.Exists("Assets/Scenes/Highway66Blockpost.unity"))
        {
            Scene sc = EditorSceneManager.OpenScene("Assets/Scenes/Highway66Blockpost.unity", OpenSceneMode.Single);
            var ctrl = Object.FindFirstObjectByType<EndingCutsceneController>();
            if (ctrl == null)
            {
                var go = new GameObject("EndingCutsceneController");
                ctrl = go.AddComponent<EndingCutsceneController>();
            }
            ctrl.cutsceneData = cutscene;
            ctrl.creditsData = credits;
            EditorUtility.SetDirty(ctrl);
            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene) && prevScene != SceneManager.GetActiveScene().path)
            EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

        return $"Reimported={reimported} VFXAdded={vfxAdded} Timeline=OK CutsceneData=OK CreditsData=OK";
    }

    static int ConfigureCutsceneSpriteImports()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Sprites/Cutscene" });
        int count = 0;
        foreach (string g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp == null) continue;

            bool changed = false;
            if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; changed = true; }
            if (imp.filterMode != FilterMode.Bilinear) { imp.filterMode = FilterMode.Bilinear; changed = true; }
            if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (imp.maxTextureSize != 4096) { imp.maxTextureSize = 4096; changed = true; }
            if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; changed = true; }

            var texSettings = new TextureImporterSettings();
            imp.ReadTextureSettings(texSettings);
            if (texSettings.spriteMeshType != SpriteMeshType.FullRect)
            {
                texSettings.spriteMeshType = SpriteMeshType.FullRect;
                imp.SetTextureSettings(texSettings);
                changed = true;
            }

            if (changed)
            {
                imp.SaveAndReimport();
                count++;
            }
        }
        return count;
    }

    static int SetupCutsceneVFX()
    {
        var vfxSettings = AssetDatabase.LoadAssetAtPath<VFXSettings>("Assets/Resources/VFX/VFXSettings.asset");
        if (vfxSettings == null) return 0;

        int added = 0;
        added += EnsureVfx(vfxSettings, "cutscene_dust_cloud", VFXKind.SmokePuff, 0.9f, 1.8f,
            new Color(0.72f, 0.68f, 0.62f, 0.65f), new Color(0.45f, 0.43f, 0.40f, 0.1f), 16, 1.5f, 5.0f, 0.28f, 0.62f, false, false);
        added += EnsureVfx(vfxSettings, "cutscene_sparks", VFXKind.ParticleBurst, 0.45f, 1.1f,
            new Color(1.0f, 0.85f, 0.35f, 1f), new Color(1.0f, 0.45f, 0.12f, 0.8f), 14, 3.0f, 9.0f, 0.06f, 0.14f, true, true);
        added += EnsureVfx(vfxSettings, "cutscene_blood_splatter", VFXKind.ParticleBurst, 0.55f, 1.4f,
            new Color(0.68f, 0.06f, 0.06f, 0.95f), new Color(0.38f, 0.02f, 0.02f, 0.7f), 20, 2.5f, 8.0f, 0.10f, 0.24f, false, false);
        added += EnsureVfx(vfxSettings, "cutscene_barrier_debris", VFXKind.DebrisCloud, 0.85f, 1.7f,
            new Color(0.78f, 0.74f, 0.68f, 0.9f), new Color(0.35f, 0.32f, 0.28f, 0.6f), 26, 4.0f, 11.0f, 0.12f, 0.28f, true, true);

        EditorUtility.SetDirty(vfxSettings);
        return added;
    }

    static int EnsureVfx(VFXSettings settings, string id, VFXKind kind, float dur, float scale, Color c1, Color c2, int count, float sMin, float sMax, float szMin, float szMax, bool shard, bool useLight)
    {
        string path = VfxDir + "VFXData_" + id + ".asset";
        var d = AssetDatabase.LoadAssetAtPath<VFXData>(path);
        if (d == null)
        {
            d = ScriptableObject.CreateInstance<VFXData>();
            AssetDatabase.CreateAsset(d, path);
        }
        d.id = id;
        d.kind = kind;
        d.duration = dur;
        d.scale = scale;
        d.color = c1;
        d.secondaryColor = c2;
        d.particleCount = count;
        d.particleSpeedMin = sMin;
        d.particleSpeedMax = sMax;
        d.particleSizeMin = szMin;
        d.particleSizeMax = szMax;
        d.useShardShape = shard;
        d.useLight = useLight;
        d.lightIntensity = 1.4f;
        d.lightRadius = 5.5f;
        d.lightDuration = 0.06f;
        d.synthFrequency = 0f; // audio driven by CutsceneData slots
        EditorUtility.SetDirty(d);

        if (!settings.effects.Contains(d))
        {
            settings.effects.Add(d);
            return 1;
        }
        return 0;
    }

    static GameObject CreateLight2DTemplatePrefab()
    {
        string path = PrefabDir + "CutsceneLight2DTemplate.prefab";
        var go = new GameObject("CutsceneLight2DTemplate");
        var l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;

        var allLayers = SortingLayer.layers;
        var so = new SerializedObject(l);
        var prop = so.FindProperty("m_ApplyToSortingLayers");
        if (prop != null)
        {
            prop.arraySize = allLayers.Length;
            for (int i = 0; i < allLayers.Length; i++)
                prop.GetArrayElementAtIndex(i).intValue = allLayers[i].id;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return saved;
    }

    static TimelineAsset CreateTimelineAsset()
    {
        string path = DataDir + "EndingCutsceneTimeline.playable";
        var tl = AssetDatabase.LoadAssetAtPath<TimelineAsset>(path);
        if (tl == null)
        {
            tl = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(tl, path);
        }

        tl.durationMode = TimelineAsset.DurationMode.FixedLength;
        tl.fixedDuration = 45.0;

        // Ensure SignalTrack exists with shot cues
        SignalTrack sigTrack = null;
        foreach (var tr in tl.GetOutputTracks())
        {
            if (tr is SignalTrack st) { sigTrack = st; break; }
        }
        if (sigTrack == null)
            sigTrack = tl.CreateTrack<SignalTrack>(null, "CutsceneCues");

        // Clear existing markers before rebuilding cleanly
        var existing = new List<IMarker>(sigTrack.GetMarkers());
        foreach (var m in existing) sigTrack.DeleteMarker(m);

        AddSignalMarker(sigTrack, "Sig_Shot1_Start", 0.0);
        AddSignalMarker(sigTrack, "Sig_SlowMo_Start", 7.7);
        AddSignalMarker(sigTrack, "Sig_Barrier_Impact", 9.2);
        AddSignalMarker(sigTrack, "Sig_Shot2_Cockpit", 14.0);
        AddSignalMarker(sigTrack, "Sig_Shot3_Dawn", 22.0);
        AddSignalMarker(sigTrack, "Sig_Shot4_TitleCredits", 32.0);

        EditorUtility.SetDirty(tl);
        return tl;
    }

    static void AddSignalMarker(SignalTrack track, string name, double time)
    {
        string sigPath = SignalDir + name + ".signal";
        var sig = AssetDatabase.LoadAssetAtPath<SignalAsset>(sigPath);
        if (sig == null)
        {
            sig = ScriptableObject.CreateInstance<SignalAsset>();
            AssetDatabase.CreateAsset(sig, sigPath);
        }
        var emitter = track.CreateMarker<SignalEmitter>(time);
        emitter.asset = sig;
    }

    static CreditsData CreateOrUpdateCreditsData()
    {
        string path = CutsceneResDir + "CreditsData_DeadQuiet.asset";
        var cd = AssetDatabase.LoadAssetAtPath<CreditsData>(path);
        if (cd == null)
        {
            cd = ScriptableObject.CreateInstance<CreditsData>();
            AssetDatabase.CreateAsset(cd, path);
        }
        cd.gameTitle = "DEAD QUIET";
        cd.thanksLine = "Thanks for playing";
        cd.statsHeader = "Run Summary";
        cd.creditsHeader = "Credits";
        cd.madeWithUnityLine = "Made with Unity";
        cd.speedUpCreditsHint = "Press any key to skip credits";
        cd.mainMenuButtonLabel = "Main Menu";
        cd.quitButtonLabel = "Quit";
        if (cd.entries == null || cd.entries.Count == 0)
        {
            cd.entries = new List<CreditsData.CreditEntry>
            {
                new CreditsData.CreditEntry { role = "Design & Development", personName = "Arina ViviDev" },
                new CreditsData.CreditEntry { role = "Art", personName = "Arina ViviDev" },
                new CreditsData.CreditEntry { role = "Music & SFX", personName = "[Placeholder]" },
            };
        }
        EditorUtility.SetDirty(cd);
        return cd;
    }

    static CutsceneData CreateOrUpdateCutsceneData(TimelineAsset timeline, GameObject lightPrefab)
    {
        string path = CutsceneResDir + "CutsceneData_Ending.asset";
        var d = AssetDatabase.LoadAssetAtPath<CutsceneData>(path);
        if (d == null)
        {
            d = ScriptableObject.CreateInstance<CutsceneData>();
            AssetDatabase.CreateAsset(d, path);
        }

        d.timelineAsset = timeline;
        d.light2DTemplatePrefab = lightPrefab;
        d.zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie.prefab");
        d.skipCircleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Circle.png");

        d.vanDefaultSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Cutscene/cutscene_sprites/van_default.png");
        d.vanDamagedSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Cutscene/cutscene_sprites/van_damaged.png");
        d.illusCockpitSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Cutscene/cutscene_sprites/illus_02_cockpit.png");
        d.illusDawnSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Cutscene/cutscene_sprites/illus_01_van_dawn.png");
        d.illusTitleBgSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Cutscene/cutscene_sprites/illus_03_title_bg.png");
        d.boomBarrierLeftSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Cutscene/road/boom_barrier_left.png");
        d.boomBarrierRightSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Cutscene/road/boom_barrier_right.png");
        d.debrisSprites = new[]
        {
            AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Cutscene/road/concrete_chunk_1.png"),
            AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Cutscene/road/concrete_chunk_2.png"),
            AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Cutscene/road/concrete_chunk_3.png"),
            AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Cutscene/road/plank_1.png"),
            AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Cutscene/road/plank_2.png"),
            AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Cutscene/road/bent_metal.png"),
            AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Cutscene/road/jersey_barrier.png"),
            AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Containers/container_barrel_metal_blue.png"),
        };

        d.vanLengthTiles = 3.2f;
        d.vanWobbleDegrees = 2.5f;
        d.letterboxRetractDuration = 0.4f;
        d.shot1To2Crossfade = 0.55f;
        d.coverOverscan = 1.12f;
        d.cutsceneCameraBgColor = new Color(0.055f, 0.082f, 0.125f, 1f);
        d.creditsScrimColor = new Color(0.05f, 0.08f, 0.13f, 0.42f);
        d.anchorFrontLeftHeadlight = new Vector2(-0.46f, 1.48f);
        d.anchorFrontRightHeadlight = new Vector2(0.46f, 1.48f);
        d.anchorRearLeftTail = new Vector2(-0.46f, -1.52f);
        d.anchorRearRightTail = new Vector2(0.46f, -1.52f);
        d.anchorExhaust = new Vector2(-0.24f, -1.62f);
        d.anchorFrontBumper = new Vector2(0.0f, 1.60f);
        d.anchorWheelFL = new Vector2(-0.62f, 0.92f);
        d.anchorWheelFR = new Vector2(0.62f, 0.92f);
        d.anchorWheelRL = new Vector2(-0.62f, -0.96f);
        d.anchorWheelRR = new Vector2(0.62f, -0.96f);

        EditorUtility.SetDirty(d);
        return d;
    }
}
