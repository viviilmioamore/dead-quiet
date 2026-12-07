using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Automatically attaches to all Button, Toggle, Slider, and inventory slot UI controls across
/// every scene, playing ui_hover, ui_click, ui_back, and ui_error via AudioManager.
/// Also provides static helpers for panel open/close and reward claim sounds.
/// </summary>
public class UISoundHook : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    public bool isBackButton;

    Selectable selectable;
    Slider slider;
    Toggle toggle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void SpawnAutoAttacher()
    {
        if (FindFirstObjectByType<UISoundAutoAttacher>() != null) return;
        var go = new GameObject("UISoundAutoAttacher");
        DontDestroyOnLoad(go);
        go.AddComponent<UISoundAutoAttacher>();
    }

    void Awake()
    {
        selectable = GetComponent<Selectable>();
        slider = GetComponent<Slider>();
        toggle = GetComponent<Toggle>();

        string n = gameObject.name.ToLowerInvariant();
        if (n.Contains("back") || n.Contains("close") || n.Contains("cancel") || n.Contains("resume"))
            isBackButton = true;

        if (slider != null)
            slider.onValueChanged.AddListener(_ => Play("ui_click"));
        if (toggle != null)
            toggle.onValueChanged.AddListener(_ => Play("ui_click"));
    }

    public void OnPointerEnter(PointerEventData _)
    {
        if (selectable != null && !selectable.interactable) return;
        Play("ui_hover");
    }

    public void OnPointerClick(PointerEventData _)
    {
        if (selectable != null && !selectable.interactable)
        {
            Play("ui_error");
            return;
        }
        Play(isBackButton ? "ui_back" : "ui_click");
    }

    public static void Play(string id)
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play(id);
    }

    public static void PlayOpenPanel() => Play("ui_open_panel");
    public static void PlayClosePanel() => Play("ui_close_panel");
    public static void PlayClaimReward() => Play("daily_reward_claim");
    public static void PlayNotification() => Play("ui_notification");
}

/// <summary>
/// Periodically hooks any dynamically spawned Buttons, Toggles, Sliders, and ItemIconViews with UISoundHook.
/// </summary>
public class UISoundAutoAttacher : MonoBehaviour
{
    float nextScanTime;

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
    void OnSceneLoaded(Scene s, LoadSceneMode m) => ScanAndAttach();

    void Update()
    {
        if (Time.unscaledTime < nextScanTime) return;
        nextScanTime = Time.unscaledTime + 0.6f;
        ScanAndAttach();
    }

    void ScanAndAttach()
    {
        var selectables = FindObjectsByType<Selectable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < selectables.Length; i++)
        {
            var s = selectables[i];
            if (s != null && s.GetComponent<UISoundHook>() == null)
                s.gameObject.AddComponent<UISoundHook>();
        }

        var slots = FindObjectsByType<ItemIconView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < slots.Length; i++)
        {
            var iv = slots[i];
            if (iv != null && iv.GetComponent<UISoundHook>() == null)
                iv.gameObject.AddComponent<UISoundHook>();
        }
    }
}
