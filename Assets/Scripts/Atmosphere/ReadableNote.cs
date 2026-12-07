using UnityEngine;

// Interactive world note: press E when nearby to display NoteData in NoteReaderUI.
public class ReadableNote : MonoBehaviour
{
    public NoteData data;

    Transform player;
    bool inRange;

    void Update()
    {
        if (data == null) return;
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

        float dist = Vector2.Distance(transform.position, player.position);
        inRange = dist <= data.interactRange;

        if (inRange && !NoteReaderUI.Instance.IsOpen && KeyInput.InteractPressed())
        {
            AudioManager.Instance.Play("note_pickup", transform.position);
            NoteReaderUI.Instance.Open(data);
        }
    }

    void OnGUI()
    {
        if (!inRange || data == null || NoteReaderUI.Instance.IsOpen || Camera.main == null) return;
        UIStyleHelper.DrawWorldPrompt(transform.position, data.promptText, 48f);
    }

    void OnDrawGizmosSelected()
    {
        if (data == null) return;
        Gizmos.color = new Color(1f, 0.85f, 0.35f, 0.7f);
        Gizmos.DrawWireSphere(transform.position, data.interactRange);
    }
}
