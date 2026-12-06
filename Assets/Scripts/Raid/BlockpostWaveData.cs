using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tunable ScriptableObject configuration for Highway 66 Blockpost waves, siren,
/// generator, spike strips, rotating lights, and finale timings.
/// </summary>
[CreateAssetMenu(fileName = "BlockpostWaveData_Highway66", menuName = "DeadQuiet/Blockpost Wave Data")]
public class BlockpostWaveData : ScriptableObject
{
    [Serializable]
    public class WaveEntry
    {
        [Tooltip("Delay in seconds from siren start (or previous wave finish) before this wave begins")]
        public float delaySeconds = 2f;
        [Tooltip("Number of standard infected in this wave")]
        public int normalCount = 4;
        [Tooltip("Number of fast runners in this wave")]
        public int runnerCount = 2;
        [Tooltip("Number of armored guards in this wave")]
        public int armoredCount = 0;
        [Tooltip("Seconds between individual zombie spawns inside this wave")]
        public float spawnInterval = 0.7f;
    }

    [Header("Wave Schedule (3 Waves)")]
    public List<WaveEntry> waves = new List<WaveEntry>
    {
        new WaveEntry { delaySeconds = 1.5f, normalCount = 4, runnerCount = 2, armoredCount = 0, spawnInterval = 0.75f },
        new WaveEntry { delaySeconds = 14f,  normalCount = 4, runnerCount = 3, armoredCount = 0, spawnInterval = 0.65f },
        new WaveEntry { delaySeconds = 16f,  normalCount = 4, runnerCount = 3, armoredCount = 1, spawnInterval = 0.60f },
    };

    [Header("Enemy Prefabs")]
    public GameObject normalPrefab;
    public GameObject runnerPrefab;
    public GameObject armoredPrefab;

    [Header("Keycard Requirement")]
    public ItemData requiredKeycard;

    [Header("Sound & Siren (Meters)")]
    [Tooltip("SoundWave radius when starting the backup generator")]
    public float generatorNoiseRadius = 42f;
    [Tooltip("Periodic siren SoundWave radius that pulls waves toward the blockpost")]
    public float sirenPulseRadius = 55f;
    [Tooltip("Seconds between siren SoundWave pulses")]
    public float sirenPulseInterval = 5.5f;
    [Tooltip("Seconds to hold [E] to start the generator")]
    public float generatorHoldDuration = 2.0f;

    [Header("Road Spike Strip Trap")]
    [Tooltip("Damage dealt to a zombie per spike hit")]
    public float spikeStripDamage = 35f;
    [Tooltip("Seconds between repeated spike hits on the same zombie")]
    public float spikeStripHitCooldown = 0.9f;
    [Tooltip("Velocity multiplier while a zombie walks across spikes")]
    [Range(0.15f, 0.95f)]
    public float spikeStripSlowMultiplier = 0.45f;
    [Tooltip("Small SoundWave radius emitted when a zombie hits the spikes")]
    public float spikeStripNoiseRadius = 5f;

    [Header("Lighting & Finale")]
    [Tooltip("Watchtower spotlight sweep speed in degrees per second")]
    public float spotlightSweepSpeed = 48f;
    [Tooltip("Watchtower spotlight sweep half-angle in degrees")]
    public float spotlightSweepHalfAngle = 55f;
    [Tooltip("Red emergency beacon rotation speed in degrees per second")]
    public float beaconRotationSpeed = 160f;
    [Tooltip("Duration in seconds of the camera pan back to the van on completion")]
    public float finishCameraPanDuration = 1.6f;
    [Tooltip("Duration in seconds of the fade to black before showing TO BE CONTINUED")]
    public float finishFadeDuration = 1.4f;
    [Tooltip("Maximum active zombies alive simultaneously to protect framerate")]
    public int maxSimultaneousWaveZombies = 18;
}
