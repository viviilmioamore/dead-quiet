using System;
using System.Collections.Generic;
using UnityEngine;

public enum SurfaceType
{
    Concrete = 0,
    Tile = 1,
    Wood = 2,
    Metal = 3,
    Gravel = 4,
    Grass = 5,
    Water = 6,
    Glass = 7,
    Carpet = 8
}

/// <summary>
/// Maps SurfaceType to footstep AudioEventData IDs and configures step cadence & volume multipliers.
/// Loaded from Resources/Audio/SurfaceData_Default.asset.
/// </summary>
[CreateAssetMenu(fileName = "SurfaceData_Default", menuName = "DeadQuiet/Audio/Surface Data")]
public class SurfaceData : ScriptableObject
{
    [Serializable]
    public class SurfaceEntry
    {
        public SurfaceType surface;
        public string footstepEventId;
    }

    public List<SurfaceEntry> entries = new List<SurfaceEntry>
    {
        new SurfaceEntry { surface = SurfaceType.Concrete, footstepEventId = "step_concrete" },
        new SurfaceEntry { surface = SurfaceType.Tile,     footstepEventId = "step_tile" },
        new SurfaceEntry { surface = SurfaceType.Wood,     footstepEventId = "step_wood" },
        new SurfaceEntry { surface = SurfaceType.Metal,    footstepEventId = "step_metal" },
        new SurfaceEntry { surface = SurfaceType.Gravel,   footstepEventId = "step_gravel" },
        new SurfaceEntry { surface = SurfaceType.Grass,    footstepEventId = "step_grass" },
        new SurfaceEntry { surface = SurfaceType.Water,    footstepEventId = "step_water" },
        new SurfaceEntry { surface = SurfaceType.Glass,    footstepEventId = "step_glass" },
        new SurfaceEntry { surface = SurfaceType.Carpet,   footstepEventId = "step_carpet" },
    };

    [Header("Cadence (Seconds between steps)")]
    public float crouchStepInterval = 0.62f;
    public float walkStepInterval = 0.42f;
    public float sprintStepInterval = 0.27f;
    public float zombieStepInterval = 0.55f;

    [Header("SoundWave Reference Radii for Volume Scaling")]
    public float crouchAudioRadius = 2.0f;
    public float walkAudioRadius = 6.0f;
    public float sprintAudioRadius = 11.0f;
    public float zombieMaxAudibleDistance = 16.0f;

    public string GetEventId(SurfaceType surface)
    {
        if (entries != null)
        {
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].surface == surface) return entries[i].footstepEventId;
        }
        return "step_concrete";
    }
}
