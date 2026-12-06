using System.Collections.Generic;
using UnityEngine;

// Electrical panel in the backroom that remotely disables a linked door alarm trap (GDD 5.4).
// Hold E near the panel to cut power to the alarm. Tunable timings come from TrapData.
public class AlarmPanel : MonoBehaviour
{
    public Trap targetAlarm;
    [Tooltip("Optional additional alarms disabled by this same electrical panel")]
    public List<Trap> extraTargetAlarms = new List<Trap>();
    public TrapData data;
    public SpriteRenderer indicatorRenderer;

    float progress;
    bool near;
    bool disabled;
    bool needRelease;

    TrapData ActiveData => data != null ? data : (targetAlarm != null ? targetAlarm.data : null);

    void Start()
    {
        UpdateIndicator();
    }

    void Update()
    {
        near = false;
        if (disabled || targetAlarm == null || targetAlarm.IsDisarmed || targetAlarm.IsTriggered)
        {
            if (!disabled && targetAlarm != null && targetAlarm.IsDisarmed)
            {
                disabled = true;
                UpdateIndicator();
            }
            return;
        }

        TrapData d = ActiveData;
        PlayerInventory inv = PlayerInventory.Instance;
        if (d == null || inv == null) return;

        near = Vector2.Distance(transform.position, inv.transform.position) <= d.disarmRange;

        if (!KeyInput.InteractHeld())
        {
            needRelease = false;
            progress = 0f;
            return;
        }

        if (!near || needRelease)
        {
            progress = 0f;
            return;
        }

        progress += Time.deltaTime;
        if (progress >= d.disarmHoldTime)
        {
            disabled = true;
            needRelease = true;
            progress = 0f;
            targetAlarm.DisarmExternally("Storage alarm disarmed at the breaker!");
            foreach (var extra in extraTargetAlarms)
                if (extra != null) extra.DisarmExternally("Alarm disarmed at the breaker!");
            VFXManager.Instance.Play("trap_electric_sparks", transform.position, Quaternion.identity);
            UpdateIndicator();
        }
    }

    void UpdateIndicator()
    {
        if (indicatorRenderer == null) return;
        TrapData d = ActiveData;
        if (d == null) return;
        indicatorRenderer.color = disabled ? d.disarmedColor : d.firedColor;
    }

    void OnGUI()
    {
        if (!near || disabled || Camera.main == null) return;
        TrapData d = ActiveData;
        if (d == null) return;

        Vector3 sp = Camera.main.WorldToScreenPoint(transform.position);
        float x = sp.x;
        float y = Screen.height - sp.y - 44f;

        if (progress > 0f)
            PlayerInventory.DrawProgressBar(new Rect(x - 55f, y, 110f, 12f), progress / Mathf.Max(0.05f, d.disarmHoldTime));
        else
            GUI.Label(new Rect(x - 140f, y, 280f, 24f), "Hold [E] — Disarm Alarm");
    }
}
