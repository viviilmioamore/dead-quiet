using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Rebuilds Assets/Scenes/Van.unity as a walkable top-down van interior.
// Menu: DeadQuiet > Rebuild Van Scene. Sizes, colors, lights and capacity live in the config assets.
public static class VanSceneBuilder
{
    const string ScenePath = "Assets/Scenes/Van.unity";
    const string InteriorPath = "Assets/Data/Van/VanInteriorConfig.asset";
    const string StoragePath = "Assets/Data/Van/VanStorageConfig.asset";
    const string LitMaterialGuid = "8302a079eb1a6da4d8aeb352f26b971d";

    static VanInteriorConfig cfg;
    static Sprite square;
    static Sprite circle;
    static Material lit;
    static Material unlit;
    static int obstacleLayer;

    [MenuItem("DeadQuiet/Rebuild Van Scene")]
    public static void Build()
    {
        System.IO.Directory.CreateDirectory("Assets/Data/Van");
        cfg = LoadOrCreate<VanInteriorConfig>(InteriorPath);
        var storageCfg = LoadOrCreate<VanStorageConfig>(StoragePath);
        var repairData = RepairDataBuilder.EnsureRepairData();

        // older config assets: mark the stand and the board props
        foreach (var p in cfg.props)
        {
            if (p.kind != VanInteriorConfig.PropKind.Plain) continue;
            if (p.label == "Стенд ремонта") p.kind = VanInteriorConfig.PropKind.RepairStand;
            else if (p.label == "Доска ремонта") p.kind = VanInteriorConfig.PropKind.RepairBoard;
            else if (p.label == "Водительское место") p.kind = VanInteriorConfig.PropKind.DriverSeat;
        }
        var mapData = MapDataBuilder.EnsureMapData();

        square = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Square.png");
        circle = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Circle.png");
        lit = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(LitMaterialGuid));
        unlit = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
        obstacleLayer = Mathf.Max(0, LayerMask.NameToLayer("Obstacle"));

        cfg.squareSprite = square;
        cfg.circleSprite = circle;
        EditorUtility.SetDirty(cfg);

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        foreach (GameObject root in scene.GetRootGameObjects()) Object.DestroyImmediate(root);

        // ---- layout numbers ----
        float totalW = 0f;
        foreach (var z in cfg.zones) totalW += z.width;
        float H = cfg.vanHeight, T = cfg.wallThickness;
        float left = -totalW / 2f;
        var centers = new float[cfg.zones.Count];
        var edges = new float[cfg.zones.Count + 1];
        float x = left;
        for (int i = 0; i < cfg.zones.Count; i++)
        {
            edges[i] = x;
            centers[i] = x + cfg.zones[i].width / 2f;
            x += cfg.zones[i].width;
        }
        edges[cfg.zones.Count] = x;

        var rootGo = new GameObject("VanInterior");
        Transform floorRoot = Child(rootGo.transform, "Floor");
        Transform wallRoot = Child(rootGo.transform, "Walls");
        Transform propRoot = Child(rootGo.transform, "Props");
        Transform lampRoot = Child(rootGo.transform, "Lamps");
        Transform decorRoot = Child(rootGo.transform, "Decor");

        // ---- floors, per zone ----
        for (int i = 0; i < cfg.zones.Count; i++)
        {
            var z = cfg.zones[i];
            Visual(floorRoot, "Floor_" + z.name, square, new Vector2(centers[i], 0f), new Vector2(z.width, H), z.floorColor, cfg.floorOrder, lit);
            // plate seams
            for (float sx = edges[i] + cfg.floorSeamSpacing; sx < edges[i + 1] - 0.1f; sx += cfg.floorSeamSpacing)
                Visual(floorRoot, "Seam", square, new Vector2(sx, 0f), new Vector2(0.04f, H), cfg.seamColor, cfg.floorOrder + 1, lit);
        }

        // ---- outer walls ----
        float outerW = totalW + 2f * T;
        // top
        Wall(wallRoot, "Wall_Top", new Vector2(0f, H / 2f + T / 2f), new Vector2(outerW, T), cfg.wallMetalColor);
        // left / right
        Wall(wallRoot, "Wall_Left", new Vector2(left - T / 2f, 0f), new Vector2(T, H), cfg.wallMetalColor);
        Wall(wallRoot, "Wall_Right", new Vector2(left + totalW + T / 2f, 0f), new Vector2(T, H), cfg.wallMetalColor);

