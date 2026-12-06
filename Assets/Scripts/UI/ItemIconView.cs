using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Unified item icon tile used across Inventory, Storage, Daily Supplies, Workbench, and Loot Toasts.
/// Renders the item sprite with Preserve Aspect = true, category-colored border from UITheme (no glow/pulse),
/// bottom-right quantity badge ("x3") when count > 1, and triggers ItemTooltipUI on hover.
/// </summary>
public class ItemIconView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Image backgroundImage;
    public Outline borderOutline;
    public Image iconImage;
    public GameObject countBadgeRoot;
    public TextMeshProUGUI countBadgeTmp;
    public GameObject claimedOverlay;

    ItemData boundItem;
    int boundCount;
    bool enableTooltip = true;

    public static ItemIconView Create(
        Transform parent,
        float width,
        float height,
        float iconPadding = 12f,
        bool withTooltip = true,
        UITheme theme = null)
    {
        theme ??= UITheme.Current;
        var rt = UIKit.NewRect("ItemIconSlot", parent);
        rt.sizeDelta = new Vector2(width, height);

        var bg = UIKit.AddPanel(rt, theme != null ? theme.slotColor : new Color(0.14f, 0.17f, 0.20f, 0.96f));
        var border = UIKit.AddBorder(rt.gameObject, theme);

        // Inner icon with Preserve Aspect = true
        var iconRt = UIKit.NewRect("Icon", rt);
        UIKit.Stretch(iconRt, iconPadding);
        var iconImg = iconRt.gameObject.AddComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        // Bottom-right quantity badge ("x3") with dark backing
        var badgeRt = UIKit.NewRect("CountBadge", rt);
        badgeRt.anchorMin = badgeRt.anchorMax = badgeRt.pivot = new Vector2(1f, 0f);
        badgeRt.anchoredPosition = new Vector2(-4f, 4f);
        badgeRt.sizeDelta = new Vector2(68f, 36f);
        var badgeBg = UIKit.AddPanel(badgeRt, new Color(0.04f, 0.05f, 0.06f, 0.90f));
        badgeBg.raycastTarget = false;
        var badgeTmp = UIKit.AddText("CountText", badgeRt, "", UITextRole.Small, theme != null ? theme.textLight : Color.white, TextAlignmentOptions.Center, true, theme);
        UIKit.Stretch(badgeTmp.rectTransform, 2f);
        badgeRt.gameObject.SetActive(false);

        // Optional claimed checkmark overlay (for Daily Supplies)
        var claimRt = UIKit.NewRect("ClaimedOverlay", rt);
        UIKit.Stretch(claimRt);
        var claimBg = UIKit.AddPanel(claimRt, new Color(0.05f, 0.09f, 0.07f, 0.58f));
        claimBg.raycastTarget = false;
        var checkTmp = UIKit.AddText("Check", claimRt, "✓", UITextRole.Heading, theme != null ? theme.successGreen : Color.green, TextAlignmentOptions.Center, true, theme);
        UIKit.Stretch(checkTmp.rectTransform);
        claimRt.gameObject.SetActive(false);

        var view = rt.gameObject.AddComponent<ItemIconView>();
        view.backgroundImage = bg;
        view.borderOutline = border;
        view.iconImage = iconImg;
        view.countBadgeRoot = badgeRt.gameObject;
        view.countBadgeTmp = badgeTmp;
        view.claimedOverlay = claimRt.gameObject;
        view.enableTooltip = withTooltip;
        return view;
    }

    public void Bind(ItemData item, int count, bool dimmed = false, bool claimed = false)
    {
        boundItem = item;
        boundCount = count;
        UITheme t = UITheme.Current;

        if (item == null)
        {
            if (iconImage != null) iconImage.enabled = false;
            if (countBadgeRoot != null) countBadgeRoot.SetActive(false);
            if (claimedOverlay != null) claimedOverlay.SetActive(false);
            if (borderOutline != null) borderOutline.effectColor = t != null ? t.borderColor : Color.gray;
            return;
        }

        Sprite sp = item.icon != null ? item.icon : (t != null ? t.fallbackItemIcon : null);
        if (iconImage != null)
        {
            iconImage.enabled = sp != null;
            iconImage.sprite = sp;
            iconImage.preserveAspect = true;
            iconImage.color = dimmed ? new Color(0.55f, 0.55f, 0.55f, 0.65f) : Color.white;
        }

        if (borderOutline != null)
        {
            Color bc = t != null ? t.GetCategoryBorderColor(item) : Color.gray;
            if (dimmed) bc *= 0.6f;
            bc.a = 1f;
            borderOutline.effectColor = bc;
        }

        if (countBadgeRoot != null && countBadgeTmp != null)
        {
            bool showCount = count > 1;
            countBadgeRoot.SetActive(showCount);
            if (showCount) countBadgeTmp.text = "x" + count;
        }

        if (claimedOverlay != null)
            claimedOverlay.SetActive(claimed);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!enableTooltip || boundItem == null) return;
        UIKit.PlayHover();
        ItemTooltipUI.RequestShow(boundItem, boundCount);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!enableTooltip) return;
        ItemTooltipUI.Hide();
    }

    void OnDisable()
    {
        if (boundItem != null) ItemTooltipUI.HideIfShowing(boundItem);
    }
}
