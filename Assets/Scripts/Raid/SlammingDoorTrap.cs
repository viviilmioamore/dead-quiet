using System.Collections;
using UnityEngine;

// Corridor door that slams shut behind the player when they pass through (GDD 5.3).
// Emits a SoundWave (10 m from TrapData) and plays wood impact VFX. Can be reopened with E.
public class SlammingDoorTrap : MonoBehaviour
{
    public TrapData data;
    public Vector2 triggerSize = new Vector2(2.2f, 2.2f);
    public Transform visual;

    SpriteRenderer sr;
    BoxCollider2D solidCol;
    bool wasInside;
    bool slamming;
    bool closed;
    bool nearToOpen;
    float nextSlamAllowed;

    void Awake()
    {
        solidCol = GetComponent<BoxCollider2D>();
        if (solidCol != null) solidCol.enabled = false;
        if (visual != null)
        {
            sr = visual.GetComponent<SpriteRenderer>();
            if (sr != null && data != null) sr.color = data.disarmedColor;
        }
    }

    void Update()
    {
        nearToOpen = false;
        if (data == null) return;
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null) return;

        Vector2 p = inv.transform.position;
        Vector2 local = transform.InverseTransformPoint(p);

        if (closed)
        {
            nearToOpen = Vector2.Distance(p, transform.position) <= data.disarmRange;
            if (nearToOpen && KeyInput.InteractPressed())
            {
                OpenDoor();
            }
            return;
        }

        if (slamming || Time.time < nextSlamAllowed) return;

        bool inside = Mathf.Abs(local.x) <= triggerSize.x * 0.5f && Mathf.Abs(local.y) <= triggerSize.y * 0.5f;
        if (wasInside && !inside)
        {
            // Player just passed through the doorway -> slam shut behind them!
            wasInside = false;
            StartCoroutine(SlamRoutine(inv));
        }
        else
        {
            wasInside = inside;
        }
    }

    IEnumerator SlamRoutine(PlayerInventory inv)
    {
        slamming = true;
        float delay = data != null ? Mathf.Max(0.05f, data.slamDelay) : 0.35f;
        yield return new WaitForSeconds(delay);

        closed = true;
        slamming = false;
        if (solidCol != null) solidCol.enabled = true;
        if (sr != null && data != null) sr.color = data.firedColor;

        float rad = data != null ? data.noiseRadius : 10f;
        SoundSystem.Emit(transform.position, rad);
        VFXManager.Instance.Play(data != null && !string.IsNullOrEmpty(data.vfxId) ? data.vfxId : "hit_wood", transform.position, Quaternion.identity);

        if (inv != null && data != null && !string.IsNullOrEmpty(data.firedMessage))
        {
            inv.Notify(data.firedMessage);
        }
    }

    void OpenDoor()
    {
        closed = false;
        nextSlamAllowed = Time.time + (data != null ? Mathf.Max(1.5f, data.rearmDelay) : 3.0f);
        if (solidCol != null) solidCol.enabled = false;
        if (sr != null && data != null) sr.color = data.disarmedColor;
    }

    void OnGUI()
    {
        if (!closed || !nearToOpen || Camera.main == null) return;
        UIStyleHelper.DrawWorldPrompt(transform.position, "[E] Open Door", 44f);
    }
}
