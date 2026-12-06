using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Controls the Highway 66 Blockpost finale sequence, top-left Objective HUD,
/// intro briefing banner, screen-edge + world objective waypoint marker,
/// van headlights, siren/waves, checkpoint respawn, and ending overlay.
/// </summary>
public class BlockpostController : MonoBehaviour
{
    public enum Stage
    {
        ReachControlBooth = 0,
        InsertKeycard = 1,
        StartGenerator = 2,
        RaiseBarrier = 3,
        RunToVan = 4,
        Completed = 5
    }

    public static BlockpostController Instance { get; private set; }
    public static event Action OnBlockpostCompleted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic()
    {
        Instance = null;
        OnBlockpostCompleted = null;
    }

    [Header("Configuration (ScriptableObjects)")]
    public BlockpostWaveData waveData;
    public BlockpostObjectiveData objectiveData;

    [Header("Scene References")]
    public Transform checkpointRespawnPoint;
    public Transform boomGatePivot;
    public Collider2D boomGateCollider;
    public Transform vanCameraTarget;
    public Transform vanDoorTarget;
    public Transform controlBoothTarget;
    public Transform keycardReaderTarget;
    public Transform generatorPosition;
    public Transform boomGateLeverTarget;
    public List<Transform> westSpawnPoints = new List<Transform>();
    public List<Transform> eastSpawnPoints = new List<Transform>();
    public List<RotatingSpotlight2D> sirenLights = new List<RotatingSpotlight2D>();
    public List<Light2D> vanHeadlights = new List<Light2D>();

    [Header("Runtime State")]
    [SerializeField] Stage currentStage = Stage.ReachControlBooth;
    [SerializeField] bool barrierRaised;
    [SerializeField] bool checkpointActive;
    [SerializeField] bool sirenActive;
    [SerializeField] int currentWaveIndex;
    [SerializeField] bool missingKeycardState;

    public Stage CurrentStage => currentStage;
    public bool IsBarrierRaised => barrierRaised;
    public bool IsCheckpointActive => checkpointActive;
    public bool IsSirenActive => sirenActive;
    public int CurrentWaveIndex => currentWaveIndex;
    public float GeneratorHoldDuration => waveData != null ? waveData.generatorHoldDuration : 2.0f;

    readonly List<ZombieHealth> spawnedWaveZombies = new List<ZombieHealth>();
    SceneBoundary sceneBoundary;
    Transform playerTransform;
    AudioSource sirenAudio;
    AudioSource generatorAudio;

    // UI elements
    Canvas hudCanvas;
    RectTransform objectivePanelRect;
    TextMeshProUGUI objectiveHeaderText;
    TextMeshProUGUI objectiveLineText;
    TextMeshProUGUI completedLineText;
    CanvasGroup introBannerGroup;
    GameObject introBannerObj;
    TextMeshProUGUI statusText;
    GameObject bottomHintObj;
    TextMeshProUGUI bottomHintText;
    RectTransform edgeArrowRect;
    TextMeshProUGUI edgeArrowDistText;
    RectTransform worldMarkerRect;
    TextMeshProUGUI worldMarkerText;
    CanvasGroup fadeGroup;

    string tempStatusMessage;
    float tempStatusUntil;
    float bottomHintUntil;
    float nextBarrierDownHintAllowed;
    float nextSirenPulseTime;
    bool finishTriggered;
    bool missingKeycardShownOnce;
    Coroutine introCoroutine;
    Coroutine animObjectiveCoroutine;

    static AudioClip cachedSirenClip;
    static AudioClip cachedGeneratorClip;

    void Awake()
    {
        Instance = this;
        sceneBoundary = FindFirstObjectByType<SceneBoundary>();
        BuildHUD();
        UpdateObjectiveText(false, null);
    }

    void Start()
    {
        FindPlayer();
        ShowIntroBanner();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void FindPlayer()
    {
        if (PlayerInventory.Instance != null) playerTransform = PlayerInventory.Instance.transform;
        else
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTransform = pc.transform;
        }
    }

    void Update()
    {
        if (playerTransform == null) FindPlayer();

        // Repeat intro briefing banner on O / Tab
        if (!PlayerController.InputLocked && currentStage != Stage.Completed && KeyInput.ObjectiveHintPressed())
        {
            ShowIntroBanner();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!PlayerController.InputLocked && currentStage != Stage.Completed && KeyInput.DevBlockpostSkipPressed())
        {
            DevGrantKeycardAndRaiseBarrier();
        }
#endif

        if (bottomHintObj != null && bottomHintObj.activeSelf && Time.time >= bottomHintUntil)
        {
            bottomHintObj.SetActive(false);
        }

        // Van headlights: on at start, switch off when player moves far away from van
        UpdateVanHeadlights();

        // Siren periodic SoundWave pulses
        if (sirenActive && currentStage != Stage.Completed)
        {
            float interval = waveData != null ? Mathf.Max(2f, waveData.sirenPulseInterval) : 5.5f;
            if (Time.time >= nextSirenPulseTime)
            {
                nextSirenPulseTime = Time.time + interval;
                Vector2 origin = generatorPosition != null ? (Vector2)generatorPosition.position : (Vector2)transform.position;
                float radius = waveData != null ? waveData.sirenPulseRadius : 55f;
                SoundSystem.Emit(origin, radius);
            }
        }

        if (statusText != null)
        {
            bool showTemp = !string.IsNullOrEmpty(tempStatusMessage) && Time.time < tempStatusUntil;
            statusText.gameObject.SetActive(showTemp);
            if (showTemp) statusText.text = tempStatusMessage;
        }

        UpdateObjectiveMarkers();
    }