        // bottom wall with a gap for each Exit prop
        float bottomY = -H / 2f - T / 2f;
        var gaps = new List<Vector2>(); // (xMin, xMax)
        foreach (var p in cfg.props)
            if (p.kind == VanInteriorConfig.PropKind.Exit)
            {
                float cx = centers[p.zone] + p.position.x;
                gaps.Add(new Vector2(cx - p.size.x / 2f, cx + p.size.x / 2f));
            }
        gaps.Sort((a, b) => a.x.CompareTo(b.x));
        float cursor = left - T;
        foreach (var g in gaps)
        {
            WallSpan(wallRoot, "Wall_Bottom", cursor, g.x, bottomY, T, cfg.wallMetalColor);
            cursor = g.y;
        }
        WallSpan(wallRoot, "Wall_Bottom", cursor, left + totalW + T, bottomY, T, cfg.wallMetalColor);

        // partitions between zones (with a doorway)
        float gapMin = cfg.doorwayCenterY - cfg.doorwayHeight / 2f;
        float gapMax = cfg.doorwayCenterY + cfg.doorwayHeight / 2f;
        for (int i = 1; i < cfg.zones.Count; i++)
        {
            float px = edges[i];
            float pt = cfg.partitionThickness;
            // upper segment: gapMax .. H/2
            Wall(wallRoot, "Partition_Up_" + i, new Vector2(px, (gapMax + H / 2f) / 2f), new Vector2(pt, H / 2f - gapMax), cfg.partitionColor);
            // lower segment: -H/2 .. gapMin
            Wall(wallRoot, "Partition_Down_" + i, new Vector2(px, (gapMin - H / 2f) / 2f), new Vector2(pt, gapMin + H / 2f), cfg.partitionColor);
        }

        // ---- tin panels on top / bottom walls ----
        var rng = new System.Random(cfg.decorSeed);
        for (float tx = left; tx < left + totalW - 0.5f; tx += cfg.tinPanelWidth + 0.08f)
        {
            Color c = cfg.tinColors[rng.Next(cfg.tinColors.Count)];
            float w = Mathf.Min(cfg.tinPanelWidth, left + totalW - tx);
            Visual(decorRoot, "TinTop", square, new Vector2(tx + w / 2f, H / 2f + T / 2f), new Vector2(w, T * 0.8f), c, cfg.wallOrder + 1, lit);
            bool inGap = false;
            foreach (var g in gaps) if (tx + w > g.x && tx < g.y) inGap = true;
            if (!inGap)
                Visual(decorRoot, "TinBottom", square, new Vector2(tx + w / 2f, bottomY), new Vector2(w, T * 0.8f), c, cfg.wallOrder + 1, lit);
        }

        // ---- rust patches and oil puddles on the floor ----
        for (int i = 0; i < cfg.rustPatchCount; i++)
        {
            Vector2 pos = new Vector2(left + (float)rng.NextDouble() * totalW, (float)(rng.NextDouble() - 0.5) * (H - 0.4f));
            float s = 0.5f + (float)rng.NextDouble() * 1.2f;
            Visual(decorRoot, "Rust", circle, pos, new Vector2(s * 1.4f, s), cfg.rustColor, cfg.decorOrder, lit);
        }
        for (int i = 0; i < cfg.oilPuddleCount; i++)
        {
            Vector2 pos = new Vector2(left + (float)rng.NextDouble() * totalW, (float)(rng.NextDouble() - 0.5) * (H - 0.8f));
            float s = 0.6f + (float)rng.NextDouble() * 0.9f;
            Visual(decorRoot, "OilPuddle", circle, pos, new Vector2(s * 1.5f, s), cfg.oilColor, cfg.decorOrder, lit);
        }

