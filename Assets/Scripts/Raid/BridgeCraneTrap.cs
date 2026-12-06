using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Overhead bridge crane moving along rails with rhythmic pauses (GDD 5.3 / 5.4).
// Deals damage + 15m noise on contact. Can also be triggered manually from Dispatch CraneLever
// to drop a heavy container onto dropTarget (25m noise + area crush to player and zombies).
public class BridgeCraneTrap : MonoBehaviour
{
    public TrapData data;
    [Tooltip("Rail axis direction (normalized)")]
    public Vector2 railAxis = Vector2.right;
    [Tooltip("Moving carriage + hook transform")]
    public Transform carriageTransform;
    [Tooltip("Target position where manual lever drops the container")]
    public Transform dropTarget;
    [Tooltip("Visual object representing the dropped container (initially inactive)")]
    public GameObject droppedContainerVisual;

    readonly Dictionary<int, float> hitCooldowns = new Dictionary<int, float>();
    bool dropTriggered;
    bool dropping;
    float cycleTimer;

    public bool HasDroppedContainer => dropTriggered;

    void Awake()
    {
        if (droppedContainerVisual != null) droppedContainerVisual.SetActive(false);
    }

    void Update()
    {
        if (data == null || carriageTransform == null || dropping) return;

        float travelHalf = Mathf.Max(0.8f, data.swingPeriod * 0.5f);
        float pause = Mathf.Max(0.2f, data.cranePauseSeconds);
        float fullCycle = (travelHalf + pause) * 2f;
        cycleTimer = (cycleTimer + Time.deltaTime) % fullCycle;

        float norm; // -1 .. +1
        if (cycleTimer < travelHalf)
        {
            norm = Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, cycleTimer / travelHalf));
        }
        else if (cycleTimer < travelHalf + pause)
        {
            norm = 1f;
        }
        else if (cycleTimer < travelHalf * 2f + pause)
        {
            float t = (cycleTimer - travelHalf - pause) / travelHalf;
            norm = Mathf.Lerp(1f, -1f, Mathf.SmoothStep(0f, 1f, t));
        }
        else
        {
            norm = -1f;
        }

        Vector2 axis = railAxis.sqrMagnitude > 0.001f ? railAxis.normalized : Vector2.right;
        carriageTransform.position = transform.position + (Vector3)(axis * (norm * data.swingAmplitude));

        // Only deal contact damage while moving (during pause player can safely cross!)
        bool isPaused = (cycleTimer >= travelHalf && cycleTimer < travelHalf + pause) ||
                        (cycleTimer >= travelHalf * 2f + pause);
        if (!isPaused) CheckImpact(carriageTransform.position);
    }

    void CheckImpact(Vector2 center)
    {
        float r = Mathf.Max(0.5f, data.swingHitRadius);
        float cd = Mathf.Max(0.2f, data.swingHitCooldown);
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, r);

        foreach (var col in hits)
        {
            if (col == null) continue;

            var ph = col.GetComponent<PlayerHealth>() ?? col.GetComponentInParent<PlayerHealth>();
            if (ph != null && CanHit(ph.GetInstanceID(), cd))
            {
                if (data.damage > 0f) ph.TakeDamage(data.damage);
                EmitImpact(center, true);
                continue;
            }

            var zh = col.GetComponent<ZombieHealth>() ?? col.GetComponentInParent<ZombieHealth>();
            if (zh != null && !zh.IsDead && CanHit(zh.GetInstanceID(), cd))
            {
                if (data.zombieDamage > 0f) zh.TakeDamage(data.zombieDamage);
                EmitImpact(center, false);
            }
        }
    }

    bool CanHit(int id, float cd)
    {
        if (hitCooldowns.TryGetValue(id, out float next) && Time.time < next) return false;
        hitCooldowns[id] = Time.time + cd;
        return true;
    }

    void EmitImpact(Vector2 pos, bool hitPlayer)
    {
        SoundSystem.Emit(pos, data.noiseRadius);
        VFXManager.Instance.Play("hit_metal", pos, Quaternion.identity);
        VFXManager.Instance.Play("trap_debris_dust", pos, Quaternion.identity);
        if (hitPlayer && PlayerInventory.Instance != null && !string.IsNullOrEmpty(data.firedMessage))
            PlayerInventory.Instance.Notify(data.firedMessage);
    }

    public void TriggerManualContainerDrop()
    {
        if (dropTriggered || dropping || data == null) return;
        dropTriggered = true;
        StartCoroutine(DropRoutine());
    }

    IEnumerator DropRoutine()
    {
        dropping = true;
        Vector3 targetPos = dropTarget != null ? dropTarget.position : transform.position;
        Vector3 startPos = carriageTransform != null ? carriageTransform.position : transform.position;

        // Move crane carriage over target
        float moveDur = 0.75f;
        float t = 0f;
        while (t < moveDur)
        {
            t += Time.deltaTime;
            if (carriageTransform != null)
                carriageTransform.position = Vector3.Lerp(startPos, targetPos, Mathf.Clamp01(t / moveDur));
            yield return null;
        }

        // Drop container with 25m SoundWave, VFX, and area crush damage
        if (droppedContainerVisual != null)
        {
            droppedContainerVisual.transform.position = targetPos;
            droppedContainerVisual.SetActive(true);
        }

        float dropNoise = Mathf.Max(data.noiseRadius, data.craneDropNoiseRadius);
        SoundSystem.Emit(targetPos, dropNoise);
        VFXManager.Instance.Play("trap_debris_dust", targetPos, Quaternion.identity);
        VFXManager.Instance.Play("hit_metal", targetPos, Quaternion.identity);
        CameraFollow.Shake(0.32f, 0.25f);

        float crushR = Mathf.Max(1.5f, data.craneDropCrushRadius);
        Collider2D[] hits = Physics2D.OverlapCircleAll(targetPos, crushR);
        var hitZombies = new HashSet<ZombieHealth>();
        bool hitPlayer = false;
        foreach (var col in hits)
        {
            if (col == null) continue;
            var zh = col.GetComponent<ZombieHealth>() ?? col.GetComponentInParent<ZombieHealth>();
            if (zh != null && !zh.IsDead && hitZombies.Add(zh))
                zh.TakeDamage(Mathf.Max(220f, data.zombieDamage));

            if (!hitPlayer)
            {
                var ph = col.GetComponent<PlayerHealth>() ?? col.GetComponentInParent<PlayerHealth>();
                if (ph != null) { hitPlayer = true; ph.TakeDamage(Mathf.Max(55f, data.damage)); }
            }
        }

        if (PlayerInventory.Instance != null)
            PlayerInventory.Instance.Notify("Crane dropped a container! (noise " + Mathf.RoundToInt(dropNoise) + "m)");

        if (PathfindingGrid.Instance != null) PathfindingGrid.Instance.BuildGrid();
        dropping = false;
    }
}
