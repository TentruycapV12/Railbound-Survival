using System.Collections;
using UnityEngine;
using Unity.Netcode;
using TrainSimulator.Core;
using TrainSimulator.Player;
using TrainSimulator.Train;
using TrainSimulator.UI;

namespace TrainSimulator.Network
{
    /// <summary>
    /// One player in a co-op session.
    /// On the machine that owns the player it enables camera/input, hooks the HUD up to this
    /// player and publishes position, facing and held tool.
    /// On every other machine it shows a simple body that follows those published values.
    /// Position is sent relative to the train while riding it, so remote players stay on the
    /// wagon floor at any train speed.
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

        [Header("Co-op")]
        [SerializeField] private float respawnDelaySeconds = 5f;

        [Tooltip("Animated character shown to the other players. A plain capsule is used when empty.")]
        [SerializeField] private GameObject remoteAvatarPrefab;

        // Published by the owner, read by everyone else.
        private NetworkVariable<Vector3> netPosition = new NetworkVariable<Vector3>(
            Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private NetworkVariable<bool> netOnTrain = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private NetworkVariable<float> netYaw = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private NetworkVariable<float> netPitch = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private NetworkVariable<int> netActiveTool = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private NetworkVariable<bool> netTorchOn = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private NetworkVariable<bool> netIsDead = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private PlayerStats playerStats;
        private Inventory inventory;

        private bool isStandingOnTrain = false;
        private Collider currentTrainFloorCollider;
        private bool controlsSuspended = false;
        private bool placedInWorld = false;

        // Remote copy state
        private GameObject remoteAvatar;
        private bool remoteInitialized = false;
        private bool remoteOnTrain = false;
        private Vector3 smoothedNetPosition;
        private float smoothedYaw;
        private int shownTool = -1;
        private bool shownTorch = false;
        private Animator remoteAnimator;
        private float remoteAnimSpeed = 0f;

        private static readonly int AnimSpeedHash = Animator.StringToHash("Speed");

        private static readonly Color[] PlayerColors =
        {
            new Color(0.90f, 0.35f, 0.25f),
            new Color(0.25f, 0.60f, 0.90f),
            new Color(0.35f, 0.80f, 0.40f),
            new Color(0.95f, 0.80f, 0.25f),
            new Color(0.75f, 0.45f, 0.90f)
        };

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
            if (playerStats == null) playerStats = GetComponent<PlayerStats>();
            if (inventory == null) inventory = GetComponent<Inventory>();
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
            SetLocalComponentsEnabled(IsOwner);

            if (IsOwner)
            {
                NetSession.LocalInventory = inventory;
                BindSceneToLocalPlayer();
                if (playerStats != null) playerStats.Died += HandleLocalDeath;

                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;

                StartCoroutine(PlaceWhenWorldReady());
            }
            else
            {
                BuildRemoteAvatar();
                netIsDead.OnValueChanged += HandleRemoteDeadChanged;
                if (playerStats != null)
                {
                    playerStats.SetDeadRemote(netIsDead.Value);
                    // Enemies run on the host: when they hit this copy, forward it to the real player.
                    if (IsServer) playerStats.RemoteDamageRouter = RouteDamageToOwner;
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            if (playerStats != null)
            {
                playerStats.Died -= HandleLocalDeath;
                playerStats.RemoteDamageRouter = null;
            }
            netIsDead.OnValueChanged -= HandleRemoteDeadChanged;

            if (IsOwner && NetSession.LocalInventory == inventory)
            {
                NetSession.LocalInventory = null;
            }
            base.OnNetworkDespawn();
        }

        // ------------------------------------------------------------------
        // Owner setup
        // ------------------------------------------------------------------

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

            bool controlsOn = isLocalOwner && !controlsSuspended;
            if (firstPersonController != null) firstPersonController.enabled = controlsOn;
            if (interactionSystem != null) interactionSystem.enabled = controlsOn;
            if (toolController != null) toolController.enabled = controlsOn;
            if (characterController != null) characterController.enabled = isLocalOwner;

            // Only the owner simulates hunger, sanity and health; otherwise every copy would
            // push its own numbers to this machine's HUD.
            if (playerStats != null) playerStats.enabled = isLocalOwner;
        }

        /// <summary>
        /// The HUD, station menus and movement script were wired to the scene's original player.
        /// Point them at this spawned player instead.
        /// </summary>
        private void BindSceneToLocalPlayer()
        {
            if (firstPersonController != null && trainController != null)
            {
                firstPersonController.BindTrain(trainController);
            }

            HUDController hud = FindAnyObjectByType<HUDController>();
            if (hud != null) hud.BindLocalPlayer(inventory, interactionSystem, toolController);

            StationUIController stationUi = FindAnyObjectByType<StationUIController>();
            if (stationUi != null) stationUi.BindLocalPlayer(inventory);

            TrainSimulator.UI.Inventory.SurvivalInventoryUI invUi = FindAnyObjectByType<TrainSimulator.UI.Inventory.SurvivalInventoryUI>();
            if (invUi != null) invUi.BindLocalPlayer(GetComponent<TrainSimulator.UI.Inventory.PlayerInventorySystem>(), playerStats);

            RailboundHUDBridge.AttachToScene();
            if (RailboundHUDBridge.Instance != null)
                RailboundHUDBridge.Instance.BindLocalPlayer(playerStats, inventory);

            EventBus.RaiseInventoryChanged();
            if (inventory != null) EventBus.RaiseHotbarChanged(inventory.ActiveSlotIndex);
        }

        /// <summary>
        /// A joining client must wait until the host's train position has been applied,
        /// otherwise it would be dropped where the train stood before it moved.
        /// </summary>
        private IEnumerator PlaceWhenWorldReady()
        {
            float waited = 0f;
            while (waited < 5f)
            {
                bool worldReady = IsServer || (NetSession.Ready && NetSession.Shared.ReplicaStateApplied);
                if (worldReady) break;
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            if (trainController == null) trainController = FindAnyObjectByType<TrainController>();
            if (firstPersonController != null && trainController != null)
            {
                firstPersonController.BindTrain(trainController);
            }

            PlaceOnSafeTrainSpawn();
            placedInWorld = true;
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

        // ------------------------------------------------------------------
        // Per-frame
        // ------------------------------------------------------------------

        private void LateUpdate()
        {
            if (!IsSpawned) return;

            if (trainController == null)
            {
                trainController = FindAnyObjectByType<TrainController>();
            }

            if (IsOwner)
            {
                PublishOwnerState();
            }
            else
            {
                ApplyRemoteState(Time.deltaTime);
            }
        }

        private void PublishOwnerState()
        {
            if (!placedInWorld) return;

            bool detected = DetectTrainFloorCollider(out currentTrainFloorCollider);
            isStandingOnTrain = firstPersonController != null ? firstPersonController.IsRidingTrain : detected;

            Vector3 trainPos = trainController != null ? trainController.transform.position : Vector3.zero;
            Vector3 encoded = PlayerNetPose.Encode(transform.position, trainPos, isStandingOnTrain);

            if (netOnTrain.Value != isStandingOnTrain)
            {
                // Position and frame of reference change together.
                netOnTrain.Value = isStandingOnTrain;
                netPosition.Value = encoded;
            }
            else if ((encoded - netPosition.Value).sqrMagnitude > 0.0004f)
            {
                netPosition.Value = encoded;
            }

            float yaw = transform.eulerAngles.y;
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, netYaw.Value)) > 0.5f) netYaw.Value = yaw;

            float pitch = firstPersonController != null ? firstPersonController.Pitch : 0f;
            if (Mathf.Abs(pitch - netPitch.Value) > 1f) netPitch.Value = pitch;

            ToolItemData tool = inventory != null ? inventory.ActiveTool : null;
            int toolType = tool != null ? (int)tool.toolType : (int)ToolType.None;
            if (netActiveTool.Value != toolType) netActiveTool.Value = toolType;

            bool torch = toolController != null && toolController.IsTorchOn;
            if (netTorchOn.Value != torch) netTorchOn.Value = torch;
        }

