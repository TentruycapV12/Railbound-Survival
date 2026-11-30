using System.Collections.Generic;
using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Player;

namespace TrainSimulator.World
{
    public class SupplyChest : MonoBehaviour, IInteractable
    {
        [SerializeField] private bool isLooted = false;
        [SerializeField] private bool containsBlueprint = true;

        // Chests on this machine by position key, plus keys the host reported as looted.
        private static readonly Dictionary<int, SupplyChest> chestsByKey = new Dictionary<int, SupplyChest>();
        private static readonly HashSet<int> knownLootedKeys = new HashSet<int>();

        public bool IsLooted => isLooted;
        public bool ContainsBlueprint => containsBlueprint;

        /// <summary>Identifier shared by every machine for this chest (derived from its position).</summary>
        public int NetKey { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            chestsByKey.Clear();
            knownLootedKeys.Clear();
        }

        /// <summary>Forgets which chests were opened (called when a run starts or restarts).</summary>
        public static void ResetKnownState()
        {
            knownLootedKeys.Clear();
        }

        public static bool TryGetByKey(int key, out SupplyChest chest)
        {
            return chestsByKey.TryGetValue(key, out chest) && chest != null;
        }

        public static int[] GetLootedKeys()
        {
            int[] keys = new int[knownLootedKeys.Count];
            knownLootedKeys.CopyTo(keys);
            return keys;
        }

        /// <summary>Client side: remember a chest is empty, and mark it now if it already exists here.</summary>
        public static void MarkLootedByKey(int key)
        {
            knownLootedKeys.Add(key);
            if (TryGetByKey(key, out SupplyChest chest)) chest.isLooted = true;
        }

        public void Initialize(bool hasBlueprint)
        {
            containsBlueprint = hasBlueprint;
        }

        private void Start()
        {
            // Registered in Start: generated chests are positioned right after they are created.
            NetKey = NetKeys.PositionKey(transform.position);
            chestsByKey[NetKey] = this;
            if (knownLootedKeys.Contains(NetKey)) isLooted = true;
        }

        private void OnDestroy()
        {
            if (chestsByKey.TryGetValue(NetKey, out SupplyChest registered) && registered == this)
            {
                chestsByKey.Remove(NetKey);
            }
        }

        public string GetInteractPrompt()
        {
            return isLooted ? "Supply Chest (Empty)" : "[E] Loot Abandoned Supply Chest";
        }

        public void Interact(GameObject interactor)
        {
            if (isLooted) return;

            if (NetSession.IsOnline && NetSession.Ready)
            {
                // Co-op: the host decides who opened it first and hands the loot to that player.
                NetSession.Shared.RequestLootChestServerRpc(NetKey);
                return;
            }

            Inventory inv = interactor != null ? interactor.GetComponent<Inventory>() : FindObjectOfType<Inventory>();
            TryMarkLooted();
            GrantLoot(inv);
            if (containsBlueprint && GameManager.Instance != null)
            {
                GameManager.Instance.UnlockTier(2);
            }
        }

        /// <summary>Authority only: claims the chest. Returns false if it was already empty.</summary>
        public bool TryMarkLooted()
        {
            if (isLooted) return false;
            isLooted = true;
            knownLootedKeys.Add(NetKey);
            return true;
        }

        /// <summary>Puts the chest contents into one player's bag.</summary>
        public static void GrantLoot(Inventory inv)
        {
            if (inv != null)
            {
                inv.AddResource(ResourceType.Food, 2);
                inv.AddResource(ResourceType.Medkit, 1);
                inv.AddResource(ResourceType.ShotgunAmmo, 4);
                inv.AddResource(ResourceType.IronIngot, 2);
            }

            if (SoundManager.Instance != null) SoundManager.Instance.PlayCraftForge();
            EventBus.RaiseNotification("Looted Supply Chest: +2 Food, +1 Medkit, +4 Ammo, +2 Iron Ingot!");
        }
    }
}
