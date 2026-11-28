using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Player;

namespace TrainSimulator.Train
{
    /// <summary>What a hammer swing on a barricade slot would do right now.</summary>
    public enum BarricadeAction : byte
    {
        None = 0,
        BuildWood = 1,
        RepairWood = 2,
        UpgradeIron = 3,
        RepairIron = 4
    }

    public class BarricadeSlot : MonoBehaviour, IInteractable
    {
        [Header("References")]
        [SerializeField] private GameBalanceConfig config;
        [SerializeField] private GameObject woodVisual;
        [SerializeField] private GameObject ironVisual;
        [SerializeField] private Collider blockingCollider;

        [Header("State")]
        [SerializeField] private BarricadeTier currentTier = BarricadeTier.None;
        [SerializeField] private float currentHP = 0f;
        [SerializeField] private float maxHP = 100f;

        public BarricadeTier CurrentTier => currentTier;
        public float CurrentHP => currentHP;
        public float MaxHP => maxHP;
        public bool HasBarricade => currentTier != BarricadeTier.None && currentHP > 0f;

        /// <summary>Index of this slot in the crew-wide ordering (assigned by SharedTrainNetworkManager).</summary>
        public int NetIndex { get; set; } = -1;

        public void Initialize(GameBalanceConfig balanceConfig, GameObject woodVis, GameObject ironVis, Collider blockCol)
        {
            config = balanceConfig;
            woodVisual = woodVis;
            ironVisual = ironVis;
            blockingCollider = blockCol;
            ApplyVisualState();
        }

        private void Start()
        {
            ApplyVisualState();
        }

        public string GetInteractPrompt()
        {
            if (currentTier == BarricadeTier.None)
                return "[LMB Hammer / E] Board Window (2 Wood, 100 HP)";
            if (currentTier == BarricadeTier.Wood)
            {
                if (currentHP < maxHP - 1f)
                    return $"[LMB Hammer / E] Repair Wood Barricade ({currentHP:0}/{maxHP:0}, 1 Wood)";
                return $"[LMB Hammer / E] Upgrade to Iron Plate ({currentHP:0}/{maxHP:0}, 2 Iron Ingot)";
            }
            if (currentHP < maxHP - 1f)
                return $"[LMB Hammer / E] Repair Iron Plate ({currentHP:0}/{maxHP:0}, 1 Iron Ingot)";
            return $"Iron Barricade Fortified ({currentHP:0}/{maxHP:0})";
        }

        public void Interact(GameObject interactor)
        {
            Inventory inv = interactor != null ? interactor.GetComponent<Inventory>() : FindObjectOfType<Inventory>();
            if (inv != null) TryBuildOrRepair(inv);
        }

        /// <summary>
        /// The action available in the current state and what it costs.
        /// </summary>
        public BarricadeAction DetermineAction(out ResourceType costType, out int costAmount)
        {
            costType = ResourceType.Wood;
            costAmount = 0;

            if (currentTier == BarricadeTier.None)
            {
                costAmount = 2;
                return BarricadeAction.BuildWood;
            }

            if (currentTier == BarricadeTier.Wood)
            {
                if (currentHP < maxHP - 1f)
                {
                    costAmount = 1;
                    return BarricadeAction.RepairWood;
                }
                costType = ResourceType.IronIngot;
                costAmount = 2;
                return BarricadeAction.UpgradeIron;
            }

            if (currentTier == BarricadeTier.Iron && currentHP < maxHP - 1f)
            {
                costType = ResourceType.IronIngot;
                costAmount = 1;
                return BarricadeAction.RepairIron;
            }

            return BarricadeAction.None;
        }

        /// <summary>Resource refunded when the host rejects an action a client already paid for.</summary>
        public static void GetActionCost(BarricadeAction action, out ResourceType costType, out int costAmount)
        {
            switch (action)
            {
                case BarricadeAction.BuildWood: costType = ResourceType.Wood; costAmount = 2; break;
                case BarricadeAction.RepairWood: costType = ResourceType.Wood; costAmount = 1; break;
                case BarricadeAction.UpgradeIron: costType = ResourceType.IronIngot; costAmount = 2; break;
                case BarricadeAction.RepairIron: costType = ResourceType.IronIngot; costAmount = 1; break;
                default: costType = ResourceType.Wood; costAmount = 0; break;
            }
        }

