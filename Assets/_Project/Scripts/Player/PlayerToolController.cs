using System;
using UnityEngine;
using TrainSimulator.AI;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Train;
using TrainSimulator.World;

namespace TrainSimulator.Player
{
    public class PlayerToolController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Inventory inventory;
        [SerializeField] private PlayerStats playerStats;
        [SerializeField] private Transform toolHolder;
        [SerializeField] private Material spikeWoodMaterial;

        [Header("Sculpted Tool Visuals")]
        [SerializeField] private GameObject visualAxe;
        [SerializeField] private GameObject visualPickaxe;
        [SerializeField] private GameObject visualHammer;
        [SerializeField] private GameObject visualBattleAxe;
        [SerializeField] private GameObject visualSword;
        [SerializeField] private GameObject visualShotgun;
        [SerializeField] private GameObject visualTorch;
        [SerializeField] private Light torchLight;
        [SerializeField] private Light muzzleFlashLight;
        private bool isTorchOn = false;
        private float muzzleFlashTimer = 0f;

        private Camera playerCam;
        private float cooldownTimer = 0f;
        private float swingAnimTimer = 0f;
        private bool isBlocking = false;
        private Vector3 baseHolderLocalPos = new Vector3(0.35f, -0.30f, 0.60f);

        public string LookTargetPrompt { get; private set; }

        /// <summary>Whether the flashlight is switched on (synced to other players).</summary>
        public bool IsTorchOn => isTorchOn;

        /// <summary>Wood material used for spikes placed by any player on this machine.</summary>
        public static Material SharedSpikeMaterial { get; private set; }

        private void Awake()
        {
            if (spikeWoodMaterial != null) SharedSpikeMaterial = spikeWoodMaterial;
        }

        /// <summary>
        /// Shows the tool a remote player holds. Works while this component is disabled,
        /// which is the case for every player that is not controlled on this machine.
        /// </summary>
        public void ShowRemoteTool(ToolType toolType, bool torchOn)
        {
            if (toolHolder != null) toolHolder.gameObject.SetActive(toolType != ToolType.None);
            if (visualAxe != null) visualAxe.SetActive(toolType == ToolType.Axe);
            if (visualPickaxe != null) visualPickaxe.SetActive(toolType == ToolType.Pickaxe);
            if (visualHammer != null) visualHammer.SetActive(toolType == ToolType.RepairHammer);
            if (visualBattleAxe != null) visualBattleAxe.SetActive(toolType == ToolType.IronAxe);
            if (visualSword != null) visualSword.SetActive(toolType == ToolType.IronSword);
            if (visualShotgun != null) visualShotgun.SetActive(toolType == ToolType.Shotgun);
            if (visualTorch != null) visualTorch.SetActive(toolType == ToolType.Flashlight);
            isTorchOn = torchOn;
            if (torchLight != null) torchLight.enabled = torchOn;
        }

        public void Initialize(Transform cam, Inventory inv, PlayerStats stats, Transform holder,
            GameObject axeObj, GameObject pickObj, GameObject hammerObj, GameObject battleAxeObj, GameObject swordObj,
            GameObject shotgunObj = null, Material woodMat = null, GameObject torchObj = null, Light tLight = null)
        {
            cameraTransform = cam;
            playerCam = cam != null ? cam.GetComponent<Camera>() : null;
            inventory = inv;
            playerStats = stats;
            toolHolder = holder;
            visualAxe = axeObj;
            visualPickaxe = pickObj;
            visualHammer = hammerObj;
            visualBattleAxe = battleAxeObj;
            visualSword = swordObj;
            visualShotgun = shotgunObj;
            spikeWoodMaterial = woodMat;
            if (torchObj != null) visualTorch = torchObj;
            if (tLight != null) torchLight = tLight;
            if (toolHolder != null) baseHolderLocalPos = toolHolder.localPosition;
        }

        private void OnEnable()
        {
            EventBus.OnHotbarChanged += HandleHotbarChanged;
        }

        private void OnDisable()
        {
            EventBus.OnHotbarChanged -= HandleHotbarChanged;
        }

