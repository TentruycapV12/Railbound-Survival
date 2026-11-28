using UnityEngine;

namespace TrainSimulator.Train
{
    public class SanityLightZone : MonoBehaviour
    {
        [SerializeField] private float radius = 6.5f;
        public float Radius => radius;

        public void SetRadius(float r) => radius = r;
    }
}
