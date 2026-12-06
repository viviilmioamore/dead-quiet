using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Expanding visual/functional sound ring. As the radius grows it notifies
/// IHearSound listeners (zombies) when it reaches them.
/// </summary>
[RequireComponent(typeof(LineRenderer))]
public class SoundWave : MonoBehaviour
{
    [SerializeField] private int segments = 64;
    private LineRenderer lineRenderer;

    private float targetRadius = 1f;
    private float currentRadius = 0.05f;
    private float expansionSpeed = 25f;
    private float fadeDuration = 0.35f;
    private float fadeTimer = 0f;
    private bool isFading = false;
    private Color ringColor = new Color(1f, 0.2f, 0.2f, 0.7f);

    private Vector3[] unitCirclePoints;
    private readonly HashSet<IHearSound> notifiedListeners = new HashSet<IHearSound>();
    private Vector2 origin;

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        ConfigureLineRenderer();
        PrecomputeCircle();
    }

    private void ConfigureLineRenderer()
    {
        lineRenderer.useWorldSpace = false;
        lineRenderer.loop = true;
        lineRenderer.startWidth = 0.15f;
        lineRenderer.endWidth = 0.15f;

        if (lineRenderer.sharedMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            lineRenderer.material = new Material(shader);
        }

        lineRenderer.startColor = ringColor;
        lineRenderer.endColor = ringColor;
        lineRenderer.sortingLayerName = "Effects";
        lineRenderer.sortingOrder = 10;
    }

    private void PrecomputeCircle()
    {
        unitCirclePoints = new Vector3[segments];
        float angleStep = (2f * Mathf.PI) / segments;
        for (int i = 0; i < segments; i++)
        {
            float angle = i * angleStep;
            unitCirclePoints[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        }
        lineRenderer.positionCount = segments;
    }

    public void Initialize(float radius, SoundConfig config)
    {
        targetRadius = radius;
        currentRadius = 0.05f;
        origin = transform.position;
        notifiedListeners.Clear();
        isFading = false;
        fadeTimer = 0f;

        if (config != null)
        {
            expansionSpeed = config.RingExpansionSpeed;
            fadeDuration = config.RingFadeTime;
            lineRenderer.startWidth = config.RingLineWidth;
            lineRenderer.endWidth = config.RingLineWidth;
        }

        // Color by radius: quiet yellow -> medium orange -> loud red (from VFXSettings SO)
        VFXSettings vfxSettings = VFXManager.Instance != null ? VFXManager.Instance.Settings : null;
        ringColor = vfxSettings != null ? vfxSettings.GetSoundWaveColor(radius) : DefaultColorForRadius(radius);
        lineRenderer.startColor = ringColor;
        lineRenderer.endColor = ringColor;

        UpdateRingPositions(currentRadius);
        // Immediate check so listeners already inside the tiny start radius are notified
        SoundSystem.NotifyReachedListeners(origin, currentRadius, targetRadius, notifiedListeners);
    }

    private void Update()
    {
        if (!isFading)
        {
            currentRadius += expansionSpeed * Time.deltaTime;
            if (currentRadius >= targetRadius)
            {
                currentRadius = targetRadius;
                isFading = true;
            }

            UpdateRingPositions(currentRadius);
            SoundSystem.NotifyReachedListeners(origin, currentRadius, targetRadius, notifiedListeners);
        }
        else
        {
            fadeTimer += Time.deltaTime;
            float alpha = Mathf.Lerp(ringColor.a, 0f, fadeTimer / Mathf.Max(0.01f, fadeDuration));
            Color currentColor = new Color(ringColor.r, ringColor.g, ringColor.b, alpha);
            lineRenderer.startColor = currentColor;
            lineRenderer.endColor = currentColor;

            if (fadeTimer >= fadeDuration)
            {
                Destroy(gameObject);
            }
        }
    }

    private static Color DefaultColorForRadius(float r)
    {
        if (r <= 5f) return new Color(1.0f, 0.92f, 0.28f, 0.72f);
        if (r >= 15f) return new Color(1.0f, 0.18f, 0.14f, 0.85f);
        return new Color(1.0f, 0.55f, 0.15f, 0.78f);
    }

    private void UpdateRingPositions(float radius)
    {
        if (unitCirclePoints == null || unitCirclePoints.Length != segments)
        {
            PrecomputeCircle();
        }

        Vector3[] positions = new Vector3[segments];
        for (int i = 0; i < segments; i++)
        {
            positions[i] = unitCirclePoints[i] * radius;
        }
        lineRenderer.SetPositions(positions);
    }
}
