using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Railbound.UI.RailboundHUD
{
    /// <summary>
    /// Renders an individual slot of the seamless 1x9 Railbound Hotbar:
    /// shortcut key label (1–9), aspect-preserved item icon, monster blood-stain overlay,
    /// color-coded durability bar (brass-gold -> orange -> red), stack/ammo count,
    /// and selected visual highlight.
    /// </summary>
    public class HotbarSlotUI : MonoBehaviour
    {
        [Header("Slot Frame & Backdrop")]
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image selectedFrameImage;
        [SerializeField] private Color normalBackdropTint = new Color(0.95f, 0.96f, 0.94f, 0.94f);
        [SerializeField] private Color selectedBackdropTint = new Color(1.15f, 1.12f, 0.92f, 1f);

        [Header("Slot Content")]
        [SerializeField] private TMP_Text shortcutNumberText;
        [SerializeField] private Image itemIcon;
        [SerializeField] private Image bloodStainOverlay;
        [SerializeField] private TMP_Text stackCountText;

        [Header("Durability Bar")]
        [SerializeField] private GameObject durabilityBarRoot;
        [SerializeField] private Image durabilityFillImage;
        [SerializeField] private Color durabilityHighColor = new Color(0.831f, 0.686f, 0.353f, 1f); // #D4AF5A Brass Gold
        [SerializeField] private Color durabilityMidColor  = new Color(0.875f, 0.482f, 0.090f, 1f); // #DF7B17 Amber Orange
        [SerializeField] private Color durabilityLowColor  = new Color(0.784f, 0.157f, 0.110f, 1f); // #C8281C Danger Crimson

        [Header("Label Colors")]
        [SerializeField] private Color normalNumberColor   = new Color(0.745f, 0.710f, 0.588f, 0.85f);
        [SerializeField] private Color selectedNumberColor = new Color(0.957f, 0.894f, 0.706f, 1f);

        private RectTransform _rectTransform;
        private HotbarItemData _currentItem;
        private bool _isSelected;

        public RectTransform RectTransform
        {
            get
            {
                if (_rectTransform == null)
                    _rectTransform = GetComponent<RectTransform>();
                return _rectTransform;
            }
        }

        public HotbarItemData CurrentItem => _currentItem;
        public bool IsSelected => _isSelected;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            if (itemIcon != null)
                itemIcon.preserveAspect = true;
        }

        /// <summary>
        /// Sets the 1-based key shortcut label (1..9) in the upper-left corner.
        /// </summary>
        public void Initialize(int slotNumber)
        {
            if (shortcutNumberText != null)
                shortcutNumberText.text = slotNumber.ToString();

            SetItem(HotbarItemData.Empty);
            SetSelected(false);
        }

        /// <summary>
        /// Refreshes icon, monster blood stain overlay, durability bar, and stack count.
        /// </summary>
        public void SetItem(HotbarItemData item)
        {
            _currentItem = item;
            bool empty = item.IsEmpty;

            if (itemIcon != null)
            {
                bool hasSprite = !empty && item.icon != null;
                itemIcon.sprite = hasSprite ? item.icon : null;
                itemIcon.enabled = hasSprite;
                itemIcon.preserveAspect = true;
            }

            if (bloodStainOverlay != null)
            {
                bloodStainOverlay.enabled = !empty && item.isBloodStained;
            }

            if (durabilityBarRoot != null)
            {
                bool showDurability = !empty && item.hasDurability && item.maxDurability > 0f;
                durabilityBarRoot.SetActive(showDurability);

                if (showDurability && durabilityFillImage != null)
                {
                    float norm = item.DurabilityNormalized;
                    durabilityFillImage.fillAmount = norm;
                    durabilityFillImage.color = EvaluateDurabilityColor(norm);
                }
            }

            if (stackCountText != null)
            {
                bool showCount = !empty && (item.stackCount > 1 || (item.showCountWhenSingle && item.stackCount > 0));
                stackCountText.enabled = showCount;
                if (showCount)
                    stackCountText.text = item.stackCount.ToString();
            }
        }

        /// <summary>
        /// Updates selected state visuals (raised gold border & warmed glass tint).
        /// </summary>
        public void SetSelected(bool selected, bool useExternalTopOverlay = false)
        {
            _isSelected = selected;

            if (selectedFrameImage != null)
                selectedFrameImage.enabled = selected && !useExternalTopOverlay;

            if (backgroundImage != null)
                backgroundImage.color = selected ? selectedBackdropTint : normalBackdropTint;

            if (shortcutNumberText != null)
                shortcutNumberText.color = selected ? selectedNumberColor : normalNumberColor;
        }

        private Color EvaluateDurabilityColor(float normalized)
        {
            if (normalized >= 0.60f)
                return durabilityHighColor;

            if (normalized >= 0.30f)
            {
                float t = Mathf.InverseLerp(0.30f, 0.60f, normalized);
                return Color.Lerp(durabilityMidColor, durabilityHighColor, t);
            }

            float lowT = Mathf.InverseLerp(0.10f, 0.30f, normalized);
            return Color.Lerp(durabilityLowColor, durabilityMidColor, lowT);
        }
    }
}
