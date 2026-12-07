using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Handle returned by AudioManager.PlayLoop() so callers can stop or fade out a specific looping voice.
/// </summary>
public struct AudioHandle
{
    public int poolIndex;
    public int token;
    public bool IsValid => poolIndex >= 0 && token > 0;
    public static AudioHandle Invalid => new AudioHandle { poolIndex = -1, token = 0 };
}

/// <summary>
/// Central singleton AudioManager (DontDestroyOnLoad) with pooled AudioSources,
/// per-event cooldown & max-instance limits, priority voice stealing, AudioMixer bus routing,
/// SoundWave-linked attenuation, and silent no-error handling when clips are unassigned.
/// </summary>
public class AudioManager : MonoBehaviour
{
    static AudioManager instance;
    public static AudioManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<AudioManager>();
                if (instance == null)
                {
                    var go = new GameObject("AudioManager");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<AudioManager>();
                }
            }
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoEnsure()
    {
        _ = Instance;
    }

    class PooledVoice
    {
        public AudioSource source;
        public string eventId;
        public AudioBusGroup bus;
        public int priority;
        public int token;
        public float baseVolume;
        public Transform followTarget;
        public bool inUse;
        public bool fadingOut;
        public float fadeSpeed;
    }

    AudioLibrary library;
    AudioConfig config;
    readonly List<PooledVoice> pool = new List<PooledVoice>();
    readonly Dictionary<string, float> lastPlayedTime = new Dictionary<string, float>(System.StringComparer.OrdinalIgnoreCase);
    int nextToken = 1;

    public AudioLibrary Library => library;
    public AudioConfig Config => config;
    public MusicController Music { get; private set; }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);

        library = Resources.Load<AudioLibrary>("Audio/AudioLibrary");
        config = Resources.Load<AudioConfig>("Audio/AudioConfig");

        int poolSize = library != null ? Mathf.Clamp(library.audioSourcePoolSize, 8, 64) : 32;
        for (int i = 0; i < poolSize; i++)
        {
            var child = new GameObject($"Voice_{i:00}");
            child.transform.SetParent(transform, false);
            var src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.rolloffMode = AudioRolloffMode.Linear;
            pool.Add(new PooledVoice { source = src, inUse = false, priority = 256 });
        }

        Music = gameObject.AddComponent<MusicController>();
        Music.Initialize(this, library, config);

        ApplyAllMixerVolumes();
    }

    void Update()
    {
        // Global M key mute toggle
        if (KeyInput.MuteTogglePressed())
        {
            UISettingsStore.IsMuted = !UISettingsStore.IsMuted;
            ApplyAllMixerVolumes();
            if (PlayerInventory.Instance != null)
                PlayerInventory.Instance.Notify(UISettingsStore.IsMuted ? "Audio Muted (M)" : "Audio Unmuted (M)");
        }

        float dt = Time.unscaledDeltaTime;
        for (int i = 0; i < pool.Count; i++)
        {
            var v = pool[i];
            if (!v.inUse) continue;

            if (v.followTarget != null)
                v.source.transform.position = v.followTarget.position;

            if (v.fadingOut)
            {
                v.source.volume = Mathf.MoveTowards(v.source.volume, 0f, v.fadeSpeed * dt);
                if (v.source.volume <= 0.001f)
                {
                    ReleaseVoice(v);
                    continue;
                }
            }
            else if (!v.source.loop && !v.source.isPlaying)
            {
                ReleaseVoice(v);
            }
        }
    }

    // ---------------- Public Playback API ----------------

    public void Play(string id)
    {
        PlayInternal(id, Vector3.zero, false, 0f, false, null);
    }

    public void Play(string id, Vector3 position)
    {
        PlayInternal(id, position, true, 0f, false, null);
    }

    /// <summary>
    /// Plays a spatial sound scaled by an action's SoundWave radius so visual & audible reach match.
    /// </summary>
    public void Play(string id, Vector3 position, float soundWaveRadius)
    {
        PlayInternal(id, position, true, soundWaveRadius, false, null);
    }

    public AudioHandle PlayLoop(string id, Transform followTarget = null)
    {
        bool hasPos = followTarget != null;
        Vector3 pos = hasPos ? followTarget.position : Vector3.zero;
        return PlayInternal(id, pos, hasPos, 0f, true, followTarget);
    }

    public void Stop(AudioHandle handle, float fadeOutSeconds = 0f)
    {
        if (!handle.IsValid || handle.poolIndex >= pool.Count) return;
        var v = pool[handle.poolIndex];
        if (!v.inUse || v.token != handle.token) return;

        if (fadeOutSeconds <= 0.01f)
        {
            ReleaseVoice(v);
        }
        else
        {
            v.fadingOut = true;
            v.fadeSpeed = Mathf.Max(0.05f, v.source.volume / fadeOutSeconds);
        }
    }

    AudioHandle PlayInternal(string id, Vector3 position, bool usePosition, float soundWaveRadius, bool forceLoop, Transform followTarget)
    {
        if (string.IsNullOrEmpty(id) || library == null) return AudioHandle.Invalid;
        if (!library.TryGet(id, out AudioEventData data) || data == null) return AudioHandle.Invalid;

        // Empty clip slots are completely valid -> silent no-op with zero warnings/errors!
        AudioClip clip = data.PickRandomClip();
        if (clip == null) return AudioHandle.Invalid;

        // Cooldown check
        float now = Time.unscaledTime;
        if (!forceLoop && data.cooldown > 0.001f && lastPlayedTime.TryGetValue(id, out float prev) && (now - prev) < data.cooldown)
            return AudioHandle.Invalid;

        // Per-event maxInstances check
        int activeForId = 0;
        int totalActive = 0;
        for (int i = 0; i < pool.Count; i++)
        {
            if (!pool[i].inUse) continue;
            totalActive++;
            if (pool[i].eventId == id) activeForId++;
        }
        if (activeForId >= Mathf.Max(1, data.maxInstances))
            return AudioHandle.Invalid;

        int maxGlobal = library.maxSimultaneousSounds > 0 ? library.maxSimultaneousSounds : 24;
        int voiceIdx = AcquireVoiceIndex(data.priority, totalActive >= maxGlobal);
        if (voiceIdx < 0) return AudioHandle.Invalid;

        lastPlayedTime[id] = now;
        var v = pool[voiceIdx];
        var src = v.source;

        v.inUse = true;
        v.fadingOut = false;
        v.eventId = id;
        v.bus = data.mixerGroup;
        v.priority = data.priority;
        v.token = nextToken++;
        v.followTarget = followTarget;

        float vol = Random.Range(Mathf.Min(data.volumeRange.x, data.volumeRange.y), Mathf.Max(data.volumeRange.x, data.volumeRange.y));
        float pitch = Random.Range(Mathf.Min(data.pitchRange.x, data.pitchRange.y), Mathf.Max(data.pitchRange.x, data.pitchRange.y));

        // Link loudness & audible distance to SoundWave radius when supplied
        float maxDist = data.maxDistance;
        if (soundWaveRadius > 0.1f)
        {
            float refRad = data.soundWaveReferenceRadius > 0.1f ? data.soundWaveReferenceRadius : 12f;
            float ratio = Mathf.Clamp(soundWaveRadius / refRad, 0.55f, 1.45f);
            vol = Mathf.Clamp01(vol * ratio);
            maxDist = Mathf.Max(data.minDistance + 2f, soundWaveRadius * 1.4f);
        }

        v.baseVolume = vol;
        src.outputAudioMixerGroup = library.GetMixerGroup(data.mixerGroup);
        src.clip = clip;
        src.loop = forceLoop || data.loop;
        src.priority = data.priority;
        src.pitch = pitch;

        bool spatial = data.isSpatial && usePosition;
        src.spatialBlend = spatial ? 0.85f : 0f;
        src.minDistance = Mathf.Max(0.5f, data.minDistance);
        src.maxDistance = Mathf.Max(src.minDistance + 1f, maxDist);
        src.transform.position = spatial ? position : Vector3.zero;
        src.volume = vol * GetSoftwareBusGain(data.mixerGroup);
        src.Play();

        return new AudioHandle { poolIndex = voiceIdx, token = v.token };
    }

    int AcquireVoiceIndex(int requestPriority, bool atGlobalCap)
    {
        if (!atGlobalCap)
        {
            for (int i = 0; i < pool.Count; i++)
                if (!pool[i].inUse) return i;
        }

        // Priority stealing: steal lowest-priority (highest numeric priority) non-looping voice
        int bestIdx = -1;
        int worstPriority = requestPriority;
        for (int i = 0; i < pool.Count; i++)
        {
            var v = pool[i];
            if (!v.inUse) return i;
            if (!v.source.loop && v.priority > worstPriority)
            {
                worstPriority = v.priority;
                bestIdx = i;
            }
        }
        if (bestIdx >= 0) ReleaseVoice(pool[bestIdx]);
        return bestIdx;
    }

    void ReleaseVoice(PooledVoice v)
    {
        if (v == null) return;
        v.inUse = false;
        v.fadingOut = false;
        v.eventId = null;
        v.followTarget = null;
        if (v.source != null)
        {
            v.source.Stop();
            v.source.clip = null;
            v.source.loop = false;
        }
    }

    // ---------------- Mixer & Volume Control ----------------

    public void ApplyAllMixerVolumes()
    {
        bool muted = UISettingsStore.IsMuted;
        float master = muted ? 0f : UISettingsStore.MasterVolume;
        AudioListener.volume = master;

        if (library != null && library.masterMixer != null)
        {
            SetMixerParam(library.masterMixer, "MasterVol", master);
            SetMixerParam(library.masterMixer, "MusicVol", UISettingsStore.MusicVolume);
            SetMixerParam(library.masterMixer, "SFXVol", UISettingsStore.SfxVolume);
            SetMixerParam(library.masterMixer, "UIVol", UISettingsStore.UiVolume);
            SetMixerParam(library.masterMixer, "AmbienceVol", UISettingsStore.AmbienceVolume);
        }

        // Also update software bus gain on active pooled voices (fallback when mixer has no exposed params)
        for (int i = 0; i < pool.Count; i++)
        {
            var v = pool[i];
            if (v.inUse && !v.fadingOut && v.source != null)
                v.source.volume = v.baseVolume * GetSoftwareBusGain(v.bus);
        }

        if (Music != null) Music.RefreshVolume();
    }

    float GetSoftwareBusGain(AudioBusGroup bus)
    {
        if (library != null && library.masterMixer != null && library.GetMixerGroup(bus) != null)
            return 1f; // Mixer group handles bus attenuation
        switch (bus)
        {
            case AudioBusGroup.Music: return UISettingsStore.MusicVolume;
            case AudioBusGroup.SFX: return UISettingsStore.SfxVolume;
            case AudioBusGroup.UI: return UISettingsStore.UiVolume;
            case AudioBusGroup.Ambience: return UISettingsStore.AmbienceVolume;
            default: return 1f;
        }
    }

    static void SetMixerParam(AudioMixer mixer, string param, float linear01)
    {
        float db = linear01 <= 0.0001f ? -80f : Mathf.Clamp(Mathf.Log10(linear01) * 20f, -80f, 0f);
        mixer.SetFloat(param, db);
    }
}
