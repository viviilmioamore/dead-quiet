using System;
using System.Collections.Generic;
using UnityEngine;

// Shows each hint only once (remembered in PlayerPrefs), one at a time, short text at the top of the screen.
public static class TutorialHints
{
    const string Key = "DeadQuiet.Hints.Shown";
    static readonly HashSet<string> shown = new HashSet<string>();
    static bool loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { shown.Clear(); loaded = false; Host.Clear(); }

    static void Load()
    {
        if (loaded) return;
        loaded = true;
        foreach (string s in PlayerPrefs.GetString(Key, "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) shown.Add(s);
    }

    public static bool WasShown(string id) { Load(); return shown.Contains(id); }

    /// <summary>Queues the hint if it was not shown before. Returns true if it was queued.</summary>
    public static bool Request(TutorialHintData data, string id)
    {
        Load();
        TutorialHintData.Hint hint = data != null ? data.Find(id) : null;
        if (hint == null || shown.Contains(id)) return false;

        shown.Add(id);
        PlayerPrefs.SetString(Key, string.Join(";", shown));
        PlayerPrefs.Save();
        Host.Enqueue(data, hint);
        return true;
    }

    public static void ResetAll()
    {
        shown.Clear();
        loaded = true;
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
    }

    class Host : MonoBehaviour
    {
        static Host instance;
        readonly Queue<TutorialHintData.Hint> queue = new Queue<TutorialHintData.Hint>();
        TutorialHintData data;
        TutorialHintData.Hint current;
        float until, nextAllowed;
        GUIStyle style;

        public static void Clear() { instance = null; }

        public static void Enqueue(TutorialHintData d, TutorialHintData.Hint h)
        {
            if (instance == null) instance = new GameObject("TutorialHints").AddComponent<Host>();
            instance.data = d;
            instance.queue.Enqueue(h);
        }

        void Update()
        {
            if (current != null && Time.unscaledTime >= until) { current = null; nextAllowed = Time.unscaledTime + (data != null ? data.gapSeconds : 0.5f); }
            if (current == null && queue.Count > 0 && Time.unscaledTime >= nextAllowed)
            {
                current = queue.Dequeue();
                until = Time.unscaledTime + current.seconds;
            }
        }

        void OnGUI()
        {
            if (current == null) return;
            float s = UIStyleHelper.Scale;
            GUIStyle st = UIStyleHelper.PromptStyle;
            st.fontSize = Mathf.Max(UIStyleHelper.CaptionFontSize, data != null ? Mathf.RoundToInt(data.fontSize * s) : UIStyleHelper.CaptionFontSize);
            float w = Mathf.Min(900f * s, Screen.width - 40f);
            float h = st.CalcHeight(new GUIContent(current.text), w) + 12f * s;
            GUI.Box(new Rect((Screen.width - w) * 0.5f, 32f * s, w, h), current.text, st);
        }
    }
}
