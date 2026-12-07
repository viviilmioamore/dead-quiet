using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Manages adaptive game music:
/// - Smooth 1.5s crossfade on scene change (menu_theme, van_theme, raid_calm_a/b, blockpost_theme, ending_theme/credits_theme)
/// - Dynamic tension layer (raid_tension): fades in over 1s when any zombie is Suspicious/Alert,
///   fades out 6s after all zombies return to Idle/Search
/// - Ducking (-6 dB for 1s) on screamers & unsuppressed gunshots
/// - Pause attenuation (lowers volume cleanly without stopping playback)
/// - Completely silent with zero errors when clips are unassigned.
/// </summary>
public class MusicController : MonoBehaviour
{
    AudioManager manager;
    AudioLibrary library;
    AudioConfig config;

    AudioSource calmA;
    AudioSource calmB;
    AudioSource tensionSource;
    bool usingA = true;

    string currentCalmId;
    string currentTensionId;
    bool menuOverrideActive;
    bool endingOverrideActive;

    float calmCrossfadeWeight = 1f;
    float tensionWeight = 0f;
    float lastEnemyAlertTime = -99f;
    float nextTensionScanTime;
    float duckMultiplier = 1f;
    float duckUntil;
    float pauseMultiplier = 1f;

    Coroutine crossfadeRoutine;

