using UnityEngine;
using UnityEngine.Rendering.Universal;

// Locked door (e.g. AutoService Oil Storage).
// Blocks movement and line of sight until unlocked with either a matching Key item or a Lockpick (hold E).
// All tunable timings and items come from TrapData.
public class LockedDoor : MonoBehaviour
{
    public TrapData data;
    [Tooltip("Door slab size in meters")]
    public Vector2 doorSize = new Vector2(1.0f, 2.0f);
    public Transform visual;
    [Tooltip("For electric locks: if true, cutting power opens the door directly; if false, cutting power allows lockpicking")]
    public bool openDirectlyOnPowerCut = true;

    SpriteRenderer sr;
    BoxCollider2D col;
    ShadowCaster2D shadow;

    bool unlocked;
    bool powerCut;
    bool near;
    bool hasKey;
    bool hasLockpick;
    bool hasCrowbar;
    bool needRelease;
    float progress;

    public bool IsUnlocked => unlocked;

    /// <summary>Called by PowerPanel when floor power is cut or restored. Re-enabling power never breaks or re-locks opened doors.</summary>
    public void SetPowerState(bool powered)
    {
        if (data == null || !data.isElectricLock) return;
        powerCut = !powered;
        if (unlocked) return;

        if (powerCut && openDirectlyOnPowerCut)
        {
            unlocked = true;
            if (col != null) col.enabled = false;
            if (shadow != null) shadow.enabled = false;
            if (sr != null) sr.color = data.disarmedColor;
            if (PathfindingGrid.Instance != null) PathfindingGrid.Instance.BuildGrid();
        }
    }

    void Awake()
    {
        col = GetComponent<BoxCollider2D>();
        shadow = GetComponent<ShadowCaster2D>();
        if (col != null) col.size = doorSize;

        if (visual != null)
        {
            sr = visual.GetComponent<SpriteRenderer>();
            Vector2 ss = sr != null && sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
            visual.localScale = new Vector3(doorSize.x / ss.x, doorSize.y / ss.y, 1f);
            if (data != null && sr != null) sr.color = data.idleColor;
        }
    }

    void Update()
    {
        near = false;
        if (unlocked || data == null) return;

        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null) return;

        Vector2 p = inv.transform.position;
        Vector2 local = transform.InverseTransformPoint(p);
        Vector2 clamped = new Vector2(
            Mathf.Clamp(local.x, -doorSize.x * 0.5f, doorSize.x * 0.5f),
            Mathf.Clamp(local.y, -doorSize.y * 0.5f, doorSize.y * 0.5f));
        Vector2 closest = transform.TransformPoint(clamped);

        near = Vector2.Distance(p, closest) <= data.disarmRange;
        hasKey = data.keyItem != null && inv.CountItem(data.keyItem) > 0;
        bool electricBlocked = data.isElectricLock && !powerCut;
        hasLockpick = !electricBlocked && data.disarmItem != null && inv.CountItem(data.disarmItem) > 0;
        hasCrowbar = !electricBlocked && data.crowbarItem != null && inv.CountItem(data.crowbarItem) > 0;

        if (!KeyInput.InteractHeld())
        {
            needRelease = false;
            progress = 0f;
            return;
        }

        bool canForce = !electricBlocked && data.allowForceBreak;
        if (!near || (!hasKey && !hasLockpick && !canForce) || needRelease)
        {
            progress = 0f;
            return;
        }

        float holdTime = GetActiveHoldTime();
        progress += Time.deltaTime;
        if (progress >= holdTime)
        {
            Unlock(inv, hasKey, hasLockpick, hasCrowbar);
        }
    }

    float GetActiveHoldTime()
    {
        if (hasKey) return Mathf.Max(0.1f, data.keyUnlockTime);
        if (hasLockpick) return Mathf.Max(0.2f, data.disarmHoldTime);
        if (hasCrowbar) return Mathf.Max(0.2f, data.crowbarBreakHoldTime);
        return Mathf.Max(0.3f, data.forceBreakHoldTime);
    }

    void Unlock(PlayerInventory inv, bool usedKey, bool usedLockpick, bool usedCrowbar)
    {
        unlocked = true;
        needRelease = true;
        progress = 0f;

        float noise = data.noiseRadius;
        if (usedKey)
        {
            if (data.consumeKey && data.keyItem != null) inv.RemoveOne(data.keyItem);
            inv.Notify(data.displayName + ": unlocked with key");
        }
        else if (usedLockpick)
        {
            if (data.consumeDisarmItem && data.disarmItem != null) inv.RemoveOne(data.disarmItem);
            inv.Notify(data.displayName + ": picked quietly");
        }
        else if (usedCrowbar)
        {
            noise = Mathf.Max(noise, data.crowbarBreakNoiseRadius);
            VFXManager.Instance.Play("hit_wood", transform.position, Quaternion.identity);
            inv.Notify(data.displayName + ": pried open (noise " + Mathf.RoundToInt(noise) + "m)");
        }
        else
        {
            noise = Mathf.Max(noise, data.forceBreakNoiseRadius);
            VFXManager.Instance.Play("hit_wood", transform.position, Quaternion.identity);
            inv.Notify(data.displayName + ": forced open (noise " + Mathf.RoundToInt(noise) + "m)");
        }

        if (noise > 0.01f) SoundSystem.Emit(transform.position, noise);
        if (col != null) col.enabled = false;
        if (shadow != null) shadow.enabled = false;
        if (sr != null) sr.color = data.disarmedColor;
        if (PathfindingGrid.Instance != null) PathfindingGrid.Instance.BuildGrid();
    }

    void OnGUI()
    {
        if (unlocked || !near || data == null || Camera.main == null) return;
        Vector3 sp = Camera.main.WorldToScreenPoint(transform.position);
        float x = sp.x;
        float y = Screen.height - sp.y - 44f;

        if (progress > 0f)
        {
            float holdTime = GetActiveHoldTime();
            PlayerInventory.DrawProgressBar(new Rect(x - 55f, y, 110f, 12f), progress / holdTime);
        }
        else if (hasKey)
        {
            UIStyleHelper.DrawWorldPrompt(transform.position, "Hold [E] — Unlock with Key", 44f);
        }
        else if (hasLockpick)
        {
            UIStyleHelper.DrawWorldPrompt(transform.position, "Hold [E] — Pick Lock Quietly", 44f);
        }
        else if (data.allowForceBreak && hasCrowbar)
        {
            UIStyleHelper.DrawWorldPrompt(transform.position, "Hold [E] — Pry Open (Loud)", 44f);
        }
        else if (data.allowForceBreak)
        {
            UIStyleHelper.DrawWorldPrompt(transform.position, "Hold [E] — Force Door (Very Loud!)", 44f);
        }
        else if (data.isElectricLock && !powerCut)
        {
            string keyName = data.keyItem != null ? data.keyItem.displayName : "Keycard";
            UIStyleHelper.DrawWorldPrompt(transform.position, "Maglock: requires " + keyName + " or cut power at breaker", 44f);
        }
        else
        {
            string keyName = data.keyItem != null ? data.keyItem.displayName : "Key";
            string pickName = data.disarmItem != null ? data.disarmItem.displayName : "Lockpick";
            UIStyleHelper.DrawWorldPrompt(transform.position, "Locked: requires " + keyName + " or " + pickName, 44f);
        }
    }
}