    void UpdateVanHeadlights()
    {
        if (vanHeadlights == null || vanHeadlights.Count == 0 || vanCameraTarget == null || playerTransform == null)
            return;

        float maxDist = objectiveData != null ? objectiveData.headlightShutoffDistance : 18f;
        float dist = Vector2.Distance(playerTransform.position, vanCameraTarget.position);
        bool keepOn = dist <= maxDist || currentStage == Stage.RunToVan;
        for (int i = 0; i < vanHeadlights.Count; i++)
        {
            if (vanHeadlights[i] != null && vanHeadlights[i].enabled != keepOn)
                vanHeadlights[i].enabled = keepOn;
        }
    }

    // ---------------- Objective Progression ----------------

    public void NotifyReachedControlBooth()
    {
        if (currentStage == Stage.ReachControlBooth)
        {
            string prev = GetObjectiveLine(Stage.ReachControlBooth);
            currentStage = Stage.InsertKeycard;

            if (!HasHighwayKeycard())
            {
                TriggerMissingKeycardNotice();
            }
            else
            {
                missingKeycardState = false;
                UpdateObjectiveText(true, prev);
            }
        }
    }

    void TriggerMissingKeycardNotice()
    {
        missingKeycardState = true;
        if (!missingKeycardShownOnce)
        {
            missingKeycardShownOnce = true;
            string msg = objectiveData != null ? objectiveData.missingKeycardNotice : "You need the highway keycard";
            ShowStatus(msg, 4.0f);
            if (PlayerInventory.Instance != null)
                PlayerInventory.Instance.Notify(msg);
        }
        UpdateObjectiveText(true, null);
    }

    public bool CanInteract(BlockpostInteractable.Kind kind)
    {
        switch (kind)
        {
            case BlockpostInteractable.Kind.KeycardReader:
                return currentStage == Stage.ReachControlBooth || currentStage == Stage.InsertKeycard;
            case BlockpostInteractable.Kind.Generator:
                return currentStage == Stage.StartGenerator;
            case BlockpostInteractable.Kind.BoomGateLever:
                return currentStage == Stage.RaiseBarrier;
            default:
                return false;
        }
    }

    public string GetPromptFor(BlockpostInteractable.Kind kind, float holdProgress)
    {
        switch (kind)
        {
            case BlockpostInteractable.Kind.KeycardReader:
                return "[E] Insert highway keycard";
            case BlockpostInteractable.Kind.Generator:
                if (holdProgress > 0.01f)
                    return $"Starting generator... {Mathf.RoundToInt(holdProgress * 100f)}%";
                return "Hold [E] Start generator (LOUD)";
            case BlockpostInteractable.Kind.BoomGateLever:
                return "[E] Raise the barrier";
            case BlockpostInteractable.Kind.VanFinishZone:
                return objectiveData != null ? objectiveData.driveAwayPrompt : "[E] Drive away";
            default:
                return "";
        }
    }

    public bool HasHighwayKeycard()
    {
        ItemData key = waveData != null ? waveData.requiredKeycard : null;
        if (key == null) return true;

        if (PlayerInventory.Instance != null)
        {
            foreach (var s in PlayerInventory.Instance.Slots)
                if (s.item == key && s.count > 0) return true;
        }
        return PlayerStash.CountOf(key) > 0;
    }

    public void TryInsertKeycard()
    {
        if (currentStage > Stage.InsertKeycard) return;

        if (!HasHighwayKeycard())
        {
            TriggerMissingKeycardNotice();
            return;
        }

        string prev = GetObjectiveLine(Stage.InsertKeycard);
        missingKeycardState = false;
        currentStage = Stage.StartGenerator;
        ShowStatus("Keycard accepted. Start the backup generator.", 3.2f);
        UpdateObjectiveText(true, prev);
    }

