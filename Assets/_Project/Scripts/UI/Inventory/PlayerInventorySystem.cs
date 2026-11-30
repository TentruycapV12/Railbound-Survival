using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Network;
using CoreInventory = TrainSimulator.Player.Inventory;

namespace TrainSimulator.UI.Inventory
{
    [Serializable]
    public class InventorySlotData
    {
        public InventoryItemData item;
        public int count;

        public bool IsEmpty => item == null || count <= 0;

        public void Clear()
        {
            item = null;
            count = 0;
        }
    }

    public class PlayerInventorySystem : NetworkBehaviour
    {
        public const int CraftedGridSize = 8;
        public const int MaterialGridSize = 8;
        public const int BaseExtraSlots = 4;
        public const int ExpandedExtraSlots = 8;

        [Header("Equipment Slots (3)")]
        [SerializeField] private InventoryItemData equippedChestArmor;
        [SerializeField] private InventoryItemData equippedBackpack;
        [SerializeField] private InventoryItemData equippedGloves;

        [Header("Inventory Grids")]
        [SerializeField] private List<InventorySlotData> craftedSlots = new List<InventorySlotData>(CraftedGridSize);
        [SerializeField] private List<InventorySlotData> materialSlots = new List<InventorySlotData>(MaterialGridSize);
        [SerializeField] private List<InventorySlotData> extraBackpackSlots = new List<InventorySlotData>(ExpandedExtraSlots);

        [Header("Survival Notebook")]
        [Range(0f, 100f)]
        [SerializeField] private float longTermMemory = 65f;

        [Header("Catalog & Starter Items")]
        [SerializeField] private List<InventoryItemData> itemDatabase = new List<InventoryItemData>();
        [SerializeField] private bool populateStarterLoadout = true;

        private CoreInventory coreInventory;
        private bool starterPopulated = false;

        public event Action OnInventoryUpdated;

        public InventoryItemData EquippedChestArmor => equippedChestArmor;
        public InventoryItemData EquippedBackpack => equippedBackpack;
        public InventoryItemData EquippedGloves => equippedGloves;

        public IReadOnlyList<InventorySlotData> CraftedSlots => craftedSlots;
        public IReadOnlyList<InventorySlotData> MaterialSlots => materialSlots;
        public IReadOnlyList<InventorySlotData> ExtraBackpackSlots => extraBackpackSlots;
        public IReadOnlyList<InventoryItemData> ItemDatabase => itemDatabase;

        public float LongTermMemory => longTermMemory;
        public int ActiveExtraSlotCount => equippedBackpack != null ? ExpandedExtraSlots : BaseExtraSlots;
        public float GatherSpeedMultiplier => equippedGloves != null ? 1.35f : 1.0f;
        public float ArmorDamageReduction => equippedChestArmor != null ? 0.25f : 0.0f;

        private void Awake()
        {
            coreInventory = GetComponent<CoreInventory>();
            EnsureSlotLists();
        }

        private void Start()
        {
            EnsureSlotLists();
            if (populateStarterLoadout && !starterPopulated)
            {
                PopulateDefaultLoadout();
            }
            SyncFromCoreInventory();
            OnInventoryUpdated?.Invoke();
        }

        private void OnEnable()
        {
            EventBus.OnInventoryChanged += HandleCoreInventoryChanged;
        }

        private void OnDisable()
        {
            EventBus.OnInventoryChanged -= HandleCoreInventoryChanged;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsOwner)
            {
                SurvivalInventoryUI ui = FindAnyObjectByType<SurvivalInventoryUI>();
                if (ui != null)
                {
                    ui.BindLocalPlayer(this, GetComponent<TrainSimulator.Player.PlayerStats>());
                }
            }
        }

        public void SetItemDatabase(List<InventoryItemData> items)
        {
            itemDatabase = items ?? new List<InventoryItemData>();
        }

        private void EnsureSlotLists()
        {
            while (craftedSlots.Count < CraftedGridSize) craftedSlots.Add(new InventorySlotData());
            while (materialSlots.Count < MaterialGridSize) materialSlots.Add(new InventorySlotData());
            while (extraBackpackSlots.Count < ExpandedExtraSlots) extraBackpackSlots.Add(new InventorySlotData());
        }

