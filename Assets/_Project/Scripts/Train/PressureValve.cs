using UnityEngine;
using TrainSimulator.Core;

namespace TrainSimulator.Train
{
    public class PressureValve : MonoBehaviour, IInteractable
    {
        [SerializeField] private TrainStats trainStats;
        [SerializeField] private Transform wheelVisual;
        private float spinRemaining;

        public void Initialize(TrainStats stats, Transform wheel)
        {
            trainStats = stats;
            wheelVisual = wheel;
        }

        private void Update()
        {
            if (spinRemaining > 0f && wheelVisual != null)
            {
                float step = 360f * Time.deltaTime;
                wheelVisual.Rotate(Vector3.forward, step, Space.Self);
                spinRemaining -= Time.deltaTime;
            }
        }

        public string GetInteractPrompt()
        {
            float p = trainStats != null ? trainStats.Pressure : 0f;
            return $"[E] Release Steam Valve (Pressure: {p:0}%)";
        }

        public void Interact(GameObject interactor)
        {
            if (trainStats != null)
            {
                trainStats.ReleasePressure();
                spinRemaining = 0.6f;
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySteamHiss();
            }
        }
    }
}
