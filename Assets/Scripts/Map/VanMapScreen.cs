using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// City map screen (uGUI + TextMeshPro) rendered as paper district sheets laid on a wooden table.
// Opened from the driver seat Interactable. Preserves all MapState / VanRepairState / BuildingData logic.
[RequireComponent(typeof(Interactable))]
public class VanMapScreen : MonoBehaviour
{
    public MapVisibilityData data;
    public VanSystemData repairData;
    public MapVisualConfig visualConfig;

    class SheetView
    {
        public MapSheetData def;
        public RectTransform root;
        public RectTransform visualRoot;
        public Image shadowImage;
        public Image silhouetteImage;
        public CanvasGroup silhouetteGroup;
        public RectTransform questionRt;
        public Image questionImage;
        public TextMeshProUGUI questionTmp;
        public Image sheetImage;
        public CanvasGroup sheetGroup;
        public readonly List<Image> tapeImages = new List<Image>();
        public readonly List<IconView> icons = new List<IconView>();
        public bool rustlePlayed;
        public bool shakeTriggered;
    }

    class IconView
    {
        public BuildingData building;
        public SheetView sheet;
        public RectTransform root;
        public RectTransform visualRoot;
        public Image iconImage;
        public Image hoverRing;
        public Image stampImage;
        public Image lockImage;
        public Image skullImage;
        public TextMeshProUGUI nameLabel;
        public GameObject roofSticker;
        public CanvasGroup group;
        public Button button;
        public MapIconHover hover;
        public float currentHoverScale = 1f;
        public int popOrder;
    }

    class DustMote
    {
        public RectTransform rt;
        public Image image;
        public Vector2 normPos;
        public Vector2 velocity;
        public float phase;
        public float speed;
        public float baseAlpha;
    }

    Interactable interactable;
    AudioSource audioSource;
    AudioClip proceduralRustle;
    TMP_FontAsset tmpFont;
    bool ownsTmpFont;
    Sprite lampGlowSprite;
    Sprite dustSprite;
    Sprite softShadowSprite;

    bool open;
    GameObject canvasGo;
    RectTransform shakeRoot;
    RectTransform boardArea;
    RectTransform routeOverlay;
    RectTransform vanMarkerRt;
    MapThreadGraphic routeThread;
    RectTransform redPinRt;
    Image lampOverlay;
    RectTransform dustRoot;

    // Top bar
    TextMeshProUGUI fuelText;
    Image repairFillImage;
    TextMeshProUGUI repairText;
    TextMeshProUGUI levelText;

    // Right column building card
    TextMeshProUGUI cardTitle;
    Image cardSkullImage;
    TextMeshProUGUI cardDifficulty;
    TextMeshProUGUI cardMeta;
    TextMeshProUGUI cardIntel;
    RectTransform cardFuelIconsRow;
    TextMeshProUGUI cardFuelText;
    TextMeshProUGUI goHint;
    Button goButton;
    Image goButtonImage;
    TextMeshProUGUI goLabel;
    GameObject skipClickBlocker;

    readonly List<SheetView> sheetViews = new List<SheetView>();
    readonly List<IconView> iconViews = new List<IconView>();
    readonly List<DustMote> dustMotes = new List<DustMote>();

    BuildingData selected;
    int currentLevel;
    bool animating;
    int animFrom;
    float animElapsed;
    float animTotalDuration;
    float shakeTimeRemaining;
    float threadAnimTime;
    bool threadAnimating;
    Vector2 lastBoardSize;

    void Awake()
    {
        MapState.Data = data;
        if (repairData != null && VanRepairState.Data == null) VanRepairState.Data = repairData;
    }

    void OnEnable()
    {
        interactable = GetComponent<Interactable>();
        interactable.Interacted += OnInteracted;
    }

    void OnDisable()
    {
        if (interactable != null) interactable.Interacted -= OnInteracted;
        Close();
    }

    void OnDestroy()
    {
        if (canvasGo != null) Destroy(canvasGo);
        if (proceduralRustle != null) Destroy(proceduralRustle);
        if (ownsTmpFont && tmpFont != null) Destroy(tmpFont);
        DestroyGeneratedSprite(lampGlowSprite);
        DestroyGeneratedSprite(dustSprite);
        DestroyGeneratedSprite(softShadowSprite);
    }

    static void DestroyGeneratedSprite(Sprite s)
    {
        if (s == null) return;
        if (s.texture != null) Destroy(s.texture);
        Destroy(s);
    }

    void Start()
    {
        if (data == null) return;
        MapState.EnsureStartingFuel();

        if (MapState.ReturnedFromRaid)
        {
            MapState.ReturnedFromRaid = false;
            if (MapState.CurrentLevel() > MapState.SeenLevel) Open();
            else VanToast.Show("Location cleared: " + MapState.LastCompletedName);
        }
    }

    void OnInteracted(Interactable _)
    {
        if (!open) Open();
    }

    void Update()
    {
        if (!open) return;

        if (KeyInput.CancelPressed())
        {
            Close();
            return;
        }

        // Keep sheet layout and route thread aligned if resolution or aspect ratio changes
        if (boardArea != null && (boardArea.rect.size - lastBoardSize).sqrMagnitude > 0.5f)
        {
            LayoutSheets();
            UpdateRouteVisuals(false);
        }

        float dt = Time.unscaledDeltaTime;

        // Skip reveal animation on click
        if (animating && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && animElapsed > 0.08f)
        {
            FinishAnimation();
        }
        else if (animating)
        {
            animElapsed += dt;
            UpdateRevealAnimation();
            if (animElapsed >= animTotalDuration)
                FinishAnimation();
        }

        UpdateScreenShake(dt);
        UpdateIdleAnimations(dt);
        UpdateRouteThreadAnimation(dt);
        UpdateAtmosphere(dt);
    }

    // ---------------- open / close ----------------

    void Open()
    {
        if (data == null) return;
        if (visualConfig == null)
        {
            Debug.LogWarning("[VanMapScreen] MapVisualConfig is not assigned.");
            return;
        }

        if (canvasGo == null) BuildCanvas();
        canvasGo.SetActive(true);
        open = true;
        PlayerController.InputLocked = true;

        currentLevel = MapState.CurrentLevel();
        int seen = MapState.SeenLevel;
        animating = currentLevel > seen;
        animFrom = animating ? seen : currentLevel;
        animElapsed = 0f;
        shakeTimeRemaining = 0f;
        if (shakeRoot != null) shakeRoot.anchoredPosition = Vector2.zero;

        if (!animating && currentLevel < seen) MapState.SeenLevel = currentLevel;

        selected = MapState.Selected;
        PrepareRevealState();
        LayoutSheets();
        RefreshTopBar();
        RefreshAllIconsState();

        if (animating)
        {
            if (skipClickBlocker != null) skipClickBlocker.SetActive(true);
            UpdateRevealAnimation();
        }
        else
        {
            if (skipClickBlocker != null) skipClickBlocker.SetActive(false);
            ApplySteadyState();
        }

        RefreshInfoCard();
        UpdateRouteVisuals(true);
    }

    void Close()
    {
        if (!open) return;
        if (animating) FinishAnimation();
        open = false;
        PlayerController.InputLocked = false;
        if (canvasGo != null) canvasGo.SetActive(false);
    }

    void PrepareRevealState()
    {
        int totalNewIcons = 0;
        foreach (var sv in sheetViews)
        {
            sv.rustlePlayed = false;
            sv.shakeTriggered = false;
            bool isNew = animating && sv.def.visibilityLevel > animFrom && sv.def.visibilityLevel <= currentLevel;
            if (!isNew) continue;
            for (int i = 0; i < sv.icons.Count; i++)
            {
                sv.icons[i].popOrder = totalNewIcons++;
            }
        }

        float baseAnim = visualConfig.revealStartDelay
                         + visualConfig.sheetDropDuration
                         + visualConfig.tapeAppearDuration;
        float iconsSpan = totalNewIcons > 0
            ? (totalNewIcons - 1) * visualConfig.iconPopInterval + visualConfig.iconPopDuration
            : 0f;
        animTotalDuration = Mathf.Clamp(baseAnim + iconsSpan, 1.2f, 1.8f);
    }

    void FinishAnimation()
    {
        animating = false;
        animFrom = currentLevel;
        MapState.SeenLevel = currentLevel;
        shakeTimeRemaining = 0f;
        if (shakeRoot != null) shakeRoot.anchoredPosition = Vector2.zero;
        if (skipClickBlocker != null) skipClickBlocker.SetActive(false);
        ApplySteadyState();
        RefreshInfoCard();
        UpdateRouteVisuals(false);
    }

