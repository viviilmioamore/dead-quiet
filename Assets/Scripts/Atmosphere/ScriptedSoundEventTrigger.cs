using System.Collections;
using UnityEngine;

// Triggers once per raid when the player enters triggerRadius, emitting a SoundWave at soundOrigin
// so nearby zombies investigate using their existing AI (Suspicious state).
public class ScriptedSoundEventTrigger : MonoBehaviour
{
    public ScriptedSoundEventData data;
    [Tooltip("Remote world position where the sound originates (defaults to this transform if null)")]
    public Transform soundOrigin;

    Transform player;
    bool triggered;
    static AudioClip cachedCrashClip;

    void Update()
    {
        if (triggered || data == null) return;

        if (player == null)
        {
            if (PlayerInventory.Instance != null) player = PlayerInventory.Instance.transform;
            else
            {
                var p = GameObject.Find("Player");
                if (p != null) player = p.transform;
            }
        }
        if (player == null) return;

        if (Vector2.Distance(transform.position, player.position) <= data.triggerRadius)
        {
            triggered = true;
            StartCoroutine(FireRoutine());
        }
    }

    IEnumerator FireRoutine()
    {
        if (data.delaySeconds > 0f)
            yield return new WaitForSeconds(data.delaySeconds);

        Vector2 pos = soundOrigin != null ? (Vector2)soundOrigin.position : (Vector2)transform.position;

        // Real SoundWave -> nearby zombies react with Suspicious state via existing AI
        SoundSystem.Emit(pos, data.soundRadius);

        if (!string.IsNullOrEmpty(data.vfxId))
            VFXManager.Instance.Play(data.vfxId, pos);

        AudioClip clip = data.audioClip != null ? data.audioClip : GetSynthCrash();
        if (clip != null && data.audioVolume > 0.001f)
            AudioSource.PlayClipAtPoint(clip, new Vector3(pos.x, pos.y, 0f), data.audioVolume);

        if (!string.IsNullOrEmpty(data.subtitleHint) && PlayerInventory.Instance != null)
            PlayerInventory.Instance.Notify(data.subtitleHint);
    }

    static AudioClip GetSynthCrash()
    {
        if (cachedCrashClip != null) return cachedCrashClip;
        int sr = 22050;
        int n = Mathf.CeilToInt(sr * 0.48f);
        float[] pcm = new float[n];
        var rng = new System.Random(404);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 7.5f);
            float noise = (float)rng.NextDouble() * 2f - 1f;
            float boom = Mathf.Sin(2f * Mathf.PI * 72f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 195f * t) * 0.25f;
            pcm[i] = Mathf.Clamp((boom + noise * 0.65f) * env * 0.85f, -1f, 1f);
        }
        cachedCrashClip = AudioClip.Create("Synth_ScriptedCrash", n, 1, sr, false);
        cachedCrashClip.SetData(pcm, 0);
        return cachedCrashClip;
    }

    void OnDrawGizmosSelected()
    {
        if (data == null) return;
        Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.65f);
        Gizmos.DrawWireSphere(transform.position, data.triggerRadius);
        if (soundOrigin != null)
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.65f);
            Gizmos.DrawLine(transform.position, soundOrigin.position);
            Gizmos.DrawWireSphere(soundOrigin.position, data.soundRadius);
        }
    }
}
