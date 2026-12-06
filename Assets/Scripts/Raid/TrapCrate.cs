using UnityEngine;

// Decoy / trap crate (GDD 5.3): looks like a normal crate, but opening it causes it to collapse loudly (12m SoundWave).
// Some crates are empty decoys; others may drop a small item from optionalLoot.
public class TrapCrate : MonoBehaviour
{
    public TrapData data;
    [Tooltip("Optional single item salvaged from the collapsed crate (null = empty decoy)")]
    public ItemData optionalItem;

    SpriteRenderer sr;
    bool triggered;
    bool near;
    bool needRelease;
    float progress;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        near = false;
        if (triggered || data == null) return;
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null) return;

        near = Vector2.Distance(transform.position, inv.transform.position) <= data.disarmRange;
        if (!KeyInput.InteractHeld())
        {
            needRelease = false;
            progress = 0f;
            return;
        }
        if (!near || needRelease) { progress = 0f; return; }

        float hold = Mathf.Max(0.3f, data.disarmHoldTime);
        progress += Time.deltaTime;
        if (progress >= hold)
        {
            Collapse(inv);
        }
    }

    void Collapse(PlayerInventory inv)
    {
        triggered = true;
        needRelease = true;
        progress = 0f;

        SoundSystem.Emit(transform.position, data.noiseRadius);
        VFXManager.Instance.Play("hit_wood", transform.position, Quaternion.identity);
        VFXManager.Instance.Play("trap_debris_dust", transform.position, Quaternion.identity);

        if (sr != null) sr.color = data.firedColor;
        var col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;

        if (optionalItem != null && inv.TryAdd(optionalItem, true))
        {
            PlayerInventory.RaiseLooted(optionalItem);
            inv.Notify("Crate collapsed with a crash! Found: " + optionalItem.displayName);
        }
        else
        {
            inv.Notify(!string.IsNullOrEmpty(data.firedMessage) ? data.firedMessage : "Booby-trapped crate crashed! (empty)");
        }
    }

    void OnGUI()
    {
        if (triggered || !near || data == null || Camera.main == null) return;
        if (progress > 0f)
        {
            Vector3 sp = Camera.main.WorldToScreenPoint(transform.position);
            float s = UIStyleHelper.Scale;
            float bw = 150f * s, bh = 16f * s;
            PlayerInventory.DrawProgressBar(new Rect(sp.x - bw * 0.5f, Screen.height - sp.y - 48f * s, bw, bh),
                progress / Mathf.Max(0.3f, data.disarmHoldTime));
        }
        else
        {
            UIStyleHelper.DrawWorldPrompt(transform.position, "Hold [E] — Search Crate", 46f);
        }
    }
}
