using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Central registry mapping string audio event IDs to AudioEventData assets,
/// plus AudioMixer group references and pool limits.
/// Loaded from Resources/Audio/AudioLibrary.asset.
/// </summary>
[CreateAssetMenu(fileName = "AudioLibrary", menuName = "DeadQuiet/Audio/Audio Library")]
public class AudioLibrary : ScriptableObject
{
    [Header("Mixer & Groups")]
    public AudioMixer masterMixer;
    public AudioMixerGroup masterGroup;
    public AudioMixerGroup musicGroup;
    public AudioMixerGroup sfxGroup;
    public AudioMixerGroup uiGroup;
    public AudioMixerGroup ambienceGroup;

    [Header("Pool & Voice Limits")]
    [Min(8)] public int audioSourcePoolSize = 32;
    [Min(4)] public int maxSimultaneousSounds = 24;

    [Header("Registered Events")]
    public List<AudioEventData> events = new List<AudioEventData>();

    Dictionary<string, AudioEventData> lookup;

    void OnEnable() => RebuildLookup();

    public void RebuildLookup()
    {
        lookup = new Dictionary<string, AudioEventData>(System.StringComparer.OrdinalIgnoreCase);
        if (events == null) return;
        for (int i = 0; i < events.Count; i++)
        {
            var e = events[i];
            if (e != null && !string.IsNullOrEmpty(e.id) && !lookup.ContainsKey(e.id))
                lookup.Add(e.id, e);
        }
    }

    public bool TryGet(string id, out AudioEventData data)
    {
        if (lookup == null) RebuildLookup();
        if (string.IsNullOrEmpty(id)) { data = null; return false; }
        return lookup.TryGetValue(id, out data);
    }

    public AudioMixerGroup GetMixerGroup(AudioBusGroup bus)
    {
        switch (bus)
        {
            case AudioBusGroup.Music: return musicGroup != null ? musicGroup : masterGroup;
            case AudioBusGroup.SFX: return sfxGroup != null ? sfxGroup : masterGroup;
            case AudioBusGroup.UI: return uiGroup != null ? uiGroup : masterGroup;
            case AudioBusGroup.Ambience: return ambienceGroup != null ? ambienceGroup : masterGroup;
            default: return masterGroup;
        }
    }
}