    // ---------------- reveal & idle animations ----------------

    void ApplySteadyState()
    {
        foreach (var sv in sheetViews)
        {
            bool revealed = sv.def.visibilityLevel <= currentLevel;
            sv.silhouetteGroup.gameObject.SetActive(!revealed);
            sv.silhouetteGroup.alpha = revealed ? 0f : 1f;
            sv.sheetGroup.gameObject.SetActive(revealed);
            sv.sheetGroup.alpha = revealed ? 1f : 0f;
            sv.visualRoot.localScale = Vector3.one * sv.def.scale;
            sv.visualRoot.localRotation = Quaternion.Euler(0f, 0f, sv.def.rotationDegrees);
            sv.shadowImage.gameObject.SetActive(revealed);
            sv.shadowImage.rectTransform.anchoredPosition = visualConfig.sheetShadowOffset;
            sv.shadowImage.color = visualConfig.sheetShadowColor;

            foreach (var tape in sv.tapeImages)
            {
                tape.gameObject.SetActive(revealed);
                tape.color = visualConfig.tapeColor;
            }

            foreach (var ic in sv.icons)
            {
                bool roofEarly = !revealed && MapState.IsRevealedByRoof(ic.building);
                bool showIcon = (revealed && ShouldShowIcon(ic.building, currentLevel)) || roofEarly;
                ic.group.gameObject.SetActive(showIcon);
                ic.group.alpha = showIcon ? 1f : 0f;
                ic.group.blocksRaycasts = showIcon;
                ic.root.localScale = Vector3.one;
            }
        }
    }

    void UpdateRevealAnimation()
    {
        float t = animElapsed - visualConfig.revealStartDelay;
        float dropDur = Mathf.Max(0.1f, visualConfig.sheetDropDuration);
        float tapeDur = Mathf.Max(0.05f, visualConfig.tapeAppearDuration);
        float iconPopDur = Mathf.Max(0.05f, visualConfig.iconPopDuration);

        foreach (var sv in sheetViews)
        {
            bool wasOpen = sv.def.visibilityLevel <= animFrom;
            bool nowOpen = sv.def.visibilityLevel <= currentLevel;

            if (wasOpen)
            {
                sv.silhouetteGroup.gameObject.SetActive(false);
                sv.sheetGroup.gameObject.SetActive(true);
                sv.sheetGroup.alpha = 1f;
                sv.visualRoot.localScale = Vector3.one * sv.def.scale;
                sv.visualRoot.localRotation = Quaternion.Euler(0f, 0f, sv.def.rotationDegrees);
                sv.shadowImage.gameObject.SetActive(true);
                foreach (var tape in sv.tapeImages) { tape.gameObject.SetActive(true); tape.color = visualConfig.tapeColor; }
                foreach (var ic in sv.icons)
                {
                    bool vis = ShouldShowIcon(ic.building, animFrom);
                    ic.group.gameObject.SetActive(vis);
                    ic.group.alpha = vis ? 1f : 0f;
                    ic.group.blocksRaycasts = vis;
                    ic.root.localScale = Vector3.one;
                }
                continue;
            }

            if (!nowOpen)
            {
                sv.silhouetteGroup.gameObject.SetActive(true);
                sv.silhouetteGroup.alpha = 1f;
                sv.sheetGroup.gameObject.SetActive(false);
                sv.shadowImage.gameObject.SetActive(false);
                foreach (var tape in sv.tapeImages) tape.gameObject.SetActive(false);
                foreach (var ic in sv.icons)
                {
                    bool roofEarly = MapState.IsRevealedByRoof(ic.building);
                    ic.group.gameObject.SetActive(roofEarly);
                    ic.group.alpha = roofEarly ? 1f : 0f;
                    ic.group.blocksRaycasts = roofEarly;
                    ic.root.localScale = Vector3.one;
                }
                continue;
            }

            // Newly revealed sheet
            if (t < 0f)
            {
                sv.silhouetteGroup.gameObject.SetActive(true);
                sv.silhouetteGroup.alpha = 1f;
                sv.sheetGroup.gameObject.SetActive(false);
                sv.shadowImage.gameObject.SetActive(false);
                foreach (var tape in sv.tapeImages) tape.gameObject.SetActive(false);
                foreach (var ic in sv.icons)
                {
                    bool roofEarly = MapState.IsRevealedByRoof(ic.building);
                    ic.group.gameObject.SetActive(roofEarly);
                    ic.group.alpha = roofEarly ? 1f : 0f;
                    ic.group.blocksRaycasts = roofEarly;
                    ic.root.localScale = Vector3.one;
                }
                continue;
            }

            if (!sv.rustlePlayed)
            {
                sv.rustlePlayed = true;
                PlayPaperRustle();
            }

            float dropP = Mathf.Clamp01(t / dropDur);
            sv.silhouetteGroup.alpha = 1f - Mathf.Clamp01(dropP * 1.8f);
            sv.silhouetteGroup.gameObject.SetActive(sv.silhouetteGroup.alpha > 0.01f);

            sv.sheetGroup.gameObject.SetActive(true);
            sv.sheetGroup.alpha = Mathf.Clamp01(dropP * 2.5f);

            // Scale 1.25 -> overshoot 0.96 -> 1.0
            float s;
            if (dropP < 0.78f)
            {
                float k = EaseOutCubic(dropP / 0.78f);
                s = Mathf.Lerp(visualConfig.sheetDropStartScale, visualConfig.sheetDropOvershootScale, k);
            }
            else
            {
                float k = EaseOutQuad((dropP - 0.78f) / 0.22f);
                s = Mathf.Lerp(visualConfig.sheetDropOvershootScale, 1f, k);
            }
            sv.visualRoot.localScale = Vector3.one * (s * sv.def.scale);

            float angleOffset = Mathf.Lerp(visualConfig.sheetDropAngleOffset, 0f, EaseOutCubic(dropP));
            sv.visualRoot.localRotation = Quaternion.Euler(0f, 0f, sv.def.rotationDegrees + angleOffset);

            // Shadow tightens as sheet drops onto the table
            sv.shadowImage.gameObject.SetActive(true);
            float shadowMul = Mathf.Lerp(2.4f, 1f, EaseOutCubic(dropP));
            sv.shadowImage.rectTransform.anchoredPosition = visualConfig.sheetShadowOffset * shadowMul;
            Color sc = visualConfig.sheetShadowColor;
            sc.a *= Mathf.Lerp(0.35f, 1f, dropP);
            sv.shadowImage.color = sc;

            if (dropP >= 0.78f && !sv.shakeTriggered)
            {
                sv.shakeTriggered = true;
                shakeTimeRemaining = visualConfig.screenShakeDuration;
            }

            // Corner tape strips fade in right after landing
            float tapeP = Mathf.Clamp01((t - dropDur * 0.85f) / tapeDur);
            foreach (var tape in sv.tapeImages)
            {
                tape.gameObject.SetActive(tapeP > 0.01f);
                Color tc = visualConfig.tapeColor;
                tc.a *= tapeP;
                tape.color = tc;
            }

            // Building icons appear one by one with 0.15s pause
            float iconsStart = dropDur + tapeDur * 0.6f;
            foreach (var ic in sv.icons)
            {
                if (!ShouldShowIcon(ic.building, currentLevel))
                {
                    ic.group.gameObject.SetActive(false);
                    continue;
                }
                float iconStart = iconsStart + ic.popOrder * visualConfig.iconPopInterval;
                float ip = Mathf.Clamp01((t - iconStart) / iconPopDur);
                ic.group.gameObject.SetActive(ip > 0.001f);
                ic.group.alpha = ip;
                ic.group.blocksRaycasts = ip >= 1f;
                float popScale = ip < 0.7f
                    ? Mathf.Lerp(0.35f, 1.12f, EaseOutQuad(ip / 0.7f))
                    : Mathf.Lerp(1.12f, 1f, (ip - 0.7f) / 0.3f);
                ic.root.localScale = Vector3.one * popScale;
            }
        }
    }

