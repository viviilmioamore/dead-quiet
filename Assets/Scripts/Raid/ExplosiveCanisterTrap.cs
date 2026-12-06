using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Explosive fuel canister trap (GDD 5.3 AutoService / 5.4).
// Detonates when shot by a bullet or touched by fire: emits a loud SoundWave, deals blast damage,
// spawns a FireZone (DoT to zombies and player), and chain-ignites nearby canisters.
// All tunable values come from TrapData.
public class ExplosiveCanisterTrap : MonoBehaviour
{
    public TrapData data;
    [Tooltip("Circle sprite used for the spawned FireZone")]
    public Sprite fireCircleSprite;

    bool detonated;
    bool pendingDetonation;

    public bool IsDetonated => detonated;

    public void DetonateDelayed(float delay)
    {
        if (detonated || pendingDetonation) return;
        pendingDetonation = true;
        StartCoroutine(DetonateAfter(delay));
    }

    IEnumerator DetonateAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        Detonate();
    }

    public void Detonate()
    {
        if (detonated || data == null) return;
        detonated = true;
        pendingDetonation = false;

        Vector2 pos = transform.position;
        SoundSystem.Emit(pos, data.noiseRadius);
        VFXManager.Instance.Play("trap_explosion", pos, Quaternion.identity);

        // Instant blast damage
        Collider2D[] hits = Physics2D.OverlapCircleAll(pos, data.explosionRadius);
        var hitZombies = new HashSet<ZombieHealth>();
        bool hitPlayer = false;

        foreach (Collider2D col in hits)
        {
            if (col == null || col.gameObject == gameObject) continue;

            var zh = col.GetComponent<ZombieHealth>() ?? col.GetComponentInParent<ZombieHealth>();
            if (zh != null && !zh.IsDead && hitZombies.Add(zh) && data.explosionDamageZombie > 0f)
            {
                zh.TakeDamage(data.explosionDamageZombie);
            }

            if (!hitPlayer && data.explosionDamagePlayer > 0f)
            {
                var ph = col.GetComponent<PlayerHealth>() ?? col.GetComponentInParent<PlayerHealth>();
                if (ph != null)
                {
                    hitPlayer = true;
                    ph.TakeDamage(data.explosionDamagePlayer);
                }
            }

            var other = col.GetComponent<ExplosiveCanisterTrap>() ?? col.GetComponentInParent<ExplosiveCanisterTrap>();
            if (other != null && other != this && !other.IsDetonated)
            {
                other.DetonateDelayed(0.15f);
            }
        }

        // Spawn burning FireZone
        FireZone.Spawn(pos, data, fireCircleSprite);

        PlayerInventory inv = PlayerInventory.Instance;
        if (inv != null && !string.IsNullOrEmpty(data.firedMessage)) inv.Notify(data.firedMessage);

        Debug.Log("[ExplosiveCanister] " + data.displayName + " exploded, noise " + data.noiseRadius + " m");
        Destroy(gameObject);
    }

    void OnDrawGizmosSelected()
    {
        if (data == null) return;
        Gizmos.color = new Color(1f, 0.35f, 0.05f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, data.explosionRadius);
        Gizmos.color = new Color(1f, 0.7f, 0.1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, data.fireRadius);
    }
}
