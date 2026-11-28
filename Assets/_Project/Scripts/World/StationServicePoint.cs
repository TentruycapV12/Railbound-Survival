using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Player;
using TrainSimulator.Train;

namespace TrainSimulator.World
{
    public enum StationServiceKind
    {
        RepairTrain = 0,
        CoupleBoxcar = 1
    }

    /// <summary>
    /// Interactive service kiosk mounted on the Japanese Station platform.
    /// Activated upon 06:00 AM arrival to repair the train hull or couple a new Boxcar wagon.
    /// </summary>
    public class StationServicePoint : MonoBehaviour, IInteractable
    {
        [SerializeField] private StationServiceKind serviceKind = StationServiceKind.RepairTrain;
        [SerializeField] private bool isUnlocked = false;
        [SerializeField] private int repairWoodCost = 2;
        [SerializeField] private float repairDurabilityAmount = 150f;

        public StationServiceKind ServiceKind => serviceKind;
        public bool IsUnlocked => isUnlocked;

        public void Configure(StationServiceKind kind, bool unlocked = false)
        {
            serviceKind = kind;
            isUnlocked = unlocked;
        }

        public void SetUnlocked(bool unlocked)
        {
            isUnlocked = unlocked;
        }

        public string GetInteractPrompt()
        {
            if (!isUnlocked)
            {
                return "Station Terminal (Unlocks when train docks at 06:00 AM)";
            }

            if (serviceKind == StationServiceKind.RepairTrain)
            {
                return $"[E] Station Repair Crew (+{repairDurabilityAmount:0} Durability, {repairWoodCost} Wood)";
            }

            TrainCarBuilder builder = FindAnyObjectByType<TrainCarBuilder>();
            if (NetSession.IsOnline && NetSession.Ready)
            {
                SharedTrainNetworkManager shared = NetSession.Shared;
                return $"[E] Station Crane: Couple Boxcar Wagon (Crew stockpile {shared.SharedWood.Value}/{shared.BoxcarWoodCost} Wood, " +
                       $"{shared.SharedOre.Value}/{shared.BoxcarOreCost} Ore)";
            }
            int woodCost = builder != null ? builder.WoodCost : 15;
            int oreCost = builder != null ? builder.OreCost : 5;
            return $"[E] Station Crane: Couple Boxcar Wagon ({woodCost} Wood + {oreCost} Ore)";
        }

        public void Interact(GameObject interactor)
        {
            if (!isUnlocked)
            {
                EventBus.RaiseNotification("Wait for the train to dock at the station first.");
                return;
            }

            Inventory inv = interactor != null ? interactor.GetComponent<Inventory>() : null;
            if (inv == null) inv = NetSession.LocalInventory;
            if (inv == null) inv = FindAnyObjectByType<Inventory>();
            if (inv == null) return;

            if (serviceKind == StationServiceKind.RepairTrain)
            {
                HandleRepairInteraction(inv);
            }
            else
            {
                HandleBoxcarInteraction(inv, interactor);
            }
        }

        private void HandleRepairInteraction(Inventory inv)
        {
            TrainController tc = FindAnyObjectByType<TrainController>();
            TrainStats stats = tc != null ? tc.Stats : FindAnyObjectByType<TrainStats>();
            if (stats == null) return;

            if (stats.Durability >= stats.MaxDurability - 0.01f)
            {
                EventBus.RaiseNotification("Train hull is already at full durability.");
                return;
            }

            if (!inv.TryConsumeResource(ResourceType.Wood, repairWoodCost))
            {
                EventBus.RaiseNotification($"Need {repairWoodCost} Wood for station hull repairs!");
                return;
            }

            stats.Repair(repairDurabilityAmount);
            if (SoundManager.Instance != null) SoundManager.Instance.PlayRepairHammer();
        }

        private void HandleBoxcarInteraction(Inventory inv, GameObject interactor)
        {
            TrainCarBuilder builder = FindAnyObjectByType<TrainCarBuilder>();
            if (builder == null)
            {
                EventBus.RaiseNotification("No Boxcar coupler station available on train!");
                return;
            }

            builder.TryBuildBoxcar(inv, interactor);
        }
    }
}