        public void PopulateDefaultLoadout()
        {
            if (starterPopulated) return;
            starterPopulated = true;
            EnsureSlotLists();

            InventoryItemData chest = FindItemById("chest_armor_leather_iron");
            InventoryItemData pack = FindItemById("backpack_survival");
            InventoryItemData gloves = FindItemById("gloves_leather");

            if (equippedChestArmor == null && chest != null) equippedChestArmor = chest;
            if (equippedBackpack == null && pack != null) equippedBackpack = pack;
            if (equippedGloves == null && gloves != null) equippedGloves = gloves;

            TryAddIfEmpty(craftedSlots, 0, FindItemById("weapon_scrap_axe"), 1);
            TryAddIfEmpty(craftedSlots, 1, FindItemById("weapon_handcrafted_musket"), 1);
            TryAddIfEmpty(craftedSlots, 2, FindItemById("ammo_brass_silver"), 12);

            TryAddIfEmpty(materialSlots, 0, FindItemById("mat_iron_ore"), 8);
            TryAddIfEmpty(materialSlots, 1, FindItemById("mat_coal"), 6);
            TryAddIfEmpty(materialSlots, 2, FindItemById("mat_scrap_metal"), 10);
            TryAddIfEmpty(materialSlots, 3, FindItemById("mat_blood_crystal"), 3);
        }

        private static void TryAddIfEmpty(List<InventorySlotData> list, int index, InventoryItemData item, int count)
        {
            if (item == null || index < 0 || index >= list.Count) return;
            if (list[index].IsEmpty)
            {
                list[index].item = item;
                list[index].count = count;
            }
        }

        public InventoryItemData FindItemById(string id)
        {
            if (string.IsNullOrEmpty(id) || itemDatabase == null) return null;
            for (int i = 0; i < itemDatabase.Count; i++)
            {
                if (itemDatabase[i] != null && itemDatabase[i].itemId == id)
                    return itemDatabase[i];
            }
            return null;
        }

        public InventoryItemData GetEquippedItem(EquipSlotType slot)
        {
            switch (slot)
            {
                case EquipSlotType.ChestArmor: return equippedChestArmor;
                case EquipSlotType.Backpack: return equippedBackpack;
                case EquipSlotType.Gloves: return equippedGloves;
                default: return null;
            }
        }

        public bool TryEquipFromGrid(bool isCraftedGrid, int slotIndex, bool isExtraGrid = false)
        {
            List<InventorySlotData> list = isExtraGrid ? extraBackpackSlots : (isCraftedGrid ? craftedSlots : materialSlots);
            if (slotIndex < 0 || slotIndex >= list.Count) return false;

            InventorySlotData slot = list[slotIndex];
            if (slot.IsEmpty || slot.item.equipSlot == EquipSlotType.None) return false;

            InventoryItemData incoming = slot.item;
            InventoryItemData previous = GetEquippedItem(incoming.equipSlot);

            SetEquippedItem(incoming.equipSlot, incoming);

            if (slot.count > 1)
            {
                slot.count -= 1;
                if (previous != null) AddItem(previous, 1);
            }
            else
            {
                slot.item = previous;
                slot.count = previous != null ? 1 : 0;
            }

            OnInventoryUpdated?.Invoke();
            EventBus.RaiseNotification($"Đã trang bị: {incoming.itemName}");
            return true;
        }

        public bool TryUnequipToInventory(EquipSlotType slotType)
        {
            InventoryItemData equipped = GetEquippedItem(slotType);
            if (equipped == null) return false;

            // Place into extraBackpackSlots or craftedSlots
            if (TryPlaceInList(extraBackpackSlots, ActiveExtraSlotCount, equipped, 1) ||
                TryPlaceInList(craftedSlots, CraftedGridSize, equipped, 1))
            {
                SetEquippedItem(slotType, null);
                OnInventoryUpdated?.Invoke();
                EventBus.RaiseNotification($"Đã tháo: {equipped.itemName}");
                return true;
            }

            EventBus.RaiseNotification("Túi đồ đã đầy, không thể tháo trang bị!");
            return false;
        }

        private void SetEquippedItem(EquipSlotType slotType, InventoryItemData item)
        {
            switch (slotType)
            {
                case EquipSlotType.ChestArmor: equippedChestArmor = item; break;
                case EquipSlotType.Backpack: equippedBackpack = item; break;
                case EquipSlotType.Gloves: equippedGloves = item; break;
            }
        }

        public bool AddItem(InventoryItemData item, int amount)
        {
            if (item == null || amount <= 0) return false;
            EnsureSlotLists();

            List<InventorySlotData> targetList = item.category == ItemCategory.Material
                ? materialSlots
                : (item.category == ItemCategory.CraftedWeapon ? craftedSlots : extraBackpackSlots);

            int maxCount = item.category == ItemCategory.Equipment ? ActiveExtraSlotCount : targetList.Count;
            bool added = TryPlaceInList(targetList, maxCount, item, amount);
            if (added && item.syncWithCoreResource && coreInventory != null)
            {
                coreInventory.AddResource(item.mappedResource, amount);
            }

            if (added)
            {
                OnInventoryUpdated?.Invoke();
            }
            return added;
        }

