using System.Collections.Generic;
using UnityEngine;

// A crate / cabinet. Hold E near it to search. Searching makes noise.
// Needs a Collider2D on the object (so it is solid) and a LootTable asset.
// After searching, the container visually changes color to indicate it's been looted.
public class LootContainer : MonoBehaviour
{
    [Header("Contents")]
    public LootTable table;

    [Header("Visual Feedback")]
    [Tooltip("Color applied to the SpriteRenderer when the container is empty")]
    public Color emptyColor = new Color(0.3f, 0.3f, 0.3f, 1f);

    // Tunable values come from the LootTable asset (ScriptableObject), not from this component.
    float interactRange => table != null ? table.interactRange : 1.5f;
    float searchTime => table != null ? table.searchTime : 1.5f;
    float searchNoiseRadius => table != null ? table.searchNoiseRadius : 3f;
    float noiseInterval => table != null ? table.noiseInterval : 0.75f;

    readonly List<ItemData> contents = new List<ItemData>();
    bool searching;
    bool needRelease;      // after a search ends you must release E before searching again
    float progress;
    float nextNoise;
    bool wasLooted;        // true once the container has been fully emptied
    SpriteRenderer spriteRenderer;
    Color originalColor;

    /// <summary>Read-only snapshot of what is inside this container.</summary>
    public IReadOnlyList<ItemData> Contents => contents;
    public bool IsEmpty => contents.Count == 0;
    public bool IsSearching => searching;
    public float SearchProgress => searchTime > 0f ? Mathf.Clamp01(progress / searchTime) : 1f;

    void Awake()
    {
        if (table != null) contents.AddRange(table.items);

        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) originalColor = spriteRenderer.color;
    }

    void Update()
    {
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null) return;

        if (!KeyInput.InteractHeld()) needRelease = false;

        float dist = Vector2.Distance(transform.position, inv.transform.position);
        bool canSearch = dist <= interactRange && contents.Count > 0 && !needRelease;

        if (canSearch && KeyInput.InteractHeld())
        {
            if (!searching)
            {
                searching = true;
                progress = 0f;
                EmitNoise();
                nextNoise = Time.time + noiseInterval;
            }

            progress += Time.deltaTime;

            if (Time.time >= nextNoise)
            {
                EmitNoise();
                nextNoise = Time.time + noiseInterval;
            }

            if (progress >= searchTime)
            {
                TransferItems(inv);
                searching = false;
                needRelease = true;
            }
        }
        else
        {
            searching = false;
        }
    }

    void EmitNoise()
    {
        // Uses the SoundSystem from the SoundWave step: Emit(position, radius)
        SoundSystem.Emit(transform.position, searchNoiseRadius);
    }

    void TransferItems(PlayerInventory inv)
    {
        int picked = 0;
        int i = 0;
        while (i < contents.Count)
        {
            if (inv.TryAdd(contents[i], true)) { contents.RemoveAt(i); picked++; }
            else i++; // does not fit, stays in the crate
        }

        if (contents.Count > 0) inv.Notify("Backpack is full! Took " + picked + ", left " + contents.Count);
        else inv.Notify("Took " + picked + " item(s)");

        // Visual feedback: dim the sprite when empty
        if (contents.Count == 0 && !wasLooted)
        {
            wasLooted = true;
            if (spriteRenderer != null) spriteRenderer.color = emptyColor;
        }
    }

    // ---------- IMGUI hints and loot preview ----------

    void OnGUI()
    {
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null || Camera.main == null) return;

        float dist = Vector2.Distance(transform.position, inv.transform.position);
        if (dist > interactRange) return;

        Vector3 sp = Camera.main.WorldToScreenPoint(transform.position);
        float x = sp.x;
        float y = Screen.height - sp.y - 50f;

        if (searching)
        {
            PlayerInventory.DrawProgressBar(new Rect(x - 50f, y, 100f, 12f), progress / searchTime);
        }
        else if (contents.Count == 0)
        {
            GUI.Label(new Rect(x - 80f, y, 160f, 24f), "Empty");
        }
        else
        {
            // Show hint + item preview
            GUI.Label(new Rect(x - 80f, y, 160f, 24f), "Hold E to search");

            // Mini loot preview: list of item names below the hint
            float previewY = y + 22f;
            // Build a summary of item names with counts
            var summary = new Dictionary<string, int>();
            foreach (var item in contents)
            {
                if (summary.ContainsKey(item.displayName)) summary[item.displayName]++;
                else summary[item.displayName] = 1;
            }
            foreach (var kv in summary)
            {
                string line = kv.Value > 1 ? kv.Key + " x" + kv.Value : kv.Key;
                GUI.Label(new Rect(x - 80f, previewY, 160f, 20f), "  " + line);
                previewY += 18f;
            }
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, interactRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, searchNoiseRadius);
    }
}
