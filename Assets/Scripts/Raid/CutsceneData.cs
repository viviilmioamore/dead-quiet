using System;
using UnityEngine;
using UnityEngine.Timeline;

/// <summary>
/// Central ScriptableObject holding all timings, AnimationCurves, sprites,
/// subtitle texts, lighting settings, and audio slots for the Ending Cutscene.
/// </summary>
[CreateAssetMenu(fileName = "CutsceneData_Ending", menuName = "DeadQuiet/Cutscene Data")]
public class CutsceneData : ScriptableObject
{
    [Serializable]
    public class AudioSlot
    {
        public string slotName;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.7f;
        [Tooltip("Start time in seconds along the cutscene timeline")]
        public float triggerTime = 0f;
        public bool loop = false;
    }

    [Header("Timeline Asset (SignalTrack + Cues)")]
    public TimelineAsset timelineAsset;

    [Header("Shot Timings (Seconds)")]
    public float shot1Duration = 14.0f;
    public float shot2Duration = 8.0f;   // 14..22s
    public float shot3Duration = 10.0f;  // 22..32s
    public float shot4TitleHold = 4.5f;  // 32..36.5s before credits roll
    public float letterboxAnimDuration = 0.6f;
    public float letterboxRetractDuration = 0.4f;
    public float letterboxHeightFraction = 0.11f;
    public float shot1To2Crossfade = 0.55f;
    public float shot2To3Crossfade = 1.0f;
    public float shot3To4Crossfade = 1.5f;
    public float skipHoldDuration = 1.0f;

    [Header("Shot 1: Top-Down Ramming")]
    [Tooltip("Visual length of the cutscene van in world units (~3 tiles)")]
    public float vanLengthTiles = 3.2f;
    [Tooltip("Max subtle steering wobble in degrees (+/-3 deg) while accelerating")]
    [Range(0f, 5f)]
    public float vanWobbleDegrees = 2.5f;
    public float engineFlickerDuration = 1.5f;
    public float slowMoLeadSeconds = 1.5f;
    public float hitStopDuration = 0.08f;
    public float impactShakeStrength = 0.55f;
    public float impactShakeDuration = 0.55f;
    public float driveShakeMax = 0.10f;
    public float cameraOrthoSizeShot1 = 6.4f;
    public AnimationCurve vanAccelCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    public AnimationCurve slowMoCurve = new AnimationCurve(
        new Keyframe(0f, 1f),
        new Keyframe(0.15f, 0.25f),
        new Keyframe(0.70f, 0.25f),
        new Keyframe(1f, 1f));

    [Header("Shot 1: Van Lights")]
    public Color headlightColor = new Color(1.0f, 0.92f, 0.72f, 1f);
    public float headlightIntensity = 1.45f;
    public float headlightRange = 13.5f;
    public Color taillightColor = new Color(1.0f, 0.15f, 0.12f, 1f);
    public float taillightIntensity = 1.15f;
    public float taillightRange = 3.5f;

    [Header("Shot 1: Van Local Anchors (Nose = +Y, Rear = -Y)")]
    public Vector2 anchorFrontLeftHeadlight = new Vector2(-0.46f, 1.48f);
    public Vector2 anchorFrontRightHeadlight = new Vector2(0.46f, 1.48f);
    public Vector2 anchorRearLeftTail = new Vector2(-0.46f, -1.52f);
    public Vector2 anchorRearRightTail = new Vector2(0.46f, -1.52f);
    public Vector2 anchorExhaust = new Vector2(-0.24f, -1.62f);
    public Vector2 anchorFrontBumper = new Vector2(0.0f, 1.60f);
    public Vector2 anchorWheelFL = new Vector2(-0.62f, 0.92f);
    public Vector2 anchorWheelFR = new Vector2(0.62f, 0.92f);
    public Vector2 anchorWheelRL = new Vector2(-0.62f, -0.96f);
    public Vector2 anchorWheelRR = new Vector2(0.62f, -0.96f);

    [Header("Shot 2 & 3: Illustration Cover & Motion")]
    [Tooltip("Overscan above exact Cover size (1.08-1.12) so zoom/pan never exposes screen edges")]
    [Range(1.04f, 1.25f)]
    public float coverOverscan = 1.12f;
    public Color cutsceneCameraBgColor = new Color(0.055f, 0.082f, 0.125f, 1f);
    public float cockpitZoomStart = 1.0f;
    public float cockpitZoomEnd = 1.08f;
    public float cockpitSwayAmplitude = 6f;
    public float cockpitRoadTremor = 2.2f;
    public Color cockpitAmberOverlay = new Color(1.0f, 0.62f, 0.18f, 0.14f);
    public float dawnZoomStart = 1.08f;
    public float dawnZoomEnd = 1.00f;
    public float dawnPanPixels = 46f;
    public Color dawnWarmOverlay = new Color(1.0f, 0.78f, 0.42f, 0.22f);

    [Header("Shot 4: Title & Credits")]
    public Color creditsScrimColor = new Color(0.05f, 0.08f, 0.13f, 0.42f);
    public float creditsScrollSpeed = 72f;
    public float creditsFastMultiplier = 3.5f;
    public float smokeDriftSpeed = 14f;
    public Color titleGlowColor = new Color(0.95f, 0.65f, 0.20f, 0.55f);

    [Header("Subtitles (English, UITheme/ThemedText >=28px)")]
    public string subtitleShot1 = "The gate is open.";
    public string subtitleShot2 = "Don't look back.";
    public string subtitleShot3 = "Somewhere ahead, it's quiet.";
    public string skipPromptText = "Hold Space to skip";

    [Header("Cutscene Sprites")]
    public Sprite vanDefaultSprite;
    public Sprite vanDamagedSprite;
    public Sprite illusCockpitSprite;
    public Sprite illusDawnSprite;
    public Sprite illusTitleBgSprite;
    public Sprite boomBarrierLeftSprite;
    public Sprite boomBarrierRightSprite;
    public Sprite[] debrisSprites;
    public Sprite skipCircleSprite;
    public GameObject zombiePrefab;
    public GameObject light2DTemplatePrefab;

    [Header("Audio Slots (leave Clip empty for silent playback without errors)")]
    public AudioSlot engineStart = new AudioSlot { slotName = "engine_start", volume = 0.75f, triggerTime = 0.4f };
    public AudioSlot engineRevLoop = new AudioSlot { slotName = "engine_rev_loop", volume = 0.65f, triggerTime = 1.6f, loop = true };
    public AudioSlot tireSkid = new AudioSlot { slotName = "tire_skid", volume = 0.70f, triggerTime = 2.2f };
    public AudioSlot impact = new AudioSlot { slotName = "impact", volume = 0.90f, triggerTime = 9.0f };
    public AudioSlot debris = new AudioSlot { slotName = "debris", volume = 0.75f, triggerTime = 9.05f };
    public AudioSlot zombieHit = new AudioSlot { slotName = "zombie_hit", volume = 0.70f, triggerTime = 6.0f };
    public AudioSlot wind = new AudioSlot { slotName = "wind", volume = 0.45f, triggerTime = 14.0f, loop = true };
    public AudioSlot music = new AudioSlot { slotName = "music", volume = 0.60f, triggerTime = 0.0f, loop = true };
    public AudioSlot creditsMusic = new AudioSlot { slotName = "credits_music", volume = 0.65f, triggerTime = 32.0f, loop = true };
}
