using System.Collections.Generic;
using UnityEngine;

// Enforces a strict active Light2D budget (default <= 8) and culls off-screen / far lamps by player distance.
public class LightBudgetManager : MonoBehaviour
{
    static LightBudgetManager instance;
    public static LightBudgetManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<LightBudgetManager>();
                if (instance == null)
                {
                    var go = new GameObject("LightBudgetManager");
                    instance = go.AddComponent<LightBudgetManager>();
                }
            }
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { instance = null; }

    public LightBudgetConfig config;

    readonly List<LightFlicker> registered = new List<LightFlicker>();
    readonly List<(LightFlicker lamp, float score)> candidates = new List<(LightFlicker, float)>();
    Transform player;
    float nextUpdateTime;

    public int ActiveLightCount { get; private set; }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    public void Register(LightFlicker lamp)
    {
        if (lamp != null && !registered.Contains(lamp))
            registered.Add(lamp);
    }

    public void Unregister(LightFlicker lamp)
    {
        if (lamp != null)
            registered.Remove(lamp);
    }

    void Update()
    {
        float interval = config != null ? Mathf.Max(0.05f, config.updateInterval) : 0.12f;
        if (Time.time < nextUpdateTime) return;
        nextUpdateTime = Time.time + interval;

        EvaluateBudget();
    }

    void EvaluateBudget()
    {
        if (player == null)
        {
            if (PlayerInventory.Instance != null) player = PlayerInventory.Instance.transform;
            else
            {
                var p = GameObject.FindWithTag("Player");
                if (p != null) player = p.transform;
                else
                {
                    var pObj = GameObject.Find("Player");
                    if (pObj != null) player = pObj.transform;
                }
            }
        }

        Camera cam = Camera.main;
        Vector2 refPos = player != null ? (Vector2)player.position : (cam != null ? (Vector2)cam.transform.position : Vector2.zero);
        int maxActive = config != null ? Mathf.Max(1, config.maxActiveLights) : 8;
        float defaultCull = config != null ? config.defaultCullDistance : 24f;
        float pad = config != null ? config.viewportPadding : 0.35f;

        candidates.Clear();

        for (int i = registered.Count - 1; i >= 0; i--)
        {
            var lamp = registered[i];
            if (lamp == null) { registered.RemoveAt(i); continue; }

            if (lamp.IsDeadPattern)
            {
                lamp.SetBudgetActive(false);
                continue;
            }

            float cullDist = lamp.data != null && lamp.data.cullDistance > 0.1f ? lamp.data.cullDistance : defaultCull;
            float dist = Vector2.Distance(refPos, lamp.transform.position);
            if (dist > cullDist)
            {
                lamp.SetBudgetActive(false);
                continue;
            }

            if (cam != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(lamp.transform.position);
                if (vp.x < -pad || vp.x > 1f + pad || vp.y < -pad || vp.y > 1f + pad)
                {
                    lamp.SetBudgetActive(false);
                    continue;
                }
            }

            int prio = lamp.data != null ? lamp.data.priority : 1;
            float score = dist - prio * 2.5f;
            candidates.Add((lamp, score));
        }

        candidates.Sort((a, b) => a.score.CompareTo(b.score));

        ActiveLightCount = 0;
        for (int i = 0; i < candidates.Count; i++)
        {
            bool allow = i < maxActive;
            candidates[i].lamp.SetBudgetActive(allow);
            if (allow) ActiveLightCount++;
        }
    }
}