    public void ActivateGenerator(Vector2 origin)
    {
        if (currentStage != Stage.StartGenerator) return;

        string prev = GetObjectiveLine(Stage.StartGenerator);
        currentStage = Stage.RaiseBarrier;
        sirenActive = true;
        UpdateObjectiveText(true, prev);
        ShowStatus("GENERATOR ONLINE - SIREN TRIGGERED!", 4f);

        float genNoise = waveData != null ? waveData.generatorNoiseRadius : 42f;
        SoundSystem.Emit(origin, genNoise);
        nextSirenPulseTime = Time.time + (waveData != null ? waveData.sirenPulseInterval : 5.5f);

        if (VFXManager.Instance != null)
            VFXManager.Instance.Play("sparks", origin, Quaternion.identity);

        CameraFollow.Shake(0.28f, 0.45f);
        StartSirenAndGeneratorAudio();

        foreach (var lightCtrl in sirenLights)
            if (lightCtrl != null) lightCtrl.SetActiveState(true);

        StartCoroutine(WaveSpawnerRoutine());
    }

    public void RaiseBoomGate()
    {
        if (currentStage != Stage.RaiseBarrier) return;

        string prev = GetObjectiveLine(Stage.RaiseBarrier);
        barrierRaised = true;
        currentStage = Stage.RunToVan;
        checkpointActive = true;

        if (boomGateCollider != null)
            boomGateCollider.enabled = false;

        if (boomGatePivot != null)
            StartCoroutine(AnimateBoomGateRoutine());

        ShowStatus("CHECKPOINT SAVED - Barrier open! Run back to the van!", 4.5f);
        UpdateObjectiveText(true, prev);
    }

