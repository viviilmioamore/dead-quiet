using System.Collections.Generic;
using UnityEngine;

// Unified VFX system with object pooling, quality presets (Low/Medium/High), decal & corpse limits (GDD 6.3).
// Auto-initializes on demand and loads VFXSettings from Resources/VFX/VFXSettings.
public class VFXManager : MonoBehaviour
{
    const string QualityPrefKey = "DeadQuiet.VFX.Quality";

    static VFXManager instance;
    public static VFXManager Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("VFXManager");
                instance = go.AddComponent<VFXManager>();
            }
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { instance = null; }

    VFXSettings settings;
    VFXQuality quality = VFXQuality.High;

    readonly Dictionary<string, VFXData> catalog = new Dictionary<string, VFXData>();
    readonly Dictionary<string, Queue<VFXInstance>> pools = new Dictionary<string, Queue<VFXInstance>>();
    readonly Dictionary<string, AudioClip> synthClips = new Dictionary<string, AudioClip>();

    readonly Queue<GameObject> activeBloodDecals = new Queue<GameObject>();
    readonly Queue<ZombieCorpse> activeCorpses = new Queue<ZombieCorpse>();

    AudioSource audioSource;
    Material particleMat;
    Sprite softCircleSprite;
    Sprite squareSprite;

    public VFXSettings Settings => settings;
    public VFXQuality Quality => quality;

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;

        settings = Resources.Load<VFXSettings>("VFX/VFXSettings");
        if (settings != null)
        {
            quality = (VFXQuality)PlayerPrefs.GetInt(QualityPrefKey, (int)settings.defaultQuality);
            foreach (var d in settings.effects)
            {
                if (d != null && !string.IsNullOrEmpty(d.id) && !catalog.ContainsKey(d.id))
                    catalog.Add(d.id, d);
            }
        }

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        Shader sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        particleMat = new Material(sh);

        softCircleSprite = CreateSoftCircleSprite();
        squareSprite = CreateSquareSprite();

        // Ensure screen VFX overlay exists in the scene
        _ = ScreenVFXOverlay.Instance;
    }

    void OnDestroy()
    {
        foreach (var kv in synthClips)
            if (kv.Value != null) Destroy(kv.Value);
        synthClips.Clear();
        if (particleMat != null) Destroy(particleMat);
        if (instance == this) instance = null;
    }

    public void SetQuality(VFXQuality newQuality)
    {
        quality = newQuality;
        PlayerPrefs.SetInt(QualityPrefKey, (int)quality);
        PlayerPrefs.Save();
    }

    public void CycleQuality()
    {
        VFXQuality next = (VFXQuality)(((int)quality + 1) % 3);
        SetQuality(next);
        if (PlayerInventory.Instance != null)
            PlayerInventory.Instance.Notify("Effects Quality: " + next);
    }

    // ---------------- public API ----------------

    public void Play(string id, Vector3 position, Quaternion rotation)
    {
        if (string.IsNullOrEmpty(id) || !catalog.TryGetValue(id, out VFXData data) || data == null) return;

        float mult = settings != null ? settings.GetParticleMultiplier(quality) : 1f;

        if (data.prefab != null)
        {
            var go = Instantiate(data.prefab, position, rotation);
            Destroy(go, Mathf.Max(0.1f, data.duration));
        }
        else
        {
            VFXInstance inst = GetFromPool(data);
            inst.PlayAt(position, rotation, mult);
        }

        PlayAudioAndShake(data);
    }

    public void Play(string id, Vector2 position, float angleDeg = 0f)
    {
        Play(id, new Vector3(position.x, position.y, 0f), Quaternion.Euler(0f, 0f, angleDeg));
    }

    public void PlayTracer(string id, Vector2 start, Vector2 end)
    {
        if (string.IsNullOrEmpty(id) || !catalog.TryGetValue(id, out VFXData data) || data == null) return;
        VFXInstance inst = GetFromPool(data);
        inst.PlayLine(start, end);
    }

    public void PlaySurfaceHit(Collider2D hitCollider, Vector2 hitPoint, Vector2 normal)
    {
        string id = settings != null ? settings.ResolveSurfaceHitVfx(hitCollider) : "hit_stone";
        float angle = normal.sqrMagnitude > 0.001f ? Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg - 90f : 0f;
        Play(id, hitPoint, angle);
    }

    public void SpawnBloodDecal(Vector2 position)
    {
        int maxDecals = settings != null ? settings.maxBloodDecals : 40;
        if (maxDecals <= 0) return;

        GameObject decal;
        if (activeBloodDecals.Count >= maxDecals)
        {
            decal = activeBloodDecals.Dequeue();
            if (decal == null) decal = CreateBloodDecalObject();
        }
        else
        {
            decal = CreateBloodDecalObject();
        }

        decal.transform.position = new Vector3(position.x, position.y, 0f);
        decal.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        float s = Random.Range(0.75f, 1.35f);
        decal.transform.localScale = new Vector3(s, s * Random.Range(0.75f, 1.15f), 1f);
        decal.SetActive(true);
        activeBloodDecals.Enqueue(decal);
    }

    public void RegisterCorpse(ZombieCorpse corpse)
    {
        if (corpse == null) return;
        string layer = settings != null ? settings.effectsSortingLayer : "Effects";
        int order = settings != null ? settings.corpseSortingOrder : 2;
        corpse.PlayFall(layer, order);

        activeCorpses.Enqueue(corpse);
        int maxCorpses = settings != null ? settings.maxCorpses : 20;
        float fadeDur = settings != null ? settings.corpseFadeDuration : 2.0f;

        while (activeCorpses.Count > maxCorpses)
        {
            ZombieCorpse oldest = activeCorpses.Dequeue();
            if (oldest != null) oldest.BeginFadeOut(fadeDur);
        }
    }

    public void ReturnToPool(VFXInstance inst)
    {
        if (inst == null || string.IsNullOrEmpty(inst.EffectId)) return;
        if (!pools.TryGetValue(inst.EffectId, out var q))
        {
            q = new Queue<VFXInstance>();
            pools[inst.EffectId] = q;
        }
        q.Enqueue(inst);
    }

    // ---------------- internals ----------------

    VFXInstance GetFromPool(VFXData data)
    {
        if (!pools.TryGetValue(data.id, out var q))
        {
            q = new Queue<VFXInstance>();
            pools[data.id] = q;
        }

        while (q.Count > 0)
        {
            VFXInstance cached = q.Dequeue();
            if (cached != null) return cached;
        }

        var go = new GameObject("VFX_" + data.id);
        go.transform.SetParent(transform, false);
        var inst = go.AddComponent<VFXInstance>();
        string layer = settings != null ? settings.effectsSortingLayer : "Effects";
        int order = settings != null ? settings.vfxSortingOrder : 15;
        inst.Setup(this, data, particleMat, softCircleSprite, squareSprite, layer, order);
        return inst;
    }

    GameObject CreateBloodDecalObject()
    {
        var go = new GameObject("BloodDecal");
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = softCircleSprite;
        sr.color = new Color(0.45f, 0.03f, 0.03f, 0.78f);
        sr.sortingLayerName = settings != null ? settings.effectsSortingLayer : "Effects";
        sr.sortingOrder = settings != null ? settings.decalSortingOrder : 1;
        return go;
    }

    void PlayAudioAndShake(VFXData data)
    {
        if (data.cameraShakeStrength > 0.001f)
            CameraFollow.Shake(data.cameraShakeStrength, data.cameraShakeDuration);

        if (audioSource == null || data.soundVolume <= 0.001f) return;

        AudioClip clip = data.soundClip;
        if (clip == null && data.synthFrequency > 1f)
            clip = GetOrBuildSynthClip(data);

        if (clip != null)
            audioSource.PlayOneShot(clip, data.soundVolume);
    }

    AudioClip GetOrBuildSynthClip(VFXData data)
    {
        if (synthClips.TryGetValue(data.id, out AudioClip existing) && existing != null) return existing;

        int sr = 22050;
        float dur = Mathf.Clamp(data.synthDuration, 0.04f, 0.8f);
        int samples = Mathf.CeilToInt(sr * dur);
        float[] pcm = new float[samples];
        var rng = new System.Random(data.id.GetHashCode());

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * (6f / dur));
            float tone = Mathf.Sin(2f * Mathf.PI * data.synthFrequency * t);
            float noise = (float)rng.NextDouble() * 2f - 1f;
            pcm[i] = Mathf.Clamp(Mathf.Lerp(tone, noise, data.synthNoiseMix) * env, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("Synth_" + data.id, samples, 1, sr, false);
        clip.SetData(pcm, 0);
        synthClips[data.id] = clip;
        return clip;
    }

    static Sprite CreateSoftCircleSprite()
    {
        const int sz = 32;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        Color[] px = new Color[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float nx = (x / (float)(sz - 1)) * 2f - 1f;
                float ny = (y / (float)(sz - 1)) * 2f - 1f;
                float d = Mathf.Sqrt(nx * nx + ny * ny);
                float a = Mathf.Clamp01(1f - d);
                px[y * sz + x] = new Color(1f, 1f, 1f, a * a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 32f);
    }

    static Sprite CreateSquareSprite()
    {
        const int sz = 8;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        Color[] px = new Color[sz * sz];
        for (int i = 0; i < px.Length; i++) px[i] = Color.white;
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 8f);
    }
}
