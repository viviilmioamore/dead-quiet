using System;
using System.Collections.Generic;
using UnityEngine;

// Tutorial hint texts (ScriptableObject). Create via: Create > DeadQuiet > Tutorial Hint Data
[CreateAssetMenu(menuName = "DeadQuiet/Tutorial Hint Data", fileName = "TutorialHintData")]
public class TutorialHintData : ScriptableObject
{
    [Serializable]
    public class Hint
    {
        public string id = "hint";
        [TextArea(1, 3)] public string text = "";
        public float seconds = 5f;
        [Tooltip("Optional: shown only while the player carries this item")]
        public ItemData requiresItem;
    }

    public List<Hint> hints = new List<Hint>();
    public float gapSeconds = 0.6f;
    public int fontSize = 20;

    public Hint Find(string id)
    {
        foreach (var h in hints) if (h.id == id) return h;
        return null;
    }
}
