using System.Collections;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class SoundDummy : MonoBehaviour, IHearSound
{
    [Header("Visual Feedback")]
    [Tooltip("Default color when idle")]
    [SerializeField] private Color normalColor = new Color(0.6f, 0.6f, 0.6f, 1f);

    [Tooltip("Color to flash when sound is heard")]
    [SerializeField] private Color hearingColor = Color.yellow;

    [Tooltip("Duration of the yellow flash in seconds")]
    [SerializeField] private float flashDuration = 0.5f;

    private SpriteRenderer spriteRenderer;
    private Coroutine flashCoroutine;

    public Vector2 ListenerPosition => transform.position;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            spriteRenderer.color = normalColor;
        }
    }

    private void OnEnable()
    {
        SoundSystem.RegisterListener(this);
    }

    private void OnDisable()
    {
        SoundSystem.UnregisterListener(this);
    }

    public void OnHearSound(Vector2 soundOrigin, float soundRadius)
    {
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
        }
        flashCoroutine = StartCoroutine(FlashYellowRoutine());
    }

    private IEnumerator FlashYellowRoutine()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.color = hearingColor;
        }

        yield return new WaitForSeconds(flashDuration);

        if (spriteRenderer != null)
        {
            spriteRenderer.color = normalColor;
        }
        flashCoroutine = null;
    }
}
