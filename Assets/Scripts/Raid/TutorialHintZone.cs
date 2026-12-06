using UnityEngine;

// Trigger area (distance based, no collider): shows its hint once when the player comes close.
public class TutorialHintZone : MonoBehaviour
{
    public TutorialHintData data;
    public string hintId = "";
    public float radius = 3f;

    void Update()
    {
        PlayerInventory inv = PlayerInventory.Instance;
        if (inv == null || data == null || TutorialHints.WasShown(hintId)) return;
        if (Vector2.Distance(transform.position, inv.transform.position) > radius) return;

        var hint = data.Find(hintId);
        if (hint == null) return;
        if (hint.requiresItem != null && inv.CountItem(hint.requiresItem) <= 0) return;
        TutorialHints.Request(data, hintId);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 1f, 0.3f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
