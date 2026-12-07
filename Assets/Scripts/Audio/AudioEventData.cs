using UnityEngine;

public enum AudioBusGroup
{
    Master = 0,
    Music = 1,
    SFX = 2,
    UI = 3,
    Ambience = 4
}

/// <summary>
/// Single audio event definition (ScriptableObject).
/// Empty clips array is valid: plays nothing with zero errors or warnings.
/// </summary>
[CreateAssetMenu(fileName = "AudioEvent_New", menuName = "DeadQuiet/Audio/Audio Event Data")]
public class AudioEventData : ScriptableObject
{
    [Header("Identity")]
    public string id = "event_id";
    public AudioBusGroup mixerGroup = AudioBusGroup.SFX;

    [Header("Clips (random without consecutive repeat; empty = silent)")]
    public AudioClip[] clips;

    [Header("Volume & Pitch")]
    public Vector2 volumeRange = new Vector2(0.85f, 1.0f);
    public Vector2 pitchRange = new Vector2(0.95f, 1.05f);

    [Header("Playback Limits")]
    [Tooltip("Minimum seconds between triggers of this event")]
    public float cooldown = 0.05f;
    [Tooltip("Maximum simultaneous active instances of this event")]
    [Min(1)] public int maxInstances = 4;
    [Tooltip("Lower value = higher Unity AudioSource priority (0 = highest, 256 = lowest)")]
    [Range(0, 256)] public int priority = 128;
    public bool loop = false;

    [Header("Spatial / SoundWave Link")]
    [Tooltip("False = 2D non-positional; True = 3D spatial with distance attenuation")]
    public bool isSpatial = true;
    public float minDistance = 2.0f;
    public float maxDistance = 18.0f;
    [Tooltip("Optional reference SoundWave radius (meters). When > 0, scales audibility with SoundWave radius.")]
    public float soundWaveReferenceRadius = 0f;

    [System.NonSerialized] int lastClipIndex = -1;

    public bool HasClip()
    {
        if (clips == null || clips.Length == 0) return false;
        for (int i = 0; i < clips.Length; i++)
            if (clips[i] != null) return true;
        return false;
    }

    public AudioClip PickRandomClip()
    {
        if (clips == null || clips.Length == 0) return null;
        if (clips.Length == 1) return clips[0];

        int chosen = -1;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            int idx = Random.Range(0, clips.Length);
            if (clips[idx] != null && idx != lastClipIndex)
            {
                chosen = idx;
                break;
            }
        }
        if (chosen < 0)
        {
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] != null) { chosen = i; break; }
        }
        if (chosen >= 0) lastClipIndex = chosen;
        return chosen >= 0 ? clips[chosen] : null;
    }
}
