using System;
using UnityEngine;

namespace Railbound.UI.RailboundHUD
{
    /// <summary>
    /// Data payload for a single Hotbar 1–9 slot in Railbound Survival.
    /// Supports stackable consumables/ammo, weapon/tool durability bars,
    /// and uncleaned monster blood stains on melee weapons.
    /// </summary>
    [Serializable]
    public struct HotbarItemData
    {
        public string itemId;
        public string displayName;
        public Sprite icon;

        [Min(0)]
        public int stackCount;

        [Min(1)]
        public int maxStack;

        [Tooltip("If true, displays a slim bottom durability bar inside the hotbar slot.")]
        public bool hasDurability;

        [Min(0f)]
        public float currentDurability;

        [Min(0f)]
        public float maxDurability;

        [Tooltip("If true, renders a dark crimson monster blood stain overlay on the slot corner.")]
        public bool isBloodStained;

        [Tooltip("Optional: show stack count even when stackCount == 1 (useful for firearms/ammo).")]
        public bool showCountWhenSingle;

        public bool IsEmpty => string.IsNullOrEmpty(itemId) || stackCount <= 0;

        public float DurabilityNormalized =>
            hasDurability && maxDurability > 0f
                ? Mathf.Clamp01(currentDurability / maxDurability)
                : 1f;

        public static HotbarItemData Empty => new HotbarItemData
        {
            itemId = string.Empty,
            displayName = string.Empty,
            icon = null,
            stackCount = 0,
            maxStack = 1,
            hasDurability = false,
            currentDurability = 0f,
            maxDurability = 0f,
            isBloodStained = false,
            showCountWhenSingle = false
        };
    }
}
