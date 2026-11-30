using System;
using Unity.Netcode;
using UnityEngine;

namespace Railbound.UI.SurvivalHUD
{
    /// <summary>
    /// Serializable snapshot of player survival stats for Railbound Survival.
    /// Implements IEquatable and INetworkSerializable for zero-allocation sync
    /// over Unity Netcode for GameObjects (NetworkVariable&lt;SurvivalStatsData&gt;).
    /// </summary>
    [Serializable]
    public struct SurvivalStatsData : IEquatable<SurvivalStatsData>, INetworkSerializable
    {
        [Header("Core Vitals (0 -> Max)")]
        public float currentHealth;
        public float maxHealth;

        public float currentStamina;
        public float maxStamina;

        public float currentHunger;
        public float maxHunger;

        public float currentThirst;
        public float maxThirst;

        public float currentSanity;
        public float maxSanity;

        [Header("Status Hazards")]
        [Tooltip("True when monster blood / contamination on gear causes infection.")]
        public bool isInfected;

        [Tooltip("True when exposed to Acid Rain weather hazard.")]
        public bool isInAcidRain;

        [Header("Knowledge & Memory Retention")]
        [Tooltip("Number of known crafting recipes whose retention dropped below 30%.")]
        public int recipesBelowThresholdCount;

        // Normalized accessors (0..1)
        public float HealthNormalized => maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;
        public float StaminaNormalized => maxStamina > 0f ? Mathf.Clamp01(currentStamina / maxStamina) : 0f;
        public float HungerNormalized => maxHunger > 0f ? Mathf.Clamp01(currentHunger / maxHunger) : 0f;
        public float ThirstNormalized => maxThirst > 0f ? Mathf.Clamp01(currentThirst / maxThirst) : 0f;
        public float SanityNormalized => maxSanity > 0f ? Mathf.Clamp01(currentSanity / maxSanity) : 0f;

        /// <summary>
        /// Computes the effective maximum stamina ratio (0.4 -> 1.0).
        /// When the average of Hunger and Thirst drops below 50%, maximum stamina
        /// becomes progressively capped down to a minimum of 40%.
        /// </summary>
        public float ComputeEffectiveMaxStaminaRatio(float nutritionCapThreshold = 0.5f, float minStaminaCapRatio = 0.4f)
        {
            float nutritionAvg = (HungerNormalized + ThirstNormalized) * 0.5f;
            if (nutritionCapThreshold <= 0f || nutritionAvg >= nutritionCapThreshold)
                return 1f;

            return Mathf.Lerp(minStaminaCapRatio, 1f, Mathf.Clamp01(nutritionAvg / nutritionCapThreshold));
        }

        /// <summary>
        /// Creates a healthy default SurvivalStatsData instance (100/100 across all vitals).
        /// </summary>
        public static SurvivalStatsData CreateDefault()
        {
            return new SurvivalStatsData
            {
                currentHealth = 100f,
                maxHealth = 100f,
                currentStamina = 100f,
                maxStamina = 100f,
                currentHunger = 100f,
                maxHunger = 100f,
                currentThirst = 100f,
                maxThirst = 100f,
                currentSanity = 100f,
                maxSanity = 100f,
                isInfected = false,
                isInAcidRain = false,
                recipesBelowThresholdCount = 0
            };
        }

        public void ClampAll()
        {
            maxHealth = Mathf.Max(1f, maxHealth);
            maxStamina = Mathf.Max(1f, maxStamina);
            maxHunger = Mathf.Max(1f, maxHunger);
            maxThirst = Mathf.Max(1f, maxThirst);
            maxSanity = Mathf.Max(1f, maxSanity);

            currentHealth = Mathf.Clamp(currentHealth, 0f, maxHealth);
            currentStamina = Mathf.Clamp(currentStamina, 0f, maxStamina);
            currentHunger = Mathf.Clamp(currentHunger, 0f, maxHunger);
            currentThirst = Mathf.Clamp(currentThirst, 0f, maxThirst);
            currentSanity = Mathf.Clamp(currentSanity, 0f, maxSanity);
            recipesBelowThresholdCount = Mathf.Max(0, recipesBelowThresholdCount);
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref currentHealth);
            serializer.SerializeValue(ref maxHealth);
            serializer.SerializeValue(ref currentStamina);
            serializer.SerializeValue(ref maxStamina);
            serializer.SerializeValue(ref currentHunger);
            serializer.SerializeValue(ref maxHunger);
            serializer.SerializeValue(ref currentThirst);
            serializer.SerializeValue(ref maxThirst);
            serializer.SerializeValue(ref currentSanity);
            serializer.SerializeValue(ref maxSanity);
            serializer.SerializeValue(ref isInfected);
            serializer.SerializeValue(ref isInAcidRain);
            serializer.SerializeValue(ref recipesBelowThresholdCount);
        }

        public bool Equals(SurvivalStatsData other)
        {
            return Mathf.Approximately(currentHealth, other.currentHealth)
                && Mathf.Approximately(maxHealth, other.maxHealth)
                && Mathf.Approximately(currentStamina, other.currentStamina)
                && Mathf.Approximately(maxStamina, other.maxStamina)
                && Mathf.Approximately(currentHunger, other.currentHunger)
                && Mathf.Approximately(maxHunger, other.maxHunger)
                && Mathf.Approximately(currentThirst, other.currentThirst)
                && Mathf.Approximately(maxThirst, other.maxThirst)
                && Mathf.Approximately(currentSanity, other.currentSanity)
                && Mathf.Approximately(maxSanity, other.maxSanity)
                && isInfected == other.isInfected
                && isInAcidRain == other.isInAcidRain
                && recipesBelowThresholdCount == other.recipesBelowThresholdCount;
        }

        public override bool Equals(object obj)
        {
            return obj is SurvivalStatsData other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = currentHealth.GetHashCode();
                hash = (hash * 397) ^ currentStamina.GetHashCode();
                hash = (hash * 397) ^ currentHunger.GetHashCode();
                hash = (hash * 397) ^ currentThirst.GetHashCode();
                hash = (hash * 397) ^ currentSanity.GetHashCode();
                hash = (hash * 397) ^ isInfected.GetHashCode();
                hash = (hash * 397) ^ isInAcidRain.GetHashCode();
                hash = (hash * 397) ^ recipesBelowThresholdCount;
                return hash;
            }
        }

        public static bool operator ==(SurvivalStatsData left, SurvivalStatsData right) => left.Equals(right);
        public static bool operator !=(SurvivalStatsData left, SurvivalStatsData right) => !left.Equals(right);
    }
}
