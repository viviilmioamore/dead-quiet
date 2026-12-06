using System;
using UnityEngine;
using UnityEngine.EventSystems;

// Tracks pointer hover state on a city map building icon for smooth scale and highlight feedback.
public class MapIconHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public bool IsHovered { get; private set; }
    public event Action<bool> HoverChanged;

    public void OnPointerEnter(PointerEventData eventData)
    {
        IsHovered = true;
        HoverChanged?.Invoke(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        IsHovered = false;
        HoverChanged?.Invoke(false);
    }

    void OnDisable()
    {
        IsHovered = false;
    }
}
