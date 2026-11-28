using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Player;

namespace TrainSimulator.World
{
    public class SupplyChest : MonoBehaviour, IInteractable
    {
        [SerializeField] private bool isLooted = false;
        [SerializeField] private bool containsBlueprint = true;

        public bool IsLooted => isLooted;

        public void Initialize(bool hasBlueprint)
        {
            containsBlueprint = hasBlueprint;
        }

        public string GetInteractPrompt()
        {
            return isLooted ? "Supply Chest (Empty)" : "[E] Loot Abandoned Supply Chest";
        }

        public void Interact(GameObject interactor)
        {
            if (isLooted) return;
            isLooted = true;

            Inventory inv = interactor != null ? interactor.GetComponent<Inventory>() : FindObjectOfType<Inventory>();
            if (inv != null)
            {
                inv.AddResource(ResourceType.Food, 2);
                inv.AddResource(ResourceType.Medkit, 1);
                inv.AddResource(ResourceType.ShotgunAmmo, 4);
                inv.AddResource(ResourceType.IronIngot, 2);
            }

            if (containsBlueprint && GameManager.Instance != null)
            {
                GameManager.Instance.UnlockTier(2);
            }

            if (SoundManager.Instance != null) SoundManager.Instance.PlayCraftForge();
            EventBus.RaiseNotification("Looted Supply Chest: +2 Food, +1 Medkit, +4 Ammo, +2 Iron Ingot!");
        }
    }
}
