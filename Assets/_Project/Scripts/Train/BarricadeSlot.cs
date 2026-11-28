using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Player;

namespace TrainSimulator.Train
{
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

        public bool TryBuildOrRepair(Inventory inv)
        {
            if (inv == null) return false;
            float woodMax = config != null ? config.woodBarricadeHP : 100f;
            float ironMax = config != null ? config.ironBarricadeHP : 300f;

            if (currentTier == BarricadeTier.None)
            {
                if (inv.TryConsumeResource(ResourceType.Wood, 2))
                {
                    currentTier = BarricadeTier.Wood;
                    maxHP = woodMax;
                    currentHP = woodMax;
                    ApplyVisualState();
                    if (SoundManager.Instance != null) SoundManager.Instance.PlayBarricadeBuild();
                    EventBus.RaiseNotification("Built Wood Barricade (100 HP)");
                    return true;
                }
                EventBus.RaiseNotification("Need 2 Wood to board up window!");
                return false;
            }

            if (currentTier == BarricadeTier.Wood)
            {
                if (currentHP < maxHP - 1f)
                {
                    if (inv.TryConsumeResource(ResourceType.Wood, 1))
                    {
                        currentHP = Mathf.Min(maxHP, currentHP + 50f);
                        if (SoundManager.Instance != null) SoundManager.Instance.PlayBarricadeBuild();
                        EventBus.RaiseNotification($"Repaired Wood Barricade ({currentHP:0}/{maxHP:0})");
                        return true;
                    }
                    EventBus.RaiseNotification("Need 1 Wood to repair barricade!");
                    return false;
                }
                else
                {
                    if (inv.TryConsumeResource(ResourceType.IronIngot, 2))
                    {
                        currentTier = BarricadeTier.Iron;
                        maxHP = ironMax;
                        currentHP = ironMax;
                        ApplyVisualState();
                        if (SoundManager.Instance != null) SoundManager.Instance.PlayRepairHammer();
                        EventBus.RaiseNotification("Upgraded to Iron Plate Barricade (300 HP)!");
                        return true;
                    }
                    EventBus.RaiseNotification("Need 2 Iron Ingot to upgrade to Iron Plate!");
                    return false;
                }
            }

            if (currentTier == BarricadeTier.Iron && currentHP < maxHP - 1f)
            {
                if (inv.TryConsumeResource(ResourceType.IronIngot, 1))
                {
                    currentHP = Mathf.Min(maxHP, currentHP + 80f);
                    if (SoundManager.Instance != null) SoundManager.Instance.PlayRepairHammer();
                    EventBus.RaiseNotification($"Repaired Iron Plate ({currentHP:0}/{maxHP:0})");
                    return true;
                }
                EventBus.RaiseNotification("Need 1 Iron Ingot to repair Iron Plate!");
                return false;
            }

            EventBus.RaiseNotification("Iron Barricade is already at full HP.");
            return false;
        }

        public void TakeDamage(float dmg)
        {
            if (!HasBarricade) return;
            currentHP = Mathf.Max(0f, currentHP - dmg);
            if (currentHP <= 0f)
            {
                currentTier = BarricadeTier.None;
                ApplyVisualState();
                if (SoundManager.Instance != null) SoundManager.Instance.PlayChopWood();
                EventBus.RaiseNotification("A window barricade was smashed open!");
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