        private void Start()
        {
            if (playerCam == null && cameraTransform != null)
                playerCam = cameraTransform.GetComponent<Camera>();
            if (toolHolder != null)
                baseHolderLocalPos = toolHolder.localPosition;
            UpdateToolVisual();
        }

        private void HandleHotbarChanged(int slot)
        {
            if (inventory != null && inventory.ActiveTool != null)
            {
                if (inventory.ActiveTool.toolType == ToolType.Flashlight)
                {
                    isTorchOn = true;
                    if (torchLight != null) torchLight.enabled = true;
                }
                else if (inventory.ActiveTool.isRanged && SoundManager.Instance != null)
                {
                    SoundManager.Instance.PlayWeaponEquip();
                }
            }
            UpdateToolVisual();
        }

        private void UpdateToolVisual()
        {
            if (toolHolder == null || inventory == null) return;
            ToolItemData active = inventory.ActiveTool;
            toolHolder.gameObject.SetActive(active != null);
            if (active == null) return;

            if (visualAxe != null) visualAxe.SetActive(active.toolType == ToolType.Axe);
            if (visualPickaxe != null) visualPickaxe.SetActive(active.toolType == ToolType.Pickaxe);
            if (visualHammer != null) visualHammer.SetActive(active.toolType == ToolType.RepairHammer);
            if (visualBattleAxe != null) visualBattleAxe.SetActive(active.toolType == ToolType.IronAxe);
            if (visualSword != null) visualSword.SetActive(active.toolType == ToolType.IronSword);
            if (visualShotgun != null) visualShotgun.SetActive(active.toolType == ToolType.Shotgun);
            if (visualTorch != null) visualTorch.SetActive(active.toolType == ToolType.Flashlight);
        }

        private void Update()
        {
            if (GameManager.Instance != null && (GameManager.Instance.IsUIOpen || GameManager.Instance.IsGameOver))
            {
                LookTargetPrompt = string.Empty;
                return;
            }

            HandleHotbarInput();
            HandleConsumables();
            if (Input.GetKeyDown(KeyCode.L))
            {
                isTorchOn = !isTorchOn;
                if (torchLight != null) torchLight.enabled = isTorchOn;
                EventBus.RaiseNotification(isTorchOn ? "Flashlight ON [L]" : "Flashlight OFF [L]");
            }
            UpdateLookPrompt();

            if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;
            isBlocking = Input.GetMouseButton(1);

            if (Input.GetMouseButtonDown(0) && cooldownTimer <= 0f)
            {
                UseActiveTool();
            }
            else if (Input.GetMouseButtonDown(1) && inventory != null && inventory.ActiveTool != null && inventory.ActiveTool.canRepairTrain)
            {
                TryPlaceWoodenSpikes();
            }

            AnimateToolHolder();
        }