        // ---- props (placeholders with collider + Interactable) ----
        foreach (var p in cfg.props)
        {
            var z = cfg.zones[p.zone];
            bool isExit = p.kind == VanInteriorConfig.PropKind.Exit;
            Vector2 pos = isExit
                ? new Vector2(centers[p.zone] + p.position.x, bottomY)
                : new Vector2(centers[p.zone] + p.position.x, p.position.y);
            Vector2 size = isExit ? new Vector2(p.size.x, T) : p.size;

            var go = new GameObject("Prop_" + p.label);
            go.transform.SetParent(propRoot, false);
            go.transform.position = pos;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;

            Visual(go.transform, "Visual", square, pos, size, p.color, cfg.propOrder, lit);
            Visual(go.transform, "Trim", square, pos, size * 0.78f, p.color * 0.7f, cfg.propOrder + 1, lit);
            Label(go.transform, p.label, pos);

            var it = go.AddComponent<Interactable>();
            it.zoneName = z.name;
            it.objectName = p.label;
            it.config = cfg;

            if (p.kind == VanInteriorConfig.PropKind.Storage)
            {
                var st = go.AddComponent<VanStorage>();
                st.config = storageCfg;
            }
            if (isExit) go.AddComponent<VanExitDoor>();
            if (p.kind == VanInteriorConfig.PropKind.RepairStand)
            {
                go.AddComponent<VanRepairStand>().data = repairData;
                var fb = go.AddComponent<VanStandFeedback>();
                fb.config = cfg;
                fb.data = repairData;
            }
            if (p.kind == VanInteriorConfig.PropKind.RepairBoard) go.AddComponent<VanRepairBoard>().data = repairData;
            if (p.kind == VanInteriorConfig.PropKind.DriverSeat)
            {
                var screen = go.AddComponent<VanMapScreen>();
                screen.data = mapData;
                screen.repairData = repairData;
            }
        }

        // ---- dashboard gauge in the cabin ----
        {
            Vector2 gpos = new Vector2(centers[cfg.dashboardZone] + cfg.dashboardPosition.x, cfg.dashboardPosition.y);
            Vector2 gs = repairData.gaugeSize;
            var gauge = new GameObject("DashboardGauge");
            gauge.transform.SetParent(propRoot, false);
            gauge.transform.position = gpos;
            Visual(gauge.transform, "Frame", square, gpos, gs + Vector2.one * repairData.gaugeBorder * 2f, repairData.gaugeFrame, cfg.propOrder, lit);
            Visual(gauge.transform, "Back", square, gpos, gs, repairData.barBackground, cfg.propOrder + 1, unlit);
            var fillGo = Visual(gauge.transform, "Fill", square, gpos, new Vector2(0.001f, gs.y), repairData.barFill, cfg.propOrder + 2, unlit);
            var txt = new GameObject("Percent");
            txt.transform.SetParent(gauge.transform, false);
            txt.transform.position = gpos;
            var tm = txt.AddComponent<TextMesh>();
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.fontSize = 48;
            tm.characterSize = gs.y * 0.05f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            tm.text = "ИСПРАВНОСТЬ 0%";
            var tmr = txt.GetComponent<MeshRenderer>();
            tmr.sharedMaterial = tm.font.material;
            tmr.sortingOrder = cfg.propOrder + 4;

            var g = gauge.AddComponent<VanReadinessGauge>();
            g.data = repairData;
            g.fill = fillGo.transform;
            g.fullWidth = gs.x;
            g.label = tm;
            g.ScaleUnit = 1f / (square != null ? square.bounds.size.x : 1f);
        }

        // ---- lights ----
        var ambientGo = new GameObject("Ambient Light 2D");
        ambientGo.transform.SetParent(rootGo.transform, false);
        var ambient = ambientGo.AddComponent<Light2D>();
        ambient.lightType = Light2D.LightType.Global;
        ambient.color = cfg.ambientColor;
        ambient.intensity = cfg.ambientIntensity;

        foreach (var l in cfg.lamps)
        {
            Vector2 pos = new Vector2(centers[l.zone] + l.position.x, l.position.y);
            var lampGo = new GameObject("Lamp");
            lampGo.transform.SetParent(lampRoot, false);
            lampGo.transform.position = pos;
            var light = lampGo.AddComponent<Light2D>();
            var lamp = lampGo.AddComponent<VanLamp>();
            lamp.config = cfg;
            light.lightType = Light2D.LightType.Point;
            Visual(lampGo.transform, "Fixture", circle, pos, Vector2.one * cfg.lampFixtureSize, cfg.lampColor, cfg.propOrder + 2, unlit);
        }

