using System.Collections.Generic;
using UnityEngine;

public static class SoundSystem
{
    private static readonly List<IHearSound> listeners = new List<IHearSound>();
    private static GameObject soundWavePrefab;
    private static SoundConfig soundConfig;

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

    public static void Emit(Vector2 position, float radius)
    {
        if (radius <= 0.001f) return;

        // 1. Notify listeners in range
        for (int i = listeners.Count - 1; i >= 0; i--)
        {
            var listener = listeners[i];
            if (listener == null || (listener is Object unityObj && unityObj == null))
            {
                listeners.RemoveAt(i);
                continue;
            }

            float distance = Vector2.Distance(position, listener.ListenerPosition);
            if (distance <= radius)
            {
                listener.OnHearSound(position, radius);
            }
        }

        // 2. Spawn SoundWave visual
        SpawnVisual(position, radius);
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
            // Fallback: procedural creation
            GameObject waveObj = new GameObject("SoundWave");
            waveObj.transform.position = position;
            SoundWave wave = waveObj.AddComponent<SoundWave>();
            wave.Initialize(radius, soundConfig);
        }
    }
}
