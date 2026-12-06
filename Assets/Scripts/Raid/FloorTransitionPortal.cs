using UnityEngine;

// Stairwell / fire-escape / elevator-shaft transition between floors in the same scene.
// Uses ScreenVFXOverlay.PlayQuickFade for a brief fade-to-black and optional SoundWave on arrival.
public class FloorTransitionPortal : MonoBehaviour
{
    public FloorTransitionData data;
    [Tooltip("Destination transform where the player arrives")]
    public Transform destination;
    [Tooltip("Per-portal label shown in the world prompt (falls back to data.defaultPrompt)")]
    public string promptLabel = "";
    [Tooltip("Optional override arrival message shown via PlayerInventory.Notify")]
    public string arrivalBanner = "";
    [Tooltip("Optional camera bounds zone for the destination floor (auto-detected by position if null)")]
    public CameraBounds destinationBounds;

    static float globalCooldownUntil;
    bool near;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { globalCooldownUntil = 0f; }

    void Update()
    {
        near = false;
        if (destination == null || PlayerController.InputLocked || Time.unscaledTime < globalCooldownUntil) return;

        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null) return;

        float range = data != null ? data.interactRange : 1.8f;
        near = Vector2.Distance(transform.position, inv.transform.position) <= range;
        if (near && KeyInput.InteractPressed())
        {
            TriggerTransition(inv);
        }
    }

    void TriggerTransition(PlayerInventory inv)
    {
        float fadeOut = data != null ? data.fadeOutSeconds : 0.16f;
        float fadeIn = data != null ? data.fadeInSeconds : 0.20f;
        float cd = data != null ? data.cooldownSeconds : 0.6f;
        globalCooldownUntil = Time.unscaledTime + fadeOut + fadeIn + cd;

        ScreenVFXOverlay.Instance.PlayQuickFade(fadeOut, fadeIn, () =>
        {
            if (inv == null || destination == null) return;
            Vector3 dest = destination.position;
            var rb = inv.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.position = dest;
                rb.linearVelocity = Vector2.zero;
            }
            inv.transform.position = new Vector3(dest.x, dest.y, inv.transform.position.z);

            if (destinationBounds != null)
            {
                destinationBounds.SetBounds(true);
            }
            else
            {
                CameraBounds zone = CameraBounds.FindZoneContaining(dest);
                if (zone != null) zone.SetBounds(true);
                else CameraFollow.SnapToTargetNow();
            }

            if (data != null && data.transitionNoiseRadius > 0.1f)
            {
                SoundSystem.Emit(dest, data.transitionNoiseRadius);
            }

            if (!string.IsNullOrEmpty(arrivalBanner))
            {
                inv.Notify(arrivalBanner);
            }
        });
    }

    void OnGUI()
    {
        if (!near || PlayerController.InputLocked || Camera.main == null) return;
        string text = !string.IsNullOrEmpty(promptLabel)
            ? promptLabel
            : (data != null ? data.defaultPrompt : "[E] Enter");
        UIStyleHelper.DrawWorldPrompt(transform.position, text, 44f);
    }

    void OnDrawGizmosSelected()
    {
        if (destination == null) return;
        Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.85f);
        Gizmos.DrawLine(transform.position, destination.position);
        Gizmos.DrawWireSphere(destination.position, 0.45f);
    }
}
