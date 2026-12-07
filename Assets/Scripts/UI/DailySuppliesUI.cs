using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// "Daily Supplies" 7-day calendar UI, Van HUD calendar icon with red badge dot,
/// flying claim particles + chime sound stub, and F9 Dev Panel (Editor / Development Build only).
/// </summary>
public class DailySuppliesUI : MonoBehaviour
{
    static DailySuppliesUI instance;
    static bool autoOpenedThisSession;

    public static DailySuppliesUI Instance => instance;
    public bool IsOpen => modalOpen;

    class DayCardView
    {
        public RectTransform root;
        public Image bg;
        public Outline border;
        public TextMeshProUGUI dayTmp;
        public RectTransform iconsContainer;
        public bool isTodayPulse;
        public bool isSpecial;
    }

    class FlyingToken
    {
        public RectTransform rt;
        public CanvasGroup cg;
        public Vector2 startPos;
        public Vector2 endPos;
        public float elapsed;
        public float duration;
    }

    Canvas modalCanvas;
    UIPanelAnimator modalAnim;
    readonly List<DayCardView> cards = new List<DayCardView>();
    Button claimBtn;
    TextMeshProUGUI claimBtnLabel;
    TextMeshProUGUI timerTmp;
    TextMeshProUGUI statusMsgTmp;
    RectTransform flyLayer;
    readonly List<FlyingToken> flyingTokens = new List<FlyingToken>();

    // Van HUD calendar button
    Canvas hudCanvas;
    GameObject hudRoot;
    GameObject hudRedDot;

    // Dev panel (Editor / Development Build only)
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    Canvas devCanvas;
    GameObject devPanel;
    TextMeshProUGUI devInfoTmp;
#endif

    AudioSource chimeAudio;
    AudioClip chimeClip;
    bool modalOpen;
    bool restoreMenuOnClose;
    string feedbackMsg = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic()
    {
        instance = null;
        autoOpenedThisSession = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoSpawn()
    {
        if (instance != null) return;
        var go = new GameObject("DailySuppliesUI");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<DailySuppliesUI>();
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        DailyRewardManager.Changed += RefreshAll;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        DailyRewardManager.Changed -= RefreshAll;
    }

    void Start()
    {
        DailyRewardManager.EnsureInitialized();
        BuildHudButton();
        BuildModalCanvas();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        BuildDevPanel();
#endif
        RefreshHudVisibility();
        RefreshAll();

        // Auto-open on launch if a daily reward is ready
        if (!autoOpenedThisSession && DailyRewardManager.CanClaimToday)
        {
            autoOpenedThisSession = true;
            Open(false);
        }
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RefreshHudVisibility();
        RefreshAll();
    }

    public static void OpenModal(bool fromMainMenu = false)
    {
        if (instance == null) AutoSpawn();
        instance.Open(fromMainMenu);
    }

    public void Open(bool fromMainMenu)
    {
        if (modalCanvas == null) BuildModalCanvas();
        restoreMenuOnClose = fromMainMenu;
        modalOpen = true;
        feedbackMsg = "";
        modalCanvas.gameObject.SetActive(true);
        PlayerController.InputLocked = true;
        RefreshAll();
        if (modalAnim != null) modalAnim.PlayOpen();
    }

    public void Close()
    {
        if (!modalOpen) return;
        modalOpen = false;
        if (modalCanvas != null) modalCanvas.gameObject.SetActive(false);
        if (!restoreMenuOnClose) PlayerController.InputLocked = false;
        restoreMenuOnClose = false;
    }

    void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame)
        {
            if (devCanvas == null) BuildDevPanel();
            bool next = !devPanel.activeSelf;
            devPanel.SetActive(next);
            if (next) RefreshDevInfo();
        }
#endif

        if (modalOpen)
        {
            if (KeyInput.CancelPressed())
            {
                Close();
                return;
            }
            UpdateTimerAndPulse();
        }

