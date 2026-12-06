using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Falling car on a hydraulic lift (GDD 5.3 AutoService / 5.4).
// While raised, zombies and the player can walk underneath.
// Player can press E near the lever (or a moving zombie can bump the lever) to drop the car:
// emits a 20m SoundWave, crushes everyone underneath (including zombies), and turns the fallen car into solid cover.
// All tunable values come from TrapData.
public class CarLiftTrap : MonoBehaviour
{
    public TrapData data;
    [Tooltip("Car visual footprint in meters")]
    public Vector2 carSize = new Vector2(4.4f, 2.0f);
    [Tooltip("Child visual of the car itself")]
    public Transform carVisual;
    [Tooltip("Child transform representing the control lever/button to the side of the lift")]
    public Transform leverTransform;
    [Tooltip("Optional lever indicator sprite renderer")]
    public SpriteRenderer leverIndicator;

    SpriteRenderer carRenderer;
    BoxCollider2D fallenCollider;
    ShadowCaster2D fallenShadow;

    bool dropped;
    bool nearLever;
    float zombieCheckTimer;

    public bool HasDropped => dropped;

    void Awake()
    {
        fallenCollider = GetComponent<BoxCollider2D>();
        fallenShadow = GetComponent<ShadowCaster2D>();

        if (fallenCollider != null)
        {
            fallenCollider.size = carSize;
            fallenCollider.enabled = false; // walkable underneath while raised
        }
        if (fallenShadow != null) fallenShadow.enabled = false;

        if (carVisual != null)
        {
            carRenderer = carVisual.GetComponent<SpriteRenderer>();
            Vector2 ss = carRenderer != null && carRenderer.sprite != null
                ? (Vector2)carRenderer.sprite.bounds.size : Vector2.one;
            carVisual.localScale = new Vector3(carSize.x / ss.x, carSize.y / ss.y, 1f);
            if (data != null && carRenderer != null) carRenderer.color = data.idleColor;
        }
    }

    void Update()
    {
        nearLever = false;
        if (dropped || data == null) return;

        Vector2 leverPos = leverTransform != null ? (Vector2)leverTransform.position : (Vector2)transform.position;

        PlayerInventory inv = PlayerInventory.Instance;
        if (inv != null)
        {
            float dist = Vector2.Distance(inv.transform.position, leverPos);
            nearLever = dist <= data.disarmRange;
            if (nearLever && KeyInput.InteractPressed())
            {
                TriggerDrop();
                return;
            }
        }

        // Check if a moving zombie bumps the lever
        if (data.leverZombieTriggerRadius > 0.01f)
        {
            zombieCheckTimer -= Time.deltaTime;
            if (zombieCheckTimer <= 0f)
            {
                zombieCheckTimer = 0.12f;
                Collider2D[] hits = Physics2D.OverlapCircleAll(leverPos, data.leverZombieTriggerRadius);
                foreach (var col in hits)
                {
                    if (col == null) continue;
                    var zc = col.GetComponent<ZombieController>() ?? col.GetComponentInParent<ZombieController>();
                    if (zc == null) continue;
                    var zrb = zc.GetComponent<Rigidbody2D>();
                    if (zrb != null && zrb.linearVelocity.sqrMagnitude > 0.05f)
                    {
                        TriggerDrop();
                        return;
                    }
                }
            }
        }
    }

    public void TriggerDrop()
    {
        if (dropped || data == null) return;
        dropped = true;
        nearLever = false;

        SoundSystem.Emit(transform.position, data.noiseRadius);
        VFXManager.Instance.Play("trap_debris_dust", transform.position, Quaternion.identity);
        if (leverTransform != null)
            VFXManager.Instance.Play("trap_electric_sparks", leverTransform.position, Quaternion.identity);
        ApplyCrushDamage();

        if (leverIndicator != null) leverIndicator.color = data.disarmedColor;

        PlayerInventory inv = PlayerInventory.Instance;
        if (inv != null && !string.IsNullOrEmpty(data.firedMessage)) inv.Notify(data.firedMessage);

        StartCoroutine(DropAnimation());
        Debug.Log("[CarLiftTrap] " + data.displayName + " dropped, noise " + data.noiseRadius + " m");
    }

    void ApplyCrushDamage()
    {
        Vector2 zone = data.crushZoneSize.sqrMagnitude > 0.01f ? data.crushZoneSize : carSize;
        Collider2D[] hits = Physics2D.OverlapBoxAll(transform.position, zone, transform.eulerAngles.z);
        var hitZombies = new HashSet<ZombieHealth>();
        bool hitPlayer = false;

        foreach (Collider2D col in hits)
        {
            if (col == null) continue;

            var zh = col.GetComponent<ZombieHealth>() ?? col.GetComponentInParent<ZombieHealth>();
            if (zh != null && !zh.IsDead && hitZombies.Add(zh))
            {
                zh.TakeDamage(data.zombieDamage);
            }

            if (!hitPlayer && data.damage > 0f)
            {
                var ph = col.GetComponent<PlayerHealth>() ?? col.GetComponentInParent<PlayerHealth>();
                if (ph != null)
                {
                    hitPlayer = true;
                    ph.TakeDamage(data.damage);
                }
            }
        }
    }

    IEnumerator DropAnimation()
    {
        if (carVisual != null)
        {
            float dur = Mathf.Max(0.05f, data.fallDuration);
            Vector3 startScale = carVisual.localScale;
            Vector3 slamScale = startScale * 0.92f;
            Vector3 startPos = carVisual.localPosition;
            Vector3 endPos = new Vector3(startPos.x, startPos.y - 0.18f, startPos.z);

            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                carVisual.localPosition = Vector3.Lerp(startPos, endPos, k * k);
                carVisual.localScale = Vector3.Lerp(startScale, slamScale, k);
                yield return null;
            }

            if (carRenderer != null)
            {
                carRenderer.color = data.firedColor;
                carRenderer.sortingOrder = 4;
            }
        }

        if (fallenCollider != null) fallenCollider.enabled = true;
        if (fallenShadow != null) fallenShadow.enabled = true;
        if (PathfindingGrid.Instance != null) PathfindingGrid.Instance.BuildGrid();
    }

    void OnGUI()
    {
        if (dropped || !nearLever || data == null || Camera.main == null) return;
        Vector3 pos = leverTransform != null ? leverTransform.position : transform.position;
        Vector3 sp = Camera.main.WorldToScreenPoint(pos);
        GUI.Label(new Rect(sp.x - 135f, Screen.height - sp.y - 42f, 270f, 24f), "[E] Pull Lift Lever");
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.8f);
        Vector2 zone = data != null && data.crushZoneSize.sqrMagnitude > 0.01f ? data.crushZoneSize : carSize;
        Gizmos.DrawWireCube(transform.position, zone);
        if (leverTransform != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(leverTransform.position, data != null ? data.disarmRange : 1.6f);
        }
    }
}
