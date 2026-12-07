using System.Collections.Generic;
using UnityEngine;

// Plays zone-specific ambient audio (looping or intermittent one-shots) with smooth distance falloff to player.
public class AmbientZone : MonoBehaviour
{
    public AmbientZoneData data;

    AudioSource source;
    Transform player;
    float nextOneShotTime;
    float nextRandomOverlayTime;

    static readonly Dictionary<AmbientSoundKind, AudioClip> synthCache = new Dictionary<AmbientSoundKind, AudioClip>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache() { synthCache.Clear(); }

    void Awake()
    {
        if (data == null) return;

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0.75f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1.5f;
        source.maxDistance = Mathf.Max(2f, data.radius);
        source.loop = data.looping;
        source.volume = 0f;
        source.clip = data.clip != null ? data.clip : GetSynthClip(data.soundKind);

        if (data.looping && source.clip != null)
            source.Play();
        else
            nextOneShotTime = Time.time + Random.Range(1.5f, Mathf.Max(2f, data.oneShotIntervalMax));
    }

    void Update()
    {
        if (data == null || source == null) return;

        if (player == null)
        {
            if (PlayerInventory.Instance != null) player = PlayerInventory.Instance.transform;
            else
            {
                var p = GameObject.Find("Player");
                if (p != null) player = p.transform;
            }
        }
        if (player == null) return;

        float dist = Vector2.Distance(transform.position, player.position);
        float factor = Mathf.Clamp01(1f - dist / Mathf.Max(0.5f, data.radius));
        float smooth = factor * factor;

        if (data.looping)
        {
            source.volume = data.volume * smooth * UISettingsStore.AmbienceVolume;
            // Rare random ambient one-shots on top (drips, creaks, distant rumble) via AudioManager
            if (smooth > 0.05f && data.randomOneShotEventIds != null && data.randomOneShotEventIds.Length > 0 && Time.time >= nextRandomOverlayTime)
            {
                nextRandomOverlayTime = Time.time + Random.Range(data.oneShotIntervalMin, Mathf.Max(data.oneShotIntervalMin, data.oneShotIntervalMax));
                string id = data.randomOneShotEventIds[Random.Range(0, data.randomOneShotEventIds.Length)];
                if (!string.IsNullOrEmpty(id))
                    AudioManager.Instance.Play(id, transform.position);
            }
        }
        else if (smooth > 0.02f && Time.time >= nextOneShotTime)
        {
            nextOneShotTime = Time.time + Random.Range(data.oneShotIntervalMin, Mathf.Max(data.oneShotIntervalMin, data.oneShotIntervalMax));
            source.pitch = 1f + Random.Range(-data.pitchVariation, data.pitchVariation);
            source.PlayOneShot(source.clip, data.volume * smooth * UISettingsStore.AmbienceVolume);
        }
    }

    static AudioClip GetSynthClip(AmbientSoundKind kind)
    {
        if (synthCache.TryGetValue(kind, out var existing) && existing != null) return existing;

        int sr = 16000;
        AudioClip clip;
        var rng = new System.Random((int)kind * 7919 + 42);

        switch (kind)
        {
            case AmbientSoundKind.DrippingWater:
            {
                int n = Mathf.CeilToInt(sr * 0.22f);
                float[] pcm = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)sr;
                    float freq = 950f + t * 1800f;
                    float env = Mathf.Exp(-t * 22f);
                    pcm[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.65f;
                }
                clip = AudioClip.Create("Synth_Drip", n, 1, sr, false);
                clip.SetData(pcm, 0);
                break;
            }
            case AmbientSoundKind.DistantKnocks:
            {
                int n = Mathf.CeilToInt(sr * 0.45f);
                float[] pcm = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)sr;
                    float k1 = Mathf.Exp(-t * 24f);
                    float k2 = t > 0.18f ? Mathf.Exp(-(t - 0.18f) * 24f) : 0f;
                    float noise = (float)rng.NextDouble() * 2f - 1f;
                    float thud = Mathf.Sin(2f * Mathf.PI * 82f * t) * 0.7f + noise * 0.3f;
                    pcm[i] = Mathf.Clamp(thud * (k1 + k2 * 0.75f) * 0.7f, -1f, 1f);
                }
                clip = AudioClip.Create("Synth_Knocks", n, 1, sr, false);
                clip.SetData(pcm, 0);
                break;
            }
            case AmbientSoundKind.MetalCreak:
            {
                int n = Mathf.CeilToInt(sr * 0.65f);
                float[] pcm = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)sr;
                    float env = Mathf.Sin(Mathf.PI * t / 0.65f);
                    float freq = 260f + Mathf.Sin(t * 14f) * 45f;
                    pcm[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.35f;
                }
                clip = AudioClip.Create("Synth_Creak", n, 1, sr, false);
                clip.SetData(pcm, 0);
                break;
            }
            case AmbientSoundKind.WindOutside:
            {
                int n = sr * 3;
                float[] pcm = new float[n];
                float lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)sr;
                    float white = (float)rng.NextDouble() * 2f - 1f;
                    lp = lp * 0.96f + white * 0.04f;
                    float gust = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * t / 3f);
                    pcm[i] = Mathf.Clamp(lp * gust * 1.4f, -1f, 1f);
                }
                clip = AudioClip.Create("Synth_Wind", n, 1, sr, false);
                clip.SetData(pcm, 0);
                break;
            }
            default: // VentilationHum
            {
                int n = sr * 2;
                float[] pcm = new float[n];
                float lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)sr;
                    float white = (float)rng.NextDouble() * 2f - 1f;
                    lp = lp * 0.94f + white * 0.06f;
                    float drone = Mathf.Sin(2f * Mathf.PI * 64f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 128f * t) * 0.15f;
                    pcm[i] = Mathf.Clamp((drone + lp * 0.6f) * 0.45f, -1f, 1f);
                }
                clip = AudioClip.Create("Synth_VentHum", n, 1, sr, false);
                clip.SetData(pcm, 0);
                break;
            }
        }

        synthCache[kind] = clip;
        return clip;
    }

    void OnDrawGizmosSelected()
    {
        if (data == null) return;
        Gizmos.color = new Color(0.35f, 0.8f, 1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, data.radius);
    }
}
