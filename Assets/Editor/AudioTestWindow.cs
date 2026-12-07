using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor utility window (Tools > Audio Test) listing every registered AudioEventData ID,
/// showing clip assignment status, providing a Play button per event, and displaying
/// a diagnostics list of all events missing audio clips.
/// </summary>
public class AudioTestWindow : EditorWindow
{
    AudioLibrary library;
    string searchFilter = "";
    bool showMissingOnly;
    bool showDiagnostics;
    Vector2 scrollPos;
    AudioSource previewSource;

    [MenuItem("Tools/Audio Test")]
    public static void Open()
    {
        var w = GetWindow<AudioTestWindow>("Audio Test");
        w.minSize = new Vector2(560f, 440f);
    }

    void OnEnable()
    {
        library = Resources.Load<AudioLibrary>("Audio/AudioLibrary");
    }

    void OnDisable()
    {
        if (previewSource != null)
        {
            DestroyImmediate(previewSource.gameObject);
            previewSource = null;
        }
    }

    void OnGUI()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("Reload Library", EditorStyles.toolbarButton, GUILayout.Width(110)))
            library = Resources.Load<AudioLibrary>("Audio/AudioLibrary");
        if (GUILayout.Button("Rebuild Assets", EditorStyles.toolbarButton, GUILayout.Width(110)))
        {
            AudioSystemBuilder.BuildAll();
            library = Resources.Load<AudioLibrary>("Audio/AudioLibrary");
        }
        GUILayout.Space(8);
        searchFilter = GUILayout.TextField(searchFilter, EditorStyles.toolbarSearchField);
        showMissingOnly = GUILayout.Toggle(showMissingOnly, "Missing Only", EditorStyles.toolbarButton, GUILayout.Width(95));
        showDiagnostics = GUILayout.Toggle(showDiagnostics, "Diagnostics", EditorStyles.toolbarButton, GUILayout.Width(90));
        EditorGUILayout.EndHorizontal();

        if (library == null)
        {
            EditorGUILayout.HelpBox("AudioLibrary not found at Assets/Resources/Audio/AudioLibrary.asset. Click 'Rebuild Assets' above.", MessageType.Warning);
            return;
        }

        int total = library.events != null ? library.events.Count : 0;
        int assigned = 0;
        var missingIds = new List<string>();
        if (library.events != null)
        {
            foreach (var ev in library.events)
            {
                if (ev == null) continue;
                if (ev.HasClip()) assigned++;
                else missingIds.Add(ev.id);
            }
        }

        EditorGUILayout.LabelField($"Total Events: {total}   |   Assigned: {assigned}   |   Empty (Silent): {missingIds.Count}", EditorStyles.boldLabel);

        if (showDiagnostics)
        {
            EditorGUILayout.HelpBox($"Events without assigned AudioClips ({missingIds.Count}):\n" + string.Join(", ", missingIds), MessageType.Info);
        }

        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);
        string filterLow = string.IsNullOrEmpty(searchFilter) ? "" : searchFilter.ToLowerInvariant();

        if (library.events != null)
        {
            foreach (var ev in library.events)
            {
                if (ev == null) continue;
                bool hasClip = ev.HasClip();
                if (showMissingOnly && hasClip) continue;
                if (!string.IsNullOrEmpty(filterLow) && !ev.id.ToLowerInvariant().Contains(filterLow) && !ev.mixerGroup.ToString().ToLowerInvariant().Contains(filterLow))
                    continue;

                EditorGUILayout.BeginHorizontal("box");
                EditorGUILayout.LabelField(ev.id, GUILayout.Width(210));
                EditorGUILayout.LabelField(ev.mixerGroup.ToString(), GUILayout.Width(75));

                Color prevCol = GUI.contentColor;
                GUI.contentColor = hasClip ? new Color(0.45f, 0.95f, 0.55f) : new Color(0.95f, 0.72f, 0.30f);
                EditorGUILayout.LabelField(hasClip ? $"Clip ({ev.clips.Length})" : "Empty", GUILayout.Width(75));
                GUI.contentColor = prevCol;

                if (GUILayout.Button("Select", GUILayout.Width(55)))
                    Selection.activeObject = ev;

                if (GUILayout.Button("Play", GUILayout.Width(55)))
                    PreviewEvent(ev);

                EditorGUILayout.EndHorizontal();
            }
        }
        EditorGUILayout.EndScrollView();
    }

    void PreviewEvent(AudioEventData ev)
    {
        if (ev == null) return;
        if (Application.isPlaying)
        {
            AudioManager.Instance.Play(ev.id);
            return;
        }

        AudioClip clip = ev.PickRandomClip();
        if (clip == null) return;

        if (previewSource == null)
        {
            var go = new GameObject("AudioTestPreview") { hideFlags = HideFlags.HideAndDontSave };
            previewSource = go.AddComponent<AudioSource>();
        }
        previewSource.clip = clip;
        previewSource.volume = ev.volumeRange.y;
        previewSource.pitch = Random.Range(ev.pitchRange.x, ev.pitchRange.y);
        previewSource.Play();
    }
}
