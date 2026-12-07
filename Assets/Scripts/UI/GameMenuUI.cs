using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Unified Main Menu (DEAD QUIET), Pause Menu (Esc), and Settings Panel (Master/Music/SFX, Effects Quality, UI Scale).
/// Auto-initializes across Van and Raid scenes with zero extra scene setup.
/// </summary>
public class GameMenuUI : MonoBehaviour
{
    static GameMenuUI instance;
    static bool mainMenuShownThisSession;

    enum ScreenState { None, MainMenu, Pause, Settings }

    ScreenState state = ScreenState.None;
    ScreenState returnFromSettings = ScreenState.Pause;

    Canvas canvas;
    GameObject dimBg;
    GameObject mainPanel;
    GameObject pausePanel;
    GameObject settingsPanel;

    UIPanelAnimator mainAnim;
    UIPanelAnimator pauseAnim;
    UIPanelAnimator settingsAnim;

    TextMeshProUGUI masterValTmp;
    TextMeshProUGUI musicValTmp;
    TextMeshProUGUI sfxValTmp;
    TextMeshProUGUI uiValTmp;
    TextMeshProUGUI ambValTmp;
    TextMeshProUGUI qualityValTmp;
    TextMeshProUGUI scaleValTmp;
    TextMeshProUGUI fullscreenValTmp;
    TextMeshProUGUI resolutionValTmp;

