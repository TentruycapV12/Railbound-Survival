using UnityEngine;
using TrainSimulator.Core;

namespace TrainSimulator.World
{
    public class OutpostTrader : MonoBehaviour, IInteractable
    {
        public string GetInteractPrompt()
        {
            return "[E] Outpost Trader (Safe Zone — Trade Ammo & Supplies)";
        }

        public void Interact(GameObject interactor)
        {
            EventBus.RaiseStationOpened(StationType.Trader);
        }
    }
}
