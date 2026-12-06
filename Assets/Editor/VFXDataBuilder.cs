using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Creates VFXSettings (in Resources/VFX), all basic-layer VFXData assets (GDD 6.3),
// registers the "Effects" sorting layer and surface tags ("Metal", "Wood", "Stone"),
// and links vfxId onto existing TrapData assets across GasStation, Supermarket, and AutoService.
// Menu: DeadQuiet > Build VFX Data
public static class VFXDataBuilder
{
    const string SettingsPath = "Assets/Resources/VFX/VFXSettings.asset";
    const string DataDir = "Assets/Data/VFX/";

    [MenuItem("DeadQuiet/Build VFX Data")]
    public static void Build()
    {
        System.IO.Directory.CreateDirectory("Assets/Resources/VFX");
        System.IO.Directory.CreateDirectory(DataDir.TrimEnd('/'));

        EnsureSortingLayer("Effects");
        EnsureTag("Metal");
        EnsureTag("Wood");
        EnsureTag("Stone");

        var settings = AssetDatabase.LoadAssetAtPath<VFXSettings>(SettingsPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<VFXSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }

        var list = new List<VFXData>
        {
            // Weapons: gunfire, tracers, casings, arrow, melee
            Make("muzzle_pistol", d =>
            {
                d.kind = VFXKind.MuzzleFlash; d.duration = 0.08f; d.scale = 1.0f;
                d.color = new Color(1f, 0.88f, 0.42f, 0.95f); d.secondaryColor = new Color(1f, 0.55f, 0.15f, 0.7f);
                d.particleCount = 6; d.particleSpeedMin = 2.5f; d.particleSpeedMax = 5.5f;
                d.particleSizeMin = 0.05f; d.particleSizeMax = 0.11f; d.spreadAngle = 45f;
                d.useLight = true; d.lightIntensity = 1.4f; d.lightRadius = 5.0f; d.lightDuration = 0.05f;
                d.lightColor = new Color(1f, 0.82f, 0.40f, 1f);
                d.soundVolume = 0.42f; d.synthFrequency = 180f; d.synthDuration = 0.11f; d.synthNoiseMix = 0.78f;
                d.cameraShakeStrength = 0.09f; d.cameraShakeDuration = 0.08f;
            }),
            Make("muzzle_suppressed", d =>
            {
                d.kind = VFXKind.MuzzleFlash; d.duration = 0.05f; d.scale = 0.35f;
                d.color = new Color(0.85f, 0.85f, 0.75f, 0.45f); d.secondaryColor = new Color(0.6f, 0.6f, 0.6f, 0.3f);
                d.particleCount = 2; d.particleSpeedMin = 1.0f; d.particleSpeedMax = 2.2f;
                d.particleSizeMin = 0.03f; d.particleSizeMax = 0.06f; d.spreadAngle = 25f;
                d.useLight = false;
                d.soundVolume = 0.25f; d.synthFrequency = 420f; d.synthDuration = 0.06f; d.synthNoiseMix = 0.85f;
                d.cameraShakeStrength = 0.025f; d.cameraShakeDuration = 0.05f;
            }),
            Make("muzzle_shotgun", d =>
            {
                d.kind = VFXKind.MuzzleFlash; d.duration = 0.12f; d.scale = 1.75f;
                d.color = new Color(1f, 0.85f, 0.35f, 1f); d.secondaryColor = new Color(1f, 0.42f, 0.10f, 0.85f);
                d.particleCount = 16; d.particleSpeedMin = 3.5f; d.particleSpeedMax = 8.5f;
                d.particleSizeMin = 0.08f; d.particleSizeMax = 0.18f; d.spreadAngle = 70f;
                d.useLight = true; d.lightIntensity = 2.4f; d.lightRadius = 8.5f; d.lightDuration = 0.07f;
                d.lightColor = new Color(1f, 0.78f, 0.32f, 1f);
                d.soundVolume = 0.65f; d.synthFrequency = 95f; d.synthDuration = 0.22f; d.synthNoiseMix = 0.82f;
                d.cameraShakeStrength = 0.28f; d.cameraShakeDuration = 0.18f;
            }),
            Make("tracer_bullet", d =>
            {
                d.kind = VFXKind.BulletTracer; d.duration = 0.06f; d.scale = 1.0f;
                d.color = new Color(1f, 0.95f, 0.62f, 0.95f); d.secondaryColor = new Color(1f, 0.68f, 0.20f, 0.15f);
            }),
            Make("shell_pistol", d =>
            {
                d.kind = VFXKind.ShellCasing; d.duration = 0.65f; d.scale = 1.0f;
                d.color = new Color(0.88f, 0.72f, 0.28f, 1f);
                d.particleSpeedMin = 1.6f; d.particleSpeedMax = 2.8f;
            }),
            Make("shell_shotgun", d =>
            {
                d.kind = VFXKind.ShellCasing; d.duration = 0.75f; d.scale = 1.35f;
                d.color = new Color(0.82f, 0.18f, 0.14f, 1f);
                d.particleSpeedMin = 1.8f; d.particleSpeedMax = 3.0f;
            }),
            Make("arrow_trail", d =>
            {
                d.kind = VFXKind.ArrowTrail; d.duration = 0.14f; d.scale = 1.0f;
                d.color = new Color(0.88f, 0.94f, 1f, 0.85f); d.secondaryColor = new Color(0.7f, 0.82f, 0.9f, 0.05f);
            }),
            Make("melee_arc", d =>
            {
                d.kind = VFXKind.MeleeArc; d.duration = 0.14f; d.scale = 1.05f;
                d.color = new Color(0.95f, 0.96f, 1f, 0.88f); d.secondaryColor = new Color(0.65f, 0.78f, 0.90f, 0.15f);
                d.soundVolume = 0.30f; d.synthFrequency = 320f; d.synthDuration = 0.09f; d.synthNoiseMix = 0.75f;
            }),

            // Surface & zombie hits
            Make("hit_metal", d =>
            {
                d.kind = VFXKind.ParticleBurst; d.duration = 0.30f; d.scale = 1.0f;
                d.color = new Color(1f, 0.86f, 0.30f, 1f); d.secondaryColor = new Color(1f, 0.50f, 0.12f, 0.9f);
                d.particleCount = 12; d.particleSpeedMin = 2.5f; d.particleSpeedMax = 6.5f;
                d.particleSizeMin = 0.04f; d.particleSizeMax = 0.10f; d.spreadAngle = 110f; d.useShardShape = true;
                d.useLight = true; d.lightIntensity = 0.8f; d.lightRadius = 2.5f; d.lightDuration = 0.04f;
                d.soundVolume = 0.32f; d.synthFrequency = 1150f; d.synthDuration = 0.08f; d.synthNoiseMix = 0.35f;
            }),
            Make("hit_wood", d =>
            {
                d.kind = VFXKind.ParticleBurst; d.duration = 0.40f; d.scale = 1.0f;
                d.color = new Color(0.62f, 0.42f, 0.22f, 1f); d.secondaryColor = new Color(0.45f, 0.28f, 0.14f, 0.9f);
                d.particleCount = 10; d.particleSpeedMin = 1.5f; d.particleSpeedMax = 4.2f;
                d.particleSizeMin = 0.06f; d.particleSizeMax = 0.14f; d.spreadAngle = 120f; d.useShardShape = true;
                d.soundVolume = 0.28f; d.synthFrequency = 260f; d.synthDuration = 0.07f; d.synthNoiseMix = 0.65f;
            }),
            Make("hit_stone", d =>
            {
                d.kind = VFXKind.ParticleBurst; d.duration = 0.38f; d.scale = 1.0f;
                d.color = new Color(0.75f, 0.74f, 0.72f, 0.9f); d.secondaryColor = new Color(0.48f, 0.47f, 0.45f, 0.8f);
                d.particleCount = 10; d.particleSpeedMin = 1.2f; d.particleSpeedMax = 4.0f;
                d.particleSizeMin = 0.05f; d.particleSizeMax = 0.12f; d.spreadAngle = 120f; d.useShardShape = true;
                d.soundVolume = 0.26f; d.synthFrequency = 340f; d.synthDuration = 0.07f; d.synthNoiseMix = 0.75f;
            }),
            Make("hit_blood", d =>
            {
                d.kind = VFXKind.ParticleBurst; d.duration = 0.36f; d.scale = 1.0f;
                d.color = new Color(0.75f, 0.05f, 0.05f, 0.95f); d.secondaryColor = new Color(0.42f, 0.02f, 0.02f, 0.9f);
                d.particleCount = 14; d.particleSpeedMin = 1.8f; d.particleSpeedMax = 4.8f;
                d.particleSizeMin = 0.06f; d.particleSizeMax = 0.15f; d.spreadAngle = 100f;
                d.soundVolume = 0.30f; d.synthFrequency = 160f; d.synthDuration = 0.08f; d.synthNoiseMix = 0.6f;
            }),

            // Zombie death: 3-6 low-poly faceted gib shards
            Make("zombie_death_gibs", d =>
            {
                d.kind = VFXKind.ParticleBurst; d.duration = 0.55f; d.scale = 1.15f;
                d.color = new Color(0.65f, 0.06f, 0.06f, 1f); d.secondaryColor = new Color(0.35f, 0.04f, 0.04f, 1f);
                d.particleCount = 5; d.particleSpeedMin = 1.6f; d.particleSpeedMax = 3.8f;
                d.particleSizeMin = 0.14f; d.particleSizeMax = 0.24f; d.spreadAngle = 360f; d.useShardShape = true;
                d.soundVolume = 0.36f; d.synthFrequency = 110f; d.synthDuration = 0.14f; d.synthNoiseMix = 0.7f;
            }),

            // Traps & environment
            Make("trap_electric_sparks", d =>
            {
                d.kind = VFXKind.ParticleBurst; d.duration = 0.42f; d.scale = 1.1f;
                d.color = new Color(0.55f, 0.90f, 1f, 1f); d.secondaryColor = new Color(1f, 0.92f, 0.35f, 1f);
                d.particleCount = 16; d.particleSpeedMin = 2.0f; d.particleSpeedMax = 5.5f;
                d.particleSizeMin = 0.05f; d.particleSizeMax = 0.12f; d.spreadAngle = 360f; d.useShardShape = true;
                d.useLight = true; d.lightIntensity = 1.3f; d.lightRadius = 4.2f; d.lightDuration = 0.08f;
                d.lightColor = new Color(0.65f, 0.90f, 1f, 1f);
                d.soundVolume = 0.38f; d.synthFrequency = 880f; d.synthDuration = 0.14f; d.synthNoiseMix = 0.55f;
            }),
            Make("trap_explosion", d =>
            {
                d.kind = VFXKind.Explosion; d.duration = 0.65f; d.scale = 1.6f;
                d.color = new Color(1f, 0.55f, 0.10f, 1f); d.secondaryColor = new Color(1f, 0.90f, 0.30f, 0.95f);
                d.particleCount = 28; d.particleSpeedMin = 3.0f; d.particleSpeedMax = 9.0f;
                d.particleSizeMin = 0.14f; d.particleSizeMax = 0.34f; d.spreadAngle = 360f;
                d.useLight = true; d.lightIntensity = 2.8f; d.lightRadius = 10f; d.lightDuration = 0.16f;
                d.lightColor = new Color(1f, 0.62f, 0.18f, 1f);
                d.soundVolume = 0.72f; d.synthFrequency = 75f; d.synthDuration = 0.38f; d.synthNoiseMix = 0.85f;
                d.cameraShakeStrength = 0.35f; d.cameraShakeDuration = 0.28f;
            }),
            Make("trap_fire_embers", d =>
            {
                d.kind = VFXKind.ParticleBurst; d.duration = 0.55f; d.scale = 1.0f;
                d.color = new Color(1f, 0.48f, 0.08f, 0.9f); d.secondaryColor = new Color(1f, 0.82f, 0.20f, 0.85f);
                d.particleCount = 7; d.particleSpeedMin = 0.8f; d.particleSpeedMax = 2.4f;
                d.particleSizeMin = 0.06f; d.particleSizeMax = 0.15f; d.spreadAngle = 360f;
            }),
            Make("trap_debris_dust", d =>
            {
                d.kind = VFXKind.DebrisCloud; d.duration = 0.75f; d.scale = 1.5f;
                d.color = new Color(0.58f, 0.54f, 0.48f, 0.80f); d.secondaryColor = new Color(0.38f, 0.34f, 0.30f, 0.75f);
                d.particleCount = 24; d.particleSpeedMin = 1.4f; d.particleSpeedMax = 4.6f;
                d.particleSizeMin = 0.16f; d.particleSizeMax = 0.36f; d.spreadAngle = 360f; d.useShardShape = true;
                d.soundVolume = 0.55f; d.synthFrequency = 105f; d.synthDuration = 0.28f; d.synthNoiseMix = 0.85f;
                d.cameraShakeStrength = 0.26f; d.cameraShakeDuration = 0.22f;
            }),
            Make("trap_glass_shards", d =>
            {
                d.kind = VFXKind.ParticleBurst; d.duration = 0.45f; d.scale = 1.0f;
                d.color = new Color(0.75f, 0.92f, 1f, 0.90f); d.secondaryColor = new Color(0.95f, 0.98f, 1f, 0.85f);
                d.particleCount = 12; d.particleSpeedMin = 1.4f; d.particleSpeedMax = 3.8f;
                d.particleSizeMin = 0.06f; d.particleSizeMax = 0.14f; d.spreadAngle = 360f; d.useShardShape = true;
                d.soundVolume = 0.35f; d.synthFrequency = 1650f; d.synthDuration = 0.11f; d.synthNoiseMix = 0.50f;
            }),
            Make("trap_oil_splash", d =>
            {
                d.kind = VFXKind.ParticleBurst; d.duration = 0.42f; d.scale = 1.05f;
                d.color = new Color(0.12f, 0.11f, 0.12f, 0.90f); d.secondaryColor = new Color(0.24f, 0.20f, 0.14f, 0.85f);
                d.particleCount = 12; d.particleSpeedMin = 1.2f; d.particleSpeedMax = 3.4f;
                d.particleSizeMin = 0.08f; d.particleSizeMax = 0.18f; d.spreadAngle = 360f;
                d.soundVolume = 0.30f; d.synthFrequency = 220f; d.synthDuration = 0.12f; d.synthNoiseMix = 0.80f;
            }),

            // Van repair stand: sparks + smoke
            Make("van_install_sparks", d =>
            {
                d.kind = VFXKind.ParticleBurst; d.duration = 0.50f; d.scale = 1.1f;
                d.color = new Color(1f, 0.82f, 0.22f, 1f); d.secondaryColor = new Color(1f, 0.55f, 0.12f, 0.95f);
                d.particleCount = 20; d.particleSpeedMin = 1.6f; d.particleSpeedMax = 4.4f;
                d.particleSizeMin = 0.05f; d.particleSizeMax = 0.13f; d.spreadAngle = 360f; d.useShardShape = true;
                d.useLight = true; d.lightIntensity = 1.4f; d.lightRadius = 3.8f; d.lightDuration = 0.12f;
                d.lightColor = new Color(1f, 0.80f, 0.35f, 1f);
            }),
            Make("van_install_smoke", d =>
            {
                d.kind = VFXKind.SmokePuff; d.duration = 0.85f; d.scale = 1.2f;
                d.color = new Color(0.65f, 0.64f, 0.62f, 0.45f); d.secondaryColor = new Color(0.45f, 0.44f, 0.42f, 0.30f);
                d.particleCount = 10; d.particleSpeedMin = 0.5f; d.particleSpeedMax = 1.4f;
                d.particleSizeMin = 0.18f; d.particleSizeMax = 0.38f; d.spreadAngle = 360f;
            }),
        };

        settings.effects.Clear();
        settings.effects.AddRange(list);
        EditorUtility.SetDirty(settings);

        // Link vfxId onto existing TrapData assets
        AssignTrapVfx("Assets/Data/GasStation/Traps/TrapData_BrokenGlass.asset", "trap_glass_shards");
        AssignTrapVfx("Assets/Data/GasStation/Traps/TrapData_FuelPuddle.asset", "trap_oil_splash");
        AssignTrapVfx("Assets/Data/GasStation/Traps/TrapData_Tripwire.asset", "trap_debris_dust");
        AssignTrapVfx("Assets/Data/Supermarket/Traps/TrapData_SodaPuddle.asset", "trap_oil_splash");
        AssignTrapVfx("Assets/Data/Supermarket/Traps/TrapData_DoorAlarm.asset", "trap_electric_sparks");
        AssignTrapVfx("Assets/Data/AutoService/Traps/TrapData_OilPuddle.asset", "trap_oil_splash");

        AssetDatabase.SaveAssets();
        Debug.Log("VFX data built: " + SettingsPath + " (" + list.Count + " effects)");
    }

