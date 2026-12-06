using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

/// <summary>
/// Repeatable character animation pipeline:
/// 1) Normalizes raw frames from Assets/animations (read-only) into Assets/Animations_Processed/<Character>/<Animation>
///    using a common canvas per character with 1:1 pixel copy (no scaling, no bilinear) and unified body anchor.
/// 2) Computes exact PPU from CharacterVisualData.targetHeightUnits and imports processed frames.
/// 3) Generates Sprite-only AnimationClips, AnimatorControllers, and SpriteAtlases.
/// 4) Wires Visual (Characters sorting layer, SpriteLitMaterial, scale 1, AlwaysAnimate) and colliders
///    into Zombie.prefab and all scenes.
/// Menu: DeadQuiet > Build Character Animations
/// </summary>
public static class AnimationAssetBuilder
{
    const string SourceRoot = "Assets/animations";
    const string ProcessedRoot = "Assets/Animations_Processed";
    const string OutputRoot = "Assets/AnimationsGenerated";
    const string SettingsPath = "Assets/Data/Animation/AnimationSettings.asset";
    const string PlayerVisualDataPath = "Assets/Data/Animation/CharacterVisualData_Player.asset";
    const string ZombieVisualDataPath = "Assets/Data/Animation/CharacterVisualData_Zombie.asset";
    const string ZombiePrefabPath = "Assets/Prefabs/Zombie.prefab";
    const string LitMaterialGuid = "8302a079eb1a6da4d8aeb352f26b971d";

    [MenuItem("DeadQuiet/Build Character Animations")]
    public static void BuildAll()
    {
        Step1_NormalizeFrames();
        Step2_ImportAndBuildAssets();
        Step3_WirePrefabAndScenes();
        Debug.Log("[AnimationAssetBuilder] Full pipeline completed.");
    }

