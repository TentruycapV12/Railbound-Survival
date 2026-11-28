using UnityEngine;
using Unity.Netcode;
using TrainSimulator.Player;
using TrainSimulator.Train;

namespace TrainSimulator.Network
{
    /// <summary>
    /// Isolates local Camera/AudioListener/Input to the owning client, spawns the player safely
    /// on the train floor, and supports riding Gevo Locomotive and Unio 1937 Boxcar floor colliders.
    /// </summary>
    public class NetworkPlayerController : NetworkBehaviour
    {
        [Header("Local Player Components")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private AudioListener audioListener;
        [SerializeField] private FirstPersonController firstPersonController;
        [SerializeField] private InteractionSystem interactionSystem;
        [SerializeField] private PlayerToolController toolController;
        [SerializeField] private CharacterController characterController;

        [Header("Train Floor Parenting")]
        [SerializeField] private TrainController trainController;
        [SerializeField] private float floorCheckRadius = 0.28f;
        [SerializeField] private float floorCheckDistance = 0.65f;

        private bool isStandingOnTrain = false;
        private Collider currentTrainFloorCollider;
        private Vector3 lastTrackedTrainPos;
        private bool hasTrackedTrainPos = false;

        public bool IsStandingOnTrain => isStandingOnTrain;
        public Collider CurrentTrainFloorCollider => currentTrainFloorCollider;

        private void Awake()
        {
            CacheReferences();
        }

        private void CacheReferences()
        {
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>(true);
            if (audioListener == null) audioListener = GetComponentInChildren<AudioListener>(true);
            if (firstPersonController == null) firstPersonController = GetComponent<FirstPersonController>();
            if (interactionSystem == null) interactionSystem = GetComponent<InteractionSystem>();
            if (toolController == null) toolController = GetComponent<PlayerToolController>();
            if (characterController == null) characterController = GetComponent<CharacterController>();
            if (trainController == null) trainController = FindAnyObjectByType<TrainController>();
        }

        public override void OnNetworkSpawn()
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            base.OnNetworkSpawn();
            CacheReferences();

            if (!IsOwner)
            {
                SetLocalComponentsEnabled(false);
                return;
            }

            SetLocalComponentsEnabled(true);
            PlaceOnSafeTrainSpawn();

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            if (trainController != null)
            {
                lastTrackedTrainPos = trainController.transform.position;
                hasTrackedTrainPos = true;
            }
        }

        private void SetLocalComponentsEnabled(bool isLocalOwner)
        {
            Camera[] cams = GetComponentsInChildren<Camera>(true);
            for (int i = 0; i < cams.Length; i++)
            {
                if (isLocalOwner)
                {
                    if (!cams[i].gameObject.activeSelf)
                        cams[i].gameObject.SetActive(true);
                    cams[i].enabled = true;
                    cams[i].gameObject.tag = "MainCamera";
                }
                else
                {
                    cams[i].enabled = false;
                    if (cams[i].gameObject.CompareTag("MainCamera"))
                        cams[i].gameObject.tag = "Untagged";
                }
            }

            AudioListener[] listeners = GetComponentsInChildren<AudioListener>(true);
            for (int i = 0; i < listeners.Length; i++)
            {
                listeners[i].enabled = isLocalOwner;
            }

            if (firstPersonController != null) firstPersonController.enabled = isLocalOwner;
            if (interactionSystem != null) interactionSystem.enabled = isLocalOwner;
            if (toolController != null) toolController.enabled = isLocalOwner;
            if (characterController != null) characterController.enabled = isLocalOwner;
        }

        private void PlaceOnSafeTrainSpawn()
        {
            if (trainController == null)
            {
                trainController = FindAnyObjectByType<TrainController>();
            }

            Vector3 spawnPos = new Vector3(0f, 1.35f, -12.0f);
            if (trainController != null)
            {
                Transform cargoCar = trainController.transform.Find("CargoCar");
                Vector3 basePos = cargoCar != null ? cargoCar.position : trainController.transform.position;

                // Spread up to 5 players cleanly along the boxcar/locomotive floor
                int slot = (int)(OwnerClientId % 5);
                float offsetX = (slot % 2 == 0 ? -0.55f : 0.55f) * (slot == 0 ? 0f : 1f);
                float offsetZ = -1.8f + (slot * 0.9f);
                spawnPos = new Vector3(basePos.x + offsetX, trainController.transform.position.y + 1.35f, basePos.z + offsetZ);
            }

            if (characterController != null) characterController.enabled = false;
            transform.position = spawnPos;
            if (characterController != null) characterController.enabled = true;
            Physics.SyncTransforms();
        }

        private void Update()
        {
            if (!IsSpawned) return;

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            SetLocalComponentsEnabled(IsOwner);
        }

        private void LateUpdate()
        {
            if (!IsSpawned || !IsOwner) return;

            if (trainController == null)
            {
                trainController = FindAnyObjectByType<TrainController>();
            }

            UpdateTrainFloorTracking();
        }

        private void UpdateTrainFloorTracking()
        {
            isStandingOnTrain = DetectTrainFloorCollider(out currentTrainFloorCollider);
            if (trainController == null) return;

            Vector3 currentTrainPos = trainController.transform.position;
            if (!hasTrackedTrainPos)
            {
                lastTrackedTrainPos = currentTrainPos;
                hasTrackedTrainPos = true;
                return;
            }

            Vector3 frameDelta = currentTrainPos - lastTrackedTrainPos;
            lastTrackedTrainPos = currentTrainPos;

            // FirstPersonController already applies trainController.LastFrameDelta during its Update;
            // only apply fallback motion here when FirstPersonController is absent/disabled.
            if (isStandingOnTrain && frameDelta != Vector3.zero && (firstPersonController == null || !firstPersonController.enabled))
            {
                if (characterController != null && characterController.enabled)
                {
                    characterController.Move(frameDelta);
                }
                else
                {
                    transform.position += frameDelta;
                }
            }
        }

        private bool DetectTrainFloorCollider(out Collider floorCollider)
        {
            floorCollider = null;
            Vector3 origin = transform.position + Vector3.up * 0.25f;
            int trainFloorLayer = LayerMask.NameToLayer("TrainFloor");

            if (Physics.SphereCast(origin, floorCheckRadius, Vector3.down, out RaycastHit hit, floorCheckDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                Collider col = hit.collider;
                if (col == null) return false;

                if (trainFloorLayer >= 0 && col.gameObject.layer == trainFloorLayer)
                {
                    floorCollider = col;
                    return true;
                }

                if (trainController != null && col.transform.IsChildOf(trainController.transform))
                {
                    floorCollider = col;
                    return true;
                }

                string colName = col.name;
                if (colName.Contains("Gevo") || colName.Contains("Boxcar") || colName.Contains("Floor"))
                {
                    floorCollider = col;
                    return true;
                }
            }

            return false;
        }
    }
}
