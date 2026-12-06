using System.Collections;
using UnityEngine;

// Handles zombie fall animation on death and fades out when evicted by VFXSettings.maxCorpses.
public class ZombieCorpse : MonoBehaviour
{
    SpriteRenderer[] renderers;
    Color[] baseColors;
    bool fading;

    public void PlayFall(string sortingLayer, int sortingOrder)
    {
        renderers = GetComponentsInChildren<SpriteRenderer>();
        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            renderers[i].sortingLayerName = sortingLayer;
            renderers[i].sortingOrder = sortingOrder;
            baseColors[i] = renderers[i].color * new Color(0.55f, 0.50f, 0.50f, 1f);
        }

        StartCoroutine(FallRoutine());
    }

    IEnumerator FallRoutine()
    {
        float dur = 0.28f;
        float t = 0f;
        Vector3 startScale = transform.localScale;
        Vector3 endScale = new Vector3(startScale.x * 1.12f, startScale.y * 0.72f, startScale.z);
        Quaternion startRot = transform.rotation;
        Quaternion endRot = startRot * Quaternion.Euler(0f, 0f, Random.value < 0.5f ? -75f : 75f);

        Color[] startColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null) startColors[i] = renderers[i].color;

        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
            transform.localScale = Vector3.Lerp(startScale, endScale, k);
            transform.rotation = Quaternion.Slerp(startRot, endRot, k);
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].color = Color.Lerp(startColors[i], baseColors[i], k);
            yield return null;
        }
    }

    public void BeginFadeOut(float duration)
    {
        if (fading) return;
        fading = true;
        StartCoroutine(FadeOutRoutine(Mathf.Max(0.2f, duration)));
    }

    IEnumerator FadeOutRoutine(float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float a = 1f - Mathf.Clamp01(t / duration);
            if (renderers != null)
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null) continue;
                    Color c = renderers[i].color;
                    c.a = a;
                    renderers[i].color = c;
                }
            }
            yield return null;
        }
        Destroy(gameObject);
    }
}
