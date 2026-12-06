using UnityEngine;
using UnityEngine.InputSystem;

public class CameraFollow : MonoBehaviour
{
    [Header("Settings Asset (ScriptableObject)")]
    [SerializeField] private CameraSettings settings;

    [Header("Follow Target")]
    [Tooltip("Target transform to follow (typically the Player)")]
    [SerializeField] private Transform target;

    [Header("Fallback Settings (used only if CameraSettings asset is null)")]
    [SerializeField] private float smoothSpeed = 10f;
    [SerializeField] private float zOffset = -10f;
    [SerializeField] private bool allowZoom = true;
    [SerializeField] private float minZoom = 5f;
    [SerializeField] private float maxZoom = 8f;
    [SerializeField] private float zoomStep = 0.8f;
    [SerializeField] private float zoomSmoothSpeed = 10f;
    [SerializeField] private float boundsPadding = 0f;
    [SerializeField] private float shakeBoundsOverflow = 0.25f;

    private Camera cam;
    private static CameraFollow activeInstance;
    private float targetZoom;
    private float shakeTimer;
    private float shakeDuration;
    private float shakeStrength;

    private bool hasBounds;
    private Bounds activeWorldBounds;
    private Vector3 smoothPosition;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() { activeInstance = null; }

    public CameraSettings Settings => settings;
    public bool HasBounds => hasBounds;
    public Bounds ActiveWorldBounds => activeWorldBounds;

    public static void Shake(float strength, float duration)
    {
        if (activeInstance == null || strength <= 0.001f || duration <= 0.001f) return;
        if (strength >= activeInstance.shakeStrength || activeInstance.shakeTimer <= 0f)
        {
            activeInstance.shakeStrength = strength;
            activeInstance.shakeDuration = duration;
            activeInstance.shakeTimer = duration;
        }
    }

    public static void SetBounds(CameraBounds zone, bool snapImmediately = false)
    {
        if (activeInstance == null || zone == null) return;
        if (zone.TryGetWorldBounds(out Bounds b))
            activeInstance.ApplyBounds(b, snapImmediately);
    }

    public static void SetBounds(Bounds worldBounds, bool snapImmediately = false)
    {
        if (activeInstance == null) return;
        activeInstance.ApplyBounds(worldBounds, snapImmediately);
    }

    public static void SnapToTargetNow()
    {
        if (activeInstance == null) return;
        activeInstance.SnapToTarget();
    }

    private void Awake()
    {
        cam = GetComponent<Camera>();
        activeInstance = this;
        ApplySettings();
        smoothPosition = transform.position;
    }

    private void Start()
    {
        if (target == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) target = pc.transform;
        }

        if (!hasBounds)
        {
            InitializeBoundsFromScene();
        }