        private void ApplyRemoteState(float dt)
        {
            bool onTrain = netOnTrain.Value;
            Vector3 target = netPosition.Value;

            if (!remoteInitialized || onTrain != remoteOnTrain || (target - smoothedNetPosition).sqrMagnitude > 36f)
            {
                // First sample, a change of reference frame, or a teleport: do not blend across it.
                smoothedNetPosition = target;
                smoothedYaw = netYaw.Value;
                remoteOnTrain = onTrain;
                remoteInitialized = true;
            }
            else
            {
                float blend = 1f - Mathf.Exp(-14f * dt);
                Vector3 before = smoothedNetPosition;
                smoothedNetPosition = Vector3.Lerp(smoothedNetPosition, target, blend);
                smoothedYaw = Mathf.LerpAngle(smoothedYaw, netYaw.Value, blend);

                // Walking speed is measured in the same frame of reference the position travels in,
                // so a player standing still on a moving train plays the idle animation.
                if (dt > 0.0001f)
                {
                    Vector3 step = smoothedNetPosition - before;
                    step.y = 0f;
                    float speed = Mathf.Min(step.magnitude / dt, 12f);
                    remoteAnimSpeed = Mathf.Lerp(remoteAnimSpeed, speed, 1f - Mathf.Exp(-10f * dt));
                }
            }

            if (remoteAnimator != null)
            {
                remoteAnimator.SetFloat(AnimSpeedHash, remoteAnimSpeed < 0.15f ? 0f : remoteAnimSpeed);
            }

            Vector3 trainPos = trainController != null ? trainController.transform.position : Vector3.zero;
            transform.SetPositionAndRotation(
                PlayerNetPose.Decode(smoothedNetPosition, trainPos, onTrain),
                Quaternion.Euler(0f, smoothedYaw, 0f));
            isStandingOnTrain = onTrain;

            if (firstPersonController != null && firstPersonController.CameraPivot != null)
            {
                firstPersonController.CameraPivot.localRotation = Quaternion.Euler(netPitch.Value, 0f, 0f);
            }

            if (toolController != null && (shownTool != netActiveTool.Value || shownTorch != netTorchOn.Value))
            {
                shownTool = netActiveTool.Value;
                shownTorch = netTorchOn.Value;
                toolController.ShowRemoteTool((ToolType)shownTool, shownTorch);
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

        // ------------------------------------------------------------------
        // Remote body
        // ------------------------------------------------------------------

        private void BuildRemoteAvatar()
        {
            if (remoteAvatar != null) return;

            remoteAvatar = new GameObject("RemoteAvatar");
            remoteAvatar.transform.SetParent(transform, false);

            if (remoteAvatarPrefab != null)
            {
                GameObject model = Instantiate(remoteAvatarPrefab, remoteAvatar.transform);
                model.name = "CharacterModel";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                foreach (Collider col in model.GetComponentsInChildren<Collider>(true))
                {
                    Destroy(col);
                }

                remoteAnimator = model.GetComponentInChildren<Animator>();
                if (remoteAnimator != null) remoteAnimator.applyRootMotion = false;

                remoteAvatar.SetActive(!netIsDead.Value);
                return;
            }

            // No character model assigned: fall back to a coloured capsule.
            Color color = PlayerColors[(int)(OwnerClientId % (ulong)PlayerColors.Length)];
            Material material = null;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null)
            {
                material = new Material(lit);
                material.SetColor("_BaseColor", color);
                material.color = color;
            }

            // Body
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(remoteAvatar.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.55f, 0.9f, 0.55f);
            StripCollider(body);
            if (material != null) body.GetComponent<Renderer>().sharedMaterial = material;

            // Visor shows which way the player faces
            GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.name = "Visor";
            visor.transform.SetParent(remoteAvatar.transform, false);
            visor.transform.localPosition = new Vector3(0f, 1.55f, 0.24f);
            visor.transform.localScale = new Vector3(0.34f, 0.12f, 0.12f);
            StripCollider(visor);
            if (material != null) visor.GetComponent<Renderer>().sharedMaterial = material;

            remoteAvatar.SetActive(!netIsDead.Value);
        }

        private static void StripCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
        }

