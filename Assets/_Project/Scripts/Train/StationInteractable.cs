using UnityEngine;
using TrainSimulator.Core;

namespace TrainSimulator.Train
{
    public class StationInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private StationType stationType = StationType.Workbench;
        [SerializeField] private string promptLabel = "Use Station";

        public StationType StationType => stationType;

        public void Initialize(StationType type, string label)
        {
            stationType = type;
            promptLabel = label;
        }

        public string GetInteractPrompt()
        {
            return $"[E] {promptLabel}";
        }

        public void Interact(GameObject interactor)
        {
            EventBus.RaiseStationOpened(stationType);
        }
    }
}
