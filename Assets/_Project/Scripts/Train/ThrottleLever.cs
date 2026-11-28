using UnityEngine;
using TrainSimulator.Core;

namespace TrainSimulator.Train
{
    public class ThrottleLever : MonoBehaviour, IInteractable
    {
        [SerializeField] private TrainController trainController;
        [SerializeField] private Transform leverPivot;

        public void Initialize(TrainController controller, Transform pivot)
        {
            trainController = controller;
            leverPivot = pivot;
        }

        private void Update()
        {
            if (trainController == null || leverPivot == null) return;
            float targetAngle = 0f;
            switch (trainController.CurrentThrottle)
            {
                case ThrottleLevel.Stop: targetAngle = -35f; break;
                case ThrottleLevel.Slow: targetAngle = 0f; break;
                case ThrottleLevel.Full: targetAngle = 35f; break;
            }
            Quaternion targetRot = Quaternion.Euler(targetAngle, 0f, 0f);
            leverPivot.localRotation = Quaternion.Slerp(leverPivot.localRotation, targetRot, Time.deltaTime * 10f);
        }

        public string GetInteractPrompt()
        {
            if (trainController == null) return "[E] Pull Throttle";
            string state = trainController.CurrentThrottle.ToString().ToUpper();
            return $"[E] Throttle ({state}) — Cycle Stop/Slow/Full";
        }

        public void Interact(GameObject interactor)
        {
            if (trainController != null)
                trainController.CycleThrottle();
        }
    }
}
