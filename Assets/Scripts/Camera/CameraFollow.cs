using UnityEngine;
using UnityEngine.InputSystem;

public class CameraFollow : MonoBehaviour
{
    [Header("Follow Target")]
    [Tooltip("Target transform to follow (typically the Player)")]
    [SerializeField] private Transform target;

    [Header("Movement Settings")]
    [Tooltip("Smooth follow damping factor. Set higher for faster following, 0 for instant snap")]
    [SerializeField] private float smoothSpeed = 10f;

    [Tooltip("Z position offset relative to target (keeps camera back)")]
    [SerializeField] private float zOffset = -10f;

    [Header("Zoom Settings")]
    [Tooltip("Enable mouse wheel zoom for testing/inspection")]
    [SerializeField] private bool allowZoom = true;

    [Tooltip("Minimum orthographic camera size")]
    [SerializeField] private float minZoom = 5f;

    [Tooltip("Maximum orthographic camera size")]
    [SerializeField] private float maxZoom = 45f;

    [Tooltip("Orthographic size change per scroll tick")]
    [SerializeField] private float zoomStep = 2f;

    private Camera cam;

    private void Awake()
    {
        cam = GetComponent<Camera>();
    }

    private void Update()
    {
        HandleZoom();
    }

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 targetPos = new Vector3(target.position.x, target.position.y, zOffset);

        if (smoothSpeed <= 0f)
        {
            transform.position = targetPos;
        }
        else
        {
            transform.position = Vector3.Lerp(transform.position, targetPos, smoothSpeed * Time.deltaTime);
        }
    }

    private void HandleZoom()
    {
        if (!allowZoom || cam == null || !cam.orthographic) return;

        if (Mouse.current != null)
        {
            float scroll = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                cam.orthographicSize = Mathf.Clamp(cam.orthographicSize - Mathf.Sign(scroll) * zoomStep, minZoom, maxZoom);
            }
        }
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        if (target != null)
        {
            transform.position = new Vector3(target.position.x, target.position.y, zOffset);
        }
    }
}