        UpdateFlyingTokens();
    }

    void UpdateTimerAndPulse()
    {
        var data = DailyRewardData.Current;
        float spd = data != null ? data.todayPulseSpeed : 3.2f;
        float amp = data != null ? data.todayPulseAmplitude : 0.035f;

        for (int i = 0; i < cards.Count; i++)
        {
            var c = cards[i];
            if (c.isTodayPulse)
            {
                float s = 1f + Mathf.Sin(Time.unscaledTime * spd) * amp;
                c.root.localScale = Vector3.one * s;
            }
            else if (c.root.localScale != Vector3.one)
            {
                c.root.localScale = Vector3.one;
            }
        }

        if (timerTmp != null)
        {
            if (DailyRewardManager.IsClockTampered)
            {
                timerTmp.text = "Clock error: device date moved backwards";
            }
            else if (DailyRewardManager.CanClaimToday)
            {
                timerTmp.text = "Daily supplies ready to claim!";
            }
            else
            {
                TimeSpan rem = DailyRewardManager.TimeUntilNextReward();
                timerTmp.text = $"Next reward in {rem.Hours:00}:{rem.Minutes:00}:{rem.Seconds:00}";
            }
        }
    }

    void UpdateFlyingTokens()
    {
        if (flyingTokens.Count == 0) return;
        float dt = Time.unscaledDeltaTime;
        for (int i = flyingTokens.Count - 1; i >= 0; i--)
        {
            var f = flyingTokens[i];
            f.elapsed += dt;
            float p = Mathf.Clamp01(f.elapsed / Mathf.Max(0.1f, f.duration));
            float ease = 1f - Mathf.Pow(1f - p, 3f);
            Vector2 pos = Vector2.Lerp(f.startPos, f.endPos, ease);
            pos.y += Mathf.Sin(p * Mathf.PI) * 90f;
            f.rt.anchoredPosition = pos;
            f.rt.localScale = Vector3.one * Mathf.Lerp(1f, 0.45f, ease);
            f.cg.alpha = 1f - Mathf.Clamp01((p - 0.7f) / 0.3f);
            if (p >= 1f)
            {
                Destroy(f.rt.gameObject);
                flyingTokens.RemoveAt(i);
            }
        }
    }

    void RefreshHudVisibility()
    {
        if (hudRoot == null) return;
        bool inVan = SceneManager.GetActiveScene().name == "Van";
        hudRoot.SetActive(inVan);
        if (hudRedDot != null) hudRedDot.SetActive(DailyRewardManager.CanClaimToday);
    }

    void RefreshAll()
    {
        if (hudRedDot != null) hudRedDot.SetActive(DailyRewardManager.CanClaimToday);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        RefreshDevInfo();
#endif
        if (modalCanvas == null || cards.Count == 0) return;

        var data = DailyRewardData.Current;
        var t = UITheme.Current;
        if (data == null) return;

        bool canClaim = DailyRewardManager.CanClaimToday;
        int activeIdx = DailyRewardManager.ActiveDayIndex;
        int claimedCount = DailyRewardManager.ClaimedCountInCycle;

        for (int i = 0; i < cards.Count && i < data.days.Count; i++)
        {
            var card = cards[i];
            var day = data.days[i];

            bool isClaimed = i < claimedCount;
            bool isToday = canClaim && i == activeIdx;
            bool isFuture = !isClaimed && !isToday;
            card.isTodayPulse = isToday;

            // Rebuild icon-only tiles (max 3 per row, >= 132px; Day 7 special larger & brighter)
            for (int c = card.iconsContainer.childCount - 1; c >= 0; c--)
            {
                var g = card.iconsContainer.GetChild(c).gameObject;
                g.SetActive(false);
                Destroy(g);
            }

            float iconSz = day.isSpecial
                ? Mathf.Clamp(t != null ? t.dailySpecialIconSize : 136f, 96f, 136f)
                : Mathf.Clamp(t != null ? t.dailyIconSize : 108f, 88f, 110f);

            var glg = card.iconsContainer.GetComponent<GridLayoutGroup>();
            if (glg != null) glg.cellSize = new Vector2(iconSz, iconSz);

            foreach (var r in day.rewards)
            {
                if (r == null || r.item == null || r.count <= 0) continue;
                var iconView = ItemIconView.Create(card.iconsContainer, iconSz, iconSz, 10f, true, t);
                iconView.Bind(r.item, r.count, dimmed: isClaimed || isFuture, claimed: isClaimed);
            }

            if (isClaimed)
            {
                card.bg.color = new Color(0.10f, 0.14f, 0.12f, 0.90f);
                card.border.effectColor = t != null ? t.secondarySage : Color.green;
                card.dayTmp.color = t != null ? t.secondarySage : Color.gray;
            }
            else if (isToday)
            {
                card.bg.color = day.isSpecial
                    ? new Color(0.28f, 0.17f, 0.08f, 0.98f)
                    : (t != null ? t.panelSecondaryColor : new Color(0.16f, 0.19f, 0.22f, 0.98f));
                card.border.effectColor = t != null ? t.highlightAmber : Color.yellow;
                card.dayTmp.color = t != null ? t.highlightAmber : Color.yellow;
            }
            else
            {
                card.bg.color = day.isSpecial
                    ? new Color(0.20f, 0.13f, 0.09f, 0.90f)
                    : new Color(0.09f, 0.11f, 0.13f, 0.86f);
                card.border.effectColor = day.isSpecial && t != null ? t.accentRust : (t != null ? t.borderColor : Color.gray);
                card.dayTmp.color = day.isSpecial && t != null ? t.accentRust : (t != null ? t.textMuted : Color.gray);
            }
        }

        if (claimBtn != null)
        {
            claimBtn.interactable = canClaim;
            claimBtnLabel.text = canClaim ? "Claim Supplies" : (DailyRewardManager.IsClockTampered ? "Clock Error" : "Claimed Today");
        }
        if (statusMsgTmp != null) statusMsgTmp.text = feedbackMsg;
    }

    void OnClaimClicked()
    {
        int claimedIdx = DailyRewardManager.ActiveDayIndex;
        if (DailyRewardManager.TryClaim(out string msg))
        {
            feedbackMsg = msg;
            PlayClaimChime();
            SpawnFlyingTokens(claimedIdx);
            VanToast.Show(msg, 3f);
            RefreshAll();
        }
        else
        {
            feedbackMsg = msg;
            if (statusMsgTmp != null) statusMsgTmp.text = msg;
        }
    }

    void SpawnFlyingTokens(int dayIdx)
    {
        if (flyLayer == null || dayIdx < 0 || dayIdx >= cards.Count) return;
        var data = DailyRewardData.Current;
        var t = UITheme.Current;
        if (data == null || dayIdx >= data.days.Count) return;

        Vector2 startLocal;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            flyLayer,
            RectTransformUtility.WorldToScreenPoint(null, cards[dayIdx].root.position),
            null,
            out startLocal);

        // Fly toward top-right stash corner
        Vector2 endLocal = new Vector2(flyLayer.rect.width * 0.42f, flyLayer.rect.height * 0.42f);

        int idx = 0;
        foreach (var r in data.days[dayIdx].rewards)
        {
            if (r == null || r.item == null) continue;
            var tok = UIKit.NewRect("FlyToken_" + idx, flyLayer);
            tok.sizeDelta = new Vector2(96f, 96f);
            tok.anchoredPosition = startLocal + new Vector2(idx * 36f - 18f, 0f);
            var img = tok.gameObject.AddComponent<Image>();
            img.sprite = r.item.icon != null ? r.item.icon : (t != null ? t.fallbackItemIcon : null);
            img.preserveAspect = true;
            img.raycastTarget = false;
            var cg = tok.gameObject.AddComponent<CanvasGroup>();
            flyingTokens.Add(new FlyingToken
            {
                rt = tok,
                cg = cg,
                startPos = tok.anchoredPosition,
                endPos = endLocal,
                elapsed = 0f,
                duration = data.claimFlyDuration + idx * 0.08f
            });
            idx++;
        }
    }

    // ---------------- UI construction ----------------

    void BuildHudButton()
    {
        UITheme t = UITheme.Current;
        hudCanvas = UIKit.CreateAdaptiveCanvas("DailyHudButtonCanvas", 60);
        DontDestroyOnLoad(hudCanvas.gameObject);

        float sz = t != null ? Mathf.Max(84f, t.hudIconSize) : 84f;
        var rt = UIKit.NewRect("DailyCalendarBtn", hudCanvas.transform);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-24f, -24f);
        rt.sizeDelta = new Vector2(sz + 130f, sz);
        hudRoot = rt.gameObject;

        var btn = UIKit.AddButton("OpenDailyBtn", rt, "DAILY", () => Open(false), t, true, sz);
        UIKit.Stretch((RectTransform)btn.transform);

        // Red notification dot
        var dot = UIKit.NewRect("RedDot", rt);
        dot.anchorMin = dot.anchorMax = dot.pivot = new Vector2(1f, 1f);
        dot.anchoredPosition = new Vector2(6f, 6f);
        dot.sizeDelta = new Vector2(26f, 26f);
        var dotImg = UIKit.AddPanel(dot, t != null ? t.dangerRed : Color.red);
        dotImg.raycastTarget = false;
        UIKit.AddBorder(dot.gameObject, t, t != null ? t.highlightAmber : (Color?)null);
        hudRedDot = dot.gameObject;
    }

    void BuildModalCanvas()
    {
        UITheme t = UITheme.Current;
        var data = DailyRewardData.Current;
        modalCanvas = UIKit.CreateAdaptiveCanvas("DailySuppliesCanvas", 260);
        DontDestroyOnLoad(modalCanvas.gameObject);

        var dim = UIKit.NewRect("Dim", modalCanvas.transform);
        UIKit.Stretch(dim);
        UIKit.AddPanel(dim, t != null ? t.dimOverlayColor : new Color(0f, 0f, 0f, 0.8f));

        // 85% x 88% adaptive panel
        var panel = UIKit.NewRect("Panel", modalCanvas.transform);
        panel.anchorMin = new Vector2(0.075f, 0.06f);
        panel.anchorMax = new Vector2(0.925f, 0.94f);
        panel.offsetMin = Vector2.zero;
        panel.offsetMax = Vector2.zero;
        UIKit.AddPanel(panel, t != null ? t.panelColor : new Color(0.08f, 0.09f, 0.11f, 0.94f));
        UIKit.AddBorder(panel.gameObject, t, t != null ? t.accentRust : (Color?)null);
        panel.gameObject.AddComponent<RectMask2D>();
        modalAnim = UIKit.AttachPanelAnimator(panel.gameObject, t);

        float pad = t != null ? t.panelPadding : 32f;
        float gap = t != null ? t.elementSpacing : 16f;

        // Header
        var header = UIKit.NewRect("Header", panel);
        header.anchorMin = new Vector2(0f, 1f);
        header.anchorMax = new Vector2(1f, 1f);
        header.pivot = new Vector2(0.5f, 1f);
        header.sizeDelta = new Vector2(0f, 96f);

        var title = UIKit.AddText("Title", header, "DAILY SUPPLIES", UITextRole.Heading, t != null ? t.highlightAmber : Color.yellow, TextAlignmentOptions.MidlineLeft, true, t);
        title.rectTransform.anchorMin = Vector2.zero;
        title.rectTransform.anchorMax = new Vector2(0.55f, 1f);
        title.rectTransform.offsetMin = new Vector2(pad, 0f);
        title.rectTransform.offsetMax = Vector2.zero;

        timerTmp = UIKit.AddText("Timer", header, "", UITextRole.Label, t != null ? t.secondarySage : Color.gray, TextAlignmentOptions.MidlineRight, false, t);
        timerTmp.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        timerTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
        timerTmp.rectTransform.offsetMin = Vector2.zero;
        timerTmp.rectTransform.offsetMax = new Vector2(-(pad + 88f), 0f);

        var closeBtn = UIKit.AddButton("CloseBtn", header, "X", Close, t, true, 72f);
        var closeRt = (RectTransform)closeBtn.transform;
        closeRt.anchorMin = closeRt.anchorMax = closeRt.pivot = new Vector2(1f, 0.5f);
        closeRt.anchoredPosition = new Vector2(-pad, 0f);
        closeRt.sizeDelta = new Vector2(72f, 72f);

        // 7-day calendar rows (Row 1: Days 1-4; Row 2: Days 5-6 + larger Day 7 Special)
        var grid = UIKit.NewRect("CalendarGrid", panel);
        grid.anchorMin = Vector2.zero;
        grid.anchorMax = Vector2.one;
        grid.offsetMin = new Vector2(pad, 148f);
        grid.offsetMax = new Vector2(-pad, -(96f + gap));

        var gVlg = grid.gameObject.AddComponent<VerticalLayoutGroup>();
        gVlg.spacing = gap;
        gVlg.childControlWidth = true;
        gVlg.childControlHeight = true;
        gVlg.childForceExpandWidth = true;
        gVlg.childForceExpandHeight = true;

        var row1 = UIKit.NewRect("Row1", grid);
        var h1 = row1.gameObject.AddComponent<HorizontalLayoutGroup>();
        h1.spacing = gap;
        h1.childControlWidth = true;
        h1.childControlHeight = true;
        h1.childForceExpandWidth = true;
        h1.childForceExpandHeight = true;

        var row2 = UIKit.NewRect("Row2", grid);
        var h2 = row2.gameObject.AddComponent<HorizontalLayoutGroup>();
        h2.spacing = gap;
        h2.childControlWidth = true;
        h2.childControlHeight = true;
        h2.childForceExpandWidth = true;
        h2.childForceExpandHeight = true;

        cards.Clear();
        int dayCount = data != null && data.days.Count > 0 ? data.days.Count : 7;
        for (int i = 0; i < dayCount; i++)
        {
            bool inRow1 = i < 4;
            bool isSpecial = data != null && i < data.days.Count && data.days[i].isSpecial;
            var parentRow = inRow1 ? row1 : row2;
            var cardRt = UIKit.NewRect("Day_" + (i + 1), parentRow);
            var le = cardRt.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 0f;
            le.preferredWidth = 0f;
            le.flexibleWidth = (!inRow1 && isSpecial) ? 1.85f : 1f;

            var bg = UIKit.AddPanel(cardRt, t != null ? t.slotColor : new Color(0.14f, 0.17f, 0.20f, 0.96f));
            var border = UIKit.AddBorder(cardRt.gameObject, t);

            var cv = cardRt.gameObject.AddComponent<VerticalLayoutGroup>();
            cv.padding = new RectOffset(20, 20, 18, 16);
            cv.spacing = 10f;
            cv.childControlWidth = true;
            cv.childControlHeight = true;
            cv.childForceExpandWidth = true;
            cv.childForceExpandHeight = false;

            string dayTitle = (data != null && i < data.days.Count && !string.IsNullOrEmpty(data.days[i].label))
                ? data.days[i].label
                : "Day " + (i + 1);
            var dTmp = UIKit.AddText("DayTitle", cardRt, dayTitle, UITextRole.Label, t != null ? t.highlightAmber : Color.yellow, TextAlignmentOptions.Center, true, t);
            dTmp.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

            var iconsRt = UIKit.NewRect("Icons", cardRt);
            var iconsLe = iconsRt.gameObject.AddComponent<LayoutElement>();
            iconsLe.minWidth = 0f;
            iconsLe.preferredWidth = 0f;
            iconsLe.flexibleHeight = 1f;
            var glg = iconsRt.gameObject.AddComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(104f, 104f);
            glg.spacing = new Vector2(12f, 12f);
            glg.childAlignment = TextAnchor.MiddleCenter;
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;

            cards.Add(new DayCardView
            {
                root = cardRt,
                bg = bg,
                border = border,
                dayTmp = dTmp,
                iconsContainer = iconsRt,
                isSpecial = isSpecial
            });
        }

        // Bottom bar: Claim button + status feedback
        claimBtn = UIKit.AddButton("ClaimBtn", panel, "Claim Supplies", OnClaimClicked, t, true, 92f);
        var cRt = (RectTransform)claimBtn.transform;
        cRt.anchorMin = cRt.anchorMax = cRt.pivot = new Vector2(0.5f, 0f);
        cRt.anchoredPosition = new Vector2(0f, pad * 0.75f);
        cRt.sizeDelta = new Vector2(420f, 92f);
        claimBtnLabel = claimBtn.GetComponentInChildren<TextMeshProUGUI>();

        statusMsgTmp = UIKit.AddText("Feedback", panel, "", UITextRole.Label, t != null ? t.dangerRed : Color.red, TextAlignmentOptions.MidlineLeft, true, t);
        statusMsgTmp.rectTransform.anchorMin = new Vector2(0f, 0f);
        statusMsgTmp.rectTransform.anchorMax = new Vector2(0.35f, 0f);
        statusMsgTmp.rectTransform.offsetMin = new Vector2(pad, pad * 0.75f);
        statusMsgTmp.rectTransform.offsetMax = new Vector2(0f, pad * 0.75f + 92f);

        // Flying tokens layer on top
        flyLayer = UIKit.NewRect("FlyLayer", modalCanvas.transform);
        UIKit.Stretch(flyLayer);

        modalCanvas.gameObject.SetActive(false);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    void BuildDevPanel()
    {
        UITheme t = UITheme.Current;
        devCanvas = UIKit.CreateAdaptiveCanvas("DailyDevCanvas", 300);
        DontDestroyOnLoad(devCanvas.gameObject);

        var p = UIKit.NewRect("DevPanel", devCanvas.transform);
        p.anchorMin = p.anchorMax = p.pivot = new Vector2(0f, 1f);
        p.anchoredPosition = new Vector2(24f, -24f);
        p.sizeDelta = new Vector2(420f, 440f);
        UIKit.AddPanel(p, t != null ? t.panelColor : new Color(0.08f, 0.09f, 0.11f, 0.95f));
        UIKit.AddBorder(p.gameObject, t, t != null ? t.dangerRed : Color.red);

        var vlg = p.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(20, 20, 18, 18);
        vlg.spacing = 12f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var hdr = UIKit.AddText("Hdr", p, "DAILY DEV PANEL [F9]", UITextRole.Label, t != null ? t.highlightAmber : Color.yellow, TextAlignmentOptions.Center, true, t);
        hdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;

        devInfoTmp = UIKit.AddText("Info", p, "", UITextRole.Small, t != null ? t.textLight : Color.white, TextAlignmentOptions.Center, false, t);
        devInfoTmp.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

        AddDevBtn(p, "Advance 1 day", () => DailyRewardManager.DevAdvanceDays(1), t);
        AddDevBtn(p, "Advance 2 days", () => DailyRewardManager.DevAdvanceDays(2), t);
        AddDevBtn(p, "Reset daily rewards", () => DailyRewardManager.DevReset(), t);

        devPanel = p.gameObject;
        devPanel.SetActive(false);
    }

    static void AddDevBtn(Transform parent, string label, Action onClick, UITheme t)
    {
        var b = UIKit.AddButton("Dev_" + label, parent, label, onClick, t, false, 84f);
        b.gameObject.AddComponent<LayoutElement>().preferredHeight = 84f;
    }

    void RefreshDevInfo()
    {
        if (devInfoTmp == null) return;
        devInfoTmp.text = $"Date: {DailyRewardManager.EffectiveToday:yyyy-MM-dd} | Day {DailyRewardManager.ActiveDayIndex + 1}";
    }
#endif

    void PlayClaimChime()
    {
        if (chimeAudio == null)
        {
            chimeAudio = gameObject.AddComponent<AudioSource>();
            chimeAudio.playOnAwake = false;
            chimeAudio.spatialBlend = 0f;
            int sr = 22050;
            int len = sr / 3;
            float[] samples = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 6.5f);
                float tone = Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.5f;
                samples[i] = tone * env * 0.5f;
            }
            chimeClip = AudioClip.Create("DailyClaimChime", len, 1, sr, false);
            chimeClip.SetData(samples, 0);
        }
        float vol = (DailyRewardData.Current != null ? DailyRewardData.Current.claimSoundVolume : 0.35f) * UISettingsStore.SfxVolume;
        if (chimeClip != null && vol > 0.001f) chimeAudio.PlayOneShot(chimeClip, vol);
    }
}