    void UpdateScreenShake(float dt)
    {
        if (shakeRoot == null) return;
        if (shakeTimeRemaining <= 0f)
        {
            if (shakeRoot.anchoredPosition.sqrMagnitude > 0.01f)
                shakeRoot.anchoredPosition = Vector2.zero;
            return;
        }
        shakeTimeRemaining = Mathf.Max(0f, shakeTimeRemaining - dt);
        float ratio = shakeTimeRemaining / Mathf.Max(0.01f, visualConfig.screenShakeDuration);
        float mag = visualConfig.screenShakeMagnitude * ratio;
        shakeRoot.anchoredPosition = new Vector2(Random.Range(-mag, mag), Random.Range(-mag, mag));
    }

    void UpdateIdleAnimations(float dt)
    {
        float time = Time.unscaledTime;

        // Unrevealed sheets: gentle pulse on "?"
        float qWave = 0.5f + 0.5f * Mathf.Sin(time * visualConfig.lockedPulseSpeed);
        float qAlpha = Mathf.Lerp(visualConfig.lockedPulseMinAlpha, visualConfig.lockedPulseMaxAlpha, qWave);
        float qScale = Mathf.Lerp(0.95f, 1.05f, qWave);
        foreach (var sv in sheetViews)
        {
            if (!sv.silhouetteGroup.gameObject.activeSelf) continue;
            sv.questionRt.localScale = Vector3.one * qScale;
            Color c = visualConfig.lockedQuestionColor;
            c.a = qAlpha;
            if (sv.questionImage != null) sv.questionImage.color = c;
            if (sv.questionTmp != null) sv.questionTmp.color = c;
        }

        // Building icons: hover 1.1x + gentle pulse for available (unvisited, unlocked) buildings
        for (int i = 0; i < iconViews.Count; i++)
        {
            var ic = iconViews[i];
            if (!ic.group.gameObject.activeInHierarchy) continue;

            bool hovered = ic.hover != null && ic.hover.IsHovered;
            float targetHover = hovered ? visualConfig.hoverScale : 1f;
            ic.currentHoverScale = Mathf.MoveTowards(ic.currentHoverScale, targetHover, dt * visualConfig.hoverSmoothSpeed);

            bool visited = MapState.IsVisited(ic.building);
            bool locked = IsBuildingLocked(ic.building);
            bool roofScoutedEarly = MapState.IsRevealedByRoof(ic.building) && !data.IsVisibleAt(ic.building, currentLevel);
            if (ic.roofSticker != null) ic.roofSticker.SetActive(roofScoutedEarly);
            float pulse = 1f;
            if (!visited && !locked && !hovered)
            {
                pulse = 1f + Mathf.Sin(time * visualConfig.availablePulseSpeed + i * 0.9f) * visualConfig.availablePulseAmplitude;
            }

            ic.visualRoot.localScale = Vector3.one * (ic.currentHoverScale * pulse);
            if (ic.hoverRing != null)
            {
                bool showRing = hovered || ic.building == selected;
                ic.hoverRing.gameObject.SetActive(showRing);
                if (showRing)
                {
                    Color rc = ic.building == selected ? visualConfig.accentColor : visualConfig.hoverHighlightTint;
                    rc.a = ic.building == selected ? 0.95f : 0.72f;
                    ic.hoverRing.color = rc;
                }
            }
        }
    }

    void UpdateRouteThreadAnimation(float dt)
    {
        if (!threadAnimating || routeThread == null) return;
        threadAnimTime += dt;
        float dur = Mathf.Max(0.05f, visualConfig.routeThreadDrawDuration);
        float p = Mathf.Clamp01(threadAnimTime / dur);
        routeThread.SetProgress(EaseOutCubic(p));
        if (p >= 1f) threadAnimating = false;
    }