    static readonly Vector2Int[] SupportedResolutions =
    {
        new Vector2Int(1280, 720),
        new Vector2Int(1600, 900),
        new Vector2Int(1920, 1080),
        new Vector2Int(1920, 1200),
        new Vector2Int(2560, 1080)
    };
    int resolutionIndex = 2;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic()
    {
        instance = null;
        mainMenuShownThisSession = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoSpawn()
    {
        if (instance != null) return;
        var go = new GameObject("GameMenuUI");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameMenuUI>();
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    void Start()
    {
        BuildUI();
        if (!mainMenuShownThisSession && SceneManager.GetActiveScene().name == "Van")
        {
            mainMenuShownThisSession = true;
            SetState(ScreenState.MainMenu);
        }
        else
        {
            SetState(ScreenState.None);
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!mainMenuShownThisSession && scene.name == "Van")
        {
            mainMenuShownThisSession = true;
            SetState(ScreenState.MainMenu);
            return;
        }
        if (state != ScreenState.MainMenu) SetState(ScreenState.None);
    }

    void Update()
    {
        if (!KeyInput.CancelPressed()) return;

        if (state == ScreenState.Settings)
        {
            SetState(returnFromSettings);
            return;
        }
        if (state == ScreenState.Pause)
        {
            SetState(ScreenState.None);
            return;
        }
        if (state == ScreenState.MainMenu)
        {
            return;
        }

        // Open Pause only when no other modal panel (Map, RepairBoard, Storage, NoteReader, DailySupplies) has locked input
        if (!PlayerController.InputLocked
            && (NoteReaderUI.Instance == null || !NoteReaderUI.Instance.IsOpen)
            && (DailySuppliesUI.Instance == null || !DailySuppliesUI.Instance.IsOpen))
        {
            SetState(ScreenState.Pause);
        }
    }

    void SetState(ScreenState next)
    {
        state = next;
        bool anyOpen = state != ScreenState.None;
        if (anyOpen) UIKit.EnsureEventSystem();

        if (canvas != null) canvas.gameObject.SetActive(anyOpen);
        if (dimBg != null) dimBg.SetActive(anyOpen);
        if (mainPanel != null) mainPanel.SetActive(state == ScreenState.MainMenu);
        if (pausePanel != null) pausePanel.SetActive(state == ScreenState.Pause);
        if (settingsPanel != null) settingsPanel.SetActive(state == ScreenState.Settings);

        PlayerController.InputLocked = anyOpen;
        Time.timeScale = anyOpen ? 0f : 1f;

        if (AudioManager.Instance != null)
        {
            if (AudioManager.Instance.Music != null)
                AudioManager.Instance.Music.SetMenuMusicActive(state == ScreenState.MainMenu);
            AudioManager.Instance.Play(anyOpen ? "ui_open_panel" : "ui_close_panel");
        }

        if (state == ScreenState.MainMenu && mainAnim != null) mainAnim.PlayOpen();
        else if (state == ScreenState.Pause && pauseAnim != null) pauseAnim.PlayOpen();
        else if (state == ScreenState.Settings)
        {
            RefreshSettingsLabels();
            if (settingsAnim != null) settingsAnim.PlayOpen();
        }
    }

    void BuildUI()
    {
        UITheme t = UITheme.Current;
        canvas = UIKit.CreateAdaptiveCanvas("GameMenuCanvas", 250);
        DontDestroyOnLoad(canvas.gameObject);

        var dim = UIKit.NewRect("DimOverlay", canvas.transform);
        UIKit.Stretch(dim);
        UIKit.AddPanel(dim, t != null ? t.dimOverlayColor : new Color(0.03f, 0.04f, 0.05f, 0.82f));
        dimBg = dim.gameObject;

        BuildMainMenuPanel(t);
        BuildPausePanel(t);
        BuildSettingsPanel(t);
    }

    void BuildMainMenuPanel(UITheme t)
    {
        var panel = UIKit.NewRect("MainMenuPanel", canvas.transform);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(720f, 790f);
        UIKit.AddPanel(panel, t != null ? t.panelColor : new Color(0.08f, 0.09f, 0.11f, 0.94f));
        UIKit.AddBorder(panel.gameObject, t, t != null ? t.accentRust : (Color?)null);

        var vlg = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(44, 44, 42, 38);
        vlg.spacing = 18f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var title = UIKit.AddText("Title", panel, "DEAD QUIET", UITextRole.Heading, t != null ? t.highlightAmber : Color.yellow, TextAlignmentOptions.Center, true, t);
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 84f;

        var sub = UIKit.AddText("Subtitle", panel, "SILENCE IS SURVIVAL", UITextRole.Small, t != null ? t.secondarySage : Color.gray, TextAlignmentOptions.Center, false, t);
        sub.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

        AddMenuButton(panel, "Continue", () => SetState(ScreenState.None), t, true);
        AddMenuButton(panel, "New Game", () =>
        {
            MapState.ResetProgress();
            TutorialHints.ResetAll();
            SetState(ScreenState.None);
            SceneManager.LoadScene("Van");
        }, t, false);
        AddMenuButton(panel, "Daily Supplies", () => DailySuppliesUI.OpenModal(true), t, false);
        AddMenuButton(panel, "Settings", () => { returnFromSettings = ScreenState.MainMenu; SetState(ScreenState.Settings); }, t, false);
        AddMenuButton(panel, "Quit", QuitGame, t, false);

        mainPanel = panel.gameObject;
        mainAnim = UIKit.AttachPanelAnimator(mainPanel, t);
    }

    void BuildPausePanel(UITheme t)
    {
        var panel = UIKit.NewRect("PausePanel", canvas.transform);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(640f, 600f);
        UIKit.AddPanel(panel, t != null ? t.panelColor : new Color(0.08f, 0.09f, 0.11f, 0.94f));
        UIKit.AddBorder(panel.gameObject, t, t != null ? t.accentRust : (Color?)null);

        var vlg = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(40, 40, 38, 36);
        vlg.spacing = 18f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var title = UIKit.AddText("Title", panel, "PAUSED", UITextRole.Heading, t != null ? t.highlightAmber : Color.yellow, TextAlignmentOptions.Center, true, t);
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 76f;

        AddMenuButton(panel, "Resume", () => SetState(ScreenState.None), t, true);
        AddMenuButton(panel, "Settings", () => { returnFromSettings = ScreenState.Pause; SetState(ScreenState.Settings); }, t, false);
        AddMenuButton(panel, "Main Menu", () => SetState(ScreenState.MainMenu), t, false);
        AddMenuButton(panel, "Quit", QuitGame, t, false);

        pausePanel = panel.gameObject;
        pauseAnim = UIKit.AttachPanelAnimator(pausePanel, t);
    }

    void BuildSettingsPanel(UITheme t)
    {
        var panel = UIKit.NewRect("SettingsPanel", canvas.transform);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(980f, 1020f);
        UIKit.AddPanel(panel, t != null ? t.panelColor : new Color(0.08f, 0.09f, 0.11f, 0.94f));
        UIKit.AddBorder(panel.gameObject, t, t != null ? t.accentRust : (Color?)null);

        var vlg = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(36, 36, 26, 26);
        vlg.spacing = 10f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var title = UIKit.AddText("Title", panel, "SETTINGS", UITextRole.Heading, t != null ? t.highlightAmber : Color.yellow, TextAlignmentOptions.Center, true, t);
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 76f;

        masterValTmp = AddStepRow(panel, "Master Volume", t,
            () => { UISettingsStore.MasterVolume -= 0.1f; RefreshSettingsLabels(); },
            () => { UISettingsStore.MasterVolume += 0.1f; RefreshSettingsLabels(); });

        musicValTmp = AddStepRow(panel, "Music Volume", t,
            () => { UISettingsStore.MusicVolume -= 0.1f; RefreshSettingsLabels(); },
            () => { UISettingsStore.MusicVolume += 0.1f; RefreshSettingsLabels(); });

        sfxValTmp = AddStepRow(panel, "SFX Volume", t,
            () => { UISettingsStore.SfxVolume -= 0.1f; RefreshSettingsLabels(); },
            () => { UISettingsStore.SfxVolume += 0.1f; RefreshSettingsLabels(); });

        uiValTmp = AddStepRow(panel, "UI Volume", t,
            () => { UISettingsStore.UiVolume -= 0.1f; RefreshSettingsLabels(); },
            () => { UISettingsStore.UiVolume += 0.1f; RefreshSettingsLabels(); });

        ambValTmp = AddStepRow(panel, "Ambience Volume", t,
            () => { UISettingsStore.AmbienceVolume -= 0.1f; RefreshSettingsLabels(); },
            () => { UISettingsStore.AmbienceVolume += 0.1f; RefreshSettingsLabels(); });

        qualityValTmp = AddStepRow(panel, "Effects Quality", t,
            () => { CycleQuality(-1); RefreshSettingsLabels(); },
            () => { CycleQuality(1); RefreshSettingsLabels(); });

        scaleValTmp = AddStepRow(panel, "UI Scale", t,
            () => { UISettingsStore.UiScale -= 0.1f; RefreshSettingsLabels(); },
            () => { UISettingsStore.UiScale += 0.1f; RefreshSettingsLabels(); });

        fullscreenValTmp = AddStepRow(panel, "Display Mode", t,
            () => { Screen.fullScreen = !Screen.fullScreen; RefreshSettingsLabels(); },
            () => { Screen.fullScreen = !Screen.fullScreen; RefreshSettingsLabels(); });

        resolutionValTmp = AddStepRow(panel, "Resolution", t,
            () => { CycleResolution(-1); RefreshSettingsLabels(); },
            () => { CycleResolution(+1); RefreshSettingsLabels(); });

        AddMenuButton(panel, "Back", () => SetState(returnFromSettings), t, true);

        settingsPanel = panel.gameObject;
        settingsAnim = UIKit.AttachPanelAnimator(settingsPanel, t);
    }

    static void AddMenuButton(Transform parent, string label, System.Action onClick, UITheme t, bool accent)
    {
        float h = t != null ? Mathf.Max(90f, t.buttonHeight) : 90f;
        var btn = UIKit.AddButton("Btn_" + label, parent, label, onClick, t, accent, h);
        var le = btn.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = h;
        le.minWidth = t != null ? t.buttonMinWidth : 320f;
    }

    static TextMeshProUGUI AddStepRow(Transform parent, string label, UITheme t, System.Action onDec, System.Action onInc)
    {
        var row = UIKit.NewRect("Row_" + label, parent);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 68f;
        UIKit.AddPanel(row, t != null ? t.panelSecondaryColor : new Color(0.11f, 0.14f, 0.16f, 0.95f));

        var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(22, 16, 10, 10);
        hlg.spacing = 14f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;

        var lbl = UIKit.AddText("Label", row, label, UITextRole.Body, t != null ? t.textLight : Color.white, TextAlignmentOptions.MidlineLeft, false, t);
        lbl.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        var decBtn = UIKit.AddButton("Dec", row, "-", onDec, t, false, 64f);
        decBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 76f;

        var valTmp = UIKit.AddText("Value", row, "100%", UITextRole.HudNumber, t != null ? t.highlightAmber : Color.yellow, TextAlignmentOptions.Center, true, t);
        valTmp.gameObject.AddComponent<LayoutElement>().preferredWidth = 180f;

        var incBtn = UIKit.AddButton("Inc", row, "+", onInc, t, false, 64f);
        incBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 76f;

        return valTmp;
    }

    static void CycleQuality(int delta)
    {
        if (VFXManager.Instance == null) return;
        int next = ((int)VFXManager.Instance.Quality + delta + 3) % 3;
        VFXManager.Instance.SetQuality((VFXQuality)next);
    }

    void CycleResolution(int delta)
    {
        resolutionIndex = (resolutionIndex + delta + SupportedResolutions.Length) % SupportedResolutions.Length;
        var res = SupportedResolutions[resolutionIndex];
        Screen.SetResolution(res.x, res.y, Screen.fullScreen);
    }

    void RefreshSettingsLabels()
    {
        if (masterValTmp != null) masterValTmp.text = Mathf.RoundToInt(UISettingsStore.MasterVolume * 100f) + "%";
        if (musicValTmp != null) musicValTmp.text = Mathf.RoundToInt(UISettingsStore.MusicVolume * 100f) + "%";
        if (sfxValTmp != null) sfxValTmp.text = Mathf.RoundToInt(UISettingsStore.SfxVolume * 100f) + "%";
        if (uiValTmp != null) uiValTmp.text = Mathf.RoundToInt(UISettingsStore.UiVolume * 100f) + "%";
        if (ambValTmp != null) ambValTmp.text = Mathf.RoundToInt(UISettingsStore.AmbienceVolume * 100f) + "%";
        if (qualityValTmp != null) qualityValTmp.text = VFXManager.Instance != null ? VFXManager.Instance.Quality.ToString() : "High";
        if (scaleValTmp != null) scaleValTmp.text = UISettingsStore.UiScale.ToString("0.0") + "x";
        if (fullscreenValTmp != null) fullscreenValTmp.text = Screen.fullScreen ? "Fullscreen" : "Windowed";
        if (resolutionValTmp != null)
        {
            var r = SupportedResolutions[resolutionIndex];
            resolutionValTmp.text = $"{r.x}x{r.y}";
        }
    }

    public static void ReturnToMainMenu()
    {
        Time.timeScale = 1f;
        PlayerController.InputLocked = false;
        mainMenuShownThisSession = false;
        if (instance != null)
            instance.SetState(ScreenState.None);
        SceneManager.LoadScene("Van");
    }

    static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