        SnapToTarget();
    }

    public void ApplySettings()
    {
        if (cam == null) cam = GetComponent<Camera>();
        if (settings != null)
        {
            smoothSpeed = settings.followSmoothSpeed;
            zOffset = settings.zOffset;
            allowZoom = settings.allowMouseWheelZoom;
            minZoom = settings.minOrthographicSize;
            maxZoom = settings.maxOrthographicSize;
            zoomStep = settings.zoomStep;
            zoomSmoothSpeed = settings.zoomSmoothSpeed;
            boundsPadding = settings.boundsPadding;
            shakeBoundsOverflow = settings.shakeBoundsOverflow;
            targetZoom = Mathf.Clamp(settings.defaultOrthographicSize, minZoom, maxZoom);
            if (cam != null)
            {
                if (cam.orthographic) cam.orthographicSize = targetZoom;
                cam.backgroundColor = settings.backgroundColor;
            }
        }
        else if (cam != null && cam.orthographic)
        {
            targetZoom = Mathf.Clamp(cam.orthographicSize, minZoom, maxZoom);
        }
    }

    private void InitializeBoundsFromScene()
    {
        Vector2 referencePos = target != null
            ? (Vector2)target.position
            : (Vector2)transform.position;

        CameraBounds zone = CameraBounds.FindZoneContaining(referencePos);
        if (zone != null && zone.TryGetWorldBounds(out Bounds zoneBounds))
        {
            activeWorldBounds = zoneBounds;
            hasBounds = true;
            return;
        }

        if (CameraBounds.TryComputeSceneBounds(out Bounds sceneBounds))
        {
            activeWorldBounds = sceneBounds;
            hasBounds = true;
        }
    }

    public void ApplyBounds(Bounds worldBounds, bool snapImmediately)
    {
        activeWorldBounds = worldBounds;
        hasBounds = true;
        if (snapImmediately)
        {
            SnapToTarget();
        }
        else
        {
            smoothPosition = ClampPosition(smoothPosition, 0f);
            transform.position = smoothPosition;
        }
    }

    public void SnapToTarget()
    {
        Vector3 raw = target != null
            ? new Vector3(target.position.x, target.position.y, zOffset)
            : new Vector3(transform.position.x, transform.position.y, zOffset);

        smoothPosition = ClampPosition(raw, 0f);
        transform.position = smoothPosition;
    }

    private void OnDestroy()
    {
        if (activeInstance == this) activeInstance = null;
    }

    private void Update()
    {
        HandleZoom();
    }

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 desired = ClampPosition(new Vector3(target.position.x, target.position.y, zOffset), 0f);
        smoothPosition = smoothSpeed <= 0f
            ? desired
            : Vector3.Lerp(smoothPosition, desired, Mathf.Clamp01(smoothSpeed * Time.deltaTime));

        // Re-clamp after smoothing so zoom or aspect-ratio changes never expose void
        smoothPosition = ClampPosition(smoothPosition, 0f);

        Vector3 finalPos = smoothPosition;
        if (shakeTimer > 0f)
        {
            shakeTimer = Mathf.Max(0f, shakeTimer - Time.unscaledDeltaTime);
            float k = shakeDuration > 0.001f ? (shakeTimer / shakeDuration) : 0f;
            Vector2 offset = Random.insideUnitCircle * (shakeStrength * k);
            finalPos = ClampPosition(
                smoothPosition + new Vector3(offset.x, offset.y, 0f),
                Mathf.Max(0f, shakeBoundsOverflow));
        }

        transform.position = finalPos;
    }

    /// <summary>
    /// Clamps a camera world position against activeWorldBounds using live orthographicSize and aspect ratio.
    /// Centers the camera along any axis where the scene is smaller than the viewport.
    /// </summary>
    public Vector3 ClampPosition(Vector3 pos, float extraOverflow)
    {
        pos.z = zOffset;
        if (!hasBounds || cam == null || !cam.orthographic) return pos;

        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;

        float pad = boundsPadding + extraOverflow;
        float minX = activeWorldBounds.min.x - pad;
        float maxX = activeWorldBounds.max.x + pad;
        float minY = activeWorldBounds.min.y - pad;
        float maxY = activeWorldBounds.max.y + pad;

        if ((maxX - minX) <= halfW * 2f)
            pos.x = (minX + maxX) * 0.5f;
        else
            pos.x = Mathf.Clamp(pos.x, minX + halfW, maxX - halfW);

        if ((maxY - minY) <= halfH * 2f)
            pos.y = (minY + maxY) * 0.5f;
        else
            pos.y = Mathf.Clamp(pos.y, minY + halfH, maxY - halfH);

        return pos;
    }

    private void HandleZoom()
    {
        if (cam == null || !cam.orthographic) return;

        if (!allowZoom)
        {
            if (settings != null)
                cam.orthographicSize = settings.defaultOrthographicSize;
            return;
        }

        if (Mouse.current != null)
        {
            float scroll = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                targetZoom = Mathf.Clamp(targetZoom - Mathf.Sign(scroll) * zoomStep, minZoom, maxZoom);
            }
        }

        float spd = zoomSmoothSpeed > 0.01f ? zoomSmoothSpeed : 10f;
        cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetZoom, Mathf.Clamp01(spd * Time.unscaledDeltaTime));
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        if (target != null)
        {
            CameraBounds zone = CameraBounds.FindZoneContaining(target.position);
            if (zone != null && zone.TryGetWorldBounds(out Bounds b))
            {
                activeWorldBounds = b;
                hasBounds = true;
            }
            SnapToTarget();
        }
    }
}