        private void HandleRemoteDeadChanged(bool previous, bool current)
        {
            if (remoteAvatar != null) remoteAvatar.SetActive(!current);
            if (playerStats != null) playerStats.SetDeadRemote(current);
            if (current)
            {
                EventBus.RaiseNotification($"Player {OwnerClientId + 1} is down — respawning on the train.");
            }
        }

        // ------------------------------------------------------------------
        // Damage, death and respawn
        // ------------------------------------------------------------------

        private void RouteDamageToOwner(float amount)
        {
            if (!IsSpawned || !IsServer) return;
            TakeDamageClientRpc(amount, new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { OwnerClientId } }
            });
        }

        [ClientRpc]
        private void TakeDamageClientRpc(float amount, ClientRpcParams clientRpcParams = default)
        {
            if (!IsOwner || playerStats == null) return;
            playerStats.TakeDamage(amount);
        }

        private void HandleLocalDeath()
        {
            if (!IsOwner || !IsSpawned) return;
            StartCoroutine(RespawnAfterDelay());
        }

        private IEnumerator RespawnAfterDelay()
        {
            netIsDead.Value = true;
            controlsSuspended = true;
            SetLocalComponentsEnabled(true);
            EventBus.RaiseNotification($"You died — respawning on the train in {respawnDelaySeconds:0}s.");

            yield return new WaitForSeconds(respawnDelaySeconds);

            PlaceOnSafeTrainSpawn();
            if (playerStats != null) playerStats.Revive();
            if (RailboundHUDBridge.Instance != null)
                RailboundHUDBridge.Instance.BindLocalPlayer(playerStats, inventory);

            controlsSuspended = false;
            SetLocalComponentsEnabled(true);
            netIsDead.Value = false;
            EventBus.RaiseNotification("Back on your feet.");
        }
    }
}
