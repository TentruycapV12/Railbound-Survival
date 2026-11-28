using UnityEngine;
using TrainSimulator.Core;

namespace TrainSimulator.World
{
    public class MapTable : MonoBehaviour, IInteractable
    {
        public string GetInteractPrompt()
        {
            return "[E] Inspect Route Map Table (5-Day Journey)";
        }

        public void Interact(GameObject interactor)
        {
            EventBus.RaiseStationOpened(StationType.MapTable);
        }
    }
}