    void UpdateAtmosphere(float dt)
    {
        float time = Time.unscaledTime;

        // Lamp flicker without post-processing
        if (lampOverlay != null)
        {
            float flicker = Mathf.Sin(time * visualConfig.lampFlickerSpeed) * 0.55f
                          + Mathf.Sin(time * visualConfig.lampFlickerSpeed * 2.37f + 1.3f) * 0.30f
                          + Mathf.Sin(time * visualConfig.lampFlickerSpeed * 5.13f + 0.4f) * 0.15f;
            Color lc = visualConfig.lampOverlayColor;
            lc.a = Mathf.Clamp01(visualConfig.lampOverlayColor.a + flicker * visualConfig.lampFlickerAmplitude);
            lampOverlay.color = lc;
        }

        // Rare drifting dust motes
        if (dustRoot != null && dustMotes.Count > 0)
        {
            Vector2 area = dustRoot.rect.size;
            if (area.x > 1f && area.y > 1f)
            {
                for (int i = 0; i < dustMotes.Count; i++)
                {
                    var m = dustMotes[i];
                    m.normPos += m.velocity * dt;
                    if (m.normPos.x > 1.05f) m.normPos.x = -0.05f;
                    if (m.normPos.x < -0.05f) m.normPos.x = 1.05f;
                    if (m.normPos.y > 1.05f) m.normPos.y = -0.05f;
                    if (m.normPos.y < -0.05f) m.normPos.y = 1.05f;

                    m.rt.anchoredPosition = new Vector2((m.normPos.x - 0.5f) * area.x, (m.normPos.y - 0.5f) * area.y);
                    float a = m.baseAlpha * (0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(time * m.speed + m.phase)));
                    Color dc = visualConfig.dustMoteColor;
                    dc.a = a;
                    m.image.color = dc;
                }
            }
        }
    }

    // ---------------- refresh UI ----------------

    void RefreshTopBar()
    {
        fuelText.text = "× " + MapState.FuelCount;

        float pct = Mathf.Clamp(VanRepairState.TotalPercent(), 0f, 100f);
        repairText.text = Mathf.RoundToInt(pct) + "%";
        if (repairFillImage != null)
        {
            repairFillImage.fillAmount = pct / 100f;
            repairFillImage.color = pct >= 99.5f
                ? visualConfig.gaugeFillHigh
                : (pct >= 50f ? visualConfig.gaugeFillMid : visualConfig.gaugeFillLow);
        }

        int maxLevel = Mathf.Max(0, data.levels.Count - 1);
        levelText.text = "Recon: " + currentLevel + " / " + maxLevel;
    }

    void RefreshAllIconsState()
    {
        foreach (var ic in iconViews)
        {
            bool visited = MapState.IsVisited(ic.building);
            bool locked = IsBuildingLocked(ic.building);
            bool roofScoutedEarly = MapState.IsRevealedByRoof(ic.building) && !data.IsVisibleAt(ic.building, currentLevel);
            if (ic.roofSticker != null) ic.roofSticker.SetActive(roofScoutedEarly);

            if (locked)
            {
                ic.iconImage.color = visualConfig.lockedIconTint;
                ic.stampImage.gameObject.SetActive(false);
                ic.lockImage.gameObject.SetActive(visualConfig.lockSprite != null);
            }
            else if (visited)
            {
                ic.iconImage.color = visualConfig.visitedIconTint;
                ic.stampImage.gameObject.SetActive(visualConfig.stampDoneSprite != null);
                ic.lockImage.gameObject.SetActive(false);
            }
            else
            {
                ic.iconImage.color = Color.white;
                ic.stampImage.gameObject.SetActive(false);
                ic.lockImage.gameObject.SetActive(false);
            }
        }
    }

    void RefreshInfoCard()
    {
        RefreshAllIconsState();

        BuildingData b = selected;
        if (b == null)
        {
            cardTitle.text = "City Map";
            cardSkullImage.gameObject.SetActive(false);
            cardDifficulty.text = "";
            cardMeta.text = "Select a location on an uncovered map sheet.";
            cardIntel.text = "Complete raids and repair van electrics to reveal more of the city.";
            ClearFuelIcons();
            cardFuelText.text = "";
            goButton.gameObject.SetActive(false);
            goHint.text = "";
            return;
        }

        cardTitle.text = b.displayName;

        int danger = MapVisualConfig.ResolveDangerLevel(b);
        Sprite skull = visualConfig.GetSkullSprite(danger);
        cardSkullImage.gameObject.SetActive(skull != null);
        if (skull != null) cardSkullImage.sprite = skull;
        cardDifficulty.text = b.difficulty;

        string goal = b.mainGoal != null ? b.mainGoal.displayName : "Break through the blockpost";
        string status = MapState.IsVisited(b) ? "Cleared" : (IsBuildingLocked(b) ? "Locked" : "Available");
        cardMeta.text = "District: " + b.district + "\nObjective: " + goal + "\nStatus: " + status;

        cardIntel.text = string.IsNullOrWhiteSpace(b.intel) ? "No intel available." : b.intel;

        bool free = MapState.IsFreeWalk(b);
        int cost = MapState.CostFor(b);
        PopulateFuelIcons(cost, free, b);

        goButton.gameObject.SetActive(true);
        bool can = MapState.CanTravel(b, out string reason);
        goButton.interactable = can && !animating;
        goLabel.text = "Deploy";
        goHint.text = can ? "" : reason;
        goHint.color = MapState.Selected == b ? visualConfig.darkInkColor : visualConfig.warnColor;
    }

    void ClearFuelIcons()
    {
        if (cardFuelIconsRow == null) return;
        for (int i = cardFuelIconsRow.childCount - 1; i >= 0; i--)
            Destroy(cardFuelIconsRow.GetChild(i).gameObject);
    }

    void PopulateFuelIcons(int cost, bool freeWalk, BuildingData b)
    {
        ClearFuelIcons();
        if (freeWalk)
        {
            cardFuelText.text = "Fuel: On foot (Free)";
            return;
        }
        if (cost <= 0)
        {
            cardFuelText.text = "Fuel: Free";
            return;
        }

        if (visualConfig.fuelIconSprite != null)
        {
            int iconsToShow = Mathf.Min(cost, 6);
            for (int i = 0; i < iconsToShow; i++)
            {
                RectTransform rt = NewRect("FuelIcon_" + i, cardFuelIconsRow);
                rt.sizeDelta = new Vector2(visualConfig.fuelCardIconSize, visualConfig.fuelCardIconSize);
                var img = AddImage(rt, Color.white, visualConfig.fuelIconSprite);
                img.preserveAspect = true;
                img.raycastTarget = false;
                var le = rt.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = visualConfig.fuelCardIconSize;
                le.preferredHeight = visualConfig.fuelCardIconSize;
            }
        }

        if (MapState.IsEngineDiscountApplied(b) && cost < b.fuelCost)
        {
            int pct = Mathf.RoundToInt(data.engineFuelDiscount * 100f);
            cardFuelText.text = cost + " can. (-" + pct + "%)";
        }
        else
        {
            cardFuelText.text = cost + " can.";
        }
    }

    void UpdateRouteVisuals(bool animateThread)
    {
        if (routeThread == null || redPinRt == null) return;

        IconView target = FindIconView(selected);
        if (target == null || !target.group.gameObject.activeInHierarchy || vanMarkerRt == null)
        {
            routeThread.gameObject.SetActive(false);
            redPinRt.gameObject.SetActive(false);
            threadAnimating = false;
            return;
        }

        Vector2 startLocal = WorldToLocal(routeOverlay, vanMarkerRt.position);
        Vector2 endLocal = WorldToLocal(routeOverlay, target.root.position);

        routeThread.gameObject.SetActive(true);
        routeThread.SetRoute(
            startLocal,
            endLocal,
            visualConfig.routeThreadSag,
            visualConfig.routeThreadThickness,
            visualConfig.routeThreadSegments,
            visualConfig.routeThreadColor,
            visualConfig.routeThreadShadowColor
        );

        if (animateThread)
        {
            threadAnimTime = 0f;
            threadAnimating = true;
            routeThread.SetProgress(0f);
        }
        else
        {
            threadAnimating = false;
            routeThread.SetProgress(1f);
        }

        redPinRt.gameObject.SetActive(visualConfig.pinRedSprite != null);
        redPinRt.anchoredPosition = endLocal + new Vector2(0f, visualConfig.buildingIconSize * 0.25f);
    }

    void OnGoClicked()
    {
        if (selected == null) return;
        if (MapState.Select(selected))
        {
            VanToast.Show("Route set: " + selected.displayName + ". Head to the rear door.");
            Close();
        }
        else
        {
            RefreshTopBar();
            RefreshInfoCard();
        }
    }

    void OnIconClicked(BuildingData b)
    {
        if (animating)
        {
            FinishAnimation();
            return;
        }
        selected = b;
        RefreshInfoCard();
        UpdateRouteVisuals(true);
    }

    bool ShouldShowIcon(BuildingData b, int level)
    {
        if (b == null) return false;
        return data.IsVisibleAt(b, level) || MapState.IsRevealedByRoof(b);
    }

    bool IsBuildingLocked(BuildingData b)
    {
        if (b == null) return false;
        int finalIdx = data.FinalLevelIndex;
        if (finalIdx >= 0 && b.unlockVisibilityLevel == finalIdx)
            return !MapState.FinalConditionsMet();
        return !data.IsVisibleAt(b, currentLevel) && !MapState.IsRevealedByRoof(b);
    }

    IconView FindIconView(BuildingData b)
    {
        if (b == null) return null;
        for (int i = 0; i < iconViews.Count; i++)
            if (iconViews[i].building == b) return iconViews[i];
        return null;
    }

    // ---------------- canvas & layout ----------------

    void BuildCanvas()
    {
        EnsureFontAndProceduralAssets();

        if (FindFirstObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        canvasGo = new GameObject("MapCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UIScaleApplier));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        audioSource = canvasGo.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        // 1. Full-screen table background (EnvelopeParent: scales without distortion, crops overflow)
        RectTransform bgMask = NewRect("BoardBackgroundMask", canvasGo.transform);
        Stretch(bgMask);
        bgMask.gameObject.AddComponent<RectMask2D>();
        Image blockerImg = AddImage(bgMask, new Color(0.05f, 0.04f, 0.03f, 1f));
        blockerImg.raycastTarget = true; // blocks clicks behind map

        RectTransform bgRt = NewRect("BoardBackground", bgMask);
        Stretch(bgRt);
        Image bgImg = AddImage(bgRt, Color.white, visualConfig.boardSprite);
        bgImg.raycastTarget = false;
        if (visualConfig.boardSprite != null && visualConfig.boardSprite.texture != null)
        {
            var fitter = bgRt.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = (float)visualConfig.boardSprite.texture.width / visualConfig.boardSprite.texture.height;
        }

        // 2. Shake container for the table sheets & route
        shakeRoot = NewRect("TableShakeRoot", canvasGo.transform);
        Stretch(shakeRoot);

        // 3. Top bar
        BuildTopBar(canvasGo.transform);

        // 4. Main content split: left ~(1 - rightColumnWidthShare) for sheets, right ~28% for building card
        float rightShare = Mathf.Clamp(visualConfig.rightColumnWidthShare, 0.20f, 0.36f);
        float leftMaxX = 1f - rightShare;
        float pad = visualConfig.boardPadding;

        boardArea = NewRect("BoardArea", shakeRoot);
        boardArea.anchorMin = new Vector2(0f, 0f);
        boardArea.anchorMax = new Vector2(leftMaxX, 1f);
        boardArea.offsetMin = new Vector2(pad, pad);
        boardArea.offsetMax = new Vector2(-pad * 0.5f, -(visualConfig.topBarHeight + pad * 0.6f));

        BuildSheetsAndIcons();

        // Route overlay on top of sheets
        routeOverlay = NewRect("RouteOverlay", shakeRoot);
        Stretch(routeOverlay);
        RectTransform threadRt = NewRect("RouteThread", routeOverlay);
        Stretch(threadRt);
        routeThread = threadRt.gameObject.AddComponent<MapThreadGraphic>();
        routeThread.raycastTarget = false;
        routeThread.gameObject.SetActive(false);

        redPinRt = NewRect("SelectedRedPin", routeOverlay);
        redPinRt.anchorMin = redPinRt.anchorMax = new Vector2(0.5f, 0.5f);
        redPinRt.pivot = new Vector2(0.5f, 0f);
        redPinRt.sizeDelta = new Vector2(visualConfig.pinSize, visualConfig.pinSize * 1.32f);
        Image pinImg = AddImage(redPinRt, Color.white, visualConfig.pinRedSprite);
        pinImg.preserveAspect = true;
        pinImg.raycastTarget = false;
        redPinRt.gameObject.SetActive(false);

        // 5. Right column building card
        RectTransform rightCol = NewRect("RightColumn", canvasGo.transform);
        rightCol.anchorMin = new Vector2(leftMaxX, 0f);
        rightCol.anchorMax = new Vector2(1f, 1f);
        rightCol.offsetMin = new Vector2(pad * 0.5f, pad);
        rightCol.offsetMax = new Vector2(-pad, -(visualConfig.topBarHeight + pad * 0.6f));
        BuildInfoCard(rightCol);

        // 6. Skip reveal click overlay (only active during reveal animation)
        RectTransform skipRt = NewRect("SkipRevealOverlay", canvasGo.transform);
        Stretch(skipRt);
        Image skipImg = AddImage(skipRt, new Color(0f, 0f, 0f, 0f));
        skipImg.raycastTarget = true;
        Button skipBtn = skipRt.gameObject.AddComponent<Button>();
        skipBtn.transition = Selectable.Transition.None;
        skipBtn.onClick.AddListener(() => { if (animating) FinishAnimation(); });
        skipClickBlocker = skipRt.gameObject;
        skipClickBlocker.SetActive(false);

        // 7. Atmosphere (lamp flicker, dust motes) — always non-blocking
        BuildAtmosphere(canvasGo.transform);

        canvasGo.SetActive(false);
    }

    void BuildTopBar(Transform parent)
    {
        RectTransform bar = NewRect("TopBar", parent);
        bar.anchorMin = new Vector2(0f, 1f);
        bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(0.5f, 1f);
        bar.anchoredPosition = Vector2.zero;
        bar.sizeDelta = new Vector2(0f, visualConfig.topBarHeight);

        Image barBg = AddImage(bar, new Color(0.06f, 0.04f, 0.03f, 0.68f));
        barBg.raycastTarget = false;

        // Fuel block (left)
        RectTransform fuelPlate = NewRect("FuelPlate", bar);
        fuelPlate.anchorMin = new Vector2(0f, 0.5f);
        fuelPlate.anchorMax = new Vector2(0f, 0.5f);
        fuelPlate.pivot = new Vector2(0f, 0.5f);
        fuelPlate.anchoredPosition = new Vector2(24f, 0f);
        fuelPlate.sizeDelta = new Vector2(210f, 64f);
        Image fuelBg = AddImage(fuelPlate, Color.white, visualConfig.topBarPlateSprite);
        fuelBg.type = Image.Type.Simple;
        fuelBg.preserveAspect = false;
        fuelBg.raycastTarget = false;

        RectTransform fuelIconRt = NewRect("FuelIcon", fuelPlate);
        fuelIconRt.anchorMin = fuelIconRt.anchorMax = new Vector2(0f, 0.5f);
        fuelIconRt.pivot = new Vector2(0f, 0.5f);
        fuelIconRt.anchoredPosition = new Vector2(18f, 0f);
        fuelIconRt.sizeDelta = new Vector2(46f, 46f);
        Image fImg = AddImage(fuelIconRt, Color.white, visualConfig.fuelIconSprite);
        fImg.preserveAspect = true;
        fImg.raycastTarget = false;

        fuelText = CreateTMP("FuelValue", fuelPlate, "× 0", BodySize(), visualConfig.lightTextColor, TextAlignmentOptions.MidlineLeft, true);
        RectTransform ftRt = fuelText.rectTransform;
        Stretch(ftRt);
        ftRt.offsetMin = new Vector2(74f, 0f);
        ftRt.offsetMax = new Vector2(-12f, 0f);

        // Van repairability gauge (center-left)
        RectTransform gaugeGroup = NewRect("RepairGauge", bar);
        gaugeGroup.anchorMin = gaugeGroup.anchorMax = new Vector2(0.38f, 0.5f);
        gaugeGroup.pivot = new Vector2(0.5f, 0.5f);
        gaugeGroup.anchoredPosition = Vector2.zero;
        gaugeGroup.sizeDelta = new Vector2(430f, 68f);

        TextMeshProUGUI gaugeLabel = CreateTMP("Label", gaugeGroup, "Van:", BodySize(), visualConfig.lightTextColor, TextAlignmentOptions.MidlineRight, true);
        RectTransform glRt = gaugeLabel.rectTransform;
        glRt.anchorMin = new Vector2(0f, 0f);
        glRt.anchorMax = new Vector2(0f, 1f);
        glRt.pivot = new Vector2(0f, 0.5f);
        glRt.anchoredPosition = Vector2.zero;
        glRt.sizeDelta = new Vector2(145f, 0f);

        RectTransform frameRt = NewRect("GaugeFrame", gaugeGroup);
        frameRt.anchorMin = new Vector2(0f, 0.5f);
        frameRt.anchorMax = new Vector2(0f, 0.5f);
        frameRt.pivot = new Vector2(0f, 0.5f);
        frameRt.anchoredPosition = new Vector2(156f, 0f);
        frameRt.sizeDelta = new Vector2(205f, 64f);

        // Dark backing + fill inside metallic gauge frame
        RectTransform fillBg = NewRect("FillBg", frameRt);
        fillBg.anchorMin = new Vector2(0.14f, 0.24f);
        fillBg.anchorMax = new Vector2(0.86f, 0.76f);
        fillBg.offsetMin = Vector2.zero;
        fillBg.offsetMax = Vector2.zero;
        AddImage(fillBg, new Color(0.08f, 0.07f, 0.06f, 0.92f)).raycastTarget = false;

        RectTransform fillRt = NewRect("Fill", fillBg);
        Stretch(fillRt);
        fillRt.offsetMin = new Vector2(3f, 3f);
        fillRt.offsetMax = new Vector2(-3f, -3f);
        repairFillImage = AddImage(fillRt, visualConfig.gaugeFillMid);
        repairFillImage.type = Image.Type.Filled;
        repairFillImage.fillMethod = Image.FillMethod.Horizontal;
        repairFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        repairFillImage.raycastTarget = false;

        RectTransform frameImgRt = NewRect("FrameOverlay", frameRt);
        Stretch(frameImgRt);
        Image frameImg = AddImage(frameImgRt, Color.white, visualConfig.gaugeFrameSprite);
        frameImg.preserveAspect = false;
        frameImg.raycastTarget = false;

        repairText = CreateTMP("RepairPct", gaugeGroup, "0%", BodySize(), visualConfig.accentColor, TextAlignmentOptions.MidlineLeft, true);
        RectTransform rpRt = repairText.rectTransform;
        rpRt.anchorMin = new Vector2(0f, 0f);
        rpRt.anchorMax = new Vector2(1f, 1f);
        rpRt.offsetMin = new Vector2(368f, 0f);
        rpRt.offsetMax = Vector2.zero;

        // Visibility level (center-right)
        RectTransform levelPlate = NewRect("LevelPlate", bar);
        levelPlate.anchorMin = levelPlate.anchorMax = new Vector2(0.76f, 0.5f);
        levelPlate.pivot = new Vector2(0.5f, 0.5f);
        levelPlate.anchoredPosition = Vector2.zero;
        levelPlate.sizeDelta = new Vector2(260f, 64f);
        Image lvlBg = AddImage(levelPlate, Color.white, visualConfig.topBarPlateSprite);
        lvlBg.raycastTarget = false;

        levelText = CreateTMP("LevelValue", levelPlate, "Recon: 0 / 3", BodySize(), visualConfig.lightTextColor, TextAlignmentOptions.Center, true);
        Stretch(levelText.rectTransform);

        // Close button (far right)
        RectTransform closeRt = NewRect("CloseButton", bar);
        closeRt.anchorMin = closeRt.anchorMax = closeRt.pivot = new Vector2(1f, 0.5f);
        closeRt.anchoredPosition = new Vector2(-20f, 0f);
        closeRt.sizeDelta = new Vector2(68f, 68f);
        Image closeImg = AddImage(closeRt, Color.white, visualConfig.closeButtonSprite);
        closeImg.preserveAspect = true;
        Button closeBtn = closeRt.gameObject.AddComponent<Button>();
        closeBtn.targetGraphic = closeImg;
        var cb = closeBtn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = visualConfig.buttonHoverTint;
        cb.pressedColor = new Color(0.8f, 0.75f, 0.7f, 1f);
        closeBtn.colors = cb;
        closeBtn.onClick.AddListener(Close);
    }

    void BuildSheetsAndIcons()
    {
        sheetViews.Clear();
        iconViews.Clear();

        var sortedSheets = new List<MapSheetData>(visualConfig.sheets);
        sortedSheets.RemoveAll(s => s == null);
        sortedSheets.Sort((a, b) => a.sortingOrder.CompareTo(b.sortingOrder));

        foreach (var def in sortedSheets)
        {
            var sv = new SheetView { def = def };

            sv.root = NewRect("Sheet_" + def.sheetId, boardArea);
            sv.root.anchorMin = sv.root.anchorMax = new Vector2(0.5f, 0.5f);
            sv.root.pivot = new Vector2(0.5f, 0.5f);

            // Drop shadow behind revealed sheet
            RectTransform shadowRt = NewRect("Shadow", sv.root);
            Stretch(shadowRt);
            sv.shadowImage = AddImage(shadowRt, visualConfig.sheetShadowColor, def.sprite != null ? def.sprite : softShadowSprite);
            sv.shadowImage.preserveAspect = false;
            sv.shadowImage.raycastTarget = false;

            sv.visualRoot = NewRect("Visual", sv.root);
            Stretch(sv.visualRoot);

            // Unrevealed dark silhouette (flat dark color using sheet alpha, no street lines visible)
            RectTransform silRt = NewRect("Silhouette", sv.visualRoot);
            Stretch(silRt);
            sv.silhouetteImage = AddImage(silRt, visualConfig.lockedSheetColor, def.sprite);
            sv.silhouetteImage.color = new Color(0f, 0f, 0f, visualConfig.lockedSheetColor.a);
            sv.silhouetteImage.raycastTarget = true;
            sv.silhouetteGroup = silRt.gameObject.AddComponent<CanvasGroup>();

            sv.questionRt = NewRect("QuestionMark", silRt);
            sv.questionRt.anchorMin = sv.questionRt.anchorMax = new Vector2(0.5f, 0.5f);
            sv.questionRt.sizeDelta = new Vector2(120f, 120f);
            if (visualConfig.questionMarkSprite != null)
            {
                sv.questionImage = AddImage(sv.questionRt, visualConfig.lockedQuestionColor, visualConfig.questionMarkSprite);
                sv.questionImage.preserveAspect = true;
                sv.questionImage.raycastTarget = false;
            }
            else
            {
                sv.questionTmp = CreateTMP("Q", sv.questionRt, "?", 86, visualConfig.lockedQuestionColor, TextAlignmentOptions.Center, true);
                Stretch(sv.questionTmp.rectTransform);
            }

            // Revealed paper sheet
            RectTransform sheetRt = NewRect("Paper", sv.visualRoot);
            Stretch(sheetRt);
            sv.sheetImage = AddImage(sheetRt, Color.white, def.sprite);
            sv.sheetImage.preserveAspect = false;
            sv.sheetImage.raycastTarget = false;
            sv.sheetGroup = sheetRt.gameObject.AddComponent<CanvasGroup>();

            // Corner tape strips (top-left & bottom-right)
            sv.tapeImages.Add(CreateCornerTape(sv.visualRoot, new Vector2(0f, 1f), new Vector2(18f, -18f), 42f));
            sv.tapeImages.Add(CreateCornerTape(sv.visualRoot, new Vector2(1f, 0f), new Vector2(-18f, 18f), 42f));

            // Van marker on Sheet A (level 0)
            if (def.visibilityLevel == 0)
            {
                vanMarkerRt = NewRect("VanMarker", sheetRt);
                vanMarkerRt.anchorMin = vanMarkerRt.anchorMax = visualConfig.vanSheetPosition;
                vanMarkerRt.pivot = new Vector2(0.5f, 0.5f);
                vanMarkerRt.sizeDelta = new Vector2(visualConfig.vanIconSize, visualConfig.vanIconSize);
                vanMarkerRt.localRotation = Quaternion.Euler(0f, 0f, -def.rotationDegrees);

                Image vanImg = AddImage(vanMarkerRt, Color.white, visualConfig.vanMarkerSprite != null ? visualConfig.vanMarkerSprite : visualConfig.pinBlueSprite);
                vanImg.preserveAspect = true;
                vanImg.raycastTarget = false;

                TextMeshProUGUI vanLbl = CreateTMP("VanLabel", vanMarkerRt, "VAN", CaptionSize(), visualConfig.accentColor, TextAlignmentOptions.Top, true);
                RectTransform vlRt = vanLbl.rectTransform;
                vlRt.anchorMin = vlRt.anchorMax = new Vector2(0.5f, 0f);
                vlRt.pivot = new Vector2(0.5f, 1f);
                vlRt.anchoredPosition = new Vector2(0f, -2f);
                vlRt.sizeDelta = new Vector2(160f, 30f);
            }

            sheetViews.Add(sv);
        }

        // Place building icons on their corresponding sheet
        foreach (var b in data.buildings)
        {
            if (b == null) continue;
            SheetView owner = FindSheetForLevel(b.unlockVisibilityLevel);
            if (owner == null && sheetViews.Count > 0) owner = sheetViews[0];
            if (owner == null) continue;

            var ic = BuildIconView(b, owner);
            owner.icons.Add(ic);
            iconViews.Add(ic);
        }
    }

    IconView BuildIconView(BuildingData b, SheetView owner)
    {
        var ic = new IconView { building = b, sheet = owner };

        ic.root = NewRect("Icon_" + b.id, owner.visualRoot);
        ic.root.anchorMin = ic.root.anchorMax = b.sheetPosition;
        ic.root.pivot = new Vector2(0.5f, 0.5f);
        float size = Mathf.Max(64f, visualConfig.buildingIconSize);
        ic.root.sizeDelta = new Vector2(size, size);
        ic.root.localRotation = Quaternion.Euler(0f, 0f, -owner.def.rotationDegrees);
        ic.group = ic.root.gameObject.AddComponent<CanvasGroup>();

        ic.visualRoot = NewRect("Visual", ic.root);
        Stretch(ic.visualRoot);

        // Selection / hover ring behind icon
        RectTransform ringRt = NewRect("HoverRing", ic.visualRoot);
        ringRt.anchorMin = ringRt.anchorMax = new Vector2(0.5f, 0.5f);
        ringRt.sizeDelta = new Vector2(size * 1.32f, size * 1.32f);
        ic.hoverRing = AddImage(ringRt, visualConfig.hoverHighlightTint, visualConfig.markCircleSprite);
        ic.hoverRing.preserveAspect = true;
        ic.hoverRing.raycastTarget = false;
        ic.hoverRing.gameObject.SetActive(false);

        // Main building icon
        Sprite iconSprite = b.icon != null ? b.icon : visualConfig.defaultBuildingIcon;
        ic.iconImage = AddImage(ic.visualRoot, Color.white, iconSprite);
        ic.iconImage.preserveAspect = true;
        ic.iconImage.raycastTarget = true;

        ic.button = ic.visualRoot.gameObject.AddComponent<Button>();
        ic.button.targetGraphic = ic.iconImage;
        ic.button.transition = Selectable.Transition.None;
        BuildingData captured = b;
        ic.button.onClick.AddListener(() => OnIconClicked(captured));

        ic.hover = ic.visualRoot.gameObject.AddComponent<MapIconHover>();

        // Cleared stamp (red checkmark)
        RectTransform stampRt = NewRect("StampDone", ic.visualRoot);
        stampRt.anchorMin = stampRt.anchorMax = new Vector2(0.85f, 0.85f);
        stampRt.sizeDelta = new Vector2(visualConfig.stampSize, visualConfig.stampSize);
        ic.stampImage = AddImage(stampRt, Color.white, visualConfig.stampDoneSprite);
        ic.stampImage.preserveAspect = true;
        ic.stampImage.raycastTarget = false;
        ic.stampImage.gameObject.SetActive(false);

        // Locked padlock (for final blockpost until conditions met)
        RectTransform lockRt = NewRect("LockIcon", ic.visualRoot);
        lockRt.anchorMin = lockRt.anchorMax = new Vector2(0.5f, 0.5f);
        lockRt.sizeDelta = new Vector2(visualConfig.lockSize, visualConfig.lockSize);
        ic.lockImage = AddImage(lockRt, Color.white, visualConfig.lockSprite);
        ic.lockImage.preserveAspect = true;
        ic.lockImage.raycastTarget = false;
        ic.lockImage.gameObject.SetActive(false);

        // Danger skulls underneath icon
        int danger = MapVisualConfig.ResolveDangerLevel(b);
        Sprite skullSprite = visualConfig.GetSkullSprite(danger);
        RectTransform skullRt = NewRect("Skulls", ic.visualRoot);
        skullRt.anchorMin = skullRt.anchorMax = new Vector2(0.5f, 0f);
        skullRt.pivot = new Vector2(0.5f, 1f);
        skullRt.anchoredPosition = new Vector2(0f, -2f);
        skullRt.sizeDelta = new Vector2(visualConfig.skullHeight * 2.1f, visualConfig.skullHeight);
        ic.skullImage = AddImage(skullRt, Color.white, skullSprite);
        ic.skullImage.preserveAspect = true;
        ic.skullImage.raycastTarget = false;
        ic.skullImage.gameObject.SetActive(skullSprite != null);

        // Readable building caption (min 24pt + TMP outline)
        ic.nameLabel = CreateTMP("Label", ic.root, b.displayName, CaptionSize(), visualConfig.lightTextColor, TextAlignmentOptions.Top, true);
        RectTransform lblRt = ic.nameLabel.rectTransform;
        lblRt.anchorMin = lblRt.anchorMax = new Vector2(0.5f, 0f);
        lblRt.pivot = new Vector2(0.5f, 1f);
        lblRt.anchoredPosition = new Vector2(0f, -(visualConfig.skullHeight + 4f));
        lblRt.sizeDelta = new Vector2(230f, 34f);

        // Roof scouting sticker ("Spotted from roof") shown when revealed early while district sheet is still closed
        RectTransform stickerRt = NewRect("RoofSticker", ic.root);
        stickerRt.anchorMin = stickerRt.anchorMax = new Vector2(0.5f, 1f);
        stickerRt.pivot = new Vector2(0.5f, 0f);
        stickerRt.anchoredPosition = new Vector2(0f, 6f);
        stickerRt.sizeDelta = new Vector2(210f, 28f);
        Image stickerBg = AddImage(stickerRt, new Color(0.95f, 0.80f, 0.24f, 0.94f), null);
        stickerBg.raycastTarget = false;
        var stickerTmp = CreateTMP("Text", stickerRt, "Spotted from roof", Mathf.Max(18, CaptionSize() - 4), visualConfig.darkInkColor, TextAlignmentOptions.Center, false);
        Stretch(stickerTmp.rectTransform);
        ic.roofSticker = stickerRt.gameObject;
        ic.roofSticker.SetActive(false);

        return ic;
    }

    Image CreateCornerTape(RectTransform parent, Vector2 anchor, Vector2 offset, float angle)
    {
        RectTransform rt = NewRect("Tape", parent);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = offset;
        rt.sizeDelta = new Vector2(82f, 22f);
        rt.localRotation = Quaternion.Euler(0f, 0f, angle);
        Image img = AddImage(rt, visualConfig.tapeColor, visualConfig.tapeStripSprite);
        img.raycastTarget = false;
        return img;
    }

    void LayoutSheets()
    {
        if (boardArea == null) return;
        Canvas.ForceUpdateCanvases();
        Vector2 area = boardArea.rect.size;
        if (area.x <= 1f || area.y <= 1f) return;
        lastBoardSize = area;

        foreach (var sv in sheetViews)
        {
            float maxW = area.x * sv.def.size.x;
            float maxH = area.y * sv.def.size.y;
            float finalW = maxW;
            float finalH = maxH;

            if (sv.def.sprite != null && sv.def.sprite.texture != null)
            {
                float spriteAspect = (float)sv.def.sprite.texture.width / sv.def.sprite.texture.height;
                float boxAspect = maxW / Mathf.Max(1f, maxH);
                if (boxAspect > spriteAspect)
                    finalW = maxH * spriteAspect;
                else
                    finalH = maxW / spriteAspect;
            }

            sv.root.sizeDelta = new Vector2(finalW, finalH);
            sv.root.anchoredPosition = new Vector2(
                (sv.def.position.x - 0.5f) * area.x,
                (sv.def.position.y - 0.5f) * area.y
            );
        }
    }

    void BuildInfoCard(RectTransform rightCol)
    {
        // Card container (notebook / sticky note visual)
        RectTransform card = NewRect("BuildingCard", rightCol);
        card.anchorMin = new Vector2(0.02f, 0.04f);
        card.anchorMax = new Vector2(0.98f, 0.96f);
        card.offsetMin = Vector2.zero;
        card.offsetMax = Vector2.zero;

        // Soft drop shadow behind card
        RectTransform shadow = NewRect("CardShadow", card);
        Stretch(shadow);
        shadow.anchoredPosition = new Vector2(8f, -10f);
        Image shImg = AddImage(shadow, new Color(0f, 0f, 0f, 0.42f), visualConfig.cardBackgroundSprite);
        shImg.raycastTarget = false;

        RectTransform paper = NewRect("CardPaper", card);
        Stretch(paper);
        Image cardBg = AddImage(paper, Color.white, visualConfig.cardBackgroundSprite);
        cardBg.preserveAspect = false;
        cardBg.raycastTarget = true;

        // Inner padded layout
        RectTransform content = NewRect("Content", paper);
        Stretch(content);
        content.offsetMin = new Vector2(34f, 34f);
        content.offsetMax = new Vector2(-34f, -44f);

        // Go button pinned at bottom
        RectTransform goRt = NewRect("GoButton", content);
        goRt.anchorMin = new Vector2(0f, 0f);
        goRt.anchorMax = new Vector2(1f, 0f);
        goRt.pivot = new Vector2(0.5f, 0f);
        goRt.anchoredPosition = Vector2.zero;
        goRt.sizeDelta = new Vector2(0f, 82f);

        goButtonImage = AddImage(goRt, Color.white, visualConfig.buttonPlateSprite);
        goButtonImage.preserveAspect = false;
        goButton = goRt.gameObject.AddComponent<Button>();
        goButton.targetGraphic = goButtonImage;
        goButton.transition = Selectable.Transition.ColorTint;
        var cb = goButton.colors;
        cb.normalColor = visualConfig.buttonNormalTint;
        cb.highlightedColor = visualConfig.buttonHoverTint;
        cb.pressedColor = new Color(0.84f, 0.78f, 0.70f, 1f);
        cb.selectedColor = visualConfig.buttonNormalTint;
        cb.disabledColor = visualConfig.buttonDisabledTint;
        goButton.colors = cb;
        goButton.onClick.AddListener(OnGoClicked);

        goLabel = CreateTMP("Label", goRt, "Deploy", TitleSize() - 4, visualConfig.lightTextColor, TextAlignmentOptions.Center, true);
        Stretch(goLabel.rectTransform);

        // Travel hint above button
        goHint = CreateTMP("Hint", content, "", CaptionSize(), visualConfig.warnColor, TextAlignmentOptions.BottomLeft, false);
        RectTransform hintRt = goHint.rectTransform;
        hintRt.anchorMin = new Vector2(0f, 0f);
        hintRt.anchorMax = new Vector2(1f, 0f);
        hintRt.pivot = new Vector2(0.5f, 0f);
        hintRt.anchoredPosition = new Vector2(0f, 92f);
        hintRt.sizeDelta = new Vector2(0f, 68f);

        // Fuel cost row above hint
        RectTransform fuelRow = NewRect("FuelCostRow", content);
        fuelRow.anchorMin = new Vector2(0f, 0f);
        fuelRow.anchorMax = new Vector2(1f, 0f);
        fuelRow.pivot = new Vector2(0.5f, 0f);
        fuelRow.anchoredPosition = new Vector2(0f, 166f);
        fuelRow.sizeDelta = new Vector2(0f, 48f);
        var fh = fuelRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        fh.spacing = 8f;
        fh.childAlignment = TextAnchor.MiddleLeft;
        fh.childControlWidth = false;
        fh.childControlHeight = false;
        fh.childForceExpandWidth = false;
        fh.childForceExpandHeight = false;

        cardFuelIconsRow = NewRect("Icons", fuelRow);
        cardFuelIconsRow.sizeDelta = new Vector2(0f, 44f);
        var fih = cardFuelIconsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        fih.spacing = 4f;
        fih.childAlignment = TextAnchor.MiddleLeft;
        fih.childControlWidth = true;
        fih.childControlHeight = true;
        fih.childForceExpandWidth = false;
        fih.childForceExpandHeight = false;
        cardFuelIconsRow.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        cardFuelText = CreateTMP("FuelCostText", fuelRow, "", BodySize(), visualConfig.darkInkColor, TextAlignmentOptions.MidlineLeft, false);
        cardFuelText.rectTransform.sizeDelta = new Vector2(360f, 44f);
        cardFuelText.fontStyle = FontStyles.Bold;

        // Top section (title, skulls/difficulty, meta, intel)
        RectTransform topStack = NewRect("TopStack", content);
        topStack.anchorMin = new Vector2(0f, 0f);
        topStack.anchorMax = new Vector2(1f, 1f);
        topStack.offsetMin = new Vector2(0f, 224f);
        topStack.offsetMax = Vector2.zero;
        var vl = topStack.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.spacing = 12f;
        vl.childAlignment = TextAnchor.UpperLeft;
        vl.childControlWidth = true;
        vl.childControlHeight = false;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;

        cardTitle = CreateTMP("Title", topStack, "City Map", TitleSize(), visualConfig.darkInkColor, TextAlignmentOptions.TopLeft, false);
        cardTitle.fontStyle = FontStyles.Bold;
        cardTitle.rectTransform.sizeDelta = new Vector2(0f, 76f);
        cardTitle.enableAutoSizing = true;
        cardTitle.fontSizeMin = BodySize();
        cardTitle.fontSizeMax = TitleSize();

        // Difficulty row (skulls + text)
        RectTransform diffRow = NewRect("DifficultyRow", topStack);
        diffRow.sizeDelta = new Vector2(0f, 42f);
        var dh = diffRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        dh.spacing = 10f;
        dh.childAlignment = TextAnchor.MiddleLeft;
        dh.childControlWidth = false;
        dh.childControlHeight = false;

        RectTransform skullRt = NewRect("Skull", diffRow);
        skullRt.sizeDelta = new Vector2(72f, 36f);
        cardSkullImage = AddImage(skullRt, Color.white, visualConfig.skull1Sprite);
        cardSkullImage.preserveAspect = true;
        cardSkullImage.raycastTarget = false;

        cardDifficulty = CreateTMP("DifficultyText", diffRow, "", CaptionSize(), visualConfig.mutedInkColor, TextAlignmentOptions.MidlineLeft, false);
        cardDifficulty.fontStyle = FontStyles.Bold;
        cardDifficulty.rectTransform.sizeDelta = new Vector2(280f, 38f);

        // Meta (district, goal, status)
        cardMeta = CreateTMP("Meta", topStack, "", CaptionSize(), visualConfig.mutedInkColor, TextAlignmentOptions.TopLeft, false);
        cardMeta.rectTransform.sizeDelta = new Vector2(0f, 118f);

        // Intel (1-2 lines, body size >= 28)
        cardIntel = CreateTMP("Intel", topStack, "", BodySize(), visualConfig.darkInkColor, TextAlignmentOptions.TopLeft, false);
        cardIntel.rectTransform.sizeDelta = new Vector2(0f, 170f);
        cardIntel.enableAutoSizing = true;
        cardIntel.fontSizeMin = CaptionSize();
        cardIntel.fontSizeMax = BodySize();
    }

    void BuildAtmosphere(Transform parent)
    {
        RectTransform atmo = NewRect("Atmosphere", parent);
        Stretch(atmo);

        // Warm flickering lamp overlay (top-left, matching the desk lamp on map_board_table)
        RectTransform lampRt = NewRect("LampFlicker", atmo);
        lampRt.anchorMin = new Vector2(-0.15f, 0.15f);
        lampRt.anchorMax = new Vector2(0.85f, 1.25f);
        lampRt.offsetMin = Vector2.zero;
        lampRt.offsetMax = Vector2.zero;
        lampOverlay = AddImage(lampRt, visualConfig.lampOverlayColor, lampGlowSprite);
        lampOverlay.raycastTarget = false;

        // Rare drifting dust motes
        dustRoot = NewRect("DustMotes", atmo);
        Stretch(dustRoot);
        dustMotes.Clear();

        int count = Mathf.Clamp(visualConfig.dustMoteCount, 0, 40);
        for (int i = 0; i < count; i++)
        {
            RectTransform mRt = NewRect("Dust_" + i, dustRoot);
            mRt.anchorMin = mRt.anchorMax = new Vector2(0.5f, 0.5f);
            float sz = Random.Range(4f, 9f);
            mRt.sizeDelta = new Vector2(sz, sz);
            Image mImg = AddImage(mRt, visualConfig.dustMoteColor, dustSprite);
            mImg.raycastTarget = false;

            float spd = visualConfig.dustMoteSpeed * 0.001f * Random.Range(0.5f, 1.3f);
            dustMotes.Add(new DustMote
            {
                rt = mRt,
                image = mImg,
                normPos = new Vector2(Random.value, Random.value),
                velocity = new Vector2(Random.Range(0.4f, 1f) * spd, Random.Range(-0.3f, 0.5f) * spd),
                phase = Random.Range(0f, Mathf.PI * 2f),
                speed = Random.Range(0.7f, 1.8f),
                baseAlpha = visualConfig.dustMoteColor.a * Random.Range(0.45f, 1f)
            });
        }
    }

    // ---------------- audio & procedural helper sprites ----------------

    void PlayPaperRustle()
    {
        if (audioSource == null) return;
        AudioClip clip = visualConfig.paperRustleClip != null ? visualConfig.paperRustleClip : proceduralRustle;
        if (clip != null) audioSource.PlayOneShot(clip, visualConfig.paperRustleVolume);
    }

    void EnsureFontAndProceduralAssets()
    {
        if (tmpFont == null)
        {
            if (UITheme.Current != null && UITheme.Current.primaryFont != null)
            {
                tmpFont = UITheme.Current.primaryFont;
                ownsTmpFont = false;
            }
            else if (TMP_Settings.defaultFontAsset != null)
            {
                tmpFont = TMP_Settings.defaultFontAsset;
                ownsTmpFont = false;
            }
            else
            {
                Font roboto = Resources.Load<Font>("UI/Roboto-Bold");
                if (roboto != null)
                {
                    tmpFont = TMP_FontAsset.CreateFontAsset(roboto);
                    ownsTmpFont = true;
                }
            }
        }

        if (lampGlowSprite == null) lampGlowSprite = CreateRadialGlowSprite(128);
        if (dustSprite == null) dustSprite = CreateRadialGlowSprite(32);
        if (softShadowSprite == null) softShadowSprite = CreateSoftRectSprite(32);
        if (proceduralRustle == null && visualConfig.paperRustleClip == null)
            proceduralRustle = CreatePaperRustleClip();
    }

    static AudioClip CreatePaperRustleClip()
    {
        const int sampleRate = 22050;
        const float duration = 0.34f;
        int len = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[len];
        float prev = 0f;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)len;
            float env = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.45f);
            float white = Random.Range(-1f, 1f);
            // High-pass-ish crisp paper texture
            float crisp = white - prev * 0.65f;
            prev = white;
            samples[i] = crisp * env * 0.28f;
        }
        AudioClip clip = AudioClip.Create("MapPaperRustle_Placeholder", len, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    static Sprite CreateRadialGlowSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float ny = (y / (float)(size - 1)) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float d = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                float a = (1f - d) * (1f - d);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    static Sprite CreateSoftRectSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    // ---------------- small helpers ----------------

    SheetView FindSheetForLevel(int level)
    {
        for (int i = 0; i < sheetViews.Count; i++)
            if (sheetViews[i].def.visibilityLevel == level) return sheetViews[i];
        return null;
    }

    int TitleSize() => UITheme.Current != null ? UITheme.Current.subheadingFontSize : Mathf.Max(42, visualConfig.titleFontSize);
    int BodySize() => UITheme.Current != null ? UITheme.Current.bodyFontSize : Mathf.Max(34, visualConfig.bodyFontSize);
    int CaptionSize() => UITheme.Current != null ? UITheme.Current.smallFontSize : Mathf.Max(28, visualConfig.captionFontSize);

    TextMeshProUGUI CreateTMP(string name, Transform parent, string text, int size, Color color, TextAlignmentOptions align, bool useOutline)
    {
        RectTransform rt = NewRect(name, parent);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (tmpFont != null) tmp.font = tmpFont;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;

        if (useOutline && tmp.fontMaterial != null)
        {
            tmp.outlineWidth = visualConfig.tmpOutlineWidth;
            tmp.outlineColor = visualConfig.tmpOutlineColor;
        }
        return tmp;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static Image AddImage(RectTransform rt, Color color, Sprite sprite = null)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        if (sprite != null) img.sprite = sprite;
        return img;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static Vector2 WorldToLocal(RectTransform target, Vector3 worldPos)
    {
        Vector3 local = target.InverseTransformPoint(worldPos);
        return new Vector2(local.x, local.y);
    }

    static float EaseOutCubic(float x)
    {
        float f = 1f - Mathf.Clamp01(x);
        return 1f - f * f * f;
    }

    static float EaseOutQuad(float x)
    {
        float f = 1f - Mathf.Clamp01(x);
        return 1f - f * f;
    }
}
