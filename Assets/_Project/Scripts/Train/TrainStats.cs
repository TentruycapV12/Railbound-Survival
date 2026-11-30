using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Network;

namespace TrainSimulator.Train
{
    public class TrainStats : MonoBehaviour
    {
        [SerializeField] private GameBalanceConfig config;

        [Header("Runtime Stats")]
        [SerializeField] private float fuel = 45f;
        [SerializeField] private float pressure = 35f;
        [SerializeField] private float durability = 1000f;
        [SerializeField] private float overpressureTimer = 0f;

        public float Fuel => fuel;
        public float MaxFuel => config != null ? config.maxFuel : 100f;
        public float Pressure => pressure;
        public float MaxPressure => config != null ? config.maxPressure : 100f;
        public float Durability => durability;
        public float MaxDurability => config != null ? config.maxDurability : 1000f;
        public bool IsOverpressured => pressure >= (config != null ? config.overpressureThreshold : 95f);
        public float OverpressureTimer => overpressureTimer;

        public void Initialize(GameBalanceConfig balanceConfig)
        {
            config = balanceConfig;
            if (config != null)
            {
                fuel = config.startingFuel;
                pressure = config.startingPressure;
                durability = config.maxDurability;
            }
        }

        public void TickTrainStats(bool isMoving, ThrottleLevel throttle, float dt)
        {
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

            // 1. Fuel consumption
            float idleDrain = config != null ? config.fuelBurnIdlePerSec : 0.05f;
            float moveDrain = config != null ? config.fuelBurnMovingPerSec : 0.5f;
            float drain = isMoving ? moveDrain : (fuel > 0f ? idleDrain : 0f);
            fuel = Mathf.Max(0f, fuel - drain * dt);

            // 2. Pressure dynamics
            float buildRate = config != null ? config.pressureBuildRate : 4.5f;
            float coolRate = config != null ? config.pressureCoolRate : 2.5f;

            if (fuel > 0f)
            {
                if (throttle == ThrottleLevel.Full)
                    pressure += buildRate * 1.35f * dt;
                else if (throttle == ThrottleLevel.Slow)
                    pressure += buildRate * 0.65f * dt;
                else
                    pressure += (buildRate * 0.25f - coolRate * 0.4f) * dt;
            }
            else
            {
                pressure -= coolRate * 1.5f * dt;
            }

            float maxP = MaxPressure;
            pressure = Mathf.Clamp(pressure, 0f, maxP);

            // 3. Overpressure hazard (>95 for 10s -> burst -20 durability)
            float threshold = config != null ? config.overpressureThreshold : 95f;
            float grace = config != null ? config.overpressureGraceSeconds : 10f;
            float burstDmg = config != null ? config.overpressureBurstDamage : 20f;

            if (pressure >= threshold)
            {
                overpressureTimer += dt;
                if (overpressureTimer >= grace)
                {
                    overpressureTimer = 0f;
                    pressure = 68f;
                    ApplyDamage(burstDmg, "Boiler pipe burst from overpressure!");
                }
            }
            else
            {
                overpressureTimer = Mathf.Max(0f, overpressureTimer - dt * 2f);
            }
        }

        public bool AddFuel(ResourceType resourceType)
        {
            float amount = 0f;
            switch (resourceType)
            {
                case ResourceType.Wood:
                    amount = config != null ? config.fuelFromWood : 5f;
                    break;
                case ResourceType.Coal:
                    amount = config != null ? config.fuelFromCoal : 15f;
                    break;
                case ResourceType.BlueCrystal:
                    amount = config != null ? config.fuelFromBlueCrystal : 35f;
                    break;
                default:
                    return false;
            }

            if (fuel >= MaxFuel - 0.01f)
            {
                EventBus.RaiseNotification("Firebox fuel is already full!");
                return false;
            }

            // Clients ask the host to burn the fuel; the result comes back through the synced stats.
            if (NetSession.IsReplica)
            {
                if (NetSession.Ready) NetSession.Shared.RequestAddFuelServerRpc((int)resourceType);
                return true;
            }

            fuel = Mathf.Min(MaxFuel, fuel + amount);
            // Burning fresh fuel gives a slight pressure kick
            pressure = Mathf.Min(MaxPressure, pressure + amount * 0.35f);
            NetSession.Notify($"Loaded {resourceType} (+{amount:0} Fuel)");
            return true;
        }

        public void ReleasePressure()
        {
            if (NetSession.IsReplica)
            {
                if (NetSession.Ready) NetSession.Shared.RequestReleasePressureServerRpc();
                return;
            }

            float drop = config != null ? config.pressureValveReleaseRate : 18f;
            pressure = Mathf.Max(20f, pressure - drop);
            overpressureTimer = 0f;
            NetSession.Notify($"Steam released! Pressure: {pressure:0}%");
        }

        public void ApplyDamage(float amount, string reason = "Train damaged!")
        {
            // Hull damage is decided by the host only (zombie AI and boiler bursts run there).
            if (NetSession.IsReplica) return;

            durability = Mathf.Max(0f, durability - amount);
            NetSession.Notify($"{reason} (-{amount:0} Durability)");
            if (durability <= 0f)
            {
                EventBus.RaiseGameOver("Train hull durability reached 0!");
            }
        }

        public bool Repair(float amount)
        {
            if (durability >= MaxDurability) return false;

            if (NetSession.IsReplica)
            {
                if (NetSession.Ready) NetSession.Shared.RequestRepairTrainServerRpc(amount);
                return true;
            }

            durability = Mathf.Min(MaxDurability, durability + amount);
            NetSession.Notify($"Repaired Train (+{amount:0} Durability)");
            return true;
        }

        /// <summary>Client side: adopt the host's boiler and hull values.</summary>
        public void ApplyNetworkState(float netFuel, float netPressure, float netDurability)
        {
            fuel = netFuel;
            pressure = netPressure;
            durability = netDurability;
        }

        public float GetPressureSpeedMultiplier()
        {
            float optMin = config != null ? config.optimalPressureMin : 60f;
            float optMax = config != null ? config.optimalPressureMax : 85f;
            if (pressure < 15f) return 0.45f;
            if (pressure < optMin) return Mathf.Lerp(0.55f, 1.0f, (pressure - 15f) / (optMin - 15f));
            if (pressure <= optMax) return 1.15f;
            return 1.15f;
        }
    }
}