    public static void Step1_NormalizeFrames()
    {
        var playerData = EnsureVisualData(PlayerVisualDataPath, "Player", 1.0f, 0.32f, "Characters", 5);
        var zombieData = EnsureVisualData(ZombieVisualDataPath, "Zombie", 1.35f, 0.34f, "Characters", 4);

        NormalizeCharacter(playerData, "Player", new[]
        {
            ("player_idle", "Idle"),
            ("player_walk", "Walk")
        });

        NormalizeCharacter(zombieData, "Zombie", new[]
        {
            ("zombie_idle", "Idle"),
            ("zombie_walk", "Walk"),
            ("zombie_attack", "Attack")
        });

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    public static void Step2_ImportAndBuildAssets()
    {
        var settings = EnsureSettings();
        var playerData = EnsureVisualData(PlayerVisualDataPath, "Player", 1.0f, 0.32f, "Characters", 5);
        var zombieData = EnsureVisualData(ZombieVisualDataPath, "Zombie", 1.35f, 0.34f, "Characters", 4);

        Directory.CreateDirectory(OutputRoot);

        ImportProcessedFolder(ProcessedRoot + "/Player/Idle", playerData.calculatedPpu, playerData.pivotNormalized);
        ImportProcessedFolder(ProcessedRoot + "/Player/Walk", playerData.calculatedPpu, playerData.pivotNormalized);
        ImportProcessedFolder(ProcessedRoot + "/Zombie/Idle", zombieData.calculatedPpu, zombieData.pivotNormalized);
        ImportProcessedFolder(ProcessedRoot + "/Zombie/Walk", zombieData.calculatedPpu, zombieData.pivotNormalized);
        ImportProcessedFolder(ProcessedRoot + "/Zombie/Attack", zombieData.calculatedPpu, zombieData.pivotNormalized);

        AssetDatabase.SaveAssets();

        var clipPlayerIdle = BuildClip(ProcessedRoot + "/Player/Idle", OutputRoot + "/Player_Idle.anim", settings.playerIdleFps, true);
        var clipPlayerWalk = BuildClip(ProcessedRoot + "/Player/Walk", OutputRoot + "/Player_Walk.anim", settings.playerWalkFps, true);
        var clipZombieIdle = BuildClip(ProcessedRoot + "/Zombie/Idle", OutputRoot + "/Zombie_Idle.anim", settings.zombieIdleFps, true);
        var clipZombieWalk = BuildClip(ProcessedRoot + "/Zombie/Walk", OutputRoot + "/Zombie_Walk.anim", settings.zombieWalkFps, true);
        var clipZombieAttack = BuildClip(ProcessedRoot + "/Zombie/Attack", OutputRoot + "/Zombie_Attack.anim", settings.zombieAttackFps, false);

        BuildPlayerController(OutputRoot + "/PlayerAnimator.controller", clipPlayerIdle, clipPlayerWalk, settings);
        BuildZombieController(OutputRoot + "/ZombieAnimator.controller", clipZombieIdle, clipZombieWalk, clipZombieAttack, settings);

        BuildSpriteAtlas(OutputRoot + "/Atlas_Player.spriteatlas", new[] { ProcessedRoot + "/Player/Idle", ProcessedRoot + "/Player/Walk" });
        BuildSpriteAtlas(OutputRoot + "/Atlas_Zombie.spriteatlas", new[] { ProcessedRoot + "/Zombie/Idle", ProcessedRoot + "/Zombie/Walk", ProcessedRoot + "/Zombie/Attack" });

        AssetDatabase.SaveAssets();
    }

    public static void Step3_WirePrefabAndScenes()
    {
        var settings = EnsureSettings();
        var playerData = EnsureVisualData(PlayerVisualDataPath, "Player", 1.0f, 0.32f, "Characters", 5);
        var zombieData = EnsureVisualData(ZombieVisualDataPath, "Zombie", 1.35f, 0.34f, "Characters", 4);

        var playerCtrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(OutputRoot + "/PlayerAnimator.controller");
        var zombieCtrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(OutputRoot + "/ZombieAnimator.controller");
        var playerDefaultSprite = LoadFirstSprite(ProcessedRoot + "/Player/Idle");
        var zombieDefaultSprite = LoadFirstSprite(ProcessedRoot + "/Zombie/Idle");
        var litMat = LoadLitMaterial();

        WireZombiePrefab(zombieCtrl, zombieDefaultSprite, settings, zombieData, litMat);
        WireAllScenes(playerCtrl, playerDefaultSprite, playerData, zombieCtrl, zombieDefaultSprite, zombieData, settings, litMat);

        AssetDatabase.SaveAssets();
    }

    public static AnimationSettings EnsureSettings()
    {
        Directory.CreateDirectory("Assets/Data/Animation");
        var settings = AssetDatabase.LoadAssetAtPath<AnimationSettings>(SettingsPath);
        if (settings != null) return settings;

        settings = ScriptableObject.CreateInstance<AnimationSettings>();
        AssetDatabase.CreateAsset(settings, SettingsPath);
        AssetDatabase.SaveAssets();
        return settings;
    }

    public static CharacterVisualData EnsureVisualData(
        string path, string charId, float targetHeight, float colliderRadius, string sortingLayer, int sortingOrder)
    {
        Directory.CreateDirectory("Assets/Data/Animation");
        var data = AssetDatabase.LoadAssetAtPath<CharacterVisualData>(path);
        if (data != null) return data;

        data = ScriptableObject.CreateInstance<CharacterVisualData>();
        data.characterId = charId;
        data.targetHeightUnits = targetHeight;
        data.colliderRadius = colliderRadius;
        data.sortingLayerName = sortingLayer;
        data.sortingOrder = sortingOrder;
        data.pivotNormalized = new Vector2(0.5f, 0.5f);
        AssetDatabase.CreateAsset(data, path);
        AssetDatabase.SaveAssets();
        return data;
    }

    static Material LoadLitMaterial()
    {
        string matPath = AssetDatabase.GUIDToAssetPath(LitMaterialGuid);
        if (!string.IsNullOrEmpty(matPath))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m != null) return m;
        }
        return AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/SpriteLitMaterial.mat");
    }

    /// <summary>
    /// Reads all raw PNGs for a character, finds a single common canvas centered on the idle body anchor,
    /// and writes exact 1:1 pixel copies (no scaling, no filtering) to Assets/Animations_Processed/<Character>/<Animation>.
    /// </summary>
    static void NormalizeCharacter(CharacterVisualData visualData, string charName, (string srcFolder, string dstName)[] anims)
    {
        // Pass 1: find body anchor in Idle frame 0, and max extent around that anchor across ALL frames
        int anchorX = -1, anchorY = -1;
        int idleOpaqueH = 0;
        int maxLeft = 0, maxRight = 0, maxDown = 0, maxUp = 0;

        foreach (var (srcFolder, _) in anims)
        {
            string dir = SourceRoot + "/" + srcFolder;
            if (!Directory.Exists(dir)) continue;
            string[] files = Directory.GetFiles(dir, "*.png");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < files.Length; i++)
            {
                byte[] bytes = File.ReadAllBytes(files[i]);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.LoadImage(bytes);
                var px = tex.GetPixels32();
                int w = tex.width, h = tex.height;

                int x0 = w, y0 = h, x1 = -1, y1 = -1;
                for (int y = 0; y < h; y++)
                {
                    int row = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        if (px[row + x].a > 15)
                        {
                            if (x < x0) x0 = x;
                            if (y < y0) y0 = y;
                            if (x > x1) x1 = x;
                            if (y > y1) y1 = y;
                        }
                    }
                }

                if (x1 >= x0 && y1 >= y0)
                {
                    if (anchorX < 0)
                    {
                        anchorX = (x0 + x1) / 2;
                        anchorY = (y0 + y1) / 2;
                        idleOpaqueH = y1 - y0 + 1;
                    }
                    maxLeft = Mathf.Max(maxLeft, anchorX - x0);
                    maxRight = Mathf.Max(maxRight, x1 - anchorX);
                    maxDown = Mathf.Max(maxDown, anchorY - y0);
                    maxUp = Mathf.Max(maxUp, y1 - anchorY);
                }

                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        if (anchorX < 0 || idleOpaqueH <= 0)
        {
            Debug.LogWarning("[AnimationAssetBuilder] No opaque pixels found for " + charName);
            return;
        }

        const int margin = 4;
        int halfW = Mathf.Max(maxLeft, maxRight) + margin;
        int halfH = Mathf.Max(maxDown, maxUp) + margin;
        int canvasW = ((halfW * 2 + 3) / 4) * 4;
        int canvasH = ((halfH * 2 + 3) / 4) * 4;
        int dstCenterX = canvasW / 2;
        int dstCenterY = canvasH / 2;

        visualData.canvasWidth = canvasW;
        visualData.canvasHeight = canvasH;
        visualData.idleOpaqueHeightPx = idleOpaqueH;
        visualData.pivotNormalized = new Vector2(0.5f, 0.5f);
        visualData.calculatedPpu = Mathf.Round(idleOpaqueH / Mathf.Max(0.1f, visualData.targetHeightUnits));
        EditorUtility.SetDirty(visualData);

        // Pass 2: 1:1 integer pixel copy into common transparent canvas
        Color32 clear = new Color32(0, 0, 0, 0);
        Color32[] dstPixels = new Color32[canvasW * canvasH];

        foreach (var (srcFolder, dstName) in anims)
        {
            string srcDir = SourceRoot + "/" + srcFolder;
            if (!Directory.Exists(srcDir)) continue;
            string dstDir = ProcessedRoot + "/" + charName + "/" + dstName;
            Directory.CreateDirectory(dstDir);

            string[] files = Directory.GetFiles(srcDir, "*.png");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            foreach (string file in files)
            {
                byte[] bytes = File.ReadAllBytes(file);
                var srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                srcTex.LoadImage(bytes);
                var srcPx = srcTex.GetPixels32();
                int sw = srcTex.width, sh = srcTex.height;

                Array.Fill(dstPixels, clear);

                int offsetX = dstCenterX - anchorX;
                int offsetY = dstCenterY - anchorY;

                int srcYStart = Mathf.Max(0, -offsetY);
                int srcYEnd = Mathf.Min(sh, canvasH - offsetY);
                int srcXStart = Mathf.Max(0, -offsetX);
                int srcXEnd = Mathf.Min(sw, canvasW - offsetX);
                int copyWidth = srcXEnd - srcXStart;

                if (copyWidth > 0)
                {
                    for (int sy = srcYStart; sy < srcYEnd; sy++)
                    {
                        int dy = sy + offsetY;
                        Array.Copy(srcPx, sy * sw + srcXStart, dstPixels, dy * canvasW + (srcXStart + offsetX), copyWidth);
                    }
                }

                var dstTex = new Texture2D(canvasW, canvasH, TextureFormat.RGBA32, false);
                dstTex.SetPixels32(dstPixels);
                dstTex.Apply(false, false);

                string outPath = dstDir + "/" + Path.GetFileName(file);
                File.WriteAllBytes(outPath, dstTex.EncodeToPNG());

                UnityEngine.Object.DestroyImmediate(srcTex);
                UnityEngine.Object.DestroyImmediate(dstTex);
            }
        }

        Debug.Log($"[AnimationAssetBuilder] Normalized {charName}: canvas={canvasW}x{canvasH}, idleOpaqueH={idleOpaqueH}px, targetH={visualData.targetHeightUnits}u, PPU={visualData.calculatedPpu}");
    }

    static void ImportProcessedFolder(string folderPath, float ppu, Vector2 pivot)
    {
        if (!AssetDatabase.IsValidFolder(folderPath)) return;
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folderPath });
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                var texSettings = new TextureImporterSettings();
                importer.ReadTextureSettings(texSettings);

                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
                if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; changed = true; }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
                if (importer.maxTextureSize != 2048) { importer.maxTextureSize = 2048; changed = true; }
                if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }

                if (Mathf.Abs(texSettings.spritePixelsPerUnit - ppu) > 0.01f) { texSettings.spritePixelsPerUnit = ppu; changed = true; }
                if (texSettings.spriteMeshType != SpriteMeshType.FullRect) { texSettings.spriteMeshType = SpriteMeshType.FullRect; changed = true; }
                if (texSettings.spriteAlignment != (int)SpriteAlignment.Custom) { texSettings.spriteAlignment = (int)SpriteAlignment.Custom; changed = true; }
                if ((texSettings.spritePivot - pivot).sqrMagnitude > 0.00001f) { texSettings.spritePivot = pivot; changed = true; }

                if (changed)
                {
                    importer.SetTextureSettings(texSettings);
                    importer.SaveAndReimport();
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
    }

    static Sprite[] LoadSortedSprites(string folderPath)
    {
        if (!AssetDatabase.IsValidFolder(folderPath)) return Array.Empty<Sprite>();
        string[] paths = AssetDatabase.FindAssets("t:Sprite", new[] { folderPath })
            .Select(AssetDatabase.GUIDToAssetPath)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var list = new List<Sprite>(paths.Length);
        foreach (string p in paths)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(p);
            if (s != null) list.Add(s);
        }
        return list.ToArray();
    }

    static Sprite LoadFirstSprite(string folderPath)
    {
        var sprites = LoadSortedSprites(folderPath);
        return sprites.Length > 0 ? sprites[0] : null;
    }

    static AnimationClip BuildClip(string folderPath, string clipPath, float fps, bool loop)
    {
        Sprite[] sprites = LoadSortedSprites(folderPath);
        if (sprites.Length == 0)
        {
            Debug.LogWarning("[AnimationAssetBuilder] No sprites found in " + folderPath);
            return null;
        }

        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, clipPath);
        }

        // Remove all existing curves (including any Transform position/scale/rotation curves)
        clip.ClearCurves();
        clip.frameRate = Mathf.Max(1f, fps);

        var binding = new EditorCurveBinding
        {
            type = typeof(SpriteRenderer),
            path = "",
            propertyName = "m_Sprite"
        };

        var keyframes = new ObjectReferenceKeyframe[sprites.Length];
        float dt = 1f / clip.frameRate;
        for (int i = 0; i < sprites.Length; i++)
        {
            keyframes[i] = new ObjectReferenceKeyframe
            {
                time = i * dt,
                value = sprites[i]
            };
        }

        AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);

        var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
        clipSettings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    static AnimatorController BuildPlayerController(string path, AnimationClip idle, AnimationClip walk, AnimationSettings settings)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null)
            AssetDatabase.DeleteAsset(path);

        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("WalkSpeedMult", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("IsCrouching", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("IsSprinting", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);

        var sm = ctrl.layers[0].stateMachine;
        var stIdle = sm.AddState("Idle");
        stIdle.motion = idle;
        sm.defaultState = stIdle;

        var stWalk = sm.AddState("Walk");
        stWalk.motion = walk;
        stWalk.speedParameterActive = true;
        stWalk.speedParameter = "WalkSpeedMult";

        float thr = settings.moveSpeedThreshold;
        var toWalk = stIdle.AddTransition(stWalk);
        toWalk.hasExitTime = false;
        toWalk.duration = 0f;
        toWalk.AddCondition(AnimatorConditionMode.Greater, thr, "Speed");

        var toIdle = stWalk.AddTransition(stIdle);
        toIdle.hasExitTime = false;
        toIdle.duration = 0f;
        toIdle.AddCondition(AnimatorConditionMode.Less, thr, "Speed");

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    static AnimatorController BuildZombieController(string path, AnimationClip idle, AnimationClip walk, AnimationClip attack, AnimationSettings settings)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null)
            AssetDatabase.DeleteAsset(path);

        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("WalkSpeedMult", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("AIState", AnimatorControllerParameterType.Int);
        ctrl.AddParameter("IsCrouching", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("IsSprinting", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);

        var sm = ctrl.layers[0].stateMachine;
        var stIdle = sm.AddState("Idle");
        stIdle.motion = idle;
        sm.defaultState = stIdle;

        var stWalk = sm.AddState("Walk");
        stWalk.motion = walk != null ? walk : idle;
        stWalk.speedParameterActive = true;
        stWalk.speedParameter = "WalkSpeedMult";

        var stAttack = sm.AddState("Attack");
        stAttack.motion = attack != null ? attack : idle;

        float thr = settings.moveSpeedThreshold;
        var toWalk = stIdle.AddTransition(stWalk);
        toWalk.hasExitTime = false;
        toWalk.duration = 0f;
        toWalk.AddCondition(AnimatorConditionMode.Greater, thr, "Speed");

        var toIdle = stWalk.AddTransition(stIdle);
        toIdle.hasExitTime = false;
        toIdle.duration = 0f;
        toIdle.AddCondition(AnimatorConditionMode.Less, thr, "Speed");

        var anyToAttack = sm.AddAnyStateTransition(stAttack);
        anyToAttack.hasExitTime = false;
        anyToAttack.duration = 0f;
        anyToAttack.canTransitionToSelf = true;
        anyToAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

        var attackToWalk = stAttack.AddTransition(stWalk);
        attackToWalk.hasExitTime = true;
        attackToWalk.exitTime = 0.95f;
        attackToWalk.duration = 0f;
        attackToWalk.AddCondition(AnimatorConditionMode.Greater, thr, "Speed");

        var attackToIdle = stAttack.AddTransition(stIdle);
        attackToIdle.hasExitTime = true;
        attackToIdle.exitTime = 0.95f;
        attackToIdle.duration = 0f;
        attackToIdle.AddCondition(AnimatorConditionMode.Less, thr, "Speed");

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    static void BuildSpriteAtlas(string atlasPath, string[] folders)
    {
        var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
        if (atlas == null)
        {
            atlas = new SpriteAtlas();
            AssetDatabase.CreateAsset(atlas, atlasPath);
        }

        var packSettings = new SpriteAtlasPackingSettings
        {
            blockOffset = 1,
            padding = 2,
            enableRotation = false,
            enableTightPacking = false
        };
        atlas.SetPackingSettings(packSettings);

        var texSettings = new SpriteAtlasTextureSettings
        {
            filterMode = FilterMode.Bilinear,
            generateMipMaps = false,
            sRGB = true
        };
        atlas.SetTextureSettings(texSettings);

        var plat = atlas.GetPlatformSettings("DefaultTexturePlatform");
        plat.maxTextureSize = 4096;
        plat.textureCompression = TextureImporterCompression.Uncompressed;
        atlas.SetPlatformSettings(plat);

        var packables = atlas.GetPackables();
        if (packables != null && packables.Length > 0) atlas.Remove(packables);

        var toAdd = new List<UnityEngine.Object>();
        foreach (string f in folders)
        {
            var folderObj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(f);
            if (folderObj != null) toAdd.Add(folderObj);
        }
        if (toAdd.Count > 0) atlas.Add(toAdd.ToArray());
        EditorUtility.SetDirty(atlas);
    }

    static void WireZombiePrefab(
        AnimatorController zombieCtrl,
        Sprite defaultSprite,
        AnimationSettings settings,
        CharacterVisualData visualData,
        Material litMat)
    {
        if (!File.Exists(ZombiePrefabPath)) return;
        GameObject root = PrefabUtility.LoadPrefabContents(ZombiePrefabPath);
        try
        {
            AttachCharacterVisual(root, zombieCtrl, defaultSprite, false, settings, visualData, litMat);
            PrefabUtility.SaveAsPrefabAsset(root, ZombiePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void WireAllScenes(
        AnimatorController playerCtrl,
        Sprite playerSprite,
        CharacterVisualData playerData,
        AnimatorController zombieCtrl,
        Sprite zombieSprite,
        CharacterVisualData zombieData,
        AnimationSettings settings,
        Material litMat)
    {
        string[] scenePaths = {
            "Assets/Scenes/Van.unity",
            "Assets/Scenes/GasStation.unity",
            "Assets/Scenes/Supermarket.unity",
            "Assets/Scenes/AutoService.unity",
            "Assets/Scenes/ApartmentBlock.unity",
            "Assets/Scenes/Prototype.unity"
        };

        foreach (string sp in scenePaths)
        {
            if (!File.Exists(sp)) continue;
            var sc = EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);

            foreach (var pc in UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
            {
                AttachCharacterVisual(pc.gameObject, playerCtrl, playerSprite, true, settings, playerData, litMat);
                EditorUtility.SetDirty(pc.gameObject);
            }

            foreach (var zc in UnityEngine.Object.FindObjectsByType<ZombieController>(FindObjectsSortMode.None))
            {
                AttachCharacterVisual(zc.gameObject, zombieCtrl, zombieSprite, false, settings, zombieData, litMat);
                EditorUtility.SetDirty(zc.gameObject);
            }

            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
        }

        EditorSceneManager.OpenScene("Assets/Scenes/Van.unity", OpenSceneMode.Single);
    }

    static void AttachCharacterVisual(
        GameObject root,
        AnimatorController ctrl,
        Sprite defaultSprite,
        bool isPlayer,
        AnimationSettings settings,
        CharacterVisualData visualData,
        Material litMat)
    {
        // Disable placeholder root SpriteRenderer and Van "Body" placeholder
        var rootSr = root.GetComponent<SpriteRenderer>();
        if (rootSr != null) rootSr.enabled = false;

        Transform oldBody = root.transform.Find("Body");
        if (oldBody != null)
        {
            var bodySr = oldBody.GetComponent<SpriteRenderer>();
            if (bodySr != null) bodySr.enabled = false;
        }

        // Fit CircleCollider2D to CharacterVisualData.colliderRadius
        var circleCol = root.GetComponent<CircleCollider2D>();
        if (circleCol != null && visualData != null && visualData.colliderRadius > 0.05f)
        {
            circleCol.radius = visualData.colliderRadius;
            EditorUtility.SetDirty(circleCol);
        }

        Transform visualTf = root.transform.Find("Visual");
        GameObject visualGo = visualTf != null ? visualTf.gameObject : new GameObject("Visual");
        if (visualTf == null) visualGo.transform.SetParent(root.transform, false);
        visualGo.SetActive(true);
        visualGo.transform.localPosition = Vector3.zero;
        visualGo.transform.localRotation = Quaternion.identity;
        visualGo.transform.localScale = Vector3.one;

        var sr = visualGo.GetComponent<SpriteRenderer>();
        if (sr == null) sr = visualGo.AddComponent<SpriteRenderer>();
        sr.enabled = true;
        sr.sprite = defaultSprite;
        sr.color = Color.white;
        sr.sortingLayerName = visualData != null ? visualData.sortingLayerName : "Characters";
        sr.sortingOrder = visualData != null ? visualData.sortingOrder : (isPlayer ? 5 : 4);
        if (litMat != null) sr.sharedMaterial = litMat;

        var anim = visualGo.GetComponent<Animator>();
        if (anim == null) anim = visualGo.AddComponent<Animator>();
        anim.enabled = true;
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        if (isPlayer)
        {
            var pa = root.GetComponent<PlayerAnimator>();
            if (pa == null) pa = root.AddComponent<PlayerAnimator>();
            pa.settings = settings;
            pa.animator = anim;
            pa.visualRenderer = sr;
        }
        else
        {
            var za = root.GetComponent<ZombieAnimator>();
            if (za == null) za = root.AddComponent<ZombieAnimator>();
            za.settings = settings;
            za.animator = anim;
            za.visualRenderer = sr;
        }
    }
}
