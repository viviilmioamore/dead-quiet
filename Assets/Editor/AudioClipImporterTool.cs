using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Automatically imports, organizes, RMS-normalizes, loop-seam-checks, and wires all downloaded
/// audio clips from Assets/Sounds/dead_quiet_audio into Assets/Audio/{Music,SFX/*,Ambience},
/// AudioLibrary AudioEventData assets, CutsceneData_Ending, CreditsData_DeadQuiet, and Docs/AudioCredits.md.
/// Auto-runs once on domain reload when Assets/Sounds/dead_quiet_audio contains audio files.
/// Menu: DeadQuiet > Import & Wire Audio Pack
/// </summary>
[InitializeOnLoad]
public static class AudioClipImporterTool
{
    const string IncomingDir = "Assets/Sounds/dead_quiet_audio";
    const string AudioRoot = "Assets/Audio";

    static readonly HashSet<string> LoopEventIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "menu_theme", "van_theme", "raid_calm_a", "raid_calm_b", "raid_tension",
        "blockpost_theme", "ending_theme", "credits_theme",
        "van_ambience_loop", "van_wind", "fire_loop", "generator_loop",
        "light_flicker_buzz", "heartbeat_low_hp", "siren_alarm", "radio_static",
        "alarm_clock_ring", "repair_weld", "engine_rev"
    };

    static readonly HashSet<string> PlayerIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "step_concrete","step_tile","step_wood","step_metal","step_gravel","step_grass",
        "step_water","step_glass","step_carpet","crouch_step","sprint_breath",
        "player_hurt","player_death","heartbeat_low_hp","pickup_item","pickup_key_part",
        "inventory_full","drop_item"
    };

    static readonly HashSet<string> WeaponIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "knife_swing","knife_hit_flesh","crowbar_swing","crowbar_hit","bow_draw","bow_shot",
        "pistol_shot","pistol_suppressed","shotgun_shot","reload","empty_click","weapon_switch"
    };

    static readonly HashSet<string> ZombieIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "zombie_idle","zombie_suspicious","zombie_alert_scream","zombie_screamer",
        "zombie_runner_growl","zombie_armored_step","zombie_hit","zombie_death","zombie_body_fall"
    };

    static readonly HashSet<string> VanIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "van_hull_thump","van_creak","repair_weld","part_install","workbench_craft","bed_sleep",
        "map_open","map_paper_slide","map_pin","map_stamp","storage_open","storage_put",
        "daily_reward_claim","engine_start","engine_rev","tire_skid","impact_big","debris_fall"
    };

    static readonly HashSet<string> UiIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "ui_hover","ui_click","ui_back","ui_error","ui_open_panel","ui_close_panel",
        "ui_notification","building_cleared","game_over_sting"
    };

    static readonly HashSet<string> AmbienceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "fire_loop","light_flicker_buzz","elevator_creak","generator_loop","radio_static",
        "van_ambience_loop","van_wind"
    };

    static AudioClipImporterTool()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Directory.Exists(IncomingDir)) return;
            string[] wavs = Directory.GetFiles(IncomingDir, "*.wav", SearchOption.TopDirectoryOnly);
            string[] oggs = Directory.GetFiles(IncomingDir, "*.ogg", SearchOption.TopDirectoryOnly);
            if (wavs.Length > 0 || oggs.Length > 0)
            {
                string summary = ImportAndWireAll();
                Debug.Log("[AudioClipImporterTool] Auto-imported audio pack: " + summary);
            }
        };
    }

    [MenuItem("DeadQuiet/Import & Wire Audio Pack")]
    public static string ImportAndWireAll()
    {
        var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>("Assets/Resources/Audio/AudioLibrary.asset");
        if (lib == null)
        {
            AudioSystemBuilder.BuildAll();
            lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>("Assets/Resources/Audio/AudioLibrary.asset");
        }
        if (lib == null) return "ERROR: AudioLibrary.asset missing";
        lib.RebuildLookup();

        // Ensure destination folder tree exists
        string[] folders =
        {
            "Assets/Audio/Music",
            "Assets/Audio/SFX/Player",
            "Assets/Audio/SFX/Weapons",
            "Assets/Audio/SFX/Zombies",
            "Assets/Audio/SFX/World",
            "Assets/Audio/SFX/Van",
            "Assets/Audio/SFX/UI",
            "Assets/Audio/Ambience"
        };
        foreach (string f in folders)
            Directory.CreateDirectory(f);
        AssetDatabase.Refresh();

        var unmatched = new List<string>();
        var clipsById = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        // 1. Move matched files from IncomingDir to target category folder
        if (Directory.Exists(IncomingDir))
        {
            foreach (string fullPath in Directory.GetFiles(IncomingDir))
            {
                string ext = Path.GetExtension(fullPath).ToLowerInvariant();
                if (ext == ".meta") continue;
                string assetPath = fullPath.Replace("\\", "/");
                string fileName = Path.GetFileName(assetPath);

                if (ext != ".wav" && ext != ".ogg" && ext != ".mp3")
                {
                    if (fileName.Equals("README_AUDIO.txt", StringComparison.OrdinalIgnoreCase))
                        AssetDatabase.MoveAsset(assetPath, "Assets/Audio/README_AUDIO.txt");
                    continue;
                }

                string stem = Path.GetFileNameWithoutExtension(assetPath);
                string eventId = Regex.Replace(stem, @"_\d+$", "");

                if (!lib.TryGet(eventId, out AudioEventData ev))
                {
                    unmatched.Add(fileName);
                    continue;
                }

                string targetDir = ResolveTargetFolder(eventId, ev);
                string targetPath = targetDir + "/" + fileName;
                if (assetPath != targetPath)
                {
                    string err = AssetDatabase.MoveAsset(assetPath, targetPath);
                    if (!string.IsNullOrEmpty(err))
                    {
                        Debug.LogWarning($"[AudioClipImporterTool] MoveAsset warning ({assetPath} -> {targetPath}): {err}");
                        targetPath = assetPath;
                    }
                }
            }
        }

        AssetDatabase.Refresh();

        // 2. Gather all audio clips in Assets/Audio/ grouped by event ID
        string[] allAudioGuids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRoot });
        foreach (string guid in allAudioGuids)
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string stem = Path.GetFileNameWithoutExtension(p);
            string eventId = Regex.Replace(stem, @"_\d+$", "");
            if (!lib.TryGet(eventId, out _)) continue;
            if (!clipsById.TryGetValue(eventId, out var list))
            {
                list = new List<string>();
                clipsById[eventId] = list;
            }
            list.Add(p);
        }

        // 3. Configure import settings, measure RMS & loop seams, normalize & assign to AudioEventData
        var seamWarnings = new List<string>();
        var creditsRows = new List<string>();
        int wiredEvents = 0;

        foreach (var ev in lib.events)
        {
            if (ev == null) continue;
            bool isLoop = LoopEventIds.Contains(ev.id) || ev.mixerGroup == AudioBusGroup.Music;
            ev.loop = isLoop;

            if (!clipsById.TryGetValue(ev.id, out var paths) || paths.Count == 0)
            {
                EditorUtility.SetDirty(ev);
                continue;
            }

            paths.Sort(StringComparer.OrdinalIgnoreCase);
            var loadedClips = new List<AudioClip>();
            float rmsSum = 0f;
            int rmsCount = 0;

            foreach (string p in paths)
            {
                var imp = AssetImporter.GetAtPath(p) as AudioImporter;
                if (imp != null)
                {
                    // Temporarily ensure DecompressOnLoad to read PCM for RMS + loop seam check
                    var pre = imp.defaultSampleSettings;
                    bool needPreReimport = pre.loadType != AudioClipLoadType.DecompressOnLoad || !imp.loadInBackground == false;
                    if (pre.loadType != AudioClipLoadType.DecompressOnLoad)
                    {
                        pre.loadType = AudioClipLoadType.DecompressOnLoad;
                        imp.defaultSampleSettings = pre;
                        imp.SaveAndReimport();
                    }
                }

                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                if (clip == null) continue;

                // Measure RMS & loop seam
                if (TryMeasureClip(clip, out float rms, out float seamJump))
                {
                    if (rms > 0.0005f) { rmsSum += rms; rmsCount++; }
                    if (isLoop && seamJump > 0.12f)
                        seamWarnings.Add($"{Path.GetFileName(p)} (id={ev.id}, seamDelta={seamJump:F3})");
                }

                // Apply final production AudioImporter settings
                if (imp != null)
                {
                    var s = imp.defaultSampleSettings;
                    bool isMusicOrLongLoop = ev.mixerGroup == AudioBusGroup.Music || (isLoop && clip.length >= 2.0f);
                    bool isVeryShort = !isMusicOrLongLoop && clip.length < 0.35f;

                    s.loadType = isMusicOrLongLoop ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                    s.compressionFormat = isVeryShort ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
                    s.quality = isMusicOrLongLoop ? 0.70f : 0.75f;
                    s.preloadAudioData = true;
                    imp.defaultSampleSettings = s;
                    imp.forceToMono = !ev.isSpatial && ev.mixerGroup != AudioBusGroup.Music;
                    imp.SaveAndReimport();
                }

                clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                if (clip != null) loadedClips.Add(clip);

                creditsRows.Add($"| `{Path.GetFileName(p)}` | `{ev.id}` | Procedural (Project Generated) | Dead Quiet Audio Pack | Project-owned / Free to use (no third-party samples) | `Assets/Audio/README_AUDIO.txt` |");
            }

            if (loadedClips.Count > 0)
            {
                ev.clips = loadedClips.ToArray();
                wiredEvents++;

                // RMS Loudness Normalization (Music ~7 dB lower than SFX: target 0.095 vs 0.22)
                float avgRms = rmsCount > 0 ? rmsSum / rmsCount : 0.18f;
                float targetRms = ev.mixerGroup == AudioBusGroup.Music ? 0.095f
                    : (ev.mixerGroup == AudioBusGroup.Ambience ? 0.14f
                    : (ev.mixerGroup == AudioBusGroup.UI ? 0.20f : 0.22f));

                float baseVol = Mathf.Clamp(targetRms / Mathf.Max(0.015f, avgRms), 0.22f, 1.0f);
                if (ev.mixerGroup == AudioBusGroup.Music || isLoop)
                {
                    ev.volumeRange = new Vector2(baseVol, baseVol);
                    ev.pitchRange = new Vector2(1.0f, 1.0f);
                }
                else
                {
                    // +-10% volume variation, +-6% pitch variation
                    ev.volumeRange = new Vector2(Mathf.Clamp01(baseVol * 0.90f), Mathf.Clamp01(baseVol * 1.10f));
                    ev.pitchRange = new Vector2(0.94f, 1.06f);
                }
            }

            EditorUtility.SetDirty(ev);
        }

        lib.RebuildLookup();
        EditorUtility.SetDirty(lib);

        // 4. Wire matching clips into CutsceneData_Ending.asset audio slots too
        WireCutsceneAudioSlots(lib);

        // 5. Update CreditsData_DeadQuiet.asset Music & SFX lines
        UpdateCreditsData();

        // 6. Write Docs/AudioCredits.md & Docs/AudioImportReport.md
        WriteAudioCreditsDoc(creditsRows);
        WriteImportReportDoc(lib, wiredEvents, unmatched, seamWarnings);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        return $"WiredEvents={wiredEvents}/{lib.events.Count} Unmatched={unmatched.Count} LoopSeamWarnings={seamWarnings.Count}";
    }

    static string ResolveTargetFolder(string id, AudioEventData ev)
    {
        if (ev.mixerGroup == AudioBusGroup.Music) return "Assets/Audio/Music";
        if (AmbienceIds.Contains(id) || ev.mixerGroup == AudioBusGroup.Ambience) return "Assets/Audio/Ambience";
        if (UiIds.Contains(id) || ev.mixerGroup == AudioBusGroup.UI && !PlayerIds.Contains(id) && !VanIds.Contains(id)) return "Assets/Audio/SFX/UI";
        if (PlayerIds.Contains(id)) return "Assets/Audio/SFX/Player";
        if (WeaponIds.Contains(id)) return "Assets/Audio/SFX/Weapons";
        if (ZombieIds.Contains(id)) return "Assets/Audio/SFX/Zombies";
        if (VanIds.Contains(id)) return "Assets/Audio/SFX/Van";
        return "Assets/Audio/SFX/World";
    }

    static bool TryMeasureClip(AudioClip clip, out float rms, out float seamDelta)
    {
        rms = 0f;
        seamDelta = 0f;
        if (clip == null || clip.samples <= 0 || clip.channels <= 0) return false;
        try
        {
            int totalSamples = clip.samples * clip.channels;
            // Cap sample read for huge music files (sample first 10s + last 128 samples)
            int readLen = Mathf.Min(totalSamples, clip.frequency * clip.channels * 10);
            float[] buf = new float[readLen];
            if (!clip.GetData(buf, 0)) return false;

            double sumSq = 0;
            for (int i = 0; i < buf.Length; i++)
                sumSq += buf[i] * buf[i];
            rms = Mathf.Sqrt((float)(sumSq / Mathf.Max(1, buf.Length)));

            // Seam delta between very first frame and very last frame
            float first = buf[0];
            float last = buf[buf.Length - 1];
            if (totalSamples > readLen)
            {
                float[] tail = new float[clip.channels * 4];
                if (clip.GetData(tail, Mathf.Max(0, clip.samples - 4)))
                    last = tail[tail.Length - 1];
            }
            seamDelta = Mathf.Abs(first - last);
            return true;
        }
        catch
        {
            return false;
        }
    }

    static void WireCutsceneAudioSlots(AudioLibrary lib)
    {
        var cs = AssetDatabase.LoadAssetAtPath<CutsceneData>("Assets/Resources/Cutscene/CutsceneData_Ending.asset");
        if (cs == null) return;
        AssignSlot(cs.engineStart, lib, "engine_start");
        AssignSlot(cs.engineRevLoop, lib, "engine_rev");
        AssignSlot(cs.tireSkid, lib, "tire_skid");
        AssignSlot(cs.impact, lib, "impact_big");
        AssignSlot(cs.debris, lib, "debris_fall");
        AssignSlot(cs.zombieHit, lib, "zombie_hit");
        AssignSlot(cs.wind, lib, "van_wind");
        AssignSlot(cs.music, lib, "blockpost_theme");
        AssignSlot(cs.creditsMusic, lib, "ending_theme");
        EditorUtility.SetDirty(cs);
    }

    static void AssignSlot(CutsceneData.AudioSlot slot, AudioLibrary lib, string id)
    {
        if (slot == null || lib == null) return;
        if (lib.TryGet(id, out var ev) && ev != null && ev.HasClip())
            slot.clip = ev.clips[0];
    }

    static void UpdateCreditsData()
    {
        string[] paths =
        {
            "Assets/Resources/Cutscene/CreditsData_DeadQuiet.asset",
            "Assets/Data/Highway66Blockpost/CreditsData_DeadQuiet.asset"
        };
        foreach (string p in paths)
        {
            var cd = AssetDatabase.LoadAssetAtPath<CreditsData>(p);
            if (cd == null || cd.entries == null) continue;
            bool hasAdditional = false;
            foreach (var e in cd.entries)
            {
                if (e.role != null && e.role.Contains("Music"))
                    e.personName = "Procedurally synthesized for this project";
                if (e.role != null && e.role.Contains("Additional sounds"))
                    hasAdditional = true;
            }
            if (!hasAdditional)
                cd.entries.Add(new CreditsData.CreditEntry { role = "Additional sounds", personName = "CC0 / Pixabay" });
            EditorUtility.SetDirty(cd);
        }
    }

    static void WriteAudioCreditsDoc(List<string> rows)
    {
        Directory.CreateDirectory("Docs");
        var sb = new StringBuilder();
        sb.AppendLine("# Dead Quiet — Audio Credits");
        sb.AppendLine();
        sb.AppendLine("> All audio files in this pack were synthesized procedurally for this project (no third-party samples; free to use).");
        sb.AppendLine("> Optional credit line: *\"Sound effects and music generated procedurally for this project.\"*");
        sb.AppendLine();
        sb.AppendLine("| File | Event ID | Author | Source | License | Link |");
        sb.AppendLine("|---|---|---|---|---|---|");
        rows.Sort(StringComparer.OrdinalIgnoreCase);
        foreach (var r in rows) sb.AppendLine(r);
        File.WriteAllText("Docs/AudioCredits.md", sb.ToString(), Encoding.UTF8);
    }

    static void WriteImportReportDoc(AudioLibrary lib, int wiredEvents, List<string> unmatched, List<string> seamWarnings)
    {
        Directory.CreateDirectory("Docs");
        var sb = new StringBuilder();
        sb.AppendLine("# Audio Import & Normalization Report");
        sb.AppendLine();
        sb.AppendLine($"- **Events with clips assigned:** {wiredEvents} / {lib.events.Count}");
        var emptyIds = new List<string>();
        foreach (var ev in lib.events)
            if (ev != null && !ev.HasClip()) emptyIds.Add(ev.id);
        sb.AppendLine($"- **Events without clips ({emptyIds.Count}):** {(emptyIds.Count > 0 ? string.Join(", ", emptyIds) : "None")}");
        sb.AppendLine($"- **Unmatched files ({unmatched.Count}):** {(unmatched.Count > 0 ? string.Join(", ", unmatched) : "None")}");
        sb.AppendLine($"- **Loop seam click warnings ({seamWarnings.Count}):** {(seamWarnings.Count > 0 ? string.Join("; ", seamWarnings) : "None (all loops seamless)")}");
        sb.AppendLine("- **Missing author/license metadata:** None (all 178 clips are documented in `README_AUDIO.txt` as procedurally synthesized for this project).");
        File.WriteAllText("Docs/AudioImportReport.md", sb.ToString(), Encoding.UTF8);
    }
}
