using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Toggleable electrical breaker panel (GDD 5.4):
// Cutting power opens/de-energizes linked electric locks AND shuts off lights on the floor (raising stealth tension).
// Re-enabling power restores floor lights without breaking or re-locking already opened doors.
public class PowerPanel : MonoBehaviour
{
    public TrapData data;
    [Tooltip("Electric doors controlled by this breaker panel")]
    public List<LockedDoor> electricDoors = new List<LockedDoor>();
    [Tooltip("Floor lights switched off when power is cut")]
    public List<GameObject> floorLightObjects = new List<GameObject>();
    public SpriteRenderer indicatorRenderer;

    bool powerOn = true;
    bool near;
    bool needRelease;
    float progress;

    public bool IsPowerOn => powerOn;

    void Start()
    {
        UpdateIndicator();
    }

    void Update()
    {
        near = false;
        if (data == null) return;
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

        float hold = Mathf.Max(0.25f, data.disarmHoldTime);
        progress += Time.deltaTime;
        if (progress >= hold)
        {
            TogglePower(inv);
        }
    }

    void TogglePower(PlayerInventory inv)
    {
        powerOn = !powerOn;
        needRelease = true;
        progress = 0f;

        foreach (var door in electricDoors)
            if (door != null) door.SetPowerState(powerOn);

        foreach (var lgo in floorLightObjects)
        {
            if (lgo == null) continue;
            lgo.SetActive(powerOn);
        }

        VFXManager.Instance.Play("trap_electric_sparks", transform.position, Quaternion.identity);
        if (data.noiseRadius > 0.1f) SoundSystem.Emit(transform.position, data.noiseRadius);

        if (inv != null)
        {
            inv.Notify(powerOn
                ? "Floor power restored: lights back on."
                : "Floor power cut! Maglocks disengaged, lights out.");
        }
        UpdateIndicator();
    }

    void UpdateIndicator()
    {
        if (indicatorRenderer == null || data == null) return;
        indicatorRenderer.color = powerOn ? data.firedColor : data.disarmedColor;
    }

    void OnGUI()
    {
        if (!near || data == null || Camera.main == null) return;
        if (progress > 0f)
        {
            Vector3 sp = Camera.main.WorldToScreenPoint(transform.position);
            float s = UIStyleHelper.Scale;
            float bw = 150f * s, bh = 16f * s;
            PlayerInventory.DrawProgressBar(new Rect(sp.x - bw * 0.5f, Screen.height - sp.y - 48f * s, bw, bh),
                progress / Mathf.Max(0.25f, data.disarmHoldTime));
        }
        else
        {
            string prompt = powerOn
                ? "Hold [E] — Cut Power (opens maglocks, kills lights)"
                : "Hold [E] — Restore Floor Power";
            UIStyleHelper.DrawWorldPrompt(transform.position, prompt, 46f);
        }
    }
}
