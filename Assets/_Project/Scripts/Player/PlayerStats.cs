using System;
using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Network;
using TrainSimulator.Train;

namespace TrainSimulator.Player
{
    public class PlayerStats : MonoBehaviour
    {
        [SerializeField] private GameBalanceConfig config;

        [Header("Runtime Stats")]
        [SerializeField] private float health = 100f;
        [SerializeField] private float stamina = 100f;
        [SerializeField] private float hunger = 100f;
        [SerializeField] private float sanity = 100f;

        private TimeManager timeManager;
        private SanityLightZone[] lightZones;

        public float Health => health;
        public float MaxHealth => config != null ? config.maxHealth : 100f;
        public float Stamina => stamina;
        public float MaxStamina => config != null ? config.maxStamina : 100f;
        public float Hunger => hunger;
        public float MaxHunger => config != null ? config.maxHunger : 100f;
        public float Sanity => sanity;
        public float MaxSanity => config != null ? config.maxSanity : 100f;

        public float MoveSpeedMultiplier => hunger < 20f ? 0.75f : 1.0f;

        /// <summary>True between dying and respawning in a co-op session.</summary>
        public bool IsDead { get; private set; }

        /// <summary>Raised on the owning machine when this player dies in a co-op session.</summary>
        public event Action Died;

        /// <summary>
        /// Set on the host for the copies of other players: damage is forwarded to the
        /// machine that owns the player instead of being applied to the local copy.
        /// </summary>
        public Action<float> RemoteDamageRouter { get; set; }

        public void Initialize(GameBalanceConfig balanceConfig)
        {
            config = balanceConfig;
            health = MaxHealth;
            stamina = MaxStamina;
            hunger = MaxHunger;
            sanity = MaxSanity;
        }

        private void Awake()
        {
            PlayerRegistry.Register(this);
        }

        private void OnDestroy()
        {
            PlayerRegistry.Unregister(this);
        }

        private void Start()
        {
            timeManager = FindObjectOfType<TimeManager>();
            lightZones = FindObjectsOfType<SanityLightZone>();
            EventBus.RaisePlayerStatsChanged(health, stamina, hunger, sanity);
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;
            if (IsDead || NetSession.IsInLobby) return;

            float dt = Time.deltaTime;

            // Hunger drain (100 -> 0 in 12 min)
            float hungerDrain = config != null ? config.hungerDrainPerSecond : (100f / 720f);
            hunger = Mathf.Max(0f, hunger - hungerDrain * dt);

            // Starvation / passive regen
            if (hunger < 20f)
            {
                float starveDmg = config != null ? config.starvationHealthDrainPerSec : 2f;
                health = Mathf.Max(0f, health - starveDmg * dt);
                if (health <= 0f)
                {
                    HandleDeath("Starved to death.");
                    return;
                }
            }
            else if (hunger > 70f && sanity > 50f && health < MaxHealth)
            {
                float regen = config != null ? config.healthRegenPerSec : 1.5f;
                health = Mathf.Min(MaxHealth, health + regen * dt);
            }

            // Sanity dynamics (Night + Dark vs Near Train Warm Light)
            bool isNight = timeManager != null && timeManager.IsNight;
            bool nearLight = IsNearWarmLight();

            if (nearLight)
            {
                float sRegen = config != null ? config.sanityRegenNearLightPerSec : 7.0f;
                sanity = Mathf.Min(MaxSanity, sanity + sRegen * dt);
            }
            else if (isNight)
            {
                float sDrain = config != null ? config.sanityDrainNightDarkPerSec : 3.5f;
                sanity = Mathf.Max(0f, sanity - sDrain * dt);
            }

            EventBus.RaisePlayerStatsChanged(health, stamina, hunger, sanity);
        }

        private bool IsNearWarmLight()
        {
            if (lightZones == null || lightZones.Length == 0)
            {
                lightZones = FindObjectsOfType<SanityLightZone>();
            }
            foreach (var zone in lightZones)
            {
                if (zone == null) continue;
                float dist = Vector3.Distance(transform.position, zone.transform.position);
                if (dist <= zone.Radius) return true;
            }
            return false;
        }

        public bool ConsumeStamina(float amount)
        {
            if (stamina < amount) return false;
            stamina = Mathf.Max(0f, stamina - amount);
            return true;
        }

        public void DrainStaminaContinuous(float ratePerSec, float dt)
        {
            stamina = Mathf.Max(0f, stamina - ratePerSec * dt);
        }

        public void RegenStamina(float dt)
        {
            float rate = config != null ? config.staminaRegenPerSec : 20f;
            stamina = Mathf.Min(MaxStamina, stamina + rate * dt);
        }

        public void TakeDamage(float amount)
        {
            if (RemoteDamageRouter != null)
            {
                RemoteDamageRouter(amount);
                return;
            }
            if (IsDead) return;

            health = Mathf.Max(0f, health - amount);
            EventBus.RaisePlayerStatsChanged(health, stamina, hunger, sanity);
            if (health <= 0f)
            {
                HandleDeath("Player died.");
            }
        }

        /// <summary>
        /// Offline a dead player ends the run. In co-op the crew keeps going: the player is
        /// marked dead and the owner respawns them on the train (see NetworkPlayerController).
        /// </summary>
        private void HandleDeath(string reason)
        {
            if (NetSession.IsOnline)
            {
                if (IsDead) return;
                IsDead = true;
                health = 0f;
                EventBus.RaisePlayerStatsChanged(health, stamina, hunger, sanity);
                Died?.Invoke();
            }
            else
            {
                EventBus.RaiseGameOver(reason);
            }
        }

        /// <summary>Marks a remote copy as dead/alive so enemies on the host ignore or target it.</summary>
        public void SetDeadRemote(bool dead)
        {
            IsDead = dead;
        }

        /// <summary>Brings a dead co-op player back with partial stats.</summary>
        public void Revive(float healthFraction = 0.5f, float minHunger = 50f)
        {
            IsDead = false;
            health = Mathf.Clamp(MaxHealth * healthFraction, 1f, MaxHealth);
            hunger = Mathf.Max(hunger, Mathf.Min(MaxHunger, minHunger));
            stamina = MaxStamina;
            sanity = Mathf.Max(sanity, MaxSanity * 0.5f);
            EventBus.RaisePlayerStatsChanged(health, stamina, hunger, sanity);
        }

        public void Heal(float amount)
        {
            health = Mathf.Min(MaxHealth, health + amount);
            EventBus.RaisePlayerStatsChanged(health, stamina, hunger, sanity);
        }

        public void RestoreHunger(float amount)
        {
            hunger = Mathf.Min(MaxHunger, hunger + amount);
            EventBus.RaisePlayerStatsChanged(health, stamina, hunger, sanity);
        }
    }
}
