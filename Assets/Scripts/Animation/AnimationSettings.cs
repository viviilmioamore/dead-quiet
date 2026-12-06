using UnityEngine;

/// <summary>
/// Tunable animation import settings, clip frame rates, speed sync thresholds, and visual scales.
/// Create via: Right click > Create > DeadQuiet > Animation Settings
/// </summary>
[CreateAssetMenu(menuName = "DeadQuiet/Animation Settings", fileName = "AnimationSettings")]
public class AnimationSettings : ScriptableObject
{
    [Header("Sprite Import (shared with environment)")]
    [Tooltip("Pixels Per Unit matching environment tiles (288 in Dead Quiet)")]
    public float pixelsPerUnit = 288f;
    [Tooltip("Max texture size per frame (512 => 512x288 for 16:9 frames)")]
    public int maxTextureSize = 512;
    [Tooltip("Unified normalized pivot for Player frames so body never jumps between clips")]
    public Vector2 playerPivot = new Vector2(0.521f, 0.465f);
    [Tooltip("Unified normalized pivot for Zombie frames so body never jumps between clips")]
    public Vector2 zombiePivot = new Vector2(0.503f, 0.460f);

    [Header("Visual Scale (~1 tile body height)")]
    public float playerVisualScale = 2.25f;
    public float zombieVisualScale = 2.15f;

    [Header("Clip Frame Rates (FPS)")]
    public float playerIdleFps = 24f;
    public float playerWalkFps = 30f;
    public float zombieIdleFps = 24f;
    public float zombieWalkFps = 30f;
    public float zombieAttackFps = 48f;

    [Header("Movement & Speed Sync")]
    [Tooltip("Minimum world speed (m/s) to switch from Idle to Walk")]
    public float moveSpeedThreshold = 0.12f;
    [Tooltip("Player movement speed (m/s) that corresponds to 1.0x walk animation speed")]
    public float playerWalkReferenceSpeed = 4.0f;
    [Tooltip("Zombie movement speed (m/s) that corresponds to 1.0x walk animation speed")]
    public float zombieWalkReferenceSpeed = 2.0f;
    [Tooltip("Minimum playback speed multiplier while walking so characters never appear frozen")]
    public float minWalkAnimSpeed = 0.5f;
    [Tooltip("Maximum playback speed multiplier while sprinting/chasing")]
    public float maxWalkAnimSpeed = 2.2f;
    [Tooltip("Walk animation speed multiplier while crouching")]
    public float crouchAnimSpeedMultiplier = 0.75f;
    [Tooltip("Walk animation speed multiplier while sprinting")]
    public float sprintAnimSpeedMultiplier = 1.35f;
}
