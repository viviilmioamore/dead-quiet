using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Something the player can use with E inside the van. Needs a Collider2D.
// Only the closest interactable in range shows the small "E" icon (no object highlight/glow).
public class Interactable : MonoBehaviour
{
    public string zoneName = "Zone";
    public string objectName = "Object";
    public VanInteriorConfig config;

    public event Action<Interactable> Interacted;

    static readonly List<Interactable> all = new List<Interactable>();
    static Interactable best;
    static int bestFrame = -1;
    static Transform playerTransform;

    Collider2D col;
    GameObject icon;

    float Range => config != null ? config.interactRange : 1.3f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        all.Clear();
        best = null;
        bestFrame = -1;
        playerTransform = null;
    }

    void OnEnable() { all.Add(this); }
    void OnDisable() { all.Remove(this); }

    void Awake()
    {
        col = GetComponent<Collider2D>();
        BuildFeedback();
    }

    void Update()
    {
        bool isBest = col != null && FindBest() == this;
        if (icon != null) icon.SetActive(isBest);
        if (isBest && KeyInput.InteractPressed()) Interact();
    }

    void Interact()
    {
        Debug.Log("[Van] " + zoneName + " (" + objectName + ")");
        Interacted?.Invoke(this);
    }

    /// <summary>Distance from the player to the nearest point of this object's collider.</summary>
    public float DistanceToPlayer()
    {
        Transform p = GetPlayer();
        if (p == null || col == null) return float.MaxValue;
        Vector2 pos = p.position;
        return Vector2.Distance(pos, col.ClosestPoint(pos));
    }

    static Transform GetPlayer()
    {
        if (playerTransform == null)
        {
            if (PlayerInventory.Instance != null) playerTransform = PlayerInventory.Instance.transform;
            else
            {
                var pc = FindFirstObjectByType<PlayerController>();
                if (pc != null) playerTransform = pc.transform;
            }
        }
        return playerTransform;
    }

    static Interactable FindBest()
    {
        if (bestFrame == Time.frameCount) return best;
        bestFrame = Time.frameCount;
        best = null;

        float bestDist = float.MaxValue;
        foreach (Interactable it in all)
        {
            if (it == null || it.col == null) continue;
            float d = it.DistanceToPlayer();
            if (d <= it.Range && d < bestDist) { bestDist = d; best = it; }
        }
        return best;
    }

    // ---------- visual feedback (built at runtime from the config) ----------

    void BuildFeedback()
    {
        if (config == null || col == null) return;

        Material unlit = new Material(Shader.Find("Sprites/Default"));
        Bounds b = col.bounds;

        // Small readable "E" icon above the object (no highlight/glow on the object itself)
        icon = new GameObject("E_Icon");
        icon.transform.SetParent(transform, false);
        icon.transform.position = new Vector3(b.center.x, b.max.y + config.iconOffset, 0f);

        UITheme theme = UITheme.Current;
        if (config.circleSprite != null)
        {
            var bg = new GameObject("Bg");
            bg.transform.SetParent(icon.transform, false);
            float s = config.iconSize / config.circleSprite.bounds.size.x;
            bg.transform.localScale = new Vector3(s, s, 1f);
            var bgr = bg.AddComponent<SpriteRenderer>();
            bgr.sprite = config.circleSprite;
            bgr.sharedMaterial = unlit;
            bgr.color = theme != null ? theme.panelColor : config.iconBackgroundColor;
            bgr.sortingLayerName = "Effects";
            bgr.sortingOrder = config.iconOrder;
        }

        var textGo = new GameObject("Text");
        textGo.transform.SetParent(icon.transform, false);
        textGo.transform.localPosition = Vector3.zero;
        textGo.transform.localScale = Vector3.one * (config.iconSize * 0.14f);
        var tmp = textGo.AddComponent<TextMeshPro>();
        tmp.text = "E";
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = theme != null ? theme.highlightAmber : config.iconTextColor;
        tmp.sortingLayerID = SortingLayer.NameToID("Effects");
        tmp.sortingOrder = config.iconOrder + 1;
        var themed = textGo.AddComponent<ThemedText>();
        themed.role = UITextRole.Small;
        themed.Apply();
        icon.SetActive(false);
    }
}