        private static string MissingResourceMessage(BarricadeAction action)
        {
            switch (action)
            {
                case BarricadeAction.BuildWood: return "Need 2 Wood to board up window!";
                case BarricadeAction.RepairWood: return "Need 1 Wood to repair barricade!";
                case BarricadeAction.UpgradeIron: return "Need 2 Iron Ingot to upgrade to Iron Plate!";
                case BarricadeAction.RepairIron: return "Need 1 Iron Ingot to repair Iron Plate!";
                default: return "Iron Barricade is already at full HP.";
            }
        }

        public bool TryBuildOrRepair(Inventory inv)
        {
            if (inv == null) return false;

            BarricadeAction action = DetermineAction(out ResourceType costType, out int costAmount);
            if (action == BarricadeAction.None)
            {
                EventBus.RaiseNotification("Iron Barricade is already at full HP.");
                return false;
            }

            if (!inv.TryConsumeResource(costType, costAmount))
            {
                EventBus.RaiseNotification(MissingResourceMessage(action));
                return false;
            }

            if (NetSession.IsReplica)
            {
                // The player paid locally; the host applies the change and tells everyone.
                // If the host finds the slot changed in the meantime it refunds the cost.
                if (NetSession.Ready) NetSession.Shared.RequestBarricadeActionServerRpc(NetIndex, (byte)action);
                PlayActionSound(action);
                return true;
            }

            ApplyAction(action);
            PlayActionSound(action);
            NotifyStateChanged();
            return true;
        }

        /// <summary>
        /// Authority only: performs the action if it is still the valid one for the current state.
        /// </summary>
        public bool ApplyAction(BarricadeAction action)
        {
            if (action == BarricadeAction.None) return false;
            if (DetermineAction(out _, out _) != action) return false;

            float woodMax = config != null ? config.woodBarricadeHP : 100f;
            float ironMax = config != null ? config.ironBarricadeHP : 300f;

            switch (action)
            {
                case BarricadeAction.BuildWood:
                    currentTier = BarricadeTier.Wood;
                    maxHP = woodMax;
                    currentHP = woodMax;
                    NetSession.Notify($"Built Wood Barricade ({woodMax:0} HP)");
                    break;
                case BarricadeAction.RepairWood:
                    currentHP = Mathf.Min(maxHP, currentHP + 50f);
                    NetSession.Notify($"Repaired Wood Barricade ({currentHP:0}/{maxHP:0})");
                    break;
                case BarricadeAction.UpgradeIron:
                    currentTier = BarricadeTier.Iron;
                    maxHP = ironMax;
                    currentHP = ironMax;
                    NetSession.Notify($"Upgraded to Iron Plate Barricade ({ironMax:0} HP)!");
                    break;
                case BarricadeAction.RepairIron:
                    currentHP = Mathf.Min(maxHP, currentHP + 80f);
                    NetSession.Notify($"Repaired Iron Plate ({currentHP:0}/{maxHP:0})");
                    break;
            }

            ApplyVisualState();
            return true;
        }

        private static void PlayActionSound(BarricadeAction action)
        {
            if (SoundManager.Instance == null) return;
            if (action == BarricadeAction.BuildWood || action == BarricadeAction.RepairWood)
                SoundManager.Instance.PlayBarricadeBuild();
            else
                SoundManager.Instance.PlayRepairHammer();
        }

        public void TakeDamage(float dmg)
        {
            // Only the authority (zombie AI runs there) breaks barricades.
            if (NetSession.IsReplica) return;
            if (!HasBarricade) return;

            currentHP = Mathf.Max(0f, currentHP - dmg);
            if (currentHP <= 0f)
            {
                currentTier = BarricadeTier.None;
                ApplyVisualState();
                if (SoundManager.Instance != null) SoundManager.Instance.PlayChopWood();
                NetSession.Notify("A window barricade was smashed open!");
            }
            NotifyStateChanged();
        }

        /// <summary>Client side: adopt the host's state for this slot.</summary>
        public void ApplyNetworkState(BarricadeTier tier, float hp, float max)
        {
            bool wasStanding = HasBarricade;
            currentTier = tier;
            currentHP = hp;
            maxHP = max;
            ApplyVisualState();
            if (wasStanding && !HasBarricade && SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayChopWood();
            }
        }

        private void NotifyStateChanged()
        {
            if (NetSession.IsServer && NetSession.Ready)
            {
                NetSession.Shared.BroadcastBarricadeState(this);
            }
        }

        private void ApplyVisualState()
        {
            if (woodVisual != null) woodVisual.SetActive(currentTier == BarricadeTier.Wood);
            if (ironVisual != null) ironVisual.SetActive(currentTier == BarricadeTier.Iron);
            if (blockingCollider != null) blockingCollider.enabled = HasBarricade;
        }
    }
}
