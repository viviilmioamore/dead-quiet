using UnityEngine;

// Scripted one-shot environmental sound event (e.g. distant crash or door slam) that emits a real SoundWave.
[CreateAssetMenu(fileName = "ScriptedSoundEventData", menuName = "DeadQuiet/Atmosphere/Scripted Sound Event Data")]
public class ScriptedSoundEventData : ScriptableObject
{
    public string eventId;
    public string description;
    [Tooltip("Radius of the SoundWave emitted at the remote origin (alerts nearby zombies to Suspicious)")]
    public float soundRadius = 13f;
    [Tooltip("Distance from trigger point at which the player activates this event")]
    public float triggerRadius = 2.6f;
    [Tooltip("Delay in seconds after entering trigger before the sound fires")]
    public float delaySeconds = 0.6f;
    [Tooltip("Optional AudioClip; procedural metallic thud used if null")]
    public AudioClip audioClip;
    [Range(0f, 1f)] public float audioVolume = 0.55f;
    [Tooltip("Optional VFXManager effect ID played at sound origin (e.g. trap_debris_dust)")]
    public string vfxId = "trap_debris_dust";
    [Tooltip("Optional short atmospheric notification shown to the player")]
    public string subtitleHint;
}