    static VFXData Make(string id, System.Action<VFXData> setup)
    {
        string path = DataDir + "VFXData_" + id + ".asset";
        var d = AssetDatabase.LoadAssetAtPath<VFXData>(path);
        if (d == null)
        {
            d = ScriptableObject.CreateInstance<VFXData>();
            AssetDatabase.CreateAsset(d, path);
        }
        d.id = id;
        setup(d);
        EditorUtility.SetDirty(d);
        return d;
    }

    static void AssignTrapVfx(string assetPath, string vfxId)
    {
        var td = AssetDatabase.LoadAssetAtPath<TrapData>(assetPath);
        if (td == null) return;
        td.vfxId = vfxId;
        EditorUtility.SetDirty(td);
    }

    static void EnsureSortingLayer(string layerName)
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets == null || assets.Length == 0) return;
        var so = new SerializedObject(assets[0]);
        var layers = so.FindProperty("m_SortingLayers");
        if (layers == null) return;

        for (int i = 0; i < layers.arraySize; i++)
        {
            if (layers.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == layerName)
                return;
        }

        int idx = layers.arraySize;
        layers.InsertArrayElementAtIndex(idx);
        var elem = layers.GetArrayElementAtIndex(idx);
        elem.FindPropertyRelative("name").stringValue = layerName;
        elem.FindPropertyRelative("uniqueID").intValue = Mathf.Abs(layerName.GetHashCode()) | 1;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void EnsureTag(string tagName)
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets == null || assets.Length == 0) return;
        var so = new SerializedObject(assets[0]);
        var tags = so.FindProperty("tags");
        if (tags == null) return;

        for (int i = 0; i < tags.arraySize; i++)
        {
            if (tags.GetArrayElementAtIndex(i).stringValue == tagName)
                return;
        }

        int idx = tags.arraySize;
        tags.InsertArrayElementAtIndex(idx);
        tags.GetArrayElementAtIndex(idx).stringValue = tagName;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
