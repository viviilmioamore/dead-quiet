using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Falling shelf trap (GDD 5.4): tips over when pushed (E or sprinting bump) or when a gunshot fires nearby.
// Emits a SoundWave (20 m) and crushes everyone in the fall zone, including zombies and the player.
// All tunable values come from TrapData.
public class FallingShelfTrap : MonoBehaviour, IHearSound
{
    public TrapData data;
    [Tooltip("Standing shelf footprint in meters")]
    public Vector2 shelfSize = new Vector2(5.5f, 1.0f);
    [Tooltip("World-space direction the shelf falls toward (normalized)")]
    public Vector2 fallDirection = Vector2.down;
    [Tooltip("Child visual transform scaled to shelfSize")]
    public Transform visual;

    SpriteRenderer visualRenderer;
    BoxCollider2D solidCollider;
    ShadowCaster2D shadowCaster;

    bool fallen;
    bool nearForPush;

    public bool HasFallen => fallen;
    public Vector2 ListenerPosition => transform.position;

    void Awake()
    {
        solidCollider = GetComponent<BoxCollider2D>();
        shadowCaster = GetComponent<ShadowCaster2D>();

        if (visual != null)
        {
            visualRenderer = visual.GetComponent<SpriteRenderer>();
            Vector2 ss = visualRenderer != null && visualRenderer.sprite != null
                ? (Vector2)visualRenderer.sprite.bounds.size : Vector2.one;
            visual.localPosition = Vector3.zero;
            visual.localScale = new Vector3(shelfSize.x / ss.x, shelfSize.y / ss.y, 1f);
            if (data != null && visualRenderer != null) visualRenderer.color = data.idleColor;
        }

        if (solidCollider != null)
        {
            solidCollider.size = shelfSize;
        }
    }

    void OnEnable()
    {
        SoundSystem.RegisterListener(this);
    }

    void OnDisable()
    {
        SoundSystem.UnregisterListener(this);
    }

    void Update()
    {
        nearForPush = false;
        if (fallen || data == null) return;

        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null) return;

        Vector2 p = inv.transform.position;
        Vector2 local = transform.InverseTransformPoint(p);
        Vector2 clamped = new Vector2(
            Mathf.Clamp(local.x, -shelfSize.x * 0.5f, shelfSize.x * 0.5f),
            Mathf.Clamp(local.y, -shelfSize.y * 0.5f, shelfSize.y * 0.5f));
        Vector2 closest = transform.TransformPoint(clamped);

        float dist = Vector2.Distance(p, closest);
        nearForPush = dist <= data.disarmRange;

        if (nearForPush && KeyInput.InteractPressed())
        {
            TriggerFall();
        }
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (fallen || data == null || collision.collider == null) return;
        PlayerController pc = collision.collider.GetComponent<PlayerController>();
        if (pc != null && pc.CurrentMode == PlayerController.MovementMode.Sprint)
        {
            TriggerFall();
        }
    }

    public void OnHearSound(Vector2 soundOrigin, float soundRadius)
    {
        if (fallen || data == null) return;
        if (soundRadius < data.gunshotMinSoundRadius) return;
        if (Vector2.Distance(soundOrigin, transform.position) <= data.gunshotTriggerDistance)
        {
            TriggerFall();
        }
    }

    public void TriggerFall()
    {
        if (fallen || data == null) return;
        fallen = true;
        nearForPush = false;

        Vector2 dir = fallDirection.sqrMagnitude > 0.001f ? fallDirection.normalized : Vector2.down;
        Vector2 fallCenter = (Vector2)transform.position + dir * (data.fallDistance * 0.5f);

        SoundSystem.Emit(fallCenter, data.noiseRadius);
        VFXManager.Instance.Play("trap_debris_dust", fallCenter, Quaternion.identity);
        ApplyCrushDamage(fallCenter);

        if (solidCollider != null) solidCollider.enabled = false;
        if (shadowCaster != null) shadowCaster.enabled = false;

        PlayerInventory inv = PlayerInventory.Instance;
        if (inv != null && !string.IsNullOrEmpty(data.firedMessage)) inv.Notify(data.firedMessage);

        StartCoroutine(FallAnimation(dir));
        Debug.Log("[FallingShelf] " + data.displayName + " fell, noise " + data.noiseRadius + " m");
    }

    void ApplyCrushDamage(Vector2 fallCenter)
    {
        Vector2 boxSize = data.crushZoneSize;
        Collider2D[] hits = Physics2D.OverlapBoxAll(fallCenter, boxSize, transform.eulerAngles.z);
        var hitZombies = new HashSet<ZombieHealth>();
        bool hitPlayer = false;

        foreach (Collider2D col in hits)
        {
            if (col == null) continue;

            ZombieHealth zh = col.GetComponent<ZombieHealth>();
            if (zh == null) zh = col.GetComponentInParent<ZombieHealth>();
            if (zh != null && !zh.IsDead && hitZombies.Add(zh))
            {
                zh.TakeDamage(data.zombieDamage);
            }

            if (!hitPlayer && data.damage > 0f)
            {
                PlayerHealth ph = col.GetComponent<PlayerHealth>();
                if (ph == null) ph = col.GetComponentInParent<PlayerHealth>();
                if (ph != null)
                {
                    hitPlayer = true;
                    ph.TakeDamage(data.damage);
                }
            }
        }
    }

    IEnumerator FallAnimation(Vector2 dir)
    {
        if (visual == null) yield break;
        float dur = Mathf.Max(0.05f, data.fallDuration);
        Vector3 startPos = visual.localPosition;
        Vector3 localDir = transform.InverseTransformDirection(dir);
        Vector3 endPos = startPos + localDir * (data.fallDistance * 0.5f);
        Vector3 startScale = visual.localScale;
        Vector3 endScale = new Vector3(startScale.x, startScale.y * 1.45f, 1f);

        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            visual.localPosition = Vector3.Lerp(startPos, endPos, k);
            visual.localScale = Vector3.Lerp(startScale, endScale, k);
            yield return null;
        }

        if (visualRenderer != null)
        {
            visualRenderer.color = data.firedColor;
            visualRenderer.sortingOrder = 1;
        }
    }

    void OnGUI()
    {
        if (fallen || !nearForPush || data == null || Camera.main == null) return;
        string prompt = !string.IsNullOrEmpty(data.pushPrompt) ? data.pushPrompt : "[E] Push Shelf";
        UIStyleHelper.DrawWorldPrompt(transform.position, prompt, 42f);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.8f);
        Vector2 dir = fallDirection.sqrMagnitude > 0.001f ? fallDirection.normalized : Vector2.down;
        float dist = data != null ? data.fallDistance : 2f;
        Vector2 zone = data != null ? data.crushZoneSize : new Vector2(5.5f, 2.2f);
        Gizmos.DrawWireCube((Vector2)transform.position + dir * (dist * 0.5f), zone);
    }
}