        // ---- player ----
        var player = new GameObject("Player");
        player.transform.position = new Vector2(centers[cfg.spawnZone] + cfg.spawnPosition.x, cfg.spawnPosition.y);
        Visual(player.transform, "Body", circle, player.transform.position, Vector2.one * cfg.playerRadius * 2f, new Color(0.2f, 0.75f, 0.95f), 10, lit);
        var pointer = Visual(player.transform, "Pointer", square, player.transform.position + Vector3.up * cfg.playerRadius, new Vector2(0.1f, 0.2f), new Color(1f, 0.85f, 0.2f), 11, lit);
        var rb = player.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        var pcol = player.AddComponent<CircleCollider2D>();
        pcol.radius = cfg.playerRadius;
        var controller = player.AddComponent<PlayerController>();
        player.AddComponent<PlayerHealth>();
        var inv = player.AddComponent<PlayerInventory>();

        var playerCfg = LoadByGuid<ScriptableObject>("777985720e7fc8b4b835319610fb2d14");
        var soundCfg = LoadByGuid<ScriptableObject>("09f1d471c26e010429dfaf8cd345b338");
        var invCfg = LoadByGuid<InventoryConfig>("80056293359d6ea42837197f0be4e8dd");
        inv.config = invCfg;

        // ---- camera ----
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        camGo.transform.position = new Vector3(player.transform.position.x, player.transform.position.y, -10f);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = cfg.cameraSize;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = cfg.cameraBackground;
        camGo.AddComponent<AudioListener>();
        var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = false;
        var follow = camGo.AddComponent<CameraFollow>();

        var soPlayer = new SerializedObject(controller);
        soPlayer.FindProperty("config").objectReferenceValue = playerCfg;
        soPlayer.FindProperty("soundConfig").objectReferenceValue = soundCfg;
        soPlayer.FindProperty("mainCamera").objectReferenceValue = cam;
        soPlayer.ApplyModifiedPropertiesWithoutUndo();

        var soHealth = new SerializedObject(player.GetComponent<PlayerHealth>());
        soHealth.FindProperty("config").objectReferenceValue = playerCfg;
        soHealth.ApplyModifiedPropertiesWithoutUndo();

        var soFollow = new SerializedObject(follow);
        soFollow.FindProperty("target").objectReferenceValue = player.transform;
        soFollow.FindProperty("minZoom").floatValue = cfg.cameraMinZoom;
        soFollow.FindProperty("maxZoom").floatValue = cfg.cameraMaxZoom;
        soFollow.ApplyModifiedPropertiesWithoutUndo();

        // ---- scene rules (silence, no vision cone) ----
        var ctrlGo = new GameObject("VanSceneController");
        var ctrl = ctrlGo.AddComponent<VanSceneController>();
        ctrl.config = cfg;
        ctrl.ambientLight = ambient;

        EditorUtility.SetDirty(cfg);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Van scene rebuilt: " + ScenePath);
    }

    // ---------- helpers ----------

    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
        }
        return asset;
    }

    static T LoadByGuid<T>(string guid) where T : Object
    {
        return AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
    }

    static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static GameObject Visual(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size, Color color, int order, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        Vector2 ss = sprite != null ? (Vector2)sprite.bounds.size : Vector2.one;
        go.transform.localScale = new Vector3(size.x / ss.x, size.y / ss.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        if (mat != null) sr.sharedMaterial = mat;
        return go;
    }

    static void Wall(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        var go = Visual(parent, name, square, pos, size, color, cfg.wallOrder, lit);
        go.layer = obstacleLayer;
        var box = go.AddComponent<BoxCollider2D>();
        box.size = square != null ? (Vector2)square.bounds.size : Vector2.one;
    }

    static void WallSpan(Transform parent, string name, float xMin, float xMax, float y, float thickness, Color color)
    {
        if (xMax - xMin < 0.01f) return;
        Wall(parent, name, new Vector2((xMin + xMax) / 2f, y), new Vector2(xMax - xMin, thickness), color);
    }

    static void Label(Transform parent, string text, Vector2 pos)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.fontSize = 48;
        tm.characterSize = 0.05f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(0.95f, 0.88f, 0.72f, 1f);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = tm.font.material;
        mr.sortingOrder = cfg.propOrder + 3;
    }
}
