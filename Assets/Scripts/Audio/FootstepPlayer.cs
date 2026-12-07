using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Plays surface-aware footsteps for Player and Zombies via AudioManager.
/// Supports both Animation Events (OnFootstepAnimEvent) and velocity-synced timing.
/// Never emits SoundWave (audio-only feedback); crouch is quieter, sprint louder & faster,
/// and zombie footsteps attenuate by distance to player.
/// </summary>
public class FootstepPlayer : MonoBehaviour
{
    public SurfaceData surfaceData;

    Rigidbody2D rb;
    PlayerController playerCtrl;
    ZombieController zombieCtrl;
    float stepTimer;
    float nextBreathTime;
    Tilemap cachedFloorMap;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToCharactersOnLoad()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AttachAll();
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) => AttachAll();

    static void AttachAll()
    {
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null && pc.GetComponent<FootstepPlayer>() == null)
            pc.gameObject.AddComponent<FootstepPlayer>();

        foreach (var zc in FindObjectsByType<ZombieController>(FindObjectsSortMode.None))
            if (zc != null && zc.GetComponent<FootstepPlayer>() == null)
                zc.gameObject.AddComponent<FootstepPlayer>();
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        playerCtrl = GetComponent<PlayerController>();
        zombieCtrl = GetComponent<ZombieController>();
        if (surfaceData == null)
            surfaceData = Resources.Load<SurfaceData>("Audio/SurfaceData_Default");
    }

    void Update()
    {
        if (rb == null) return;
        float speed = rb.linearVelocity.magnitude;
        if (speed < 0.25f)
        {
            stepTimer = 0f;
            return;
        }

        float interval = GetStepInterval();
        stepTimer += Time.deltaTime;
        if (stepTimer >= interval)
        {
            stepTimer = 0f;
            PlayStep();
        }

        // Player sprint breath cue when sprinting at low stamina
        if (playerCtrl != null && playerCtrl.CurrentMode == PlayerController.MovementMode.Sprint
            && playerCtrl.Config != null && playerCtrl.CurrentStamina < playerCtrl.Config.MaxStamina * 0.35f
            && Time.time >= nextBreathTime)
        {
            nextBreathTime = Time.time + 2.4f;
            AudioManager.Instance.Play("sprint_breath");
        }
    }

    /// <summary>Optional hook for Animation Clips to trigger a step directly on foot-plant frame.</summary>
    public void OnFootstepAnimEvent()
    {
        stepTimer = 0f;
        PlayStep();
    }

    float GetStepInterval()
    {
        if (playerCtrl != null)
        {
            if (playerCtrl.CurrentMode == PlayerController.MovementMode.Crouch)
                return surfaceData != null ? surfaceData.crouchStepInterval : 0.62f;
            if (playerCtrl.CurrentMode == PlayerController.MovementMode.Sprint)
                return surfaceData != null ? surfaceData.sprintStepInterval : 0.27f;
            return surfaceData != null ? surfaceData.walkStepInterval : 0.42f;
        }
        return surfaceData != null ? surfaceData.zombieStepInterval : 0.55f;
    }

    void PlayStep()
    {
        if (AudioManager.Instance == null) return;

        // Armored zombies play heavy metallic step
        if (zombieCtrl != null)
        {
            if (zombieCtrl.Config is EnemyData ed && ed.FrontalArmorDamageMultiplier < 0.99f)
            {
                AudioManager.Instance.Play("zombie_armored_step", transform.position, 8f);
                return;
            }
            SurfaceType zSurf = DetectSurface();
            string zId = surfaceData != null ? surfaceData.GetEventId(zSurf) : "step_concrete";
            float maxDist = surfaceData != null ? surfaceData.zombieMaxAudibleDistance : 16f;
            AudioManager.Instance.Play(zId, transform.position, maxDist * 0.65f);
            return;
        }

        // Player footsteps
        if (playerCtrl != null)
        {
            if (playerCtrl.CurrentMode == PlayerController.MovementMode.Crouch)
            {
                float r = surfaceData != null ? surfaceData.crouchAudioRadius : 2f;
                AudioManager.Instance.Play("crouch_step", transform.position, r);
                return;
            }

            SurfaceType surf = DetectSurface();
            string id = surfaceData != null ? surfaceData.GetEventId(surf) : "step_concrete";
            float rad = playerCtrl.CurrentMode == PlayerController.MovementMode.Sprint
                ? (surfaceData != null ? surfaceData.sprintAudioRadius : 11f)
                : (surfaceData != null ? surfaceData.walkAudioRadius : 6f);
            AudioManager.Instance.Play(id, transform.position, rad);
        }
    }

    SurfaceType DetectSurface()
    {
        // 1. Check overlapping SurfaceMarker triggers/colliders
        var hits = Physics2D.OverlapPointAll(transform.position);
        for (int i = 0; i < hits.Length; i++)
        {
            var marker = hits[i].GetComponent<SurfaceMarker>();
            if (marker != null) return marker.surfaceType;
        }

        // 2. Check Floor Tilemap tile name heuristic
        if (cachedFloorMap == null)
        {
            var floorGo = GameObject.Find("Floor");
            if (floorGo != null) cachedFloorMap = floorGo.GetComponent<Tilemap>();
        }
        if (cachedFloorMap != null)
        {
            var tile = cachedFloorMap.GetTile(cachedFloorMap.WorldToCell(transform.position));
            if (tile != null)
            {
                string n = tile.name.ToLowerInvariant();
                if (n.Contains("grass") || n.Contains("dirt")) return SurfaceType.Grass;
                if (n.Contains("gravel")) return SurfaceType.Gravel;
                if (n.Contains("wood") || n.Contains("plank")) return SurfaceType.Wood;
                if (n.Contains("metal") || n.Contains("grate")) return SurfaceType.Metal;
                if (n.Contains("tile") || n.Contains("marble")) return SurfaceType.Tile;
                if (n.Contains("water") || n.Contains("puddle") || n.Contains("mud")) return SurfaceType.Water;
                if (n.Contains("glass")) return SurfaceType.Glass;
                if (n.Contains("carpet") || n.Contains("rug")) return SurfaceType.Carpet;
            }
        }

        return SurfaceType.Concrete;
    }
}
