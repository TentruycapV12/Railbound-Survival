using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrainSimulator.UI.Inventory
{
    public class InventorySlotUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Image frameImage;
        [SerializeField] private Image iconImage;
        [SerializeField] private Text titleText;
        [SerializeField] private Text countText;

        private InventoryItemData currentItem;
        private int currentCount;
        private Action<InventorySlotUI, PointerEventData.InputButton> onClick;
        private Action<InventorySlotUI, InventoryItemData, int> onHoverEnter;
        private Action<InventorySlotUI> onHoverExit;

        private static readonly Color EmptyFrameColor = new Color(0.11f, 0.12f, 0.14f, 0.85f);
        private static readonly Color FilledFrameColor = new Color(0.16f, 0.16f, 0.18f, 0.92f);

        public void InitializeRefs(Image frame, Image icon, Text title, Text count)
        {
            frameImage = frame;
            iconImage = icon;
            titleText = title;
            countText = count;
        }

        public void SetupCallbacks(
            Action<InventorySlotUI, PointerEventData.InputButton> clickCallback,
            Action<InventorySlotUI, InventoryItemData, int> hoverEnterCallback,
            Action<InventorySlotUI> hoverExitCallback)
        {
            onClick = clickCallback;
            onHoverEnter = hoverEnterCallback;
            onHoverExit = hoverExitCallback;
        }

        public void Bind(InventoryItemData item, int count, string fallbackTitle = "")
        {
            currentItem = item;
            currentCount = count;

            bool hasItem = item != null && count > 0;
            if (frameImage != null)
                frameImage.color = hasItem ? FilledFrameColor : EmptyFrameColor;

            if (iconImage != null)
            {
                iconImage.enabled = hasItem && item.icon != null;
                iconImage.sprite = hasItem ? item.icon : null;
                iconImage.color = Color.white;
            }

            if (titleText != null)
            {
                titleText.text = hasItem ? item.itemName.ToUpperInvariant() : fallbackTitle.ToUpperInvariant();
                titleText.enabled = hasItem || !string.IsNullOrEmpty(fallbackTitle);
            }

            if (countText != null)
            {
                if (!hasItem)
                {
                    countText.text = string.Empty;
                }
                else if (!string.IsNullOrEmpty(item.conditionLabel))
                {
                    countText.text = count > 1 ? $"{item.conditionLabel} x{count}" : item.conditionLabel;
                }
                else
                {
                    countText.text = count > 1 ? $"x{count}" : string.Empty;
                }
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            onClick?.Invoke(this, eventData.button);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (currentItem != null)
            {
                onHoverEnter?.Invoke(this, currentItem, currentCount);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            onHoverExit?.Invoke(this);
        }
    }
}
