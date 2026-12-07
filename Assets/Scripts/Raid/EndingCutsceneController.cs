using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Full 45-second finale cutscene and scrolling credits controller.
/// Entry point: EndingCutsceneController.PlayEnding() (invoked by BlockpostController.OnBlockpostCompleted
/// or via F11 in Editor / Development Builds from any scene).
/// Uses Unity PlayableDirector (UnscaledGameTime) for Timeline cue tracking + unscaled coroutines
/// driven by CutsceneData AnimationCurves for camera, van acceleration, hit-stop, slow-mo, debris,
/// cover-mode illustrations (16:9 / 16:10 / 21:9), skip-hold circle, and scrolling credits.
/// </summary>
public class EndingCutsceneController : MonoBehaviour
{
    public static EndingCutsceneController ActiveInstance { get; private set; }
    public static bool IsPlaying { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic()
    {
        ActiveInstance = null;
        IsPlaying = false;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void SpawnDevHotkeyListener()
    {
        if (FindFirstObjectByType<CutsceneDevHotkeyListener>() != null) return;
        var go = new GameObject("CutsceneDevHotkeyListener");
        DontDestroyOnLoad(go);
        go.AddComponent<CutsceneDevHotkeyListener>();
    }
#endif

    [Header("Configuration (ScriptableObjects)")]
    public CutsceneData cutsceneData;
    public CreditsData creditsData;

    PlayableDirector director;
    Canvas cutsceneCanvas;
    RectTransform topLetterbox;
    RectTransform bottomLetterbox;
    Image fadeOverlay;
    Image flashOverlay;
    Image warmOverlay;

    // Cover-mode illustration layers
    CanvasGroup cockpitGroup;
    RectTransform cockpitImgRect;
    CanvasGroup dawnGroup;
    RectTransform dawnImgRect;
    CanvasGroup titleBgGroup;
    RectTransform titleBgImgRect;
    RectTransform smokeLayerRect;

    // Subtitles & Skip indicator
    CanvasGroup subtitleGroup;
    TextMeshProUGUI subtitleText;
    GameObject skipRoot;
    Image skipFillCircle;

    // Shot 4 Title & Credits
    CanvasGroup titleHeaderGroup;
    CanvasGroup creditsScrimGroup;
    RectTransform creditsScrollContainer;
    GameObject speedHintObj;
    GameObject buttonsRowObj;

    // Audio sources (fade out cleanly on skip)
    readonly List<AudioSource> activeAudioSources = new List<AudioSource>();
    AudioSource musicSource;
    AudioSource creditsMusicSource;

    // Shot 1 spawned world actors (cleaned up when transitioning to Shot 2 or on skip)
    readonly List<GameObject> shot1Spawned = new List<GameObject>();
    CameraFollow disabledCamFollow;
    float savedCamOrtho = 6f;
    Color savedCamBgColor = Color.black;
    bool hasSavedCamBg;

    bool skipRequested;
    bool inCredits;
    bool allowSkipInput;
    float skipHoldTimer;
    Coroutine masterRoutine;

    void OnEnable()
    {
        BlockpostController.OnBlockpostCompleted += PlayEnding;
    }

    void OnDisable()
    {
        BlockpostController.OnBlockpostCompleted -= PlayEnding;
    }

    void OnDestroy()
    {
        CleanupTimeScaleAndActors();
        if (ActiveInstance == this)
        {
            ActiveInstance = null;
            IsPlaying = false;
        }
    }

    public static void PlayGlobal()
    {
        if (IsPlaying) return;
        var existing = FindFirstObjectByType<EndingCutsceneController>();
        if (existing == null)
        {
            var go = new GameObject("EndingCutsceneController");
            existing = go.AddComponent<EndingCutsceneController>();
        }
        existing.PlayEnding();
    }

    public void PlayEnding()
    {
        if (IsPlaying) return;
        IsPlaying = true;
        ActiveInstance = this;

        if (cutsceneData == null)
            cutsceneData = Resources.Load<CutsceneData>("Cutscene/CutsceneData_Ending");
        if (creditsData == null)
            creditsData = Resources.Load<CreditsData>("Cutscene/CreditsData_DeadQuiet");

        PlayerController.InputLocked = true;
        Time.timeScale = 1f;

        // Start Unity Timeline PlayableDirector in UnscaledGameTime if assigned
        if (cutsceneData != null && cutsceneData.timelineAsset != null)
        {
            director = GetComponent<PlayableDirector>();
            if (director == null) director = gameObject.AddComponent<PlayableDirector>();
            director.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime;
            director.playableAsset = cutsceneData.timelineAsset;
            director.Play();
        }

        BuildCutsceneUI();
        if (masterRoutine != null) StopCoroutine(masterRoutine);
        masterRoutine = StartCoroutine(RunFullCutsceneRoutine());
    }

    void Update()
    {
        if (!IsPlaying) return;

        // Skip logic: hold Space or Esc for 1s -> jump straight to Shot 4 Credits
        if (allowSkipInput && !inCredits && !skipRequested)
        {
            float holdDur = cutsceneData != null ? Mathf.Max(0.3f, cutsceneData.skipHoldDuration) : 1.0f;
            if (KeyInput.CutsceneSkipHeld())
            {
                skipHoldTimer += Time.unscaledDeltaTime;
                if (skipFillCircle != null)
                    skipFillCircle.fillAmount = Mathf.Clamp01(skipHoldTimer / holdDur);

                if (skipHoldTimer >= holdDur)
                {
                    skipRequested = true;
                    skipHoldTimer = 0f;
                    if (skipRoot != null) skipRoot.SetActive(false);
                }
            }
            else
            {
                skipHoldTimer = Mathf.Max(0f, skipHoldTimer - Time.unscaledDeltaTime * 3f);
                if (skipFillCircle != null)
                    skipFillCircle.fillAmount = Mathf.Clamp01(skipHoldTimer / holdDur);
            }
        }
    }

    // ---------------- Master Sequence ----------------

    IEnumerator RunFullCutsceneRoutine()
    {
        CutsceneData d = cutsceneData;
        skipRequested = false;
        inCredits = false;
        allowSkipInput = true;

        // Hide gameplay HUD canvases & freeze world actors
        HideGameplayHUD();
        FreezeWorldActors();

        // Start music slot if assigned + AudioManager ending theme
        if (d != null)
        {
            musicSource = PlayAudioSlot(d.music, true);
        }
        if (AudioManager.Instance != null && AudioManager.Instance.Music != null)
            AudioManager.Instance.Music.PlayEndingMusic(false);

        // Animate letterbox in (0.6s)
        float lbDur = d != null ? d.letterboxAnimDuration : 0.6f;
        StartCoroutine(AnimateLetterbox(true, lbDur));

        // SHOT 1 (0 - 14s): Top-down van ramming in Highway66Blockpost
        if (!skipRequested)
            yield return StartCoroutine(RunShot1Routine());

        // Ensure Time.timeScale = 1 immediately after Shot 1 / skip
        Time.timeScale = 1f;

        // Hide skip prompt after Shot 1 per design spec
        if (skipRoot != null) skipRoot.SetActive(false);

        // Retract letterbox bars smoothly (0.4s) — letterbox is ONLY in Shot 1, never over illustrations!
        float retractDur = d != null ? d.letterboxRetractDuration : 0.4f;
        StartCoroutine(AnimateLetterbox(false, retractDur));

        // SHOT 2 (14 - 22s): Cockpit illustration (direct crossfade over Shot 1, then clean up Shot 1 actors)
        if (!skipRequested)
            yield return StartCoroutine(RunShot2CockpitRoutine());
        else
            CleanupShot1Actors();

        // SHOT 3 (22 - 32s): Dawn illustration
        if (!skipRequested)
            yield return StartCoroutine(RunShot3DawnRoutine());

        // If skipped, fade out active SFX/music cleanly & clear Shot 1/2/3 visuals
        if (skipRequested)
        {
            Time.timeScale = 1f;
            CleanupShot1Actors();
            FadeAllShotAudioImmediate();
            if (cockpitGroup != null) cockpitGroup.alpha = 0f;
            if (dawnGroup != null) dawnGroup.alpha = 0f;
            if (warmOverlay != null) warmOverlay.color = new Color(1f, 0.78f, 0.42f, 0f);
            if (subtitleGroup != null) subtitleGroup.alpha = 0f;
        }

        // SHOT 4 (32 - 45s+): Title BG, "DEAD QUIET", "Thanks for playing", scrolling credits, buttons
        yield return StartCoroutine(RunShot4TitleAndCreditsRoutine(skipRequested));
    }

    // ---------------- SHOT 1: Top-Down Ramming (0-14s) ----------------

    IEnumerator RunShot1Routine()
    {
        CutsceneData d = cutsceneData;
        float totalDur = d != null ? d.shot1Duration : 14.0f;
        float flickerDur = d != null ? d.engineFlickerDuration : 1.5f;
        float slowMoLead = d != null ? d.slowMoLeadSeconds : 1.5f;
        float hitStopDur = d != null ? d.hitStopDuration : 0.08f;
        float maxWobble = d != null ? d.vanWobbleDegrees : 2.5f;

        // Setup camera (disable CameraFollow & CameraBounds during Shot 1; dark navy bg from UITheme, never black)
        Camera cam = Camera.main;
        if (cam != null)
        {
            savedCamOrtho = cam.orthographicSize;
            savedCamBgColor = cam.backgroundColor;
            hasSavedCamBg = true;
            cam.backgroundColor = d != null ? d.cutsceneCameraBgColor : new Color(0.055f, 0.082f, 0.125f, 1f);
            disabledCamFollow = cam.GetComponent<CameraFollow>();
            if (disabledCamFollow != null) disabledCamFollow.enabled = false;
        }

        // Hide original parked PlayerVan & Player visual so VanCutsceneVisual takes over cleanly
        var origVan = GameObject.Find("PlayerVan");
        Vector3 startPos = origVan != null ? origVan.transform.position : new Vector3(7f, 15.5f, 0f);
        if (origVan != null) origVan.SetActive(false);
        var playerObj = GameObject.Find("Player");
        if (playerObj != null) playerObj.SetActive(false);

        // Find boom gate impact point directly ahead along +X (eastbound)
        var boomPivot = GameObject.Find("BoomGate_Pivot");
        Vector3 impactPos = boomPivot != null
            ? new Vector3(boomPivot.transform.position.x, startPos.y, 0f)
            : new Vector3(startPos.x + 31f, startPos.y, 0f);
        Vector3 endPos = impactPos + new Vector3(28f, 0f, 0f);
        Vector2 travelDir = ((Vector2)(endPos - startPos)).normalized; // (+1, 0) -> east -> angle = -90 deg

        // Spawn VanCutsceneVisual (nose-UP sprite rotated via Atan2(dir.y, dir.x)*Rad2Deg - 90 = -90 deg, positive scale!)
        var vanGo = new GameObject("CutsceneVan");
        vanGo.transform.position = startPos;
        shot1Spawned.Add(vanGo);
        var vanVisual = vanGo.AddComponent<VanCutsceneVisual>();
        vanVisual.Initialize(d);
        vanVisual.SetTravelDirection(travelDir, 0f);

        // Spawn roadside zombies that rush toward the van along the lane (using real Zombie.prefab in Alert!)
        var rushZombies = SpawnRoadsideRushZombies(startPos, impactPos, d);

        // Phase 1A: Engine start & headlight flicker (0 .. 1.5s)
        if (d != null) PlayAudioSlot(d.engineStart, false);
        AudioManager.Instance.Play("engine_start");
        float t = 0f;
        Vector3 camStart = cam != null ? cam.transform.position : new Vector3(startPos.x, startPos.y, -10f);
        float targetOrtho = d != null ? d.cameraOrthoSizeShot1 : 6.4f;
        float nextIdleExhaust = 0.35f;

        while (t < flickerDur && !skipRequested)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / flickerDur);
            bool blink = (Mathf.Sin(t * 28f) > -0.15f) || k > 0.75f;
            vanVisual.SetHeadlightsEnabled(blink, blink);

            // Engine ignition puff from Exhaust anchor only (directed opposite to travel)
            if (t >= nextIdleExhaust && VFXManager.Instance != null && vanVisual.exhaust != null)
            {
                nextIdleExhaust = t + 0.42f;
                VFXManager.Instance.Play("cutscene_dust_cloud", vanVisual.exhaust.position, vanVisual.GetBackwardRotation());
            }

            if (cam != null)
            {
                Vector3 desired = new Vector3(startPos.x + 2.5f, startPos.y, camStart.z);
                cam.transform.position = Vector3.Lerp(camStart, desired, Mathf.SmoothStep(0f, 1f, k));
                cam.orthographicSize = Mathf.Lerp(savedCamOrtho, targetOrtho, k);
            }
            yield return null;
        }
        if (skipRequested) yield break;

        vanVisual.SetHeadlightsEnabled(true, true);
        if (d != null)
        {
            PlayAudioSlot(d.engineRevLoop, true);
            PlayAudioSlot(d.tireSkid, false);
        }
        AudioManager.Instance.Play("engine_rev");
        AudioManager.Instance.Play("tire_skid");

        // Phase 1B: Acceleration -> Zombie hits -> Slow-mo -> Barrier Impact -> Drive through
        float driveTotal = Mathf.Max(4f, totalDur - flickerDur);
        float impactNorm = 0.62f;
        float impactTime = driveTotal * impactNorm;
        float slowMoStart = Mathf.Max(0.5f, impactTime - slowMoLead);
        float slowMoEnd = impactTime + 1.1f;

        bool impactDone = false;
        bool subtitleShown = false;
        float nextWheelDustTime = 0f;
        float nextExhaustTime = 0f;
        float shakeDecay = 0f;
        float impactWobble = 0f;
        float elapsed = 0f;
        Vector3 prevVanPos = startPos;

        var flyingDebris = new List<DebrisPiece>();

        while (elapsed < driveTotal && !skipRequested)
        {
            float udt = Time.unscaledDeltaTime;
            elapsed += udt;

            // Slow-mo timeScale curve (independent of Time.timeScale because loop uses unscaledDeltaTime!)
            if (elapsed >= slowMoStart && elapsed <= slowMoEnd)
            {
                float smK = Mathf.Clamp01((elapsed - slowMoStart) / (slowMoEnd - slowMoStart));
                float ts = d != null && d.slowMoCurve != null ? Mathf.Clamp(d.slowMoCurve.Evaluate(smK), 0.15f, 1f) : 0.25f;
                Time.timeScale = ts;
            }
            else if (Time.timeScale < 0.99f)
            {
                Time.timeScale = 1f;
            }

            // Van position along acceleration curve
            float norm = Mathf.Clamp01(elapsed / driveTotal);
            float accel = d != null && d.vanAccelCurve != null ? d.vanAccelCurve.Evaluate(norm) : norm;
            float vanX = norm <= impactNorm
                ? Mathf.Lerp(startPos.x, impactPos.x, accel / Mathf.Max(0.01f, d != null ? d.vanAccelCurve.Evaluate(impactNorm) : impactNorm))
                : Mathf.Lerp(impactPos.x, endPos.x, (norm - impactNorm) / Mathf.Max(0.01f, 1f - impactNorm));
            Vector3 nextPos = new Vector3(vanX, startPos.y, 0f);
            Vector2 velocityDir = (nextPos - prevVanPos).sqrMagnitude > 0.00001f
                ? ((Vector2)(nextPos - prevVanPos)).normalized
                : travelDir;
            prevVanPos = nextPos;
            vanGo.transform.position = nextPos;

            // Keep nose pointed along travel direction with subtle steering wobble (+/- maxWobble deg)
            impactWobble = Mathf.Lerp(impactWobble, 0f, udt * 4.5f);
            float roadWobble = Mathf.Sin(elapsed * 5.2f) * (maxWobble * 0.45f * norm) + impactWobble;
            vanVisual.SetTravelDirection(velocityDir, Mathf.Clamp(roadWobble, -maxWobble, maxWobble));

            // Rear wheels (WheelRL & WheelRR) emit dust & dirt ONLY (rotated backward opposite to motion)
            if (Time.unscaledTime >= nextWheelDustTime && VFXManager.Instance != null)
            {
                nextWheelDustTime = Time.unscaledTime + 0.15f;
                Quaternion backRot = vanVisual.GetBackwardRotation();
                if (vanVisual.wheelRL != null)
                    VFXManager.Instance.Play("cutscene_dust_cloud", vanVisual.wheelRL.position, backRot);
                if (vanVisual.wheelRR != null)
                    VFXManager.Instance.Play("cutscene_dust_cloud", vanVisual.wheelRR.position, backRot);
            }

            // Exhaust anchor ONLY emits exhaust smoke & faint sparks backward (never from doors!)
            if (Time.unscaledTime >= nextExhaustTime && VFXManager.Instance != null && vanVisual.exhaust != null)
            {
                nextExhaustTime = Time.unscaledTime + 0.24f;
                Quaternion backRot = vanVisual.GetBackwardRotation();
                VFXManager.Instance.Play("cutscene_dust_cloud", vanVisual.exhaust.position, backRot);
                if (norm > 0.30f && norm < 0.85f)
                    VFXManager.Instance.Play("cutscene_sparks", vanVisual.exhaust.position, backRot);
            }

            // Check roadside zombie collisions -> blood VFX + flying body
            for (int i = rushZombies.Count - 1; i >= 0; i--)
            {
                var z = rushZombies[i];
                if (z == null) { rushZombies.RemoveAt(i); continue; }
                float dist = Vector2.Distance(vanGo.transform.position, z.transform.position);
                if (dist < 1.95f)
                {
                    if (VFXManager.Instance != null)
                        VFXManager.Instance.Play("cutscene_blood_splatter", z.transform.position, vanVisual.GetBackwardRotation());
                    if (d != null) PlayAudioSlot(d.zombieHit, false);

                    var zc = z.GetComponent<ZombieController>();
                    if (zc != null) zc.enabled = false;
                    var zm = z.GetComponent<ZombieMover>();
                    if (zm != null) zm.enabled = false;
                    float side = z.transform.position.y >= startPos.y ? 1f : -1f;
                    flyingDebris.Add(new DebrisPiece
                    {
                        tr = z.transform,
                        vel = new Vector2(10f, side * 6.5f),
                        angVel = side * 420f
                    });
                    rushZombies.RemoveAt(i);
                }
            }

            // BARRIER IMPACT! Sparks & debris strictly from FrontBumper + barrier impact point!
            if (!impactDone && elapsed >= impactTime)
            {
                impactDone = true;
                if (boomPivot != null) boomPivot.SetActive(false);

                if (d != null)
                {
                    PlayAudioSlot(d.impact, false);
                    PlayAudioSlot(d.debris, false);
                }
                AudioManager.Instance.Play("impact_big");
                AudioManager.Instance.Play("debris_fall");

                // Swap to van_damaged (same nose-UP orientation, positive scale)
                vanVisual.SwapToDamagedSprite(d != null ? d.vanDamagedSprite : null);
                impactWobble = maxWobble;

                Vector3 hitPoint = vanVisual.frontBumper != null ? vanVisual.frontBumper.position : impactPos;

                // White impact flash + VFXManager dust/sparks/debris at FrontBumper
                StartCoroutine(PlayWhiteFlash(0.22f));
                if (VFXManager.Instance != null)
                {
                    VFXManager.Instance.Play("cutscene_barrier_debris", hitPoint, Quaternion.identity);
                    VFXManager.Instance.Play("cutscene_dust_cloud", hitPoint, Quaternion.identity);
                    VFXManager.Instance.Play("cutscene_sparks", hitPoint, Quaternion.identity);
                }

                SpawnImpactDebris(hitPoint, d, flyingDebris);
                shakeDecay = d != null ? d.impactShakeStrength : 0.55f;

                // 80ms unscaled Hit-Stop
                yield return new WaitForSecondsRealtime(hitStopDur);
            }

            // Flicker damaged right headlight after impact
            if (impactDone)
            {
                vanVisual.SetHeadlightsEnabled(true, Mathf.Sin(elapsed * 34f) > 0.2f);
            }

            // Show Shot 1 subtitle shortly after smashing barrier
            if (impactDone && !subtitleShown && elapsed >= impactTime + 0.5f)
            {
                subtitleShown = true;
                ShowSubtitle(d != null ? d.subtitleShot1 : "The gate is open.", 3.6f);
            }

            // Update flying debris pieces
            for (int i = 0; i < flyingDebris.Count; i++)
            {
                var p = flyingDebris[i];
                if (p.tr == null) continue;
                p.tr.position += (Vector3)(p.vel * udt);
                p.vel *= Mathf.Pow(0.28f, udt);
                p.tr.Rotate(0f, 0f, p.angVel * udt);
                flyingDebris[i] = p;
            }

            // Camera follows alongside the van with building road shake + impact shake
            if (cam != null)
            {
                float driveShake = (d != null ? d.driveShakeMax : 0.10f) * Mathf.Clamp01(norm * 1.4f);
                shakeDecay = Mathf.Max(0f, shakeDecay - udt * 1.1f);
                Vector2 shakeOff = Random.insideUnitCircle * (driveShake + shakeDecay);
                cam.transform.position = new Vector3(vanGo.transform.position.x + 3.2f + shakeOff.x, startPos.y + 0.6f + shakeOff.y, -10f);
            }

            yield return null;
        }

        Time.timeScale = 1f;
    }

