using System.Collections.Generic;
using UnityEngine;

// Moving crane load trap (GDD 5.4): swings rhythmically back and forth along swingAxis.
// Damages both player and zombies on impact, emits a 15m SoundWave, and plays metal/dust VFX.
// All rhythm, damage, and noise values live in TrapData.
public class SwingingCraneTrap : MonoBehaviour
{
    public TrapData data;
    [Tooltip("World-space swing direction (normalized)")]
    public Vector2 swingAxis = Vector2.right;
    [Tooltip("Initial phase offset in radians")]
    public float phaseOffset = 0f;
    [Tooltip("Child transform representing the swinging load & hook")]
    public Transform loadTransform;

    readonly Dictionary<int, float> hitCooldowns = new Dictionary<int, float>();
    float prevSin;
    bool crossedPeak;

    void Update()
    {
        if (data == null || loadTransform == null) return;

        float period = Mathf.Max(0.8f, data.swingPeriod);
        float amp = Mathf.Max(0.5f, data.swingAmplitude);
        float phase = (Time.time / period) * Mathf.PI * 2f + phaseOffset;
        float s = Mathf.Sin(phase);

        Vector2 axis = swingAxis.sqrMagnitude > 0.001f ? swingAxis.normalized : Vector2.right;
        Vector3 worldOffset = new Vector3(axis.x * s * amp, axis.y * s * amp, 0f);
        loadTransform.position = transform.position + worldOffset;

        // Slight visual tilt matching swing velocity
        float vel = Mathf.Cos(phase);
        loadTransform.localRotation = Quaternion.Euler(0f, 0f, -vel * 10f);

        // Periodic loud metallic creak at swing extremes when player is nearby
        if (Mathf.Abs(s) > 0.985f && !crossedPeak)
        {
            crossedPeak = true;
            if (PlayerInventory.Instance != null &&
                Vector2.Distance(PlayerInventory.Instance.transform.position, loadTransform.position) <= 18f)
            {
                SoundSystem.Emit(loadTransform.position, data.noiseRadius);
            }
        }
        else if (Mathf.Abs(s) < 0.85f)
        {
            crossedPeak = false;
        }
        prevSin = s;

        CheckImpact(loadTransform.position);
    }

    void CheckImpact(Vector2 center)
    {
        float radius = Mathf.Max(0.4f, data.swingHitRadius);
        float cooldown = Mathf.Max(0.2f, data.swingHitCooldown);
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, radius);

        foreach (Collider2D col in hits)
        {
            if (col == null) continue;

            // Player impact
            var ph = col.GetComponent<PlayerHealth>() ?? col.GetComponentInParent<PlayerHealth>();
            if (ph != null && CanHit(ph.GetInstanceID(), cooldown))
            {
                if (data.damage > 0f) ph.TakeDamage(data.damage);
                OnImpact(center, true);
                continue;
            }

            // Zombie impact
            var zh = col.GetComponent<ZombieHealth>() ?? col.GetComponentInParent<ZombieHealth>();
            if (zh != null && !zh.IsDead && CanHit(zh.GetInstanceID(), cooldown))
            {
                if (data.zombieDamage > 0f) zh.TakeDamage(data.zombieDamage);
                OnImpact(center, false);
            }
        }
    }

    bool CanHit(int id, float cooldown)
    {
        if (hitCooldowns.TryGetValue(id, out float next) && Time.time < next) return false;
        hitCooldowns[id] = Time.time + cooldown;
        return true;
    }

    void OnImpact(Vector2 pos, bool hitPlayer)
    {
        SoundSystem.Emit(pos, data.noiseRadius);
        VFXManager.Instance.Play("hit_metal", pos, Quaternion.identity);
        VFXManager.Instance.Play("trap_debris_dust", pos, Quaternion.identity);
        if (hitPlayer && PlayerInventory.Instance != null && !string.IsNullOrEmpty(data.firedMessage))
        {
            PlayerInventory.Instance.Notify(data.firedMessage);
        }
    }

    void OnDrawGizmosSelected()
    {
        Vector2 axis = swingAxis.sqrMagnitude > 0.001f ? swingAxis.normalized : Vector2.right;
        float amp = data != null ? data.swingAmplitude : 4.5f;
        float r = data != null ? data.swingHitRadius : 1.35f;
        Vector3 a = transform.position - (Vector3)(axis * amp);
        Vector3 b = transform.position + (Vector3)(axis * amp);
        Gizmos.color = Color.red;
        Gizmos.DrawLine(a, b);
        Gizmos.DrawWireSphere(a, r);
        Gizmos.DrawWireSphere(b, r);
    }
}
