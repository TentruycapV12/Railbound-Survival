using System;
using TMPro;
using UnityEngine;

namespace Railbound.UI.RailboundHUD
{
    /// <summary>
    /// Manages the seamless 1x9 Railbound Survival Hotbar:
    /// - Keyboard keys 1–9 (Alpha1..Alpha9) and Mouse Scroll Wheel switching
    /// - Tactile brass mechanical click audio on slot switch (supports custom clip or procedural fallback)
    /// - Floating top-layer golden selection frame that overlays adjacent cell seams cleanly
    /// - Item display name banner above the hotbar (visible 2s then smoothly fades out)
    /// - Fires OnSlotSelected(int index, HotbarItemData item) for weapon/tool controllers.
    /// </summary>
    public class HotbarController : MonoBehaviour
    {
        public const int SlotCount = 9;

        [Header("Slots & Selection Overlay")]
        [SerializeField] private HotbarSlotUI[] slots = new HotbarSlotUI[SlotCount];
        [Tooltip("Optional raised golden frame rendered above the HorizontalLayoutGroup so all 4 edges stay unobstructed.")]
        [SerializeField] private RectTransform selectionOverlay;
        [SerializeField] private float selectionGlideSpeed = 28f;

        [Header("Selected Item Name Banner")]
        [SerializeField] private TMP_Text itemNameText;
        [SerializeField] private CanvasGroup itemNameGroup;
        [SerializeField] private float nameHoldDuration = 2.0f;
        [SerializeField] private float nameFadeDuration = 0.55f;

        [Header("Input & Mechanical Click Audio")]
        [SerializeField] private bool inputEnabled = true;
        [SerializeField] private bool invertScrollDirection = false;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip slotSwitchClip;
        [Range(0f, 1f)]
        [SerializeField] private float switchSoundVolume = 0.35f;

        /// <summary>Raised whenever the active slot changes or the active slot's item updates.</summary>
        public event Action<int, HotbarItemData> OnSlotSelected;

        private readonly HotbarItemData[] _items = new HotbarItemData[SlotCount];
        private int _selectedIndex;
        private float _nameTimer;
        private bool _hasOverlayTarget;
        private Vector2 _overlayTargetPos;
        private AudioClip _proceduralClickClip;

        public int SelectedIndex => _selectedIndex;
        public HotbarItemData SelectedItem => _items[_selectedIndex];
        public bool InputEnabled
        {
            get => inputEnabled;
            set => inputEnabled = value;
        }

        private void Awake()
        {
            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();

            if (slotSwitchClip == null)
                _proceduralClickClip = BuildProceduralMechanicalClick();

            for (int i = 0; i < SlotCount; i++)
            {
                _items[i] = HotbarItemData.Empty;
                if (slots != null && i < slots.Length && slots[i] != null)
                    slots[i].Initialize(i + 1);
            }

            if (itemNameGroup != null)
                itemNameGroup.alpha = 0f;
        }

        private void OnEnable()
        {
            _hasOverlayTarget = false;
        }

        private void Start()
        {
            Canvas.ForceUpdateCanvases();
            SelectSlot(0, playSound: false, showName: true, snapOverlay: true);
        }

        private void Update()
        {
            if (inputEnabled)
                HandleHotbarInput();

            UpdateSelectionOverlayPosition(Time.deltaTime);
            UpdateItemNameFade(Time.deltaTime);
        }

        private void HandleHotbarInput()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            // 1. Direct shortcut keys 1–9
            for (int i = 0; i < SlotCount; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    SelectSlot(i);
                    return;
                }
            }

            // 2. Mouse Scroll Wheel (wraps seamlessly around 0..8)
            float scrollY = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scrollY) > 0.05f)
            {
                int step = scrollY > 0f ? -1 : 1;
                if (invertScrollDirection) step = -step;

                int next = (_selectedIndex + step + SlotCount) % SlotCount;
                SelectSlot(next);
            }