        private bool TryPlaceInList(List<InventorySlotData> list, int usableCount, InventoryItemData item, int amount)
        {
            int limit = Mathf.Min(usableCount, list.Count);
            int remaining = amount;

            for (int i = 0; i < limit && remaining > 0; i++)
            {
                if (!list[i].IsEmpty && list[i].item == item && list[i].count < item.maxStack)
                {
                    int space = item.maxStack - list[i].count;
                    int toAdd = Mathf.Min(space, remaining);
                    list[i].count += toAdd;
                    remaining -= toAdd;
                }
            }

            for (int i = 0; i < limit && remaining > 0; i++)
            {
                if (list[i].IsEmpty)
                {
                    int toAdd = Mathf.Min(item.maxStack, remaining);
                    list[i].item = item;
                    list[i].count = toAdd;
                    remaining -= toAdd;
                }
            }

            return remaining < amount;
        }

        public int GetItemCount(InventoryItemData item)
        {
            if (item == null) return 0;
            return SumCount(craftedSlots, item) + SumCount(materialSlots, item) + SumCount(extraBackpackSlots, item);
        }

        private static int SumCount(List<InventorySlotData> list, InventoryItemData item)
        {
            int total = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (!list[i].IsEmpty && list[i].item == item)
                    total += list[i].count;
            }
            return total;
        }

        public bool RemoveItem(InventoryItemData item, int amount)
        {
            if (item == null || amount <= 0) return true;
            if (GetItemCount(item) < amount) return false;

            int remaining = amount;
            remaining = ConsumeFromList(materialSlots, item, remaining);
            remaining = ConsumeFromList(craftedSlots, item, remaining);
            remaining = ConsumeFromList(extraBackpackSlots, item, remaining);

            if (item.syncWithCoreResource && coreInventory != null)
            {
                coreInventory.TryConsumeResource(item.mappedResource, amount);
            }

            OnInventoryUpdated?.Invoke();
            return true;
        }

        private static int ConsumeFromList(List<InventorySlotData> list, InventoryItemData item, int remaining)
        {
            for (int i = 0; i < list.Count && remaining > 0; i++)
            {
                if (!list[i].IsEmpty && list[i].item == item)
                {
                    int take = Mathf.Min(list[i].count, remaining);
                    list[i].count -= take;
                    remaining -= take;
                    if (list[i].count <= 0) list[i].Clear();
                }
            }
            return remaining;
        }

        public bool CanQuickCraft(InventoryItemData targetItem)
        {
            if (targetItem == null || targetItem.craftIngredients == null || targetItem.craftIngredients.Count == 0)
                return false;

            for (int i = 0; i < targetItem.craftIngredients.Count; i++)
            {
                CraftIngredient ing = targetItem.craftIngredients[i];
                if (ing.item == null || GetItemCount(ing.item) < ing.amount)
                    return false;
            }
            return true;
        }

        public bool TryQuickCraft(InventoryItemData targetItem)
        {
            if (!CanQuickCraft(targetItem))
            {
                EventBus.RaiseNotification("Không đủ nguyên liệu để chế tạo!");
                return false;
            }

            for (int i = 0; i < targetItem.craftIngredients.Count; i++)
            {
                CraftIngredient ing = targetItem.craftIngredients[i];
                RemoveItem(ing.item, ing.amount);
            }

            AddItem(targetItem, Mathf.Max(1, targetItem.craftOutputCount));
            AddLongTermMemory(2.5f);
            EventBus.RaiseNotification($"Chế tạo thành công: {targetItem.itemName} (+2.5% Độ nhớ)");
            return true;
        }

        public void AddLongTermMemory(float delta)
        {
            longTermMemory = Mathf.Clamp(longTermMemory + delta, 0f, 100f);
            OnInventoryUpdated?.Invoke();
        }

        private void HandleCoreInventoryChanged()
        {
            SyncFromCoreInventory();
            OnInventoryUpdated?.Invoke();
        }

        private void SyncFromCoreInventory()
        {
            if (coreInventory == null || itemDatabase == null) return;

            for (int i = 0; i < itemDatabase.Count; i++)
            {
                InventoryItemData item = itemDatabase[i];
                if (item == null || !item.syncWithCoreResource) continue;

                int coreCount = coreInventory.GetCount(item.mappedResource);
                if (coreCount > 0)
                {
                    int current = GetItemCount(item);
                    if (coreCount > current)
                    {
                        List<InventorySlotData> targetList = item.category == ItemCategory.Material ? materialSlots : craftedSlots;
                        TryPlaceInList(targetList, targetList.Count, item, coreCount - current);
                    }
                }
            }
        }
    }
}
