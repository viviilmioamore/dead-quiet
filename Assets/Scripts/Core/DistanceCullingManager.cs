using System.Collections.Generic;
using UnityEngine;

// Disables far-away zombie AI and ambient particle systems beyond radii defined in DistanceCullingConfig.
// Keeps large scenes (120x80+) running at high, stable FPS without breaking nearby gameplay.
public class DistanceCullingManager : MonoBehaviour
{
    public DistanceCullingConfig config;

    readonly List<ZombieController> zombies = new List<ZombieController>();
    readonly List<ParticleSystem> particles = new List<ParticleSystem>();
    Transform player;
    float nextCheckTime;

    void Start()
    {
        zombies.AddRange(FindObjectsByType<ZombieController>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        particles.AddRange(FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        FindPlayer();
    }

    void FindPlayer()
    {
        if (PlayerInventory.Instance != null) player = PlayerInventory.Instance.transform;
        else
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }
    }

    void Update()
    {
        float interval = config != null ? Mathf.Max(0.1f, config.checkInterval) : 0.25f;
        if (Time.time < nextCheckTime) return;
        nextCheckTime = Time.time + interval;

        if (player == null) { FindPlayer(); if (player == null) return; }
        Vector2 p = player.position;

        float aiRadSq = (config != null ? config.aiActiveRadius : 38f);
        aiRadSq *= aiRadSq;

        for (int i = zombies.Count - 1; i >= 0; i--)
        {
            var z = zombies[i];
            if (z == null) { zombies.RemoveAt(i); continue; }
            var zh = z.GetComponent<ZombieHealth>();
            if (zh != null && zh.IsDead) continue;

            float dSq = ((Vector2)z.transform.position - p).sqrMagnitude;
            bool shouldRun = dSq <= aiRadSq || z.CurrentState == ZombieController.ZombieState.Alert;
            if (z.enabled != shouldRun)
            {
                z.enabled = shouldRun;
                var mover = z.GetComponent<ZombieMover>();
                if (mover != null)
                {
                    if (!shouldRun) mover.Stop();
                    mover.enabled = shouldRun;
                }
                if (!shouldRun)
                {
                    var rb = z.GetComponent<Rigidbody2D>();
                    if (rb != null) rb.linearVelocity = Vector2.zero;
                }
            }
        }

        float ptRadSq = (config != null ? config.particleActiveRadius : 28f);
        ptRadSq *= ptRadSq;
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            var ps = particles[i];
            if (ps == null) { particles.RemoveAt(i); continue; }
            float dSq = ((Vector2)ps.transform.position - p).sqrMagnitude;
            bool active = dSq <= ptRadSq;
            if (active && !ps.isPlaying) ps.Play();
            else if (!active && ps.isPlaying) ps.Pause();
        }
    }
}
