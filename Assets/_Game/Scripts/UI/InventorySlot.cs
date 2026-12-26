using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// One box in the inventory: an item icon with its quantity. Clicking or moving onto it selects it;
/// Enter (or the gamepad's confirm button) uses the item right away.
/// </summary>
[RequireComponent(typeof(Selectable))]
public class InventorySlot : MonoBehaviour, ISelectHandler, ISubmitHandler
{
    const float IconArea = 96f;

    [SerializeField] Image frame;
    [SerializeField] Sprite normalFrame;
    [SerializeField] Sprite selectedFrame;
    [SerializeField] Image icon;
    [SerializeField] TMP_Text quantityText;

    public event Action<InventorySlot> Selected;
    public event Action<InventorySlot> Submitted;

    public void Show(Sprite sprite, int quantity)
    {
        icon.enabled = quantityText.enabled = true;
        icon.sprite = sprite;
        // The biggest whole-number scale that fits, so the pixel art stays crisp.
        Vector2 size = sprite.rect.size;
        icon.rectTransform.sizeDelta = size * Mathf.Max(1f, Mathf.Floor(IconArea / Mathf.Max(size.x, size.y)));
        quantityText.text = $"x{quantity}";
        GetComponent<Selectable>().interactable = true;
    }

    public void ShowEmpty()
    {
        icon.enabled = quantityText.enabled = false;
        GetComponent<Selectable>().interactable = false; // keyboard navigation skips it
    }

    /// <summary>Golden frame around the item whose description is shown.</summary>
    public void SetSelected(bool selected) => frame.sprite = selected ? selectedFrame : normalFrame;

    public void OnSelect(BaseEventData eventData) => Selected?.Invoke(this);
    public void OnSubmit(BaseEventData eventData) => Submitted?.Invoke(this);
}
