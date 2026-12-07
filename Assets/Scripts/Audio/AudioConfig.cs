using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tunable ScriptableObject for MusicController crossfades, tension layers,
/// ducking, pause attenuation, and scene-to-music mappings.
/// </summary>
[CreateAssetMenu(fileName = "AudioConfig", menuName = "DeadQuiet/Audio/Audio Config")]
public class AudioConfig : ScriptableObject
{
    [Serializable]
    public class SceneMusicMapping
    {
        public string sceneName;
        public string calmTrackId;
        public string tensionTrackId;
    }

    [Header("Music Transitions")]
    public float sceneCrossfadeDuration = 1.5f;
    public float tensionFadeInDuration = 1.0f;
    public float tensionReleaseDelay = 6.0f;
    public float tensionFadeOutDuration = 2.0f;

    [Header("Ducking & Pause")]
    [Tooltip("Ducking attenuation in dB (e.g. -6 dB) on screamers and unsuppressed gunshots")]
    public float duckDecibels = -6.0f;
    public float duckDuration = 1.0f;
    [Range(0.1f, 1.0f)] public float pauseMusicMultiplier = 0.42f;

    [Header("Special Themes")]
    public string menuThemeId = "menu_theme";
    public string endingThemeId = "ending_theme";
    public string creditsThemeId = "credits_theme";

    [Header("Scene Music Map")]
    public List<SceneMusicMapping> sceneMappings = new List<SceneMusicMapping>
    {
        new SceneMusicMapping { sceneName = "Van", calmTrackId = "van_theme", tensionTrackId = "" },
        new SceneMusicMapping { sceneName = "GasStation", calmTrackId = "raid_calm_a", tensionTrackId = "raid_tension" },
        new SceneMusicMapping { sceneName = "Supermarket", calmTrackId = "raid_calm_a", tensionTrackId = "raid_tension" },
        new SceneMusicMapping { sceneName = "ApartmentBlock", calmTrackId = "raid_calm_a", tensionTrackId = "raid_tension" },
        new SceneMusicMapping { sceneName = "AutoService", calmTrackId = "raid_calm_b", tensionTrackId = "raid_tension" },
        new SceneMusicMapping { sceneName = "Hospital", calmTrackId = "raid_calm_b", tensionTrackId = "raid_tension" },
        new SceneMusicMapping { sceneName = "Highway66Blockpost", calmTrackId = "blockpost_theme", tensionTrackId = "raid_tension" },
    };

    public bool TryGetSceneMapping(string sceneName, out SceneMusicMapping mapping)
    {
        if (sceneMappings != null)
        {
            for (int i = 0; i < sceneMappings.Count; i++)
            {
                if (string.Equals(sceneMappings[i].sceneName, sceneName, StringComparison.OrdinalIgnoreCase))
                {
                    mapping = sceneMappings[i];
                    return true;
                }
            }
        }
        mapping = null;
        return false;
    }
}
