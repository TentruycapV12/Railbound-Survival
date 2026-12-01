using System;
using System.Collections.Generic;
using UnityEngine;
using TrainSimulator.Core;

namespace TrainSimulator.Player
{
    public class Inventory : MonoBehaviour
    {
        [Header("Starting Hotbar Tools (4 Slots)")]
        [SerializeField] private ToolItemData[] hotbar = new ToolItemData[4];
        [SerializeField] private int activeSlotIndex = 0;

        private readonly Dictionary<ResourceType, int> resources = new Dictionary<ResourceType, int>();

        public int ActiveSlotIndex => activeSlotIndex;
        public ToolItemData ActiveTool => (activeSlotIndex >= 0 && activeSlotIndex < hotbar.Length) ? hotbar[activeSlotIndex] : null;
        public ToolItemData[] Hotbar => hotbar;

        public void InitializeDefaults(ToolItemData axe, ToolItemData pickaxe, ToolItemData hammer)
        {
            if (hotbar == null || hotbar.Length != 4) hotbar = new ToolItemData[4];
            hotbar[0] = axe;
            hotbar[1] = pickaxe;
            hotbar[2] = hammer;
            hotbar[3] = null;
        }

        private void Awake()
        {
            foreach (ResourceType rt in Enum.GetValues(typeof(ResourceType)))
            {
                if (!resources.ContainsKey(rt)) resources[rt] = 0;
            }
        }

        private void Start()
        {
            if (hotbar != null && hotbar.Length > 3 && hotbar[3] != null && hotbar[3].isRanged && GetCount(ResourceType.ShotgunAmmo) < 21)
            {
                resources[ResourceType.ShotgunAmmo] = 21;
            }
            EventBus.RaiseInventoryChanged();
            EventBus.RaiseHotbarChanged(activeSlotIndex);
        }

        public int GetCount(ResourceType type)
        {
            return resources.TryGetValue(type, out int count) ? count : 0;
        }

        public void AddResource(ResourceType type, int amount)
        {
            if (amount <= 0) return;
            resources[type] = GetCount(type) + amount;
            EventBus.RaiseInventoryChanged();
            EventBus.RaiseNotification($"+{amount} {type}");
        }

        public bool TryConsumeResource(ResourceType type, int amount)
        {
            if (amount <= 0) return true;
            int current = GetCount(type);
            if (current < amount) return false;
            resources[type] = current - amount;
            EventBus.RaiseInventoryChanged();
            return true;
        }

        public bool HasIngredients(IEnumerable<ResourceAmount> list)
        {
            foreach (var item in list)
            {
                if (GetCount(item.type) < item.amount) return false;
            }
            return true;
        }

        public bool ConsumeIngredients(IEnumerable<ResourceAmount> list)
        {
            if (!HasIngredients(list)) return false;
            foreach (var item in list)
            {
                resources[item.type] -= item.amount;
            }
            EventBus.RaiseInventoryChanged();
            return true;
        }

        public void SelectSlot(int index)
        {
            if (index < 0 || index >= hotbar.Length) return;
            activeSlotIndex = index;
            EventBus.RaiseHotbarChanged(activeSlotIndex);
        }

        public void EquipCraftedTool(ToolItemData tool)
        {
            if (tool == null) return;
            hotbar[3] = tool;
            activeSlotIndex = 3;
            if (tool.isRanged && GetCount(ResourceType.ShotgunAmmo) < 4)
            {
                resources[ResourceType.ShotgunAmmo] = GetCount(ResourceType.ShotgunAmmo) + 4;
            }
            EventBus.RaiseInventoryChanged();
            EventBus.RaiseHotbarChanged(activeSlotIndex);
            EventBus.RaiseNotification($"Equipped {tool.displayName} in Hotbar Slot 4!");
        }
    }
}