    public void Initialize(AudioManager mgr, AudioLibrary lib, AudioConfig cfg)
    {
        manager = mgr;
        library = lib;
        config = cfg;

        calmA = CreateMusicSource("Music_CalmA");
        calmB = CreateMusicSource("Music_CalmB");
        tensionSource = CreateMusicSource("Music_Tension");

        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    AudioSource CreateMusicSource(string srcName)
    {
        var go = new GameObject(srcName);
        go.transform.SetParent(transform, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = true;
        src.spatialBlend = 0f;
        src.priority = 0;
        if (library != null) src.outputAudioMixerGroup = library.GetMixerGroup(AudioBusGroup.Music);
        return src;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        endingOverrideActive = false;
        if (menuOverrideActive) return;
        ApplySceneMusic(scene.name);
    }

    public void SetMenuMusicActive(bool active)
    {
        menuOverrideActive = active;
        if (active)
        {
            string menuId = config != null ? config.menuThemeId : "menu_theme";
            TransitionTo(menuId, "");
        }
        else if (!endingOverrideActive)
        {
            ApplySceneMusic(SceneManager.GetActiveScene().name);
        }
    }

    public void PlayEndingMusic(bool isCredits = false)
    {
        endingOverrideActive = true;
        string id = isCredits
            ? (config != null ? config.creditsThemeId : "credits_theme")
            : (config != null ? config.endingThemeId : "ending_theme");

        // Fallback credits_theme -> ending_theme if credits_theme has no clip
        if (isCredits && (library == null || !library.TryGet(id, out var ev) || !ev.HasClip()))
            id = config != null ? config.endingThemeId : "ending_theme";

        TransitionTo(id, "");
    }

    public void Duck(float db = -6f, float duration = 1.0f)
    {
        float d = config != null ? config.duckDecibels : db;
        float dur = config != null ? config.duckDuration : duration;
        duckMultiplier = Mathf.Pow(10f, d / 20f);
        duckUntil = Time.unscaledTime + Mathf.Max(0.1f, dur);
    }

    public void RefreshVolume()
    {
        ApplyVolumes();
    }

    void ApplySceneMusic(string sceneName)
    {
        if (config != null && config.TryGetSceneMapping(sceneName, out var map))
        {
            TransitionTo(map.calmTrackId, map.tensionTrackId);
            return;
        }

        // Default fallback
        if (sceneName == "Van") TransitionTo("van_theme", "");
        else if (sceneName == "Highway66Blockpost") TransitionTo("blockpost_theme", "raid_tension");
        else if (sceneName == "AutoService" || sceneName == "Hospital") TransitionTo("raid_calm_b", "raid_tension");
        else TransitionTo("raid_calm_a", "raid_tension");
    }

    void TransitionTo(string calmId, string tensionId)
    {
        if (calmId != currentCalmId)
        {
            currentCalmId = calmId;
            AudioClip nextClip = ResolveClip(calmId);
            if (crossfadeRoutine != null) StopCoroutine(crossfadeRoutine);
            crossfadeRoutine = StartCoroutine(CrossfadeRoutine(nextClip));
        }

        if (tensionId != currentTensionId)
        {
            currentTensionId = tensionId;
            AudioClip tClip = ResolveClip(tensionId);
            if (tClip != null)
            {
                tensionSource.clip = tClip;
                if (!tensionSource.isPlaying) tensionSource.Play();
            }
            else
            {
                tensionSource.Stop();
                tensionSource.clip = null;
            }
        }
    }

    AudioClip ResolveClip(string id)
    {
        if (string.IsNullOrEmpty(id) || library == null) return null;
        if (!library.TryGet(id, out AudioEventData data) || data == null) return null;
        return data.PickRandomClip();
    }

    IEnumerator CrossfadeRoutine(AudioClip nextClip)
    {
        AudioSource outgoing = usingA ? calmA : calmB;
        AudioSource incoming = usingA ? calmB : calmA;
        usingA = !usingA;

        incoming.clip = nextClip;
        incoming.volume = 0f;
        if (nextClip != null) incoming.Play();
        else incoming.Stop();

        float dur = config != null ? Mathf.Max(0.1f, config.sceneCrossfadeDuration) : 1.5f;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / dur;
            calmCrossfadeWeight = Mathf.Clamp01(t);
            ApplyVolumes();
            yield return null;
        }
        calmCrossfadeWeight = 1f;
        outgoing.Stop();
        outgoing.clip = null;
        ApplyVolumes();
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;

        // Pause attenuation without stopping music
        float targetPause = Time.timeScale < 0.05f ? (config != null ? config.pauseMusicMultiplier : 0.42f) : 1f;
        pauseMultiplier = Mathf.MoveTowards(pauseMultiplier, targetPause, dt * 4f);

        // Duck recovery
        if (Time.unscaledTime >= duckUntil && duckMultiplier < 0.999f)
            duckMultiplier = Mathf.MoveTowards(duckMultiplier, 1f, dt * 2.5f);

        // Tension layer polling (every 0.35s)
        if (!string.IsNullOrEmpty(currentTensionId) && Time.unscaledTime >= nextTensionScanTime)
        {
            nextTensionScanTime = Time.unscaledTime + 0.35f;
            if (AnyEnemyAlertOrSuspicious())
                lastEnemyAlertTime = Time.unscaledTime;
        }

        float releaseDelay = config != null ? config.tensionReleaseDelay : 6.0f;
        bool wantTension = !string.IsNullOrEmpty(currentTensionId) && (Time.unscaledTime - lastEnemyAlertTime) <= releaseDelay;
        float fadeInRate = 1f / Mathf.Max(0.1f, config != null ? config.tensionFadeInDuration : 1.0f);
        float fadeOutRate = 1f / Mathf.Max(0.1f, config != null ? config.tensionFadeOutDuration : 2.0f);
        tensionWeight = Mathf.MoveTowards(tensionWeight, wantTension ? 1f : 0f, dt * (wantTension ? fadeInRate : fadeOutRate));

        ApplyVolumes();
    }

    bool AnyEnemyAlertOrSuspicious()
    {
        var zombies = FindObjectsByType<ZombieController>(FindObjectsSortMode.None);
        for (int i = 0; i < zombies.Length; i++)
        {
            var z = zombies[i];
            if (z == null || !z.isActiveAndEnabled) continue;
            if (z.CurrentState == ZombieController.ZombieState.Alert || z.CurrentState == ZombieController.ZombieState.Suspicious)
                return true;
        }
        return false;
    }

    void ApplyVolumes()
    {
        float busGain = (library != null && library.masterMixer != null && library.musicGroup != null)
            ? 1f
            : UISettingsStore.MusicVolume;

        float masterGain = busGain * duckMultiplier * pauseMultiplier;
        AudioSource active = usingA ? calmA : calmB;
        AudioSource prev = usingA ? calmB : calmA;

        if (active != null) active.volume = calmCrossfadeWeight * masterGain;
        if (prev != null) prev.volume = (1f - calmCrossfadeWeight) * masterGain;
        if (tensionSource != null) tensionSource.volume = tensionWeight * masterGain;
    }
}
