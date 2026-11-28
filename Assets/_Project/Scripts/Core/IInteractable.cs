using UnityEngine;

namespace TrainSimulator.Core
{
    public interface IInteractable
    {
        string GetInteractPrompt();
        void Interact(GameObject interactor);
    }
}
