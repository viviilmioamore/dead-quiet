using System.Collections;
using UnityEngine;

// Armory security gate trap (GDD 5.3):
// Stepping into the sensor zone inside the armory slams heavy prison bars across the doorway for 10 seconds
// (rearmDelay in TrapData) and emits a 15m SoundWave, then automatically reopens.
public class ArmoryGateTrap : MonoBehaviour
{
    public TrapData data;
    [Tooltip("Sensor trigger size inside the armory")]
    public Vector2 sensorSize = new Vector2(3.0f, 2.4f);
    [Tooltip("Prison bars GameObject placed in the doorway (solid BoxCollider2D, initially inactive)")]
    public GameObject barsObject;

    bool triggered;
    bool closed;

    void Awake()
    {
        if (barsObject != null) barsObject.SetActive(false);
    }

    void Update()
    {
        if (triggered || data == null) return;
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null) return;

        Vector2 local = transform.InverseTransformPoint(inv.transform.position);
        if (Mathf.Abs(local.x) <= sensorSize.x * 0.5f && Mathf.Abs(local.y) <= sensorSize.y * 0.5f)
        {
            triggered = true;
            StartCoroutine(CloseGateRoutine(inv));
        }
    }

    IEnumerator CloseGateRoutine(PlayerInventory inv)
    {
        closed = true;
        Vector3 pos = barsObject != null ? barsObject.transform.position : transform.position;
        if (barsObject != null) barsObject.SetActive(true);

        SoundSystem.Emit(pos, data.noiseRadius);
        VFXManager.Instance.Play("hit_metal", pos, Quaternion.identity);
        if (inv != null)
            inv.Notify(!string.IsNullOrEmpty(data.firedMessage) ? data.firedMessage : "Armory gate slammed shut for 10s! (15m)");

        if (PathfindingGrid.Instance != null) PathfindingGrid.Instance.BuildGrid();

        float lockDur = Mathf.Max(2f, data.rearmDelay);
        yield return new WaitForSeconds(lockDur);

        if (barsObject != null) barsObject.SetActive(false);
        closed = false;
        if (PathfindingGrid.Instance != null) PathfindingGrid.Instance.BuildGrid();
        if (inv != null) inv.Notify("Armory gate opened again.");
    }
}