#endif
        }

        /// <summary>
        /// Selects a hotbar slot (0..8), updates visual border, plays click audio,
        /// triggers the 2-second item name fade banner, and fires OnSlotSelected.
        /// </summary>
        public void SelectSlot(int index, bool playSound = true, bool showName = true, bool snapOverlay = false)
        {
            if (index < 0 || index >= SlotCount) return;

            bool changed = index != _selectedIndex;
            _selectedIndex = index;

            bool useExternalOverlay = selectionOverlay != null;
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots != null && i < slots.Length && slots[i] != null)
                    slots[i].SetSelected(i == _selectedIndex, useExternalOverlay);
            }

            UpdateOverlayTarget(snapOverlay);

            if (playSound && changed)
                PlayMechanicalClick();

            if (showName)
                TriggerItemNameBanner(_items[_selectedIndex]);

            OnSlotSelected?.Invoke(_selectedIndex, _items[_selectedIndex]);
        }

        /// <summary>
        /// Assigns an item to slot index (0..8) and refreshes that slot's UI.
        /// </summary>
        public void SetSlotItem(int index, HotbarItemData item)
        {
            if (index < 0 || index >= SlotCount) return;

            _items[index] = item;
            if (slots != null && index < slots.Length && slots[index] != null)
                slots[index].SetItem(item);

            if (index == _selectedIndex)
            {
                TriggerItemNameBanner(item);
                OnSlotSelected?.Invoke(_selectedIndex, item);
            }
        }

        public void ClearSlot(int index)
        {
            SetSlotItem(index, HotbarItemData.Empty);
        }

        public HotbarItemData GetSlotItem(int index)
        {
            if (index < 0 || index >= SlotCount) return HotbarItemData.Empty;
            return _items[index];
        }

        /// <summary>
        /// Toggles monster blood stain state on a slot (e.g. uncleaned melee weapon).
        /// </summary>
        public void SetSlotBloodStained(int index, bool isBloodStained)
        {
            if (index < 0 || index >= SlotCount || _items[index].IsEmpty) return;

            HotbarItemData item = _items[index];
            item.isBloodStained = isBloodStained;
            SetSlotItem(index, item);
        }

        /// <summary>
        /// Adjusts durability on a slot with durability enabled (clamped 0..maxDurability).
        /// </summary>
        public void ModifySlotDurability(int index, float delta)
        {
            if (index < 0 || index >= SlotCount || _items[index].IsEmpty) return;

            HotbarItemData item = _items[index];
            if (!item.hasDurability) return;

            item.currentDurability = Mathf.Clamp(item.currentDurability + delta, 0f, item.maxDurability);
            SetSlotItem(index, item);
        }

        /// <summary>
        /// Decrements stack count by amount; clears the slot if count reaches 0.
        /// </summary>
        public bool ConsumeStack(int index, int amount = 1)
        {
            if (index < 0 || index >= SlotCount || _items[index].IsEmpty || amount <= 0)
                return false;

            HotbarItemData item = _items[index];
            item.stackCount -= amount;
            if (item.stackCount <= 0)
                ClearSlot(index);
            else
                SetSlotItem(index, item);

            return true;
        }

        /// <summary>
        /// Returns true if any hotbar slot currently holds a blood-stained weapon (Infection trigger).
        /// </summary>
        public bool HasAnyBloodStainedItem()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (!_items[i].IsEmpty && _items[i].isBloodStained)
                    return true;
            }
            return false;
        }

        private void TriggerItemNameBanner(HotbarItemData item)
        {
            if (itemNameText == null || itemNameGroup == null) return;

            if (item.IsEmpty)
            {
                itemNameText.text = string.Empty;
                _nameTimer = 0f;
                return;
            }

            itemNameText.text = item.isBloodStained
                ? $"{item.displayName} <color=#C94545>[Dính Máu]</color>"
                : item.displayName;

            _nameTimer = nameHoldDuration + nameFadeDuration;
            itemNameGroup.alpha = 1f;
        }

        private void UpdateItemNameFade(float dt)
        {
            if (itemNameGroup == null) return;

            if (_nameTimer <= 0f)
            {
                itemNameGroup.alpha = Mathf.Lerp(itemNameGroup.alpha, 0f, dt * 10f);
                return;
            }

            _nameTimer -= dt;
            if (_nameTimer > nameFadeDuration)
            {
                itemNameGroup.alpha = 1f;
            }
            else
            {
                itemNameGroup.alpha = Mathf.Clamp01(_nameTimer / Mathf.Max(0.01f, nameFadeDuration));
            }
        }

        private void UpdateOverlayTarget(bool snapImmediately)
        {
            if (selectionOverlay == null || slots == null || _selectedIndex < 0 || _selectedIndex >= slots.Length)
                return;

            HotbarSlotUI targetSlot = slots[_selectedIndex];
            if (targetSlot == null) return;

            // Convert active slot center into selectionOverlay's anchor-relative local coordinates
            RectTransform overlayParent = selectionOverlay.parent as RectTransform;
            if (overlayParent == null) return;

            Vector3 worldCenter = targetSlot.RectTransform.TransformPoint(targetSlot.RectTransform.rect.center);
            Vector2 localPoint = overlayParent.InverseTransformPoint(worldCenter);

            Vector2 anchorCenter = (selectionOverlay.anchorMin + selectionOverlay.anchorMax) * 0.5f;
            Rect parentRect = overlayParent.rect;
            Vector2 anchorOriginInParent = new Vector2(
                Mathf.Lerp(parentRect.xMin, parentRect.xMax, anchorCenter.x),
                Mathf.Lerp(parentRect.yMin, parentRect.yMax, anchorCenter.y));

            _overlayTargetPos = localPoint - anchorOriginInParent;
            _hasOverlayTarget = true;

            if (snapImmediately)
                selectionOverlay.anchoredPosition = _overlayTargetPos;
        }

        private void UpdateSelectionOverlayPosition(float dt)
        {
            if (selectionOverlay == null) return;

            // Refresh target lazily in case HorizontalLayoutGroup laid out after Start
            UpdateOverlayTarget(snapImmediately: !_hasOverlayTarget);

            if (_hasOverlayTarget)
            {
                selectionOverlay.anchoredPosition = Vector2.Lerp(
                    selectionOverlay.anchoredPosition,
                    _overlayTargetPos,
                    1f - Mathf.Exp(-selectionGlideSpeed * dt));
            }
        }

        private void PlayMechanicalClick()
        {
            if (audioSource == null) return;

            AudioClip clip = slotSwitchClip != null ? slotSwitchClip : _proceduralClickClip;
            if (clip != null)
            {
                audioSource.pitch = UnityEngine.Random.Range(0.96f, 1.05f);
                audioSource.PlayOneShot(clip, switchSoundVolume);
            }
        }

        /// <summary>
        /// Synthesizes a short 36ms metallic brass detent click clip when no external AudioClip is provided.
        /// </summary>
        private static AudioClip BuildProceduralMechanicalClick()
        {
            const int sampleRate = 44100;
            const int sampleCount = 1600; // ~36 ms
            float[] samples = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * 140f);
                float metallic = Mathf.Sin(2f * Mathf.PI * 1950f * t) * 0.45f
                               + Mathf.Sin(2f * Mathf.PI * 3420f * t) * 0.25f;
                float thud = Mathf.Sin(2f * Mathf.PI * 310f * t) * Mathf.Exp(-t * 95f) * 0.45f;
                samples[i] = (metallic * env + thud) * 0.65f;
            }

            AudioClip clip = AudioClip.Create("Hotbar_MechanicalClick", sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (_proceduralClickClip != null)
            {
                Destroy(_proceduralClickClip);
                _proceduralClickClip = null;
            }
        }
    }
}
