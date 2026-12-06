using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Railroad signal & runaway freight railcar hazard (GDD 5.3 / 5.4).
// Triggers once when the player approaches the tracks: warns with signal & message, then rolls
// the railcar along the track dealing heavy damage on hit and emitting a 20m SoundWave.
public class RailcarHazardTrap : MonoBehaviour
{
    public TrapData data;
    [Tooltip("Moving railcar visual transform")]
    public Transform railcarTransform;
    [Tooltip("Start and end world X positions along the track")]
    public Vector2 startPos;
    public Vector2 endPos;

    readonly HashSet<int> hitIds = new HashSet<int>();
    bool triggered;
    bool rolling;

    void Awake()
    {
        if (railcarTransform != null)
            railcarTransform.position = new Vector3(startPos.x, startPos.y, 0f);
    }

    void Update()
    {
        if (data == null || triggered) return;
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null) return;

        if (Vector2.Distance(inv.transform.position, transform.position) <= data.railcarTriggerRadius)
        {
            triggered = true;
            StartCoroutine(RunRailcar(inv));
        }
    }

    IEnumerator RunRailcar(PlayerInventory inv)
    {
        if (inv != null)
            inv.Notify("Track alarm! A railcar is rolling down the line!");

        SoundSystem.Emit(transform.position, data.noiseRadius * 0.6f);
        yield return new WaitForSeconds(Mathf.Max(0.5f, data.railcarWarningDelay));

        rolling = true;
        float speed = Mathf.Max(4f, data.railcarSpeed);
        float dist = Vector2.Distance(startPos, endPos);
        float dur = dist / speed;
        float t = 0f;
        float nextNoise = 0f;

        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            Vector2 pos = Vector2.Lerp(startPos, endPos, k);
            if (railcarTransform != null)
                railcarTransform.position = new Vector3(pos.x, pos.y, 0f);

            if (Time.time >= nextNoise)
            {
                SoundSystem.Emit(pos, data.noiseRadius);
                VFXManager.Instance.Play("trap_debris_dust", pos, Quaternion.identity);
                nextNoise = Time.time + 1.1f;
            }

            CheckHit(pos);
            yield return null;
        }

        if (railcarTransform != null)
            railcarTransform.position = new Vector3(endPos.x, endPos.y, 0f);
        rolling = false;
    }

    void CheckHit(Vector2 center)
    {
        Collider2D[] hits = Physics2D.OverlapBoxAll(center, new Vector2(5.2f, 2.5f), 0f);
        foreach (var col in hits)
        {
            if (col == null) continue;
            var ph = col.GetComponent<PlayerHealth>() ?? col.GetComponentInParent<PlayerHealth>();
            if (ph != null && hitIds.Add(ph.GetInstanceID()))
            {
                ph.TakeDamage(data.damage);
                VFXManager.Instance.Play("hit_metal", center, Quaternion.identity);
                if (PlayerInventory.Instance != null && !string.IsNullOrEmpty(data.firedMessage))
                    PlayerInventory.Instance.Notify(data.firedMessage);
                continue;
            }
            var zh = col.GetComponent<ZombieHealth>() ?? col.GetComponentInParent<ZombieHealth>();
            if (zh != null && !zh.IsDead && hitIds.Add(zh.GetInstanceID()))
            {
                zh.TakeDamage(data.zombieDamage);
                VFXManager.Instance.Play("hit_metal", center, Quaternion.identity);
            }
        }
    }
}
