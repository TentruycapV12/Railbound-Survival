using System;
using UnityEngine;
using TrainSimulator.Core;

namespace TrainSimulator.Player
{
    public class InteractionSystem : MonoBehaviour
    {
        [SerializeField] private Transform rayOrigin;
        [SerializeField] private float interactDistance = 4.2f;
        [SerializeField] private float castRadius = 0.25f;

        public string CurrentPrompt { get; private set; }
        private IInteractable currentTarget;

        public void Initialize(Transform cameraTransform)
        {
            rayOrigin = cameraTransform;
        }

        private void Update()
        {
            if (GameManager.Instance != null && (GameManager.Instance.IsUIOpen || GameManager.Instance.IsGameOver))
            {
                CurrentPrompt = string.Empty;
                currentTarget = null;
                return;
            }

            FindTarget();

            if (currentTarget != null && Input.GetKeyDown(KeyCode.E))
            {
                currentTarget.Interact(gameObject);
            }
        }

        private void FindTarget()
        {
            currentTarget = null;
            CurrentPrompt = string.Empty;

            if (rayOrigin == null) return;

            Ray ray = new Ray(rayOrigin.position, rayOrigin.forward);

            // 1. Direct precise raycast first (prioritize exact crosshair object)
            RaycastHit[] directHits = Physics.RaycastAll(ray, interactDistance, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(directHits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (var h in directHits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                IInteractable inter = h.collider.GetComponent<IInteractable>() ?? h.collider.GetComponentInParent<IInteractable>();
                if (inter != null)
                {
                    currentTarget = inter;
                    CurrentPrompt = inter.GetInteractPrompt();
                    return;
                }
                // Stop if we hit a solid non-interactable blocker directly in front (except train glass/interior triggers)
                if (!h.collider.isTrigger && h.collider.gameObject.layer != LayerMask.NameToLayer("Interactable"))
                {
                    break;
                }
            }

            // 2. Generous SphereCast fallback so thin levers/valves/stations never feel finicky
            RaycastHit[] sphereHits = Physics.SphereCastAll(ray, castRadius, interactDistance, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(sphereHits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (var h in sphereHits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                IInteractable inter = h.collider.GetComponent<IInteractable>() ?? h.collider.GetComponentInParent<IInteractable>();
                if (inter != null)
                {
                    currentTarget = inter;
                    CurrentPrompt = inter.GetInteractPrompt();
                    return;
                }
            }
        }
    }
}
