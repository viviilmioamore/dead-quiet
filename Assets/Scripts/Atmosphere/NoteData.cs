using UnityEngine;

// Readable note text and interaction settings (ScriptableObject).
[CreateAssetMenu(fileName = "NoteData", menuName = "DeadQuiet/Atmosphere/Note Data")]
public class NoteData : ScriptableObject
{
    public string noteId;
    public string title = "Note";
    [TextArea(2, 6)]
    public string body;
    public float interactRange = 1.7f;
    public string promptText = "Press [E] — Read";
}
