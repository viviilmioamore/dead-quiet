using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Central sound emitter. Any gameplay action that makes noise should call Emit().
/// Spawns a SoundWave that expands visually and notifies listeners as the ring grows.
/// </summary>
public static class SoundSystem
{
    private static readonly List<IHearSound> listeners = new List<IHearSound>();
    private static readonly List<Collider2D> overlapBuffer = new List<Collider2D>(64);
    private static readonly ContactFilter2D overlapFilter = new ContactFilter2D().NoFilter();
    private static GameObject soundWavePrefab;
    private static SoundConfig soundConfig;

    /// <summary>When true, Emit() creates nothing (the van is safe: its noises do not count).</summary>
    public static bool Silenced;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSilenced() { Silenced = false; }

    public static SoundConfig Config
    {
        get => soundConfig;
        set => soundConfig = value;
    }

    public static void RegisterListener(IHearSound listener)
    {
        if (listener != null && !listeners.Contains(listener))
        {
            listeners.Add(listener);
        }
    }

    public static void UnregisterListener(IHearSound listener)
    {
        if (listener != null)
        {
            listeners.Remove(listener);
        }
    }

    public static void ClearListeners()
    {
        listeners.Clear();
    }

    /// <summary>
    /// Spawn a SoundWave at the given position. The ring expands over time and
    /// notifies IHearSound listeners when it intersects their position/collider.
    /// </summary>
    public static void Emit(Vector2 position, float radius)
    {
        if (Silenced || radius <= 0.001f) return;
        SpawnVisual(position, radius);
    }

    /// <summary>
    /// Called each frame by SoundWave while expanding.
    /// Notifies each listener once when the growing radius reaches them.
    /// </summary>
    public static void NotifyReachedListeners(
        Vector2 origin,
        float currentRadius,
        float maxRadius,
        HashSet<IHearSound> alreadyNotified)
    {
        if (alreadyNotified == null) return;

        // 1) Registered listeners (zombies, sound dummies, etc.)
        for (int i = listeners.Count - 1; i >= 0; i--)
        {
            var listener = listeners[i];
            if (listener == null || (listener is Object unityObj && unityObj == null))
            {
                listeners.RemoveAt(i);
                continue;
            }

            if (alreadyNotified.Contains(listener)) continue;

            float distance = Vector2.Distance(origin, listener.ListenerPosition);
            if (distance <= currentRadius)
            {
                alreadyNotified.Add(listener);
                listener.OnHearSound(origin, maxRadius);
            }
        }

        // 2) Physics overlap — catches colliders that implement IHearSound
        overlapBuffer.Clear();
        Physics2D.OverlapCircle(origin, currentRadius, overlapFilter, overlapBuffer);
        for (int i = 0; i < overlapBuffer.Count; i++)
        {
            Collider2D col = overlapBuffer[i];
            if (col == null) continue;

            IHearSound hear = col.GetComponent<IHearSound>();
            if (hear == null) hear = col.GetComponentInParent<IHearSound>();
            if (hear == null || alreadyNotified.Contains(hear)) continue;

            alreadyNotified.Add(hear);
            hear.OnHearSound(origin, maxRadius);
        }
    }

    private static void SpawnVisual(Vector2 position, float radius)
    {
        if (soundWavePrefab == null)
        {
            soundWavePrefab = Resources.Load<GameObject>("SoundWave");
        }

        if (soundWavePrefab != null)
        {
            GameObject waveObj = Object.Instantiate(soundWavePrefab, position, Quaternion.identity);
            SoundWave wave = waveObj.GetComponent<SoundWave>();
            if (wave != null)
            {
                wave.Initialize(radius, soundConfig);
            }
        }
        else
        {
            GameObject waveObj = new GameObject("SoundWave");
            waveObj.transform.position = position;
            SoundWave wave = waveObj.AddComponent<SoundWave>();
            wave.Initialize(radius, soundConfig);
        }
    }
}
