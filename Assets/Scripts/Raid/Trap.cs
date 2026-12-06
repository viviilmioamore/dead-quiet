using UnityEngine;

// A trap zone (rectangle in local space). No colliders are used, so zombie line-of-sight raycasts are never blocked.
// All numbers come from the TrapData asset. Noise goes through SoundSystem.Emit (the existing SoundWave system).
public class Trap : MonoBehaviour
{
    public TrapData data;
    [Tooltip("Zone size in meters (local X/Y)")]
    public Vector2 size = new Vector2(2f, 2f);
    [Tooltip("Child object with a SpriteRenderer, scaled to the zone size")]
    public Transform visual;

    SpriteRenderer visualRenderer;
    PlayerController controller;
    Rigidbody2D playerBody;

    bool wasInside, latched, triggered, disarmed;
    float nextFire, exitTime = -99f, disarmProgress;
    bool nearForDisarm, hasDisarmItem, needRelease;

    public bool IsTriggered => triggered;
    public bool IsDisarmed => disarmed;

    void Awake()
    {
        if (visual != null)
        {
            visualRenderer = visual.GetComponent<SpriteRenderer>();
            Vector2 sprite = visualRenderer != null && visualRenderer.sprite != null ? (Vector2)visualRenderer.sprite.bounds.size : Vector2.one;
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.localScale = new Vector3(size.x / sprite.x, size.y / sprite.y, 1f);
        }
        SetColor(data != null ? data.idleColor : Color.gray);
    }

    void SetColor(Color c)
    {
        if (visualRenderer != null) visualRenderer.color = c;
    }

    void Update()
    {
        if (data == null || disarmed) return;
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null) return;

        if (controller == null) controller = inv.GetComponent<PlayerController>();
        if (playerBody == null) playerBody = inv.GetComponent<Rigidbody2D>();

        Vector2 p = inv.transform.position;
        Vector2 local = transform.InverseTransformPoint(p);
        bool inside = Mathf.Abs(local.x) <= size.x * 0.5f && Mathf.Abs(local.y) <= size.y * 0.5f;

        UpdateDisarm(inv, p, local);
        if (data.triggerOnce && triggered) return;

        if (!inside)
        {
            if (wasInside) exitTime = Time.time;
            wasInside = false;
            if (latched && Time.time - exitTime >= data.rearmDelay) latched = false;
            return;
        }
        wasInside = true;

        bool crouching = controller != null && controller.CurrentMode == PlayerController.MovementMode.Crouch;
        bool moving = playerBody != null && playerBody.linearVelocity.sqrMagnitude > 0.04f;
        if (!moving || (data.crouchSafe && crouching)) return;

        if (data.repeatWhileMoving)
        {
            if (Time.time >= nextFire)
            {
                Fire(inv, p);
                nextFire = Time.time + data.repeatInterval;
            }
        }
        else if (!latched)
        {
            latched = true;
            Fire(inv, p);
        }
    }

    void Fire(PlayerInventory inv, Vector2 playerPos)
    {
        triggered = true;
        Vector2 at = data.emitAtPlayer ? playerPos : (Vector2)transform.position;
        SoundSystem.Emit(at, data.noiseRadius);   // SoundWave, GDD 3.2
        SetColor(data.firedColor);

        if (!string.IsNullOrEmpty(data.vfxId))
            VFXManager.Instance.Play(data.vfxId, at, Quaternion.identity);

        if (data.slipDuration > 0f && data.slipSpeed > 0f && controller != null)
        {
            Vector2 dir = playerBody != null && playerBody.linearVelocity.sqrMagnitude > 0.01f
                ? playerBody.linearVelocity.normalized
                : (Vector2)controller.transform.up;
            controller.ApplySlip(dir, data.slipSpeed, data.slipDuration);
        }

        if (data.damage > 0f)
        {
            var health = inv.GetComponent<PlayerHealth>();
            if (health != null) health.TakeDamage(data.damage);
        }
        if (!string.IsNullOrEmpty(data.firedMessage)) inv.Notify(data.firedMessage);
        Debug.Log("[Trap] " + data.displayName + " fired, noise " + data.noiseRadius + " m");
    }

    // ---------- disarm (hold E with the needed item) ----------

    void UpdateDisarm(PlayerInventory inv, Vector2 playerPos, Vector2 local)
    {
        nearForDisarm = false;
        if (!data.canBeDisarmed || triggered) return;

        Vector2 clamped = new Vector2(Mathf.Clamp(local.x, -size.x * 0.5f, size.x * 0.5f), Mathf.Clamp(local.y, -size.y * 0.5f, size.y * 0.5f));
        Vector2 closest = transform.TransformPoint(clamped);
        nearForDisarm = Vector2.Distance(playerPos, closest) <= data.disarmRange;
        hasDisarmItem = data.disarmItem == null || inv.CountItem(data.disarmItem) > 0;

        if (!KeyInput.InteractHeld()) { needRelease = false; disarmProgress = 0f; return; }
        if (!nearForDisarm || !hasDisarmItem || needRelease) { disarmProgress = 0f; return; }

        disarmProgress += Time.deltaTime;
        if (disarmProgress >= data.disarmHoldTime)
        {
            disarmed = true;
            needRelease = true;
            disarmProgress = 0f;
            if (data.disarmItem != null && data.consumeDisarmItem) inv.RemoveOne(data.disarmItem);
            SetColor(data.disarmedColor);
            inv.Notify(data.displayName + ": disarmed");
        }
    }

    /// <summary>Disarms the trap remotely (e.g. from an electrical panel).</summary>
    public void DisarmExternally(string message = null)
    {
        if (disarmed || triggered) return;
        disarmed = true;
        disarmProgress = 0f;
        if (data != null) SetColor(data.disarmedColor);
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv != null)
        {
            string msg = !string.IsNullOrEmpty(message) ? message : (data != null ? data.displayName + ": disabled" : "Disabled");
            inv.Notify(msg);
        }
    }

    void OnGUI()
    {
        if (data == null || disarmed || triggered || !nearForDisarm || Camera.main == null) return;

        float s = UIStyleHelper.Scale;
        Vector3 sp = Camera.main.WorldToScreenPoint(transform.position);

        if (!hasDisarmItem)
            UIStyleHelper.DrawWorldPrompt(transform.position, "Requires: " + data.disarmItem.displayName, 54f);
        else if (disarmProgress > 0f)
        {
            float bw = 160f * s, bh = 18f * s;
            float x = Mathf.Clamp(sp.x - bw * 0.5f, 12f, Screen.width - bw - 12f);
            float y = Mathf.Clamp(Screen.height - sp.y - 54f * s, 12f, Screen.height - bh - 12f);
            PlayerInventory.DrawProgressBar(new Rect(x, y, bw, bh), disarmProgress / data.disarmHoldTime);
        }
        else
            UIStyleHelper.DrawWorldPrompt(transform.position, "Hold [E] — Disarm", 54f);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(size.x, size.y, 0.1f));
    }
}
