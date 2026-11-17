using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Follow Target")]
    [Tooltip("Target transform to follow (typically the Player)")]
    [SerializeField] private Transform target;

    [Header("Settings")]
    [Tooltip("Smooth follow damping factor. Set higher for faster following, 0 for instant snap")]
    [SerializeField] private float smoothSpeed = 10f;

    [Tooltip("Z position offset relative to target (keeps camera back)")]
    [SerializeField] private float zOffset = -10f;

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

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        if (target != null)
        {
            transform.position = new Vector3(target.position.x, target.position.y, zOffset);
        }
    }
}
