using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Train;

namespace TrainSimulator.Player
{
    public struct PlayerInputState
    {
        public Vector2 moveAxis;
        public Vector2 lookDelta;
        public bool sprintHeld;
        public bool jumpPressed;
    }

    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameBalanceConfig config;
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private TrainController trainController;
        [SerializeField] private PlayerStats playerStats;

        [Header("Platform Tracking")]
        [SerializeField] private LayerMask trainFloorLayer;

        private CharacterController controller;
        private float pitch = 0f;
        private float verticalVelocity = 0f;
        private bool wasOnTrain = false;
        private Vector3 basePivotLocalPos = new Vector3(0f, 1.62f, 0f);
        private float rumbleTimer = 0f;

        public Transform CameraPivot => cameraPivot;

        /// <summary>Camera pitch in degrees (negative looks up), sent to other players.</summary>
        public float Pitch => pitch;

        /// <summary>True while the player rides the train (standing on it or mid-jump above it).</summary>
        public bool IsRidingTrain => wasOnTrain;

        /// <summary>
        /// Scene references cannot be stored in the network player prefab, so the spawned
        /// player is told which train to ride.
        /// </summary>
        public void BindTrain(TrainController train)
        {
            trainController = train;
        }

        public void Initialize(GameBalanceConfig balanceConfig, Transform camPivot, TrainController train, PlayerStats stats)
        {
            config = balanceConfig;
            cameraPivot = camPivot;
            trainController = train;
            playerStats = stats;
            if (cameraPivot != null) basePivotLocalPos = cameraPivot.localPosition;
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (playerStats == null) playerStats = GetComponent<PlayerStats>();
            if (trainFloorLayer.value == 0)
            {
                int layerIdx = LayerMask.NameToLayer("TrainFloor");
                if (layerIdx >= 0) trainFloorLayer = 1 << layerIdx;
            }
            if (cameraPivot != null) basePivotLocalPos = cameraPivot.localPosition;
        }

        private void Start()
        {
            if (trainController == null) trainController = FindAnyObjectByType<TrainController>();
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver)
                return;

            if (GameManager.Instance != null && GameManager.Instance.IsUIOpen)
            {
                // Keep platform tracking (moving train) and gravity active while UI is open
                // so the player does not freeze in mid-air or drift off the train.
                ApplyMovement(default(PlayerInputState), Time.deltaTime);
                ApplyTrainRumble(false, Time.deltaTime);
                return;
            }

            PlayerInputState input = ReadInput();
            ApplyLook(input.lookDelta);
            ApplyMovement(input, Time.deltaTime);
            ApplyTrainRumble(input.moveAxis.sqrMagnitude > 0.01f, Time.deltaTime);
        }

        private PlayerInputState ReadInput()
        {
            return new PlayerInputState
            {
                moveAxis = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")),
                lookDelta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")),
                sprintHeld = Input.GetKey(KeyCode.LeftShift),
                jumpPressed = Input.GetButtonDown("Jump")
            };
        }

        private void ApplyLook(Vector2 lookDelta)
        {
            float baseSens = config != null ? config.mouseSensitivity : 2.0f;
            float userMult = PlayerPrefs.GetFloat("Settings_Sensitivity", 1.0f);
            float sens = baseSens * Mathf.Clamp(userMult, 0.2f, 3.0f);
            transform.Rotate(Vector3.up, lookDelta.x * sens);

            pitch -= lookDelta.y * sens;
            pitch = Mathf.Clamp(pitch, -82f, 82f);
            if (cameraPivot != null)
            {
                cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }

        private void ApplyTrainRumble(bool walking, float dt)
        {
            if (cameraPivot == null) return;
            rumbleTimer += dt;
            Vector3 offset = Vector3.zero;

            // Subtle vibration when train is moving
            if (wasOnTrain && trainController != null && trainController.IsMoving)
            {
                float normSpd = Mathf.Clamp01(trainController.CurrentSpeed / 12.5f);
                float amp = 0.018f * normSpd;
                offset.y += Mathf.Sin(rumbleTimer * 28f) * amp + Mathf.Sin(rumbleTimer * 43f) * (amp * 0.5f);
                offset.x += Mathf.Cos(rumbleTimer * 19f) * (amp * 0.6f);
            }

            // Gentle walking headbob
            if (walking && controller.isGrounded)
            {
                offset.y += Mathf.Sin(rumbleTimer * 11f) * 0.025f;
            }

            cameraPivot.localPosition = Vector3.Lerp(cameraPivot.localPosition, basePivotLocalPos + offset, dt * 16f);
        }

        private void ApplyMovement(PlayerInputState input, float dt)
        {
            bool onTrainNow = CheckStandingOnTrain();
            if (onTrainNow)
                wasOnTrain = true;
            else if (controller.isGrounded)
                wasOnTrain = false;

            if ((onTrainNow || wasOnTrain) && trainController != null && trainController.LastFrameDelta != Vector3.zero)
            {
                controller.Move(trainController.LastFrameDelta);
            }

            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2.5f;
            }

            bool isMoving = input.moveAxis.sqrMagnitude > 0.01f;
            bool isSprinting = isMoving && input.sprintHeld && (playerStats == null || playerStats.Stamina > 2f);

            if (isSprinting && playerStats != null)
            {
                float drain = config != null ? config.staminaSprintDrainPerSec : 14f;
                playerStats.DrainStaminaContinuous(drain, dt);
            }
            else if (playerStats != null)
            {
                playerStats.RegenStamina(dt);
            }

            float walkSpd = config != null ? config.walkSpeed : 5.0f;
            float sprintSpd = config != null ? config.sprintSpeed : 8.2f;
            float baseSpeed = isSprinting ? sprintSpd : walkSpd;
            float hungerMult = playerStats != null ? playerStats.MoveSpeedMultiplier : 1f;

            Vector3 moveDir = (transform.right * input.moveAxis.x + transform.forward * input.moveAxis.y).normalized;
            Vector3 horizontalMotion = moveDir * (baseSpeed * hungerMult);

            if (controller.isGrounded && input.jumpPressed)
            {
                float jumpCost = config != null ? config.staminaJumpCost : 10f;
                if (playerStats == null || playerStats.ConsumeStamina(jumpCost))
                {
                    float jumpH = config != null ? config.jumpHeight : 1.35f;
                    float grav = config != null ? config.gravity : -20f;
                    verticalVelocity = Mathf.Sqrt(jumpH * -2f * grav);
                }
            }

            float gravityVal = config != null ? config.gravity : -20f;
            verticalVelocity += gravityVal * dt;

            Vector3 totalMove = horizontalMotion + Vector3.up * verticalVelocity;
            controller.Move(totalMove * dt);
        }

        private bool CheckStandingOnTrain()
        {
            Vector3 origin = transform.position + Vector3.up * 0.25f;
            if (Physics.SphereCast(origin, 0.28f, Vector3.down, out RaycastHit hit, 0.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                int tfLayer = LayerMask.NameToLayer("TrainFloor");
                if (hit.collider.gameObject.layer == tfLayer) return true;
                if (trainController != null && hit.collider.transform.IsChildOf(trainController.transform)) return true;
            }
            return false;
        }
    }
}
