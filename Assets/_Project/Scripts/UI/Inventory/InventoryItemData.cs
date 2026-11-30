using System;
using System.Collections.Generic;
using UnityEngine;
using TrainSimulator.Core;

namespace TrainSimulator.UI.Inventory
{
    public enum ItemCategory
    {
        Equipment = 0,
        CraftedWeapon = 1,
        Material = 2
    }

    public enum EquipSlotType
    {
        None = 0,
        ChestArmor = 1,
        Backpack = 2,
        Gloves = 3
    }

    [Serializable]
    public struct CraftIngredient
    {
        public InventoryItemData item;
        public int amount;
    }

    [CreateAssetMenu(fileName = "NewInventoryItem", menuName = "Train Simulator/Inventory/Item Data")]
    public class InventoryItemData : ScriptableObject
    {
        [Header("Identity")]
        public string itemId;
        public string itemName;
        public ItemCategory category = ItemCategory.Material;
        public EquipSlotType equipSlot = EquipSlotType.None;

        [Header("Visuals & Stack")]
        public Sprite icon;
        [Min(1)] public int maxStack = 99;
        public string conditionLabel = string.Empty;

        [TextArea(2, 5)]
        public string description;

        [Header("Core Resource Sync (Optional)")]
        public bool syncWithCoreResource = false;
        public ResourceType mappedResource = ResourceType.IronOre;

        [Header("Quick Craft Recipe (Optional)")]
        public List<CraftIngredient> craftIngredients = new List<CraftIngredient>();
        [Min(1)] public int craftOutputCount = 1;
    }
}
