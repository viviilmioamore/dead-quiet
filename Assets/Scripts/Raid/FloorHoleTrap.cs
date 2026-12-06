using UnityEngine;

// Slab floor hole trap (GDD 5.4): stepping into an unbridged hole drops the player to the lower level
// (or dropTarget position), deals fall damage, emits an 8m SoundWave, and bursts dust VFX.
// Visible by its dark edge and periodic crumbling dust puffs; bypassed using wooden plank bridges.
public class FloorHoleTrap : MonoBehaviour
{
    public TrapData data;
    [Tooltip("Hole opening size in meters")]
    public Vector2 size = new Vector2(2.6f, 2.2f);
    [Tooltip("Optional lower-level landing transform; if null, nudges player slightly off the hole")]
    public Transform dropTarget;
    [Tooltip("Child visual transform")]
    public Transform visual;

    float nextTriggerTime;
    float nextDustTime;

    void Awake()
    {
        if (visual != null)
        {
            var sr = visual.GetComponent<SpriteRenderer>();
            Vector2 ss = sr != null && sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
            visual.localPosition = Vector3.zero;
            visual.localScale = new Vector3(size.x / ss.x, size.y / ss.y, 1f);
            if (data != null && sr != null) sr.color = data.idleColor;
        }
        nextDustTime = Time.time + Random.Range(0.5f, 2.5f);
    }

    void Update()
    {
        if (data == null) return;

        // Ambient crumbling dust hint when player is reasonably close
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null) return;

        Vector2 playerPos = inv.transform.position;
        if (data.holeDustInterval > 0.2f && Time.time >= nextDustTime)
        {
            if (Vector2.Distance(playerPos, transform.position) <= 14f)
            {
                VFXManager.Instance.Play("trap_debris_dust", transform.position, Quaternion.identity);
            }
            nextDustTime = Time.time + data.holeDustInterval + Random.Range(-0.5f, 0.7f);
        }

        if (Time.time < nextTriggerTime) return;

        Vector2 local = transform.InverseTransformPoint(playerPos);
        bool inside = Mathf.Abs(local.x) <= size.x * 0.44f && Mathf.Abs(local.y) <= size.y * 0.44f;
        if (!inside) return;

        nextTriggerTime = Time.time + Mathf.Max(0.8f, data.rearmDelay);

        // Emit noise & VFX
        Vector2 dropPos = dropTarget != null
            ? (Vector2)dropTarget.position
            : (Vector2)transform.position + Vector2.down * (size.y * 0.85f);

        SoundSystem.Emit(dropPos, data.noiseRadius);
        VFXManager.Instance.Play(string.IsNullOrEmpty(data.vfxId) ? "trap_debris_dust" : data.vfxId, dropPos, Quaternion.identity);

        // Teleport/drop player to lower level landing point
        var rb = inv.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.position = dropPos;
            rb.linearVelocity = Vector2.zero;
        }
        inv.transform.position = new Vector3(dropPos.x, dropPos.y, inv.transform.position.z);

        // Apply fall damage
        if (data.damage > 0f)
        {
            var health = inv.GetComponent<PlayerHealth>();
            if (health != null) health.TakeDamage(data.damage);
        }

        if (!string.IsNullOrEmpty(data.firedMessage))
            inv.Notify(data.firedMessage);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.8f, 0.3f, 0.1f, 0.85f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(size.x, size.y, 0.1f));
        if (dropTarget != null)
        {
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(transform.position, dropTarget.position);
        }
    }
}