        private void HandleHotbarInput()
        {
            if (inventory == null) return;
            if (Input.GetKeyDown(KeyCode.Alpha1)) inventory.SelectSlot(0);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) inventory.SelectSlot(1);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) inventory.SelectSlot(2);
            else if (Input.GetKeyDown(KeyCode.Alpha4)) inventory.SelectSlot(3);

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (scroll > 0.05f) inventory.SelectSlot((inventory.ActiveSlotIndex + 3) % 4);
            else if (scroll < -0.05f) inventory.SelectSlot((inventory.ActiveSlotIndex + 1) % 4);
        }

        private void HandleConsumables()
        {
            if (inventory == null || playerStats == null) return;
            if (Input.GetKeyDown(KeyCode.F))
            {
                if (playerStats.Hunger >= playerStats.MaxHunger - 1f)
                {
                    EventBus.RaiseNotification("Hunger is already full!");
                }
                else if (inventory.TryConsumeResource(ResourceType.Food, 1))
                {
                    playerStats.RestoreHunger(35f);
                    if (SoundManager.Instance != null) SoundManager.Instance.PlayEatHeal();
                    EventBus.RaiseNotification("Ate Canned Food (+35 Hunger)");
                }
                else
                {
                    EventBus.RaiseNotification("No Food in bag! Loot Abandoned Villages or Trade at Safe Outpost.");
                }
            }
            else if (Input.GetKeyDown(KeyCode.H))
            {
                if (playerStats.Health >= playerStats.MaxHealth - 1f)
                {
                    EventBus.RaiseNotification("Health is already full!");
                }
                else if (inventory.TryConsumeResource(ResourceType.Medkit, 1))
                {
                    playerStats.Heal(45f);
                    if (SoundManager.Instance != null) SoundManager.Instance.PlayEatHeal();
                    EventBus.RaiseNotification("Used Medkit (+45 HP)");
                }
                else
                {
                    EventBus.RaiseNotification("No Medkits in bag!");
                }
            }
        }

        private bool FindToolTarget(float range, float sphereRadius, out RaycastHit hit)
        {
            hit = default;
            if (cameraTransform == null) return false;
            Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);
            RaycastHit[] hits = Physics.SphereCastAll(ray, sphereRadius, range, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                hit = h;
                return true;
            }
            return false;
        }

        private void UpdateLookPrompt()
        {
            LookTargetPrompt = string.Empty;
            if (cameraTransform == null || inventory == null) return;

            ToolItemData active = inventory.ActiveTool;
            if (active == null) return;

            float range = active.range;
            if (FindToolTarget(range, active.isRanged ? 0.25f : 0.18f, out RaycastHit hit))
            {
                EnemyAI enemy = hit.collider.GetComponent<EnemyAI>() ?? hit.collider.GetComponentInParent<EnemyAI>();
                if (enemy != null && !enemy.IsDead)
                {
                    string act = active.isRanged ? "[LMB Shoot]" : "[LMB Attack]";
                    LookTargetPrompt = $"{act} Mutant ({Mathf.CeilToInt(enemy.CurrentHP)} HP)";
                    return;
                }

                ResourceNode node = hit.collider.GetComponent<ResourceNode>() ?? hit.collider.GetComponentInParent<ResourceNode>();
                if (node != null && !node.IsDepleted)
                {
                    LookTargetPrompt = node.GetPrompt();
                    return;
                }

                if (active.canRepairTrain)
                {
                    BarricadeSlot slot = hit.collider.GetComponent<BarricadeSlot>() ?? hit.collider.GetComponentInParent<BarricadeSlot>();
                    if (slot != null)
                    {
                        LookTargetPrompt = slot.GetInteractPrompt();
                        return;
                    }

                    if (hit.collider.gameObject.name == "Ground" || hit.collider.gameObject.name == "ChunkGround")
                    {
                        LookTargetPrompt = "[RMB] Place Wooden Spikes (3 Wood)";
                        return;
                    }

                    TrainController train = hit.collider.GetComponentInParent<TrainController>();
                    if (train != null && train.Stats != null && train.Stats.Durability < train.Stats.MaxDurability)
                    {
                        LookTargetPrompt = "[LMB] Repair Train (+35 Durability, 1 Wood)";
                    }
                }
            }
        }

        private void UseActiveTool()
        {
            if (inventory == null || inventory.ActiveTool == null || cameraTransform == null) return;
            ToolItemData tool = inventory.ActiveTool;

            if (tool.toolType == ToolType.Flashlight)
            {
                isTorchOn = !isTorchOn;
                if (torchLight != null) torchLight.enabled = isTorchOn;
                cooldownTimer = 0.25f;
                EventBus.RaiseNotification(isTorchOn ? "Flashlight ON" : "Flashlight OFF");
                return;
            }

            if (tool.isRanged)
            {
                FireShotgun(tool);
                return;
            }

            if (playerStats != null && !playerStats.ConsumeStamina(6f))
            {
                EventBus.RaiseNotification("Out of stamina!");
                return;
            }

            cooldownTimer = tool.swingCooldown;
            swingAnimTimer = 0.25f;

            if (FindToolTarget(tool.range, 0.22f, out RaycastHit hit))
            {
                // 1. Enemy combat
                EnemyAI enemy = hit.collider.GetComponent<EnemyAI>() ?? hit.collider.GetComponentInParent<EnemyAI>();
                if (enemy != null && !enemy.IsDead)
                {
                    enemy.TakeDamage(tool.damage, cameraTransform.forward * 1.5f);
                    if (SoundManager.Instance != null) SoundManager.Instance.PlayChopWood();
                    return;
                }

                // 2. Resource harvesting
                ResourceNode node = hit.collider.GetComponent<ResourceNode>() ?? hit.collider.GetComponentInParent<ResourceNode>();
                if (node != null && !node.IsDepleted)
                {
                    if (NetSession.IsOnline && NetSession.Ready)
                    {
                        // Co-op: the host owns node health and hands the yield to whoever landed the last hit.
                        float hitDamage = node.ComputeHarvestDamage(tool);
                        node.PlayHitFeedback();
                        if (SoundManager.Instance != null)
                        {
                            bool isWood = node.Data != null && node.Data.resourceType == ResourceType.Wood;
                            if (isWood) SoundManager.Instance.PlayChopWood();
                            else SoundManager.Instance.PlayMineOre();
                        }
                        NetSession.Shared.RequestHarvestHitServerRpc(node.NetKey, hitDamage);
                    }
                    else if (node.TakeHarvestHit(tool, out ResourceType rType, out int amount))
                    {
                        if (SoundManager.Instance != null)
                        {
                            if (rType == ResourceType.Wood) SoundManager.Instance.PlayChopWood();
                            else SoundManager.Instance.PlayMineOre();
                        }
                        if (amount > 0)
                        {
                            inventory.AddResource(rType, amount);
                            if (GameManager.Instance != null) GameManager.Instance.RegisterResourceHarvested(amount);
                        }
                    }
                    return;
                }

                // 3. Repair Hammer -> BarricadeSlot or Train Hull
                if (tool.canRepairTrain)
                {
                    BarricadeSlot slot = hit.collider.GetComponent<BarricadeSlot>() ?? hit.collider.GetComponentInParent<BarricadeSlot>();
                    if (slot != null)
                    {
                        slot.TryBuildOrRepair(inventory);
                        return;
                    }

                    TrainController train = hit.collider.GetComponentInParent<TrainController>();
                    if (train != null && train.Stats != null)
                    {
                        if (train.Stats.Durability >= train.Stats.MaxDurability)
                        {
                            EventBus.RaiseNotification("Train hull is already at 100% Durability.");
                            return;
                        }

                        if (inventory.TryConsumeResource(ResourceType.Wood, 1))
                        {
                            train.Stats.Repair(tool.repairAmount);
                            if (SoundManager.Instance != null) SoundManager.Instance.PlayRepairHammer();
                        }
                        else
                        {
                            EventBus.RaiseNotification("Need 1 Wood to repair train!");
                        }
                    }
                }
            }
        }

        private void FireShotgun(ToolItemData tool)
        {
            if (!inventory.TryConsumeResource(ResourceType.ShotgunAmmo, 1))
            {
                EventBus.RaiseNotification("Out of .50 AE Ammo! Craft at Workbench or Trade at Safe Outpost.");
                return;
            }

            cooldownTimer = Mathf.Min(tool.swingCooldown, 0.32f);
            swingAnimTimer = 0.24f;
            if (muzzleFlashLight != null)
            {
                muzzleFlashLight.enabled = true;
                muzzleFlashTimer = 0.055f;
            }
            if (SoundManager.Instance != null) SoundManager.Instance.PlayShotgunBlast();

            // Precision heavy .50 AE Desert Eagle round (CS2 / CS 1.6 feel!)
            float spread = isBlocking ? 0.003f : 0.014f;
            float dmg = Mathf.Max(tool.damage, 85f);
            Vector3 dir = cameraTransform.forward
                + cameraTransform.right * UnityEngine.Random.Range(-spread, spread)
                + cameraTransform.up * UnityEngine.Random.Range(-spread, spread);
            Ray ray = new Ray(cameraTransform.position, dir.normalized);
            RaycastHit[] hits = Physics.RaycastAll(ray, Mathf.Max(tool.range, 65f), ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                EnemyAI enemy = h.collider.GetComponent<EnemyAI>() ?? h.collider.GetComponentInParent<EnemyAI>();
                if (enemy != null && !enemy.IsDead)
                {
                    enemy.TakeDamage(dmg, dir.normalized * 3.2f);
                }
                break;
            }
        }

        private void TryPlaceWoodenSpikes()
        {
            if (cameraTransform == null || inventory == null) return;
            Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, 4.8f, ~0, QueryTriggerInteraction.Ignore))
            {
                string hitName = hit.collider.gameObject.name;
                if (hitName == "Ground" || hitName == "ChunkGround")
                {
                    if (inventory.TryConsumeResource(ResourceType.Wood, 3))
                    {
                        Vector3 pos = new Vector3(hit.point.x, 0f, hit.point.z);
                        Quaternion rot = Quaternion.LookRotation(new Vector3(cameraTransform.forward.x, 0f, cameraTransform.forward.z).normalized);
                        float sHp = GameManager.Instance != null && GameManager.Instance.BalanceConfig != null ? GameManager.Instance.BalanceConfig.spikesHP : 120f;
                        float sDmg = GameManager.Instance != null && GameManager.Instance.BalanceConfig != null ? GameManager.Instance.BalanceConfig.spikesDamage : 25f;
                        if (NetSession.IsOnline && NetSession.Ready)
                        {
                            // Co-op: the host places the spikes for everyone.
                            NetSession.Shared.RequestPlaceSpikesServerRpc(pos, rot.eulerAngles.y);
                        }
                        else
                        {
                            WoodenSpikes.SpawnSpikes(pos, rot, spikeWoodMaterial, sHp, sDmg);
                        }
                        if (SoundManager.Instance != null) SoundManager.Instance.PlayBarricadeBuild();
                        EventBus.RaiseNotification("Placed Wooden Spikes (-3 Wood)");
                    }
                    else
                    {
                        EventBus.RaiseNotification("Need 3 Wood to place Wooden Spikes!");
                    }
                }
            }
        }

        private void AnimateToolHolder()
        {
            if (toolHolder == null) return;

            ToolItemData active = inventory != null ? inventory.ActiveTool : null;
            bool isGun = active != null && active.isRanged;

            Vector3 targetPos = baseHolderLocalPos;
            Quaternion targetRot = Quaternion.identity;

            if (playerCam != null)
            {
                float targetFov = (isBlocking && isGun) ? 44f : 60f;
                playerCam.fieldOfView = Mathf.Lerp(playerCam.fieldOfView, targetFov, Time.deltaTime * 12f);
            }

            if (isBlocking)
            {
                if (isGun)
                {
                    targetPos = new Vector3(0.0f, -0.22f, 0.48f);
                    targetRot = Quaternion.identity;
                }
                else
                {
                    targetPos = baseHolderLocalPos + new Vector3(-0.18f, 0.08f, -0.05f);
                    targetRot = Quaternion.Euler(15f, -35f, 35f);
                }
            }

            if (muzzleFlashTimer > 0f)
            {
                muzzleFlashTimer -= Time.deltaTime;
                if (muzzleFlashTimer <= 0f && muzzleFlashLight != null)
                    muzzleFlashLight.enabled = false;
            }

            if (swingAnimTimer > 0f)
            {
                swingAnimTimer -= Time.deltaTime;
                float t = Mathf.Sin((swingAnimTimer / 0.25f) * Mathf.PI);
                if (isGun)
                {
                    targetPos += new Vector3(0f, 0.045f * t, -0.11f * t);
                    targetRot = Quaternion.Euler(-26f * t, 0f, 0f);
                }
                else
                {
                    targetPos += new Vector3(-0.08f * t, -0.08f * t, 0.24f * t);
                    targetRot = Quaternion.Euler(58f * t, -15f * t, 12f * t);
                }
            }

            toolHolder.localPosition = Vector3.Lerp(toolHolder.localPosition, targetPos, Time.deltaTime * 18f);
            toolHolder.localRotation = Quaternion.Slerp(toolHolder.localRotation, targetRot, Time.deltaTime * 18f);
        }
    }
}