    struct DebrisPiece
    {
        public Transform tr;
        public Vector2 vel;
        public float angVel;
    }

    List<GameObject> SpawnRoadsideRushZombies(Vector3 startPos, Vector3 impactPos, CutsceneData d)
    {
        var list = new List<GameObject>();
        GameObject zPref = d != null ? d.zombiePrefab : null;
        if (zPref == null) return list;

        float[] xFracs = { 0.30f, 0.45f, 0.55f, 0.76f };
        float[] yOffs = { 2.6f, -2.5f, 2.2f, -2.2f };

        for (int i = 0; i < xFracs.Length; i++)
        {
            Vector3 p = new Vector3(Mathf.Lerp(startPos.x, impactPos.x, xFracs[i]), startPos.y + yOffs[i], 0f);
            var z = Instantiate(zPref, p, Quaternion.identity);
            z.name = $"CutsceneZombie_{i}";
            shot1Spawned.Add(z);
            var zc = z.GetComponent<ZombieController>();
            if (zc != null)
                zc.OnHearSound(new Vector2(p.x + 1.5f, startPos.y), 60f);
            list.Add(z);
        }
        return list;
    }

    void SpawnImpactDebris(Vector3 origin, CutsceneData d, List<DebrisPiece> list)
    {
        if (d == null) return;
        // Left & right halves of the boom barrier
        AddDebrisSprite(d.boomBarrierLeftSprite, origin + new Vector3(0f, 0.8f, 0f), new Vector2(8.5f, 5.2f), 260f, 1.0f, list);
        AddDebrisSprite(d.boomBarrierRightSprite, origin + new Vector3(0f, -0.8f, 0f), new Vector2(9.0f, -4.8f), -290f, 1.0f, list);

        // Concrete chunks, planks, bent metal
        if (d.debrisSprites != null && d.debrisSprites.Length > 0)
        {
            for (int i = 0; i < 10; i++)
            {
                Sprite sp = d.debrisSprites[i % d.debrisSprites.Length];
                if (sp == null) continue;
                float ang = Random.Range(-55f, 55f) * Mathf.Deg2Rad;
                float spd = Random.Range(6.5f, 15.5f);
                Vector2 vel = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd);
                AddDebrisSprite(sp, origin + (Vector3)(Random.insideUnitCircle * 0.6f), vel, Random.Range(-420f, 420f), Random.Range(0.75f, 1.15f), list);
            }
        }
    }

    void AddDebrisSprite(Sprite sp, Vector3 pos, Vector2 vel, float angVel, float scale, List<DebrisPiece> list)
    {
        if (sp == null) return;
        var go = new GameObject("CutsceneDebris_" + sp.name);
        go.transform.position = pos;
        go.transform.localScale = new Vector3(scale, scale, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingLayerName = "Effects";
        sr.sortingOrder = 15;
        shot1Spawned.Add(go);
        list.Add(new DebrisPiece { tr = go.transform, vel = vel, angVel = angVel });
    }

    // ---------------- SHOT 2: Cockpit Illustration (14-22s) ----------------

    IEnumerator RunShot2CockpitRoutine()
    {
        CutsceneData d = cutsceneData;
        float xfade = d != null ? d.shot1To2Crossfade : 0.55f;
        float dur = d != null ? d.shot2Duration : 8.0f;

        if (d != null) PlayAudioSlot(d.wind, true);

        // Pure crossfade directly into Cockpit illustration (NO fade to black!)
        float zStart = d != null ? d.cockpitZoomStart : 1.0f;
        float zEnd = d != null ? d.cockpitZoomEnd : 1.08f;
        float sway = d != null ? d.cockpitSwayAmplitude : 6f;
        float tremor = d != null ? d.cockpitRoadTremor : 2.2f;
        Color amber = d != null ? d.cockpitAmberOverlay : new Color(1f, 0.62f, 0.18f, 0.14f);

        bool cleanedShot1 = false;
        bool subShown = false;

        float t = 0f;
        while (t < dur && !skipRequested)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            float fk = Mathf.Clamp01(t / Mathf.Max(0.1f, xfade));
            if (cockpitGroup != null) cockpitGroup.alpha = fk;

            if (!cleanedShot1 && fk >= 1f)
            {
                cleanedShot1 = true;
                CleanupShot1Actors();
            }
            if (!subShown && fk >= 0.6f)
            {
                subShown = true;
                ShowSubtitle(d != null ? d.subtitleShot2 : "Don't look back.", 4.2f);
            }

            if (cockpitImgRect != null)
            {
                float s = Mathf.Lerp(zStart, zEnd, k);
                cockpitImgRect.localScale = new Vector3(s, s, 1f);
                float sx = Mathf.Sin(t * 1.4f) * sway + Random.Range(-tremor, tremor);
                float sy = Mathf.Cos(t * 2.1f) * (sway * 0.5f) + Random.Range(-tremor, tremor);
                cockpitImgRect.anchoredPosition = new Vector2(sx, sy);
            }
            if (warmOverlay != null)
            {
                float pulse = 0.65f + 0.35f * Mathf.Sin(t * 9.5f);
                warmOverlay.color = new Color(amber.r, amber.g, amber.b, amber.a * pulse * fk);
            }
            yield return null;
        }
        if (!cleanedShot1) CleanupShot1Actors();
    }

    // ---------------- SHOT 3: Dawn Illustration (22-32s) ----------------

    IEnumerator RunShot3DawnRoutine()
    {
        CutsceneData d = cutsceneData;
        float xfade = d != null ? d.shot2To3Crossfade : 1.0f;
        float dur = d != null ? d.shot3Duration : 10.0f;
        float zStart = d != null ? d.dawnZoomStart : 1.10f;
        float zEnd = d != null ? d.dawnZoomEnd : 1.02f;
        float panPx = d != null ? d.dawnPanPixels : 54f;
        Color dawnCol = d != null ? d.dawnWarmOverlay : new Color(1f, 0.78f, 0.42f, 0.22f);

        ShowSubtitle(d != null ? d.subtitleShot3 : "Somewhere ahead, it's quiet.", 5.0f);

        float t = 0f;
        while (t < dur && !skipRequested)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            float fk = Mathf.Clamp01(t / Mathf.Max(0.1f, xfade));
            if (dawnGroup != null) dawnGroup.alpha = fk;
            if (cockpitGroup != null) cockpitGroup.alpha = 1f - fk;

            if (dawnImgRect != null)
            {
                float s = Mathf.Lerp(zStart, zEnd, k);
                dawnImgRect.localScale = new Vector3(s, s, 1f);
                dawnImgRect.anchoredPosition = new Vector2(Mathf.Lerp(-panPx, panPx, k), 0f);
            }
            if (warmOverlay != null)
            {
                warmOverlay.color = new Color(dawnCol.r, dawnCol.g, dawnCol.b, Mathf.Lerp(0.04f, dawnCol.a, k));
            }
            yield return null;
        }
        if (cockpitGroup != null) cockpitGroup.alpha = 0f;
    }

    // ---------------- SHOT 4: Title & Scrolling Credits (32-45s+) ----------------

    IEnumerator RunShot4TitleAndCreditsRoutine(bool wasSkipped)
    {
        CutsceneData d = cutsceneData;
        inCredits = true;
        allowSkipInput = false;

        // Crossfade to credits music if assigned
        if (d != null)
            creditsMusicSource = PlayAudioSlot(d.creditsMusic, true);
        if (AudioManager.Instance != null && AudioManager.Instance.Music != null)
            AudioManager.Instance.Music.PlayEndingMusic(true);

        // Ensure letterbox bars are completely gone (zero bars over illustrations/credits)
        if (topLetterbox != null) topLetterbox.sizeDelta = Vector2.zero;
        if (bottomLetterbox != null) bottomLetterbox.sizeDelta = Vector2.zero;

        float xfade = wasSkipped ? 0.45f : (d != null ? d.shot3To4Crossfade : 1.5f);
        float t = 0f;
        float startDawnAlpha = dawnGroup != null ? dawnGroup.alpha : 0f;
        while (t < xfade)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.1f, xfade));
            if (titleBgGroup != null) titleBgGroup.alpha = k;
            if (dawnGroup != null) dawnGroup.alpha = Mathf.Lerp(startDawnAlpha, 0f, k);
            if (warmOverlay != null) warmOverlay.color = new Color(1f, 0.78f, 0.42f, Mathf.Lerp(0.18f, 0f, k));
            if (musicSource != null) musicSource.volume = Mathf.Lerp(musicSource.volume, 0f, k);
            yield return null;
        }
        if (dawnGroup != null) dawnGroup.alpha = 0f;

        // Fade in "DEAD QUIET", "Thanks for playing", and translucent dark-blue credits scrim over illus_03_title_bg
        float titleFade = 1.2f;
        t = 0f;
        while (t < titleFade)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / titleFade);
            if (titleHeaderGroup != null) titleHeaderGroup.alpha = k;
            if (creditsScrimGroup != null) creditsScrimGroup.alpha = k;
            UpdateSmokeDrift();
            yield return null;
        }

        // Main Menu & Quit buttons are available immediately in credits
        if (buttonsRowObj != null) buttonsRowObj.SetActive(true);
        if (speedHintObj != null) speedHintObj.SetActive(true);

        // Scroll credits smoothly upward; holding any key accelerates scroll without skipping
        float baseSpeed = d != null ? d.creditsScrollSpeed : 72f;
        float fastMult = d != null ? d.creditsFastMultiplier : 3.5f;
        float startY = -560f;
        float endY = 640f;

        if (creditsScrollContainer != null)
        {
            creditsScrollContainer.gameObject.SetActive(true);
            float y = startY;
            creditsScrollContainer.anchoredPosition = new Vector2(0f, y);

            while (y < endY)
            {
                float mult = KeyInput.AnyKeyHeld() ? fastMult : 1f;
                y += baseSpeed * mult * Time.unscaledDeltaTime;
                creditsScrollContainer.anchoredPosition = new Vector2(0f, y);
                UpdateSmokeDrift();
                yield return null;
            }
        }

        if (speedHintObj != null) speedHintObj.SetActive(false);

        // Keep gentle smoke drift alive while player decides Main Menu or Quit
        while (IsPlaying)
        {
            UpdateSmokeDrift();
            yield return null;
        }
    }

    void UpdateSmokeDrift()
    {
        if (smokeLayerRect == null) return;
        float spd = cutsceneData != null ? cutsceneData.smokeDriftSpeed : 14f;
        float offset = Mathf.PingPong(Time.unscaledTime * spd, 42f) - 21f;
        smokeLayerRect.anchoredPosition = new Vector2(offset, offset * 0.35f);
    }

    // ---------------- UI Construction (UITheme + ThemedText, Cover Mode, Zero Placeholders) ----------------

    void BuildCutsceneUI()
    {
        if (cutsceneCanvas != null) Destroy(cutsceneCanvas.gameObject);

        UITheme t = UITheme.Current;
        CutsceneData d = cutsceneData;
        CreditsData c = creditsData;
        Sprite uiSpr = t != null && t.buttonPlateSprite != null ? t.buttonPlateSprite : (t != null ? t.woodPlateSprite : null);
        Color amber = t != null ? t.highlightAmber : new Color(0.95f, 0.72f, 0.25f, 1f);
        Color light = t != null ? t.textLight : Color.white;
        Color sage = t != null ? t.secondarySage : new Color(0.65f, 0.78f, 0.70f, 1f);

        cutsceneCanvas = UIKit.CreateAdaptiveCanvas("EndingCutsceneCanvas", 230);
        cutsceneCanvas.transform.SetParent(transform, false);

        // Cover-mode illustrations (AspectRatioFitter.EnvelopeParent inside RectMask2D = zero distortion in 16:9, 16:10, 21:9!)
        cockpitGroup = CreateCoverIllustration("Shot2_Cockpit", cutsceneCanvas.transform, d != null ? d.illusCockpitSprite : uiSpr, out cockpitImgRect);
        dawnGroup = CreateCoverIllustration("Shot3_Dawn", cutsceneCanvas.transform, d != null ? d.illusDawnSprite : uiSpr, out dawnImgRect);
        titleBgGroup = CreateCoverIllustration("Shot4_TitleBg", cutsceneCanvas.transform, d != null ? d.illusTitleBgSprite : uiSpr, out titleBgImgRect);

        // Subtle animated smoke layer over Shot 4 background (uses CoverFit with extra overscan!)
        if (titleBgGroup != null && d != null && d.illusTitleBgSprite != null)
        {
            var smokeRt = UIKit.NewRect("SmokeDriftLayer", titleBgGroup.transform);
            var smokeImg = smokeRt.gameObject.AddComponent<Image>();
            smokeImg.sprite = d.illusTitleBgSprite;
            smokeImg.color = new Color(1f, 1f, 1f, 0.14f);
            smokeImg.raycastTarget = false;
            var smokeCover = smokeRt.gameObject.AddComponent<CoverFit>();
            smokeCover.overscan = (d.coverOverscan > 1f ? d.coverOverscan : 1.12f) + 0.08f;
            smokeCover.ApplyCover();
            smokeLayerRect = smokeRt;
        }

        // Translucent dark-blue scrim over illus_03_title_bg for readable credits (never black!)
        var scrimRt = UIKit.NewRect("CreditsScrim", cutsceneCanvas.transform);
        UIKit.Stretch(scrimRt);
        Color scrimCol = d != null ? d.creditsScrimColor : new Color(0.05f, 0.08f, 0.13f, 0.42f);
        UIKit.AddPanel(scrimRt, scrimCol, uiSpr).raycastTarget = false;
        creditsScrimGroup = scrimRt.gameObject.AddComponent<CanvasGroup>();
        creditsScrimGroup.alpha = 0f;
        creditsScrimGroup.blocksRaycasts = false;

        // Warm / amber lighting overlay
        var warmRt = UIKit.NewRect("WarmOverlay", cutsceneCanvas.transform);
        UIKit.Stretch(warmRt);
        warmOverlay = UIKit.AddPanel(warmRt, new Color(1f, 0.7f, 0.3f, 0f), uiSpr);
        warmOverlay.raycastTarget = false;

        // Shot 4 Title & Credits Layer
        BuildShot4TitleAndCreditsUI(t, c, uiSpr, amber, light, sage);

        // Letterbox black bars (top & bottom)
        topLetterbox = UIKit.NewRect("LetterboxTop", cutsceneCanvas.transform);
        topLetterbox.anchorMin = new Vector2(0f, 1f);
        topLetterbox.anchorMax = new Vector2(1f, 1f);
        topLetterbox.pivot = new Vector2(0.5f, 1f);
        topLetterbox.sizeDelta = new Vector2(0f, 0f);
        UIKit.AddPanel(topLetterbox, Color.black, uiSpr).raycastTarget = false;

        bottomLetterbox = UIKit.NewRect("LetterboxBottom", cutsceneCanvas.transform);
        bottomLetterbox.anchorMin = new Vector2(0f, 0f);
        bottomLetterbox.anchorMax = new Vector2(1f, 0f);
        bottomLetterbox.pivot = new Vector2(0.5f, 0f);
        bottomLetterbox.sizeDelta = new Vector2(0f, 0f);
        UIKit.AddPanel(bottomLetterbox, Color.black, uiSpr).raycastTarget = false;

        // Subtitle bar (bottom center, min 28px at 1080p)
        var subRt = UIKit.NewRect("SubtitleBar", cutsceneCanvas.transform);
        subRt.anchorMin = new Vector2(0.5f, 0f);
        subRt.anchorMax = new Vector2(0.5f, 0f);
        subRt.pivot = new Vector2(0.5f, 0f);
        subRt.anchoredPosition = new Vector2(0f, 128f);
        subRt.sizeDelta = new Vector2(1280f, 64f);
        subtitleGroup = subRt.gameObject.AddComponent<CanvasGroup>();
        subtitleGroup.alpha = 0f;
        subtitleText = UIKit.AddText("SubtitleText", subRt, "", UITextRole.Body, light, TextAlignmentOptions.Center, true, t);
        UIKit.Stretch(subtitleText.rectTransform);

        // Skip indicator (bottom-right: circular radial fill + "Hold Space to skip")
        var skipRt = UIKit.NewRect("SkipIndicator", cutsceneCanvas.transform);
        skipRt.anchorMin = new Vector2(1f, 0f);
        skipRt.anchorMax = new Vector2(1f, 0f);
        skipRt.pivot = new Vector2(1f, 0f);
        skipRt.anchoredPosition = new Vector2(-36f, 24f);
        skipRt.sizeDelta = new Vector2(360f, 52f);
        var skipHlg = skipRt.gameObject.AddComponent<HorizontalLayoutGroup>();
        skipHlg.spacing = 12f;
        skipHlg.childAlignment = TextAnchor.MiddleRight;
        skipHlg.childControlWidth = false;
        skipHlg.childControlHeight = false;

        var circleRt = UIKit.NewRect("SkipCircle", skipRt);
        circleRt.sizeDelta = new Vector2(40f, 40f);
        skipFillCircle = circleRt.gameObject.AddComponent<Image>();
        skipFillCircle.sprite = d != null && d.skipCircleSprite != null ? d.skipCircleSprite : uiSpr;
        skipFillCircle.type = Image.Type.Filled;
        skipFillCircle.fillMethod = Image.FillMethod.Radial360;
        skipFillCircle.fillAmount = 0f;
        skipFillCircle.color = amber;
        skipFillCircle.raycastTarget = false;

        string skipLbl = d != null ? d.skipPromptText : "Hold Space to skip";
        var skipTxt = UIKit.AddText("SkipText", skipRt, skipLbl, UITextRole.Small, light, TextAlignmentOptions.MidlineRight, false, t);
        skipTxt.rectTransform.sizeDelta = new Vector2(290f, 44f);
        skipRoot = skipRt.gameObject;

        // White impact flash & black transition fade overlays
        var flashRt = UIKit.NewRect("ImpactFlash", cutsceneCanvas.transform);
        UIKit.Stretch(flashRt);
        flashOverlay = UIKit.AddPanel(flashRt, new Color(1f, 1f, 1f, 0f), uiSpr);
        flashOverlay.raycastTarget = false;

        var fadeRt = UIKit.NewRect("BlackFade", cutsceneCanvas.transform);
        UIKit.Stretch(fadeRt);
        fadeOverlay = UIKit.AddPanel(fadeRt, new Color(0f, 0f, 0f, 0f), uiSpr);
        fadeOverlay.raycastTarget = false;
    }

    CanvasGroup CreateCoverIllustration(string name, Transform parent, Sprite sprite, out RectTransform imgRect)
    {
        var maskRt = UIKit.NewRect(name, parent);
        UIKit.Stretch(maskRt);
        maskRt.gameObject.AddComponent<RectMask2D>();
        var cg = maskRt.gameObject.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.blocksRaycasts = false;

        imgRect = UIKit.NewRect(name + "_Img", maskRt);
        var img = imgRect.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = Color.white;
        img.preserveAspect = false;
        img.raycastTarget = false;

        var cover = imgRect.gameObject.AddComponent<CoverFit>();
        cover.overscan = cutsceneData != null ? Mathf.Clamp(cutsceneData.coverOverscan, 1.04f, 1.25f) : 1.12f;
        cover.ApplyCover();

        return cg;
    }

    void BuildShot4TitleAndCreditsUI(UITheme t, CreditsData c, Sprite uiSpr, Color amber, Color light, Color sage)
    {
        // Top-third Title Header ("DEAD QUIET" + "Thanks for playing")
        var hdrRt = UIKit.NewRect("TitleHeader", cutsceneCanvas.transform);
        hdrRt.anchorMin = new Vector2(0.5f, 1f);
        hdrRt.anchorMax = new Vector2(0.5f, 1f);
        hdrRt.pivot = new Vector2(0.5f, 1f);
        hdrRt.anchoredPosition = new Vector2(0f, -64f);
        hdrRt.sizeDelta = new Vector2(1000f, 170f);
        titleHeaderGroup = hdrRt.gameObject.AddComponent<CanvasGroup>();
        titleHeaderGroup.alpha = 0f;
        var hdrVlg = hdrRt.gameObject.AddComponent<VerticalLayoutGroup>();
        hdrVlg.spacing = 10f;
        hdrVlg.childAlignment = TextAnchor.UpperCenter;
        hdrVlg.childControlWidth = true;
        hdrVlg.childControlHeight = true;
        hdrVlg.childForceExpandWidth = true;
        hdrVlg.childForceExpandHeight = false;

        string titleStr = c != null ? c.gameTitle : "DEAD QUIET";
        var titleTmp = UIKit.AddText("TitleText", hdrRt, titleStr, UITextRole.Heading, amber, TextAlignmentOptions.Center, true, t);
        titleTmp.gameObject.AddComponent<LayoutElement>().preferredHeight = 84f;
        var glow = titleTmp.gameObject.AddComponent<Outline>();
        glow.effectColor = cutsceneData != null ? cutsceneData.titleGlowColor : new Color(0.95f, 0.65f, 0.2f, 0.55f);
        glow.effectDistance = new Vector2(3f, -3f);

        string thanksStr = c != null ? c.thanksLine : "Thanks for playing";
        var thanksTmp = UIKit.AddText("ThanksText", hdrRt, thanksStr, UITextRole.Subheading, light, TextAlignmentOptions.Center, false, t);
        thanksTmp.gameObject.AddComponent<LayoutElement>().preferredHeight = 54f;

        // Masked center region for scrolling credits
        var maskRt = UIKit.NewRect("CreditsMask", cutsceneCanvas.transform);
        maskRt.anchorMin = new Vector2(0.5f, 0.5f);
        maskRt.anchorMax = new Vector2(0.5f, 0.5f);
        maskRt.pivot = new Vector2(0.5f, 0.5f);
        maskRt.anchoredPosition = new Vector2(0f, -20f);
        maskRt.sizeDelta = new Vector2(960f, 520f);
        maskRt.gameObject.AddComponent<RectMask2D>();

        creditsScrollContainer = UIKit.NewRect("CreditsScroll", maskRt);
        creditsScrollContainer.anchorMin = new Vector2(0.5f, 0.5f);
        creditsScrollContainer.anchorMax = new Vector2(0.5f, 0.5f);
        creditsScrollContainer.pivot = new Vector2(0.5f, 0.5f);
        creditsScrollContainer.sizeDelta = new Vector2(900f, 680f);
        var cvlg = creditsScrollContainer.gameObject.AddComponent<VerticalLayoutGroup>();
        cvlg.spacing = 14f;
        cvlg.childAlignment = TextAnchor.UpperCenter;
        cvlg.childControlWidth = true;
        cvlg.childControlHeight = true;
        cvlg.childForceExpandWidth = true;
        cvlg.childForceExpandHeight = false;

        UIKit.AddText("CredHeader", creditsScrollContainer, c != null ? c.creditsHeader : "Credits", UITextRole.Subheading, amber, TextAlignmentOptions.Center, true, t)
            .gameObject.AddComponent<LayoutElement>().preferredHeight = 50f;

        if (c != null && c.entries != null && c.entries.Count > 0)
        {
            foreach (var e in c.entries)
            {
                UIKit.AddText("Cred_" + e.role, creditsScrollContainer, $"{e.role}: {e.personName}", UITextRole.Body, light, TextAlignmentOptions.Center, false, t)
                    .gameObject.AddComponent<LayoutElement>().preferredHeight = 42f;
            }
        }

        if (c != null && !string.IsNullOrEmpty(c.specialThanksLine))
        {
            UIKit.AddText("CredSpecial", creditsScrollContainer, c.specialThanksLine, UITextRole.Small, sage, TextAlignmentOptions.Center, false, t)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;
        }

        UIKit.AddText("CredUnity", creditsScrollContainer, c != null ? c.madeWithUnityLine : "Made with Unity", UITextRole.Small, sage, TextAlignmentOptions.Center, false, t)
            .gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

        // Run stats (only existing saved stats; skip untracked stats)
        UIKit.AddText("StatHeader", creditsScrollContainer, c != null ? c.statsHeader : "Run Summary", UITextRole.Label, amber, TextAlignmentOptions.Center, true, t)
            .gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;
        UIKit.AddText("StatBld", creditsScrollContainer, $"Buildings cleared: {MapState.VisitedCount}", UITextRole.Small, light, TextAlignmentOptions.Center, false, t)
            .gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;
        UIKit.AddText("StatDeaths", creditsScrollContainer, $"Deaths: {MapState.DeathCount}", UITextRole.Small, light, TextAlignmentOptions.Center, false, t)
            .gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

        creditsScrollContainer.gameObject.SetActive(false);

        // Speed-up hint while credits scroll
        var hintRt = UIKit.NewRect("SpeedUpHint", cutsceneCanvas.transform);
        hintRt.anchorMin = new Vector2(0.5f, 0f);
        hintRt.anchorMax = new Vector2(0.5f, 0f);
        hintRt.pivot = new Vector2(0.5f, 0f);
        hintRt.anchoredPosition = new Vector2(0f, 146f);
        hintRt.sizeDelta = new Vector2(720f, 38f);
        string hintStr = c != null ? c.speedUpCreditsHint : "Press any key to skip credits";
        UIKit.AddText("HintLbl", hintRt, hintStr, UITextRole.Small, sage, TextAlignmentOptions.Center, false, t);
        speedHintObj = hintRt.gameObject;
        speedHintObj.SetActive(false);

        // Bottom Buttons Row: Main Menu + Quit
        var btnRow = UIKit.NewRect("ButtonsRow", cutsceneCanvas.transform);
        btnRow.anchorMin = new Vector2(0.5f, 0f);
        btnRow.anchorMax = new Vector2(0.5f, 0f);
        btnRow.pivot = new Vector2(0.5f, 0f);
        btnRow.anchoredPosition = new Vector2(0f, 38f);
        btnRow.sizeDelta = new Vector2(760f, 92f);
        var hlg = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 28f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        UIKit.AddButton("BtnMainMenu", btnRow, c != null ? c.mainMenuButtonLabel : "Main Menu", () =>
        {
            StartCoroutine(ReturnToMainMenuRoutine());
        }, t, true, 90f);

        UIKit.AddButton("BtnQuit", btnRow, c != null ? c.quitButtonLabel : "Quit", () =>
        {
            CleanupTimeScaleAndActors();
            IsPlaying = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }, t, false, 90f);

        buttonsRowObj = btnRow.gameObject;
        buttonsRowObj.SetActive(false);
    }

    // ---------------- Helpers ----------------

    IEnumerator ReturnToMainMenuRoutine()
    {
        yield return StartCoroutine(FadeBlack(0f, 1f, 0.35f));
        CleanupTimeScaleAndActors();
        IsPlaying = false;
        if (cutsceneCanvas != null) Destroy(cutsceneCanvas.gameObject);
        GameMenuUI.ReturnToMainMenu();
    }

    AudioSource PlayAudioSlot(CutsceneData.AudioSlot slot, bool loopOverride)
    {
        if (slot == null || slot.clip == null) return null;
        var src = gameObject.AddComponent<AudioSource>();
        src.clip = slot.clip;
        src.loop = loopOverride || slot.loop;
        src.spatialBlend = 0f;
        src.volume = slot.volume * UISettingsStore.SfxVolume * UISettingsStore.MasterVolume;
        src.Play();
        activeAudioSources.Add(src);
        return src;
    }

    void FadeAllShotAudioImmediate()
    {
        foreach (var s in activeAudioSources)
        {
            if (s != null && s != creditsMusicSource)
            {
                s.volume = 0f;
                s.Stop();
            }
        }
    }

    IEnumerator AnimateLetterbox(bool show, float dur)
    {
        float frac = cutsceneData != null ? cutsceneData.letterboxHeightFraction : 0.11f;
        float targetH = show ? 1080f * frac : 0f;
        float startH = topLetterbox != null ? topLetterbox.sizeDelta.y : 0f;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.05f, dur);
            float h = Mathf.Lerp(startH, targetH, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));
            if (topLetterbox != null) topLetterbox.sizeDelta = new Vector2(0f, h);
            if (bottomLetterbox != null) bottomLetterbox.sizeDelta = new Vector2(0f, h);
            yield return null;
        }
    }

    void ShowSubtitle(string text, float holdSeconds)
    {
        if (subtitleText == null || subtitleGroup == null || string.IsNullOrEmpty(text)) return;
        StartCoroutine(SubtitleRoutine(text, holdSeconds));
    }

    IEnumerator SubtitleRoutine(string text, float holdSeconds)
    {
        subtitleText.text = text;
        float t = 0f;
        while (t < 0.35f) { t += Time.unscaledDeltaTime; subtitleGroup.alpha = Mathf.Clamp01(t / 0.35f); yield return null; }
        yield return new WaitForSecondsRealtime(holdSeconds);
        t = 0f;
        while (t < 0.45f) { t += Time.unscaledDeltaTime; subtitleGroup.alpha = 1f - Mathf.Clamp01(t / 0.45f); yield return null; }
        subtitleGroup.alpha = 0f;
    }

    IEnumerator PlayWhiteFlash(float dur)
    {
        if (flashOverlay == null) yield break;
        flashOverlay.color = new Color(1f, 1f, 1f, 0.88f);
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            flashOverlay.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.88f, 0f, t / dur));
            yield return null;
        }
        flashOverlay.color = new Color(1f, 1f, 1f, 0f);
    }

    IEnumerator FadeBlack(float from, float to, float dur)
    {
        if (fadeOverlay == null) yield break;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            fadeOverlay.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, Mathf.Clamp01(t / Mathf.Max(0.05f, dur))));
            yield return null;
        }
        fadeOverlay.color = new Color(0f, 0f, 0f, to);
    }

    void HideGameplayHUD()
    {
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c == null || c == cutsceneCanvas || c.name == "GameMenuCanvas") continue;
            c.gameObject.SetActive(false);
        }
    }

    void FreezeWorldActors()
    {
        foreach (var zc in FindObjectsByType<ZombieController>(FindObjectsSortMode.None))
        {
            if (zc == null) continue;
            var mover = zc.GetComponent<ZombieMover>();
            if (mover != null) { mover.Stop(); mover.enabled = false; }
            var rb = zc.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            zc.enabled = false;
        }
    }

    void CleanupShot1Actors()
    {
        foreach (var go in shot1Spawned)
            if (go != null) Destroy(go);
        shot1Spawned.Clear();

        if (disabledCamFollow != null)
        {
            disabledCamFollow.enabled = true;
            disabledCamFollow = null;
        }
    }

    void CleanupTimeScaleAndActors()
    {
        Time.timeScale = 1f;
        if (director != null) director.Stop();
        CleanupShot1Actors();
        if (hasSavedCamBg && Camera.main != null)
        {
            Camera.main.backgroundColor = savedCamBgColor;
            hasSavedCamBg = false;
        }
    }
}

#if UNITY_EDITOR || DEVELOPMENT_BUILD
/// <summary>
/// Editor / Development Build helper: pressing F11 from any scene immediately triggers the ending cutscene.
/// </summary>
public class CutsceneDevHotkeyListener : MonoBehaviour
{
    void Update()
    {
        if (!EndingCutsceneController.IsPlaying && KeyInput.DevCutsceneTriggerPressed())
        {
            EndingCutsceneController.PlayGlobal();
        }
    }
}
#endif
