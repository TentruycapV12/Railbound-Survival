using UnityEngine;

namespace TrainSimulator.Core
{
    [CreateAssetMenu(fileName = "GameBalanceConfig", menuName = "TrainSimulator/Game Balance Config")]
    public class GameBalanceConfig : ScriptableObject
    {
        [Header("Time Settings (6 real min = 1 game day)")]
        public float dayDurationSeconds = 240f;   // 06:00 - 18:00 (4 min)
        public float nightDurationSeconds = 120f; // 18:00 - 06:00 (2 min)
        public float fastForwardMultiplier = 15f;
        public int targetDays = 5;

        [Header("Train Fuel")]
        public float maxFuel = 100f;
        public float startingFuel = 45f;
        public float fuelBurnMovingPerSec = 0.5f;
        public float fuelBurnIdlePerSec = 0.05f;
        public float fuelFromWood = 5f;
        public float fuelFromCoal = 15f;
        public float fuelFromBlueCrystal = 35f;

        [Header("Train Boiler Pressure")]
        public float maxPressure = 100f;
        public float startingPressure = 35f;
        public float optimalPressureMin = 60f;
        public float optimalPressureMax = 85f;
        public float overpressureThreshold = 95f;
        public float overpressureGraceSeconds = 10f;
        public float overpressureBurstDamage = 20f;
        public float pressureBuildRate = 4.5f;
        public float pressureCoolRate = 2.5f;
        public float pressureValveReleaseRate = 18f;

        [Header("Train Speed & Durability")]
        public float maxDurability = 1000f;
        public float slowSpeed = 5.5f;
        public float fullSpeed = 12.5f;
        public float acceleration = 3.5f;
        public float deceleration = 5.0f;

        [Header("Player Survival")]
        public float maxHealth = 100f;
        public float maxStamina = 100f;
        public float maxHunger = 100f;
        public float maxSanity = 100f;
        public float hungerDrainPerSecond = 100f / 720f; // 12 min
        public float starvationHealthDrainPerSec = 2f;
        public float healthRegenPerSec = 1.5f;
        public float staminaSprintDrainPerSec = 14f;
        public float staminaJumpCost = 10f;
        public float staminaSwingCost = 8f;
        public float staminaRegenPerSec = 20f;
        public float sanityDrainNightDarkPerSec = 3.5f;
        public float sanityRegenNearLightPerSec = 7.0f;

        [Header("Player Movement")]
        public float walkSpeed = 5.0f;
        public float sprintSpeed = 8.2f;
        public float jumpHeight = 1.35f;
        public float gravity = -20f;
        public float mouseSensitivity = 2.0f;

        [Header("Stage 2 Route & Stops")]
        public float totalRouteDistance = 4500f;
        public float firstStopDistance = 160f;
        public float stopIntervalMin = 240f;
        public float stopIntervalMax = 340f;

        [Header("Stage 2 Barricades & Spikes")]
        public float woodBarricadeHP = 100f;
        public float ironBarricadeHP = 300f;
        public float spikesHP = 120f;
        public float spikesDamage = 25f;

        [Header("Stage 2 Zombies & Blood Moon")]
        public float zombieMaxHP = 80f;
        public float zombieChaseSpeed = 3.5f;
        public float zombieDamageToPlayer = 12f;
        public float zombieDamageToBarricade = 18f;
        public float zombieDamageToTrain = 8f;
        public int baseNightWaveSize = 4;
    }
}
