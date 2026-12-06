using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Road spike strip trap usable by the player against zombies.
/// Damages and slows zombies crossing the strip and emits a small SoundWave.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class SpikeStripTrap : MonoBehaviour
{
    public BlockpostWaveData config;
    readonly Dictionary<int, float> nextHitTime = new Dictionary<int, float>();

    void Awake()
    {
        var col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (other == null) return;
        var zh = other.GetComponent<ZombieHealth>();
        if (zh == null) zh = other.GetComponentInParent<ZombieHealth>();
        if (zh == null || zh.IsDead) return;

        float slowMult = config != null ? config.spikeStripSlowMultiplier : 0.45f;
        var rb = zh.GetComponent<Rigidbody2D>();
        if (rb != null)
            rb.linearVelocity *= slowMult;

        int id = zh.GetInstanceID();
        float now = Time.time;
        if (nextHitTime.TryGetValue(id, out float allowed) && now < allowed)
            return;

        float cooldown = config != null ? config.spikeStripHitCooldown : 0.9f;
        float damage = config != null ? config.spikeStripDamage : 35f;
        float noise = config != null ? config.spikeStripNoiseRadius : 5f;

        nextHitTime[id] = now + cooldown;
        zh.TakeDamage(damage);

        if (VFXManager.Instance != null)
            VFXManager.Instance.Play("blood_hit", zh.transform.position, Quaternion.identity);

        if (noise > 0.1f)
            SoundSystem.Emit(zh.transform.position, noise);
    }
}
