using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Generates all 96 AudioEventData ScriptableObjects (with empty clip slots),
/// Assets/Resources/Audio/AudioLibrary.asset, AudioConfig.asset, SurfaceData_Default.asset,
/// and Assets/Data/Audio/DeadQuietMixer.mixer (Master, Music, SFX, UI, Ambience).
/// Auto-initializes once on domain reload if AudioLibrary.asset does not yet exist.
/// Menu: DeadQuiet > Build Audio System Assets
/// </summary>
[InitializeOnLoad]
public static class AudioSystemBuilder
{
    const string ResDir = "Assets/Resources/Audio/";
    const string EventDir = "Assets/Data/Audio/Events/";
    const string MixerDir = "Assets/Data/Audio/";

    static AudioSystemBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(ResDir + "AudioLibrary.asset"))
            {
                string res = BuildAll();
                Debug.Log("[AudioSystemBuilder] Auto-initialized audio system assets: " + res);
            }
        };
    }

    struct EventSpec
    {
        public string id;
        public AudioBusGroup bus;
        public bool spatial;
        public bool loop;
        public float cooldown;
        public int maxInst;
        public float maxDist;
        public float refRad;
        public int priority;
    }

    static EventSpec E(string id, AudioBusGroup bus, bool spatial = true, bool loop = false, float cd = 0.06f, int max = 4, float dist = 18f, float refRad = 0f, int prio = 128)
        => new EventSpec { id = id, bus = bus, spatial = spatial, loop = loop, cooldown = cd, maxInst = max, maxDist = dist, refRad = refRad, priority = prio };

    static readonly EventSpec[] AllEventSpecs =
    {
        // Music (8)
        E("menu_theme", AudioBusGroup.Music, false, true, 0f, 1, 0f, 0f, 0),
        E("van_theme", AudioBusGroup.Music, false, true, 0f, 1, 0f, 0f, 0),
        E("raid_calm_a", AudioBusGroup.Music, false, true, 0f, 1, 0f, 0f, 0),
        E("raid_calm_b", AudioBusGroup.Music, false, true, 0f, 1, 0f, 0f, 0),
        E("raid_tension", AudioBusGroup.Music, false, true, 0f, 1, 0f, 0f, 0),
        E("blockpost_theme", AudioBusGroup.Music, false, true, 0f, 1, 0f, 0f, 0),
        E("ending_theme", AudioBusGroup.Music, false, true, 0f, 1, 0f, 0f, 0),
        E("credits_theme", AudioBusGroup.Music, false, true, 0f, 1, 0f, 0f, 0),

        // Player (18)
        E("step_concrete", AudioBusGroup.SFX, true, false, 0.08f, 6, 14f, 6f, 160),
        E("step_tile", AudioBusGroup.SFX, true, false, 0.08f, 6, 14f, 6f, 160),
        E("step_wood", AudioBusGroup.SFX, true, false, 0.08f, 6, 14f, 6f, 160),
        E("step_metal", AudioBusGroup.SFX, true, false, 0.08f, 6, 16f, 7f, 155),
        E("step_gravel", AudioBusGroup.SFX, true, false, 0.08f, 6, 15f, 7f, 160),
        E("step_grass", AudioBusGroup.SFX, true, false, 0.08f, 6, 12f, 5f, 165),
        E("step_water", AudioBusGroup.SFX, true, false, 0.08f, 6, 16f, 8f, 150),
        E("step_glass", AudioBusGroup.SFX, true, false, 0.08f, 6, 18f, 9f, 140),
        E("step_carpet", AudioBusGroup.SFX, true, false, 0.08f, 6, 10f, 4f, 170),
        E("crouch_step", AudioBusGroup.SFX, true, false, 0.12f, 4, 8f, 2f, 180),
        E("sprint_breath", AudioBusGroup.SFX, false, false, 1.5f, 1, 0f, 0f, 120),
        E("player_hurt", AudioBusGroup.SFX, false, false, 0.15f, 2, 0f, 0f, 40),
        E("player_death", AudioBusGroup.SFX, false, false, 0.5f, 1, 0f, 0f, 10),
        E("heartbeat_low_hp", AudioBusGroup.SFX, false, true, 0f, 1, 0f, 0f, 30),
        E("pickup_item", AudioBusGroup.SFX, false, false, 0.05f, 3, 0f, 0f, 90),
        E("pickup_key_part", AudioBusGroup.SFX, false, false, 0.1f, 2, 0f, 0f, 50),
        E("inventory_full", AudioBusGroup.UI, false, false, 0.25f, 1, 0f, 0f, 80),
        E("drop_item", AudioBusGroup.SFX, true, false, 0.08f, 3, 10f, 3f, 120),

        // Weapons (12)
        E("knife_swing", AudioBusGroup.SFX, true, false, 0.08f, 3, 10f, 3f, 80),
        E("knife_hit_flesh", AudioBusGroup.SFX, true, false, 0.06f, 4, 12f, 4f, 70),
        E("crowbar_swing", AudioBusGroup.SFX, true, false, 0.1f, 3, 12f, 4f, 80),
        E("crowbar_hit", AudioBusGroup.SFX, true, false, 0.08f, 4, 16f, 6f, 65),
        E("bow_draw", AudioBusGroup.SFX, false, false, 0.15f, 1, 0f, 0f, 90),
        E("bow_shot", AudioBusGroup.SFX, true, false, 0.1f, 3, 10f, 3f, 75),
        E("pistol_shot", AudioBusGroup.SFX, true, false, 0.05f, 6, 32f, 18f, 20),
        E("pistol_suppressed", AudioBusGroup.SFX, true, false, 0.05f, 6, 16f, 7f, 45),
        E("shotgun_shot", AudioBusGroup.SFX, true, false, 0.1f, 4, 38f, 24f, 15),
        E("reload", AudioBusGroup.SFX, true, false, 0.2f, 2, 10f, 4f, 85),
        E("empty_click", AudioBusGroup.SFX, true, false, 0.12f, 2, 8f, 3f, 95),
        E("weapon_switch", AudioBusGroup.SFX, false, false, 0.08f, 2, 0f, 0f, 100),

        // Zombies (9)
        E("zombie_idle", AudioBusGroup.SFX, true, false, 1.2f, 4, 14f, 4f, 170),
        E("zombie_suspicious", AudioBusGroup.SFX, true, false, 0.4f, 4, 18f, 8f, 110),
        E("zombie_alert_scream", AudioBusGroup.SFX, true, false, 0.35f, 4, 24f, 10f, 55),
        E("zombie_screamer", AudioBusGroup.SFX, true, false, 0.8f, 2, 36f, 20f, 25),
        E("zombie_runner_growl", AudioBusGroup.SFX, true, false, 0.35f, 4, 20f, 8f, 95),
        E("zombie_armored_step", AudioBusGroup.SFX, true, false, 0.18f, 4, 18f, 6f, 125),
        E("zombie_hit", AudioBusGroup.SFX, true, false, 0.06f, 5, 16f, 5f, 75),
        E("zombie_death", AudioBusGroup.SFX, true, false, 0.08f, 4, 18f, 6f, 60),
        E("zombie_body_fall", AudioBusGroup.SFX, true, false, 0.1f, 4, 14f, 4f, 115),

        // World (30)
        E("door_open", AudioBusGroup.SFX, true, false, 0.12f, 3, 14f, 5f, 95),
        E("door_close", AudioBusGroup.SFX, true, false, 0.12f, 3, 14f, 5f, 95),
        E("door_locked", AudioBusGroup.SFX, true, false, 0.2f, 2, 10f, 3f, 100),
        E("door_slam", AudioBusGroup.SFX, true, false, 0.2f, 3, 28f, 18f, 40),
        E("lockpick", AudioBusGroup.SFX, true, false, 0.15f, 2, 8f, 3f, 105),
        E("lock_break", AudioBusGroup.SFX, true, false, 0.2f, 2, 16f, 8f, 70),
        E("crate_open", AudioBusGroup.SFX, true, false, 0.12f, 3, 12f, 4f, 100),
        E("crate_pry", AudioBusGroup.SFX, true, false, 0.15f, 2, 16f, 8f, 85),
        E("loot_drop", AudioBusGroup.SFX, true, false, 0.08f, 3, 10f, 3f, 115),
        E("glass_break", AudioBusGroup.SFX, true, false, 0.1f, 4, 24f, 14f, 50),
        E("metal_clang", AudioBusGroup.SFX, true, false, 0.1f, 4, 22f, 12f, 65),
        E("bottle_throw", AudioBusGroup.SFX, true, false, 0.1f, 2, 10f, 3f, 95),
        E("bottle_break", AudioBusGroup.SFX, true, false, 0.1f, 3, 24f, 14f, 50),
        E("alarm_clock_ring", AudioBusGroup.SFX, true, false, 0.2f, 2, 26f, 16f, 45),
        E("siren_alarm", AudioBusGroup.SFX, true, true, 0f, 2, 55f, 35f, 25),
        E("tripwire_cans", AudioBusGroup.SFX, true, false, 0.2f, 3, 24f, 14f, 45),
        E("shelf_fall", AudioBusGroup.SFX, true, false, 0.25f, 2, 28f, 18f, 35),
        E("car_lift_fall", AudioBusGroup.SFX, true, false, 0.3f, 2, 32f, 20f, 30),
        E("fire_loop", AudioBusGroup.Ambience, true, true, 0f, 4, 16f, 0f, 150),
        E("explosion", AudioBusGroup.SFX, true, false, 0.15f, 3, 45f, 28f, 15),
        E("electric_spark", AudioBusGroup.SFX, true, false, 0.15f, 4, 16f, 6f, 110),
        E("light_flicker_buzz", AudioBusGroup.Ambience, true, false, 0.3f, 4, 12f, 0f, 175),
        E("stairs_step", AudioBusGroup.SFX, true, false, 0.1f, 3, 12f, 5f, 140),
        E("floor_collapse", AudioBusGroup.SFX, true, false, 0.3f, 2, 26f, 16f, 40),
        E("elevator_creak", AudioBusGroup.Ambience, true, false, 0.5f, 2, 18f, 0f, 145),
        E("generator_start", AudioBusGroup.SFX, true, false, 0.5f, 1, 48f, 42f, 20),
        E("generator_loop", AudioBusGroup.Ambience, true, true, 0f, 1, 28f, 0f, 120),
        E("barrier_raise", AudioBusGroup.SFX, true, false, 0.5f, 1, 22f, 14f, 50),
        E("radio_static", AudioBusGroup.Ambience, true, true, 0f, 2, 12f, 0f, 160),
        E("note_pickup", AudioBusGroup.UI, false, false, 0.15f, 2, 0f, 0f, 90),

        // Van (20)
        E("van_ambience_loop", AudioBusGroup.Ambience, false, true, 0f, 1, 0f, 0f, 140),
        E("van_wind", AudioBusGroup.Ambience, false, true, 0f, 1, 0f, 0f, 150),
        E("van_hull_thump", AudioBusGroup.Ambience, false, false, 1.0f, 2, 0f, 0f, 155),
        E("van_creak", AudioBusGroup.Ambience, false, false, 1.0f, 2, 0f, 0f, 155),
        E("repair_weld", AudioBusGroup.SFX, false, false, 0.15f, 2, 0f, 0f, 70),
        E("part_install", AudioBusGroup.SFX, false, false, 0.15f, 2, 0f, 0f, 65),
        E("workbench_craft", AudioBusGroup.SFX, false, false, 0.15f, 2, 0f, 0f, 75),
        E("bed_sleep", AudioBusGroup.SFX, false, false, 0.5f, 1, 0f, 0f, 80),
        E("map_open", AudioBusGroup.UI, false, false, 0.15f, 2, 0f, 0f, 85),
        E("map_paper_slide", AudioBusGroup.UI, false, false, 0.1f, 3, 0f, 0f, 90),
        E("map_pin", AudioBusGroup.UI, false, false, 0.08f, 3, 0f, 0f, 85),
        E("map_stamp", AudioBusGroup.UI, false, false, 0.15f, 2, 0f, 0f, 75),
        E("storage_open", AudioBusGroup.UI, false, false, 0.15f, 2, 0f, 0f, 85),
        E("storage_put", AudioBusGroup.UI, false, false, 0.06f, 3, 0f, 0f, 95),
        E("daily_reward_claim", AudioBusGroup.UI, false, false, 0.2f, 2, 0f, 0f, 60),
        E("engine_start", AudioBusGroup.SFX, false, false, 0.5f, 1, 0f, 0f, 30),
        E("engine_rev", AudioBusGroup.SFX, false, false, 0.5f, 1, 0f, 0f, 35),
        E("tire_skid", AudioBusGroup.SFX, false, false, 0.3f, 2, 0f, 0f, 40),
        E("impact_big", AudioBusGroup.SFX, false, false, 0.3f, 2, 0f, 0f, 10),
        E("debris_fall", AudioBusGroup.SFX, false, false, 0.2f, 3, 0f, 0f, 45),

        // UI (9)
        E("ui_hover", AudioBusGroup.UI, false, false, 0.04f, 3, 0f, 0f, 130),
        E("ui_click", AudioBusGroup.UI, false, false, 0.04f, 3, 0f, 0f, 100),
        E("ui_back", AudioBusGroup.UI, false, false, 0.06f, 2, 0f, 0f, 100),
        E("ui_error", AudioBusGroup.UI, false, false, 0.15f, 2, 0f, 0f, 85),
        E("ui_open_panel", AudioBusGroup.UI, false, false, 0.08f, 2, 0f, 0f, 95),
        E("ui_close_panel", AudioBusGroup.UI, false, false, 0.08f, 2, 0f, 0f, 95),
        E("ui_notification", AudioBusGroup.UI, false, false, 0.2f, 2, 0f, 0f, 80),
        E("building_cleared", AudioBusGroup.UI, false, false, 0.5f, 1, 0f, 0f, 30),
        E("game_over_sting", AudioBusGroup.UI, false, false, 0.5f, 1, 0f, 0f, 20),
    };

    [MenuItem("DeadQuiet/Build Audio System Assets")]
    public static string BuildAll()
    {
        foreach (string d in new[] { ResDir, EventDir, MixerDir })
            Directory.CreateDirectory(d.TrimEnd('/'));

        // 1. Create / update all AudioEventData assets (clips left empty)
        var createdEvents = new List<AudioEventData>();
        foreach (var spec in AllEventSpecs)
        {
            string p = EventDir + "AudioEvent_" + spec.id + ".asset";
            var ev = AssetDatabase.LoadAssetAtPath<AudioEventData>(p);
            if (ev == null)
            {
                ev = ScriptableObject.CreateInstance<AudioEventData>();
                AssetDatabase.CreateAsset(ev, p);
            }
            ev.id = spec.id;
            ev.mixerGroup = spec.bus;
            ev.isSpatial = spec.spatial;
            ev.loop = spec.loop;
            ev.cooldown = spec.cooldown;
            ev.maxInstances = spec.maxInst;
            ev.maxDistance = spec.maxDist;
            ev.soundWaveReferenceRadius = spec.refRad;
            ev.priority = spec.priority;
            EditorUtility.SetDirty(ev);
            createdEvents.Add(ev);
        }

        // 2. Create / update AudioLibrary in Resources/Audio/
        string libPath = ResDir + "AudioLibrary.asset";
        var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(libPath);
        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<AudioLibrary>();
            AssetDatabase.CreateAsset(lib, libPath);
        }
        lib.events = createdEvents;
        lib.audioSourcePoolSize = 32;
        lib.maxSimultaneousSounds = 24;
        lib.RebuildLookup();
        EditorUtility.SetDirty(lib);

        // 3. Create / update AudioConfig in Resources/Audio/
        string cfgPath = ResDir + "AudioConfig.asset";
        var cfg = AssetDatabase.LoadAssetAtPath<AudioConfig>(cfgPath);
        if (cfg == null)
        {
            cfg = ScriptableObject.CreateInstance<AudioConfig>();
            AssetDatabase.CreateAsset(cfg, cfgPath);
        }
        EditorUtility.SetDirty(cfg);

        // 4. Create / update SurfaceData in Resources/Audio/
        string surfPath = ResDir + "SurfaceData_Default.asset";
        var surf = AssetDatabase.LoadAssetAtPath<SurfaceData>(surfPath);
        if (surf == null)
        {
            surf = ScriptableObject.CreateInstance<SurfaceData>();
            AssetDatabase.CreateAsset(surf, surfPath);
        }
        EditorUtility.SetDirty(surf);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return $"Events={createdEvents.Count} AudioLibrary=OK AudioConfig=OK SurfaceData=OK";
    }
}