    public void NotifyVanBarrierStillDown()
    {
        if (barrierRaised || finishTriggered) return;
        if (Time.time < nextBarrierDownHintAllowed) return;

        float cooldown = objectiveData != null ? Mathf.Max(2f, objectiveData.barrierDownHintCooldown) : 10f;
        nextBarrierDownHintAllowed = Time.time + cooldown;

        string hint = objectiveData != null
            ? objectiveData.barrierDownHint
            : "The barrier is still down. Start the generator and raise it.";

        if (bottomHintObj != null && bottomHintText != null)
        {
            bottomHintText.text = hint;
            bottomHintObj.SetActive(true);
            bottomHintUntil = Time.time + 4.5f;
        }

        // Pulse/highlight current objective panel so player sees what to do next
        if (gameObject.activeInHierarchy)
        {
            if (animObjectiveCoroutine != null) StopCoroutine(animObjectiveCoroutine);
            animObjectiveCoroutine = StartCoroutine(ObjectiveTransitionRoutine(null));
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public void DevGrantKeycardAndRaiseBarrier()
    {
        if (waveData != null && waveData.requiredKeycard != null && !HasHighwayKeycard())
            PlayerStash.Add(waveData.requiredKeycard, 1);

        missingKeycardState = false;
        barrierRaised = true;
        checkpointActive = true;
        currentStage = Stage.RunToVan;

        if (boomGateCollider != null)
            boomGateCollider.enabled = false;
        if (boomGatePivot != null)
            boomGatePivot.localRotation = Quaternion.Euler(0f, 0f, 82f);

        UpdateObjectiveText(true, null);
        ShowStatus("DEV [F10]: Keycard granted & barrier raised! Head to the van.", 4.5f);
    }
#endif

    IEnumerator AnimateBoomGateRoutine()
    {
        Quaternion startRot = boomGatePivot.localRotation;
        Quaternion endRot = Quaternion.Euler(0f, 0f, 82f);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime * 1.4f;
            boomGatePivot.localRotation = Quaternion.Slerp(startRot, endRot, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
    }

    // ---------------- Checkpoint Death Handling ----------------

    public static bool TryHandleCheckpointDeath(PlayerHealth health)
    {
        var inst = Instance != null ? Instance : FindFirstObjectByType<BlockpostController>();
        if (inst == null || !inst.checkpointActive || inst.finishTriggered)
            return false;

        inst.RespawnAtCheckpoint(health);
        return true;
    }

    void RespawnAtCheckpoint(PlayerHealth health)
    {
        if (health == null) return;

        health.Heal(health.MaxHealth);

        if (checkpointRespawnPoint != null)
        {
            health.transform.position = checkpointRespawnPoint.position;
            var rb = health.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
        }

        Vector2 respawnPos = health.transform.position;
        var allZombies = FindObjectsByType<ZombieHealth>(FindObjectsSortMode.None);
        foreach (var zh in allZombies)
        {
            if (zh == null || zh.IsDead) continue;
            Vector2 delta = (Vector2)zh.transform.position - respawnPos;
            if (delta.magnitude < 5.5f)
            {
                Vector2 dir = delta.sqrMagnitude > 0.01f ? delta.normalized : Vector2.right;
                Vector3 pushed = respawnPos + dir * 7.5f;
                if (sceneBoundary != null && sceneBoundary.HasBounds)
                    pushed = sceneBoundary.ClampPoint(pushed);
                zh.transform.position = pushed;
            }
        }

        CameraFollow.SnapToTargetNow();
        ShowStatus("Respawned at Control Booth checkpoint", 3.5f);
    }

    // ---------------- Wave Spawner ----------------

    IEnumerator WaveSpawnerRoutine()
    {
        if (waveData == null || waveData.waves == null || waveData.waves.Count == 0)
            yield break;

        for (int w = 0; w < waveData.waves.Count; w++)
        {
            if (finishTriggered) yield break;
            var entry = waveData.waves[w];
            if (entry.delaySeconds > 0f)
                yield return new WaitForSeconds(entry.delaySeconds);

            if (finishTriggered) yield break;
            currentWaveIndex = w + 1;
            ShowStatus($"WAVE {currentWaveIndex} / {waveData.waves.Count} INCOMING!", 3.2f);

            var spawnQueue = new List<GameObject>();
            for (int i = 0; i < entry.normalCount; i++) spawnQueue.Add(waveData.normalPrefab);
            for (int i = 0; i < entry.runnerCount; i++) spawnQueue.Add(waveData.runnerPrefab != null ? waveData.runnerPrefab : waveData.normalPrefab);
            for (int i = 0; i < entry.armoredCount; i++) spawnQueue.Add(waveData.armoredPrefab != null ? waveData.armoredPrefab : waveData.normalPrefab);

            for (int i = 0; i < spawnQueue.Count; i++)
            {
                if (finishTriggered) yield break;
                PruneDeadWaveZombies();
                int cap = waveData.maxSimultaneousWaveZombies > 0 ? waveData.maxSimultaneousWaveZombies : 16;
                while (spawnedWaveZombies.Count >= cap && !finishTriggered)
                {
                    yield return new WaitForSeconds(0.5f);
                    PruneDeadWaveZombies();
                }
                if (finishTriggered) yield break;

                SpawnWaveZombie(spawnQueue[i], i % 2 == 0);
                if (entry.spawnInterval > 0.05f)
                    yield return new WaitForSeconds(entry.spawnInterval);
            }
        }
    }

    void PruneDeadWaveZombies()
    {
        for (int i = spawnedWaveZombies.Count - 1; i >= 0; i--)
        {
            if (spawnedWaveZombies[i] == null || spawnedWaveZombies[i].IsDead)
                spawnedWaveZombies.RemoveAt(i);
        }
    }

    void SpawnWaveZombie(GameObject prefab, bool fromWest)
    {
        if (prefab == null) return;
        var list = fromWest && westSpawnPoints.Count > 0 ? westSpawnPoints : eastSpawnPoints;
        if (list.Count == 0) list = westSpawnPoints;
        if (list.Count == 0) return;

        Transform sp = list[UnityEngine.Random.Range(0, list.Count)];
        if (sp == null) return;

        Vector3 pos = sp.position + (Vector3)(UnityEngine.Random.insideUnitCircle * 0.6f);
        if (sceneBoundary != null && sceneBoundary.HasBounds)
            pos = sceneBoundary.ClampPoint(pos);

        GameObject z = Instantiate(prefab, pos, Quaternion.identity);
        z.SetActive(true);
        z.name = $"Wave{currentWaveIndex}_{prefab.name}";

        var zh = z.GetComponent<ZombieHealth>();
        if (zh != null) spawnedWaveZombies.Add(zh);

        var zc = z.GetComponent<ZombieController>();
        if (zc != null)
        {
            Vector2 targetPos = generatorPosition != null ? (Vector2)generatorPosition.position : (Vector2)transform.position;
            zc.OnHearSound(targetPos, 60f);
        }
    }

    // ---------------- Finish Sequence ----------------

    public void TryTriggerFinish()
    {
        if (finishTriggered || !barrierRaised || currentStage != Stage.RunToVan) return;
        finishTriggered = true;
        currentStage = Stage.Completed;
        if (bottomHintObj != null) bottomHintObj.SetActive(false);
        UpdateObjectiveText(false, null);
        StartCoroutine(FinishSequenceRoutine());
    }

    IEnumerator FinishSequenceRoutine()
    {
        PlayerController.InputLocked = true;

        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            var rb = pc.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
        }

        // Put all enemies into Idle / stop movement during finale
        foreach (var zc in FindObjectsByType<ZombieController>(FindObjectsSortMode.None))
        {
            if (zc == null) continue;
            var mover = zc.GetComponent<ZombieMover>();
            if (mover != null) { mover.Stop(); mover.enabled = false; }
            var zrb = zc.GetComponent<Rigidbody2D>();
            if (zrb != null) zrb.linearVelocity = Vector2.zero;
            zc.enabled = false;
        }

        // Smooth camera pan to van + fade out siren/generator audio + fade to black (1.5s)
        Camera cam = Camera.main;
        CameraFollow follow = cam != null ? cam.GetComponent<CameraFollow>() : null;
        if (follow != null) follow.enabled = false;

        float fadeDur = objectiveData != null
            ? Mathf.Max(0.4f, objectiveData.finishFadeDuration)
            : (waveData != null ? Mathf.Max(0.4f, waveData.finishFadeDuration) : 1.5f);

        Vector3 camStart = cam != null ? cam.transform.position : Vector3.zero;
        Vector3 camTarget = camStart;
        if (cam != null && vanCameraTarget != null)
        {
            camTarget = new Vector3(vanCameraTarget.position.x, vanCameraTarget.position.y, camStart.z);
            if (follow != null) camTarget = follow.ClampPosition(camTarget, 0f);
        }

        float sirenStartVol = sirenAudio != null ? sirenAudio.volume : 0f;
        float genStartVol = generatorAudio != null ? generatorAudio.volume : 0f;

        if (fadeGroup != null)
        {
            fadeGroup.gameObject.SetActive(true);
            fadeGroup.blocksRaycasts = true;
            fadeGroup.alpha = 0f;
        }

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / fadeDur;
            float k = Mathf.Clamp01(t);
            if (cam != null)
                cam.transform.position = Vector3.Lerp(camStart, camTarget, Mathf.SmoothStep(0f, 1f, k));
            if (sirenAudio != null) sirenAudio.volume = Mathf.Lerp(sirenStartVol, 0f, k);
            if (generatorAudio != null) generatorAudio.volume = Mathf.Lerp(genStartVol, 0f, k);
            if (fadeGroup != null) fadeGroup.alpha = k;
            yield return null;
        }

        if (sirenAudio != null) sirenAudio.Stop();
        if (generatorAudio != null) generatorAudio.Stop();

        // Mark game completed in save (not stuck in raid; New Game starts fresh)
        MapState.MarkGameCompleted();

        // Fire OnBlockpostCompleted -> EndingCutsceneController.PlayEnding() opens EndingScreen
        if (OnBlockpostCompleted != null)
        {
            OnBlockpostCompleted.Invoke();
        }
        else
        {
            var cutscene = FindFirstObjectByType<EndingCutsceneController>();
            if (cutscene != null) cutscene.PlayEnding();
            else EndingScreen.Show(null);
        }
    }

    // ---------------- Audio Stubs ----------------

    void StartSirenAndGeneratorAudio()
    {
        if (sirenAudio == null)
        {
            sirenAudio = gameObject.AddComponent<AudioSource>();
            sirenAudio.loop = true;
            sirenAudio.spatialBlend = 0f;
            sirenAudio.volume = 0.22f * UISettingsStore.SfxVolume * UISettingsStore.MasterVolume;
            sirenAudio.clip = GetSirenClip();
        }
        if (!sirenAudio.isPlaying) sirenAudio.Play();

        if (generatorAudio == null)
        {
            generatorAudio = gameObject.AddComponent<AudioSource>();
            generatorAudio.loop = true;
            generatorAudio.spatialBlend = 0f;
            generatorAudio.volume = 0.18f * UISettingsStore.SfxVolume * UISettingsStore.MasterVolume;
            generatorAudio.clip = GetGeneratorClip();
        }
        if (!generatorAudio.isPlaying) generatorAudio.Play();
    }

    static AudioClip GetSirenClip()
    {
        if (cachedSirenClip != null) return cachedSirenClip;
        int sr = 22050;
        float len = 2.4f;
        int n = Mathf.CeilToInt(sr * len);
        float[] pcm = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float freq = Mathf.Lerp(420f, 780f, 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t / len));
            phase += 2f * Mathf.PI * freq / sr;
            pcm[i] = Mathf.Sin(phase) * 0.45f;
        }
        cachedSirenClip = AudioClip.Create("Synth_BlockpostSiren", n, 1, sr, false);
        cachedSirenClip.SetData(pcm, 0);
        return cachedSirenClip;
    }

    static AudioClip GetGeneratorClip()
    {
        if (cachedGeneratorClip != null) return cachedGeneratorClip;
        int sr = 22050;
        float len = 1.0f;
        int n = Mathf.CeilToInt(sr * len);
        float[] pcm = new float[n];
        var rng = new System.Random(66);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float hum = Mathf.Sin(2f * Mathf.PI * 58f * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * 116f * t) * 0.25f;
            float rattle = ((float)rng.NextDouble() * 2f - 1f) * 0.12f;
            pcm[i] = Mathf.Clamp(hum + rattle, -1f, 1f) * 0.5f;
        }
        cachedGeneratorClip = AudioClip.Create("Synth_GeneratorHum", n, 1, sr, false);
        cachedGeneratorClip.SetData(pcm, 0);
        return cachedGeneratorClip;
    }

    // ---------------- Objective Waypoint Marker ----------------

    Transform GetActiveObjectiveTarget(out string shortLabel)
    {
        shortLabel = "BOOTH";
        switch (currentStage)
        {
            case Stage.ReachControlBooth:
                shortLabel = "BOOTH";
                return controlBoothTarget != null ? controlBoothTarget : keycardReaderTarget;
            case Stage.InsertKeycard:
                shortLabel = missingKeycardState ? "VAN" : "KEYCARD";
                return missingKeycardState
                    ? (vanDoorTarget != null ? vanDoorTarget : vanCameraTarget)
                    : (keycardReaderTarget != null ? keycardReaderTarget : controlBoothTarget);
            case Stage.StartGenerator:
                shortLabel = "GENERATOR";
                return generatorPosition;
            case Stage.RaiseBarrier:
                shortLabel = "BARRIER";
                return boomGateLeverTarget != null ? boomGateLeverTarget : boomGatePivot;
            case Stage.RunToVan:
                shortLabel = "VAN";
                return vanDoorTarget != null ? vanDoorTarget : vanCameraTarget;
            default:
                return null;
        }
    }

    void UpdateObjectiveMarkers()
    {
        if (edgeArrowRect == null || worldMarkerRect == null) return;
        Camera cam = Camera.main;
        Transform target = GetActiveObjectiveTarget(out string label);
        if (cam == null || target == null || currentStage == Stage.Completed || PlayerController.InputLocked)
        {
            edgeArrowRect.gameObject.SetActive(false);
            worldMarkerRect.gameObject.SetActive(false);
            return;
        }

        Vector3 refPos = playerTransform != null ? playerTransform.position : cam.transform.position;
        float distMeters = Vector2.Distance(refPos, target.position);
        float hideDist = objectiveData != null ? objectiveData.hideArrowDistance : 5.0f;

        Vector3 vp = cam.WorldToViewportPoint(target.position);
        bool onScreen = vp.z > 0f && vp.x >= 0.05f && vp.x <= 0.95f && vp.y >= 0.05f && vp.y <= 0.95f;
        bool nearCenter = onScreen && Vector2.Distance(new Vector2(vp.x, vp.y), new Vector2(0.5f, 0.5f)) < 0.30f;

        // World marker above objective target when visible
        if (onScreen)
        {
            worldMarkerRect.gameObject.SetActive(true);
            Vector2 screenPos = cam.WorldToScreenPoint(target.position + new Vector3(0f, 1.15f, 0f));
            worldMarkerRect.position = screenPos;
            worldMarkerText.text = $"{label}  {Mathf.CeilToInt(distMeters)}m";
        }
        else
        {
            worldMarkerRect.gameObject.SetActive(false);
        }

        // Screen-edge directional arrow (hidden when target is centered and closer than 5m)
        bool showArrow = !(nearCenter && distMeters < hideDist);
        edgeArrowRect.gameObject.SetActive(showArrow);
        if (showArrow)
        {
            Vector2 dir = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (vp.z < 0f) dir = -dir;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
            dir.Normalize();

            float margin = (objectiveData != null ? objectiveData.edgeMarginPx : 64f) * (Screen.height / 1080f);
            float halfW = Screen.width * 0.5f - margin;
            float halfH = Screen.height * 0.5f - margin;
            float scale = Mathf.Min(
                Mathf.Abs(dir.x) > 0.001f ? halfW / Mathf.Abs(dir.x) : float.MaxValue,
                Mathf.Abs(dir.y) > 0.001f ? halfH / Mathf.Abs(dir.y) : float.MaxValue);

            Vector2 arrowPos = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f) + dir * scale;
            edgeArrowRect.position = arrowPos;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            edgeArrowRect.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, angle);
            edgeArrowDistText.text = $"{Mathf.CeilToInt(distMeters)}m";
        }
    }

    // ---------------- UI (UITheme + ThemedText, >=28px at 1080p) ----------------

    void BuildHUD()
    {
        UITheme t = UITheme.Current;
        hudCanvas = UIKit.CreateAdaptiveCanvas("BlockpostHUDCanvas", 120);
        Color panelCol = t != null ? t.panelColor : new Color(0.08f, 0.09f, 0.11f, 0.90f);
        Color amberCol = t != null ? t.highlightAmber : new Color(0.95f, 0.72f, 0.25f, 1f);
        Color lightCol = t != null ? t.textLight : Color.white;
        Color sageCol = t != null ? t.secondarySage : new Color(0.55f, 0.85f, 0.60f, 1f);

        // 1. Top-Left Objective Panel
        objectivePanelRect = UIKit.NewRect("ObjectivePanel", hudCanvas.transform);
        objectivePanelRect.anchorMin = new Vector2(0f, 1f);
        objectivePanelRect.anchorMax = new Vector2(0f, 1f);
        objectivePanelRect.pivot = new Vector2(0f, 1f);
        objectivePanelRect.anchoredPosition = new Vector2(24f, -24f);
        objectivePanelRect.sizeDelta = new Vector2(640f, 136f);
        UIKit.AddPanel(objectivePanelRect, panelCol);
        UIKit.AddBorder(objectivePanelRect.gameObject, t, t != null ? t.accentRust : (Color?)null);

        var objVlg = objectivePanelRect.gameObject.AddComponent<VerticalLayoutGroup>();
        objVlg.padding = new RectOffset(20, 20, 12, 12);
        objVlg.spacing = 4f;
        objVlg.childControlWidth = true;
        objVlg.childControlHeight = true;
        objVlg.childForceExpandWidth = true;
        objVlg.childForceExpandHeight = false;

        string headerLabel = objectiveData != null ? objectiveData.panelHeader : "Objective";
        objectiveHeaderText = UIKit.AddText("ObjectiveHeader", objectivePanelRect, headerLabel, UITextRole.Small,
            sageCol, TextAlignmentOptions.MidlineLeft, true, t);
        objectiveHeaderText.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;

        objectiveLineText = UIKit.AddText("ObjectiveLine", objectivePanelRect, "", UITextRole.Body,
            amberCol, TextAlignmentOptions.MidlineLeft, true, t);
        objectiveLineText.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

        completedLineText = UIKit.AddText("CompletedLine", objectivePanelRect, "", UITextRole.Small,
            sageCol, TextAlignmentOptions.MidlineLeft, false, t);
        completedLineText.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;
        completedLineText.gameObject.SetActive(false);

        // 2. Intro Briefing Banner (top-center, 4s then collapses)
        var introRect = UIKit.NewRect("IntroBriefingBanner", hudCanvas.transform);
        introRect.anchorMin = new Vector2(0.5f, 1f);
        introRect.anchorMax = new Vector2(0.5f, 1f);
        introRect.pivot = new Vector2(0.5f, 1f);
        introRect.anchoredPosition = new Vector2(0f, -172f);
        introRect.sizeDelta = new Vector2(980f, 108f);
        UIKit.AddPanel(introRect, panelCol);
        UIKit.AddBorder(introRect.gameObject, t, amberCol);
        introBannerGroup = introRect.gameObject.AddComponent<CanvasGroup>();
        introBannerObj = introRect.gameObject;

        string introStr = objectiveData != null
            ? objectiveData.introBannerText
            : "Highway 66 Blockpost: Reach the booth, start the generator, raise the barrier, return to the van.";
        var introTxt = UIKit.AddText("IntroText", introRect, introStr, UITextRole.Small, lightCol, TextAlignmentOptions.Center, false, t);
        UIKit.Stretch(introTxt.rectTransform, 16f);

        // 3. Status subtitle (temporary alerts)
        var statusRect = UIKit.NewRect("StatusText", hudCanvas.transform);
        statusRect.anchorMin = new Vector2(0.5f, 1f);
        statusRect.anchorMax = new Vector2(0.5f, 1f);
        statusRect.pivot = new Vector2(0.5f, 1f);
        statusRect.anchoredPosition = new Vector2(0f, -26f);
        statusRect.sizeDelta = new Vector2(820f, 52f);
        statusText = UIKit.AddText("StatusLabel", statusRect, "", UITextRole.Body, amberCol, TextAlignmentOptions.Center, true, t);
        UIKit.Stretch(statusText.rectTransform);
        statusText.gameObject.SetActive(false);

        // 4. Screen-edge directional arrow marker
        edgeArrowRect = UIKit.NewRect("ObjectiveEdgeArrow", hudCanvas.transform);
        edgeArrowRect.sizeDelta = new Vector2(96f, 84f);
        var arrowGlyph = UIKit.AddText("ArrowGlyph", edgeArrowRect, ">", UITextRole.Heading, amberCol, TextAlignmentOptions.Center, true, t);
        arrowGlyph.rectTransform.anchoredPosition = new Vector2(0f, 14f);
        arrowGlyph.rectTransform.sizeDelta = new Vector2(64f, 48f);
        edgeArrowDistText = UIKit.AddText("ArrowDist", edgeArrowRect, "0m", UITextRole.Small, lightCol, TextAlignmentOptions.Center, true, t);
        edgeArrowDistText.rectTransform.anchoredPosition = new Vector2(0f, -22f);
        edgeArrowDistText.rectTransform.sizeDelta = new Vector2(96f, 34f);
        edgeArrowRect.gameObject.SetActive(false);

        // 5. On-screen world objective marker above target
        worldMarkerRect = UIKit.NewRect("ObjectiveWorldMarker", hudCanvas.transform);
        worldMarkerRect.sizeDelta = new Vector2(240f, 44f);
        UIKit.AddPanel(worldMarkerRect, new Color(0.06f, 0.08f, 0.10f, 0.80f));
        UIKit.AddBorder(worldMarkerRect.gameObject, t, amberCol);
        worldMarkerText = UIKit.AddText("MarkerLabel", worldMarkerRect, "BOOTH 12m", UITextRole.Small, amberCol, TextAlignmentOptions.Center, true, t);
        UIKit.Stretch(worldMarkerText.rectTransform, 6f);
        worldMarkerRect.gameObject.SetActive(false);

        // 5b. Bottom-center hint banner (e.g. barrier still down)
        var bottomRect = UIKit.NewRect("BottomHintBanner", hudCanvas.transform);
        bottomRect.anchorMin = new Vector2(0.5f, 0f);
        bottomRect.anchorMax = new Vector2(0.5f, 0f);
        bottomRect.pivot = new Vector2(0.5f, 0f);
        bottomRect.anchoredPosition = new Vector2(0f, 36f);
        bottomRect.sizeDelta = new Vector2(920f, 74f);
        UIKit.AddPanel(bottomRect, panelCol);
        UIKit.AddBorder(bottomRect.gameObject, t, amberCol);
        bottomHintText = UIKit.AddText("BottomHintLabel", bottomRect, "", UITextRole.Small, amberCol, TextAlignmentOptions.Center, true, t);
        UIKit.Stretch(bottomHintText.rectTransform, 14f);
        bottomHintObj = bottomRect.gameObject;
        bottomHintObj.SetActive(false);

        // 6. Fade to black overlay (uses UIKit panel sprite so zero untextured Image)
        var fadeRect = UIKit.NewRect("FinishFade", hudCanvas.transform);
        UIKit.Stretch(fadeRect);
        UIKit.AddPanel(fadeRect, Color.black);
        fadeGroup = fadeRect.gameObject.AddComponent<CanvasGroup>();
        fadeGroup.alpha = 0f;
        fadeGroup.blocksRaycasts = false;
        fadeRect.gameObject.SetActive(false);
    }

    public void ShowIntroBanner()
    {
        if (introBannerObj == null || introBannerGroup == null) return;
        if (introCoroutine != null) StopCoroutine(introCoroutine);
        introCoroutine = StartCoroutine(IntroBannerRoutine());
    }

    IEnumerator IntroBannerRoutine()
    {
        introBannerObj.SetActive(true);
        introBannerGroup.alpha = 1f;
        float dur = objectiveData != null ? Mathf.Max(1.5f, objectiveData.introBannerDuration) : 4.0f;
        yield return new WaitForSecondsRealtime(dur);

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime * 2.5f;
            introBannerGroup.alpha = 1f - Mathf.Clamp01(t);
            yield return null;
        }
        introBannerObj.SetActive(false);
    }

    string GetObjectiveLine(Stage stage)
    {
        if (missingKeycardState && stage == Stage.InsertKeycard)
            return objectiveData != null ? objectiveData.findKeycardObjective : "Find the highway keycard in Apartment Block";

        switch (stage)
        {
            case Stage.ReachControlBooth:
                return objectiveData != null ? objectiveData.reachBoothText : "Reach the control booth";
            case Stage.InsertKeycard:
                return objectiveData != null ? objectiveData.insertKeycardText : "Insert the highway keycard";
            case Stage.StartGenerator:
                return objectiveData != null ? objectiveData.startGeneratorText : "Start the generator";
            case Stage.RaiseBarrier:
                return objectiveData != null ? objectiveData.raiseBarrierText : "Raise the barrier";
            case Stage.RunToVan:
                return objectiveData != null ? objectiveData.runToVanText : "Run back to the van!";
            default:
                return "";
        }
    }

    void UpdateObjectiveText(bool animate, string completedPrev)
    {
        if (objectiveLineText == null) return;
        if (currentStage == Stage.Completed)
        {
            if (objectivePanelRect != null) objectivePanelRect.gameObject.SetActive(false);
            return;
        }

        objectiveLineText.text = GetObjectiveLine(currentStage);

        if (animate && gameObject.activeInHierarchy)
        {
            if (animObjectiveCoroutine != null) StopCoroutine(animObjectiveCoroutine);
            animObjectiveCoroutine = StartCoroutine(ObjectiveTransitionRoutine(completedPrev));
        }
    }

    IEnumerator ObjectiveTransitionRoutine(string completedPrev)
    {
        if (completedLineText != null && !string.IsNullOrEmpty(completedPrev))
        {
            completedLineText.text = "[v] " + completedPrev;
            completedLineText.gameObject.SetActive(true);
        }

        if (objectivePanelRect != null)
        {
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime * 5f;
                float s = 1f + Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 0.06f;
                objectivePanelRect.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            objectivePanelRect.localScale = Vector3.one;
        }

        if (completedLineText != null && !string.IsNullOrEmpty(completedPrev))
        {
            yield return new WaitForSecondsRealtime(3.0f);
            completedLineText.gameObject.SetActive(false);
        }
    }

    void ShowStatus(string msg, float duration)
    {
        tempStatusMessage = msg;
        tempStatusUntil = Time.time + duration;
    }
}
