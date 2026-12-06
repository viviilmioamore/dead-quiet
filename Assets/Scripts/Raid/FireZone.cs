using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Burning fire zone spawned by an ExplosiveCanisterTrap.
// Deals damage over time to both zombies and the player, and ignites nearby canisters.
// All tunable values (duration, radius, tick interval, damage) come from TrapData.
public class FireZone : MonoBehaviour
{
    public TrapData data;

    SpriteRenderer sr;
    Light2D fireLight;
    float elapsed;
    float nextTick;

    public static FireZone Spawn(Vector2 position, TrapData data, Sprite circleSprite)
    {
        var go = new GameObject("FireZone");
        go.transform.position = position;
        var zone = go.AddComponent<FireZone>();
        zone.data = data;
        zone.BuildVisual(circleSprite);
        return zone;
    }

    void BuildVisual(Sprite circleSprite)
    {
        float radius = data != null ? data.fireRadius : 2.6f;
        Color col = data != null ? data.fireColor : new Color(1f, 0.42f, 0.08f, 0.65f);

        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = circleSprite;
        sr.color = col;
        sr.sortingOrder = 3;

        Vector2 ss = circleSprite != null ? (Vector2)circleSprite.bounds.size : Vector2.one;
        float diam = radius * 2f;
        transform.localScale = new Vector3(diam / ss.x, diam / ss.y, 1f);

        fireLight = gameObject.AddComponent<Light2D>();
        fireLight.lightType = Light2D.LightType.Point;
        fireLight.color = new Color(1f, 0.52f, 0.15f, 1f);
        fireLight.intensity = 1.15f;
        fireLight.pointLightOuterRadius = radius * 2.2f;
        fireLight.pointLightInnerRadius = radius * 0.4f;
        fireLight.shadowsEnabled = false;
    }

    void Update()
    {
        if (data == null)
        {
            Destroy(gameObject);
            return;
        }

        elapsed += Time.deltaTime;
        float duration = Mathf.Max(0.5f, data.fireDuration);
        if (elapsed >= duration)
        {
            Destroy(gameObject);
            return;
        }

        // Flicker visual & light
        float remainingFrac = 1f - (elapsed / duration);
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 16f);
        if (sr != null)
        {
            Color c = data.fireColor;
            c.a = data.fireColor.a * Mathf.Clamp01(remainingFrac * 2f) * pulse;
            sr.color = c;
        }
        if (fireLight != null)
        {
            fireLight.intensity = 1.15f * Mathf.Clamp01(remainingFrac * 2f) * pulse;
        }

        if (Time.time >= nextTick)
        {
            nextTick = Time.time + Mathf.Max(0.1f, data.fireTickInterval);
            VFXManager.Instance.Play("trap_fire_embers", transform.position, Quaternion.identity);
            ApplyFireTick();
        }
    }

    void ApplyFireTick()
    {
        float radius = data.fireRadius;
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, radius);
        var hitZombies = new HashSet<ZombieHealth>();
        bool hitPlayer = false;

        foreach (Collider2D col in hits)
        {
            if (col == null) continue;

            var zh = col.GetComponent<ZombieHealth>() ?? col.GetComponentInParent<ZombieHealth>();
            if (zh != null && !zh.IsDead && hitZombies.Add(zh) && data.fireDamagePerTickZombie > 0f)
            {
                zh.TakeDamage(data.fireDamagePerTickZombie);
            }

            if (!hitPlayer && data.fireDamagePerTickPlayer > 0f)
            {
                var ph = col.GetComponent<PlayerHealth>() ?? col.GetComponentInParent<PlayerHealth>();
                if (ph != null)
                {
                    hitPlayer = true;
                    ph.TakeDamage(data.fireDamagePerTickPlayer);
                }
            }

            var canister = col.GetComponent<ExplosiveCanisterTrap>() ?? col.GetComponentInParent<ExplosiveCanisterTrap>();
            if (canister != null && !canister.IsDetonated)
            {
                canister.DetonateDelayed(0.15f);
            }
        }
    }
}
