using System.Collections.Generic;
using UnityEngine;
using TrainSimulator.Core;
using TrainSimulator.Network;

namespace TrainSimulator.World
{
    public class ResourceNode : MonoBehaviour
    {
        [SerializeField] private ResourceNodeData data;
        [SerializeField] private float currentHealth = 75f;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Collider nodeCollider;

        private bool isDepleted = false;
        private Vector3 baseLocalPos;
        private float shakeTimer = 0f;

        // Every node on this machine by its position key, plus the keys the host has
        // reported as depleted (a node may be generated after that report arrives).
        private static readonly Dictionary<int, ResourceNode> nodesByKey = new Dictionary<int, ResourceNode>();
        private static readonly HashSet<int> knownDepletedKeys = new HashSet<int>();

        public ResourceNodeData Data => data;
        public float CurrentHealth => currentHealth;
        public float MaxHealth => data != null ? data.maxHealth : 75f;
        public bool IsDepleted => isDepleted;

        /// <summary>Identifier shared by every machine for this node (derived from its position).</summary>
        public int NetKey { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            nodesByKey.Clear();
            knownDepletedKeys.Clear();
        }

        /// <summary>Forgets which nodes were harvested (called when a run starts or restarts).</summary>
        public static void ResetKnownState()
        {
            knownDepletedKeys.Clear();
        }

        public static bool TryGetByKey(int key, out ResourceNode node)
        {
            return nodesByKey.TryGetValue(key, out node) && node != null;
        }

        /// <summary>Keys of all nodes depleted so far (sent to players who join late).</summary>
        public static int[] GetDepletedKeys()
        {
            int[] keys = new int[knownDepletedKeys.Count];
            knownDepletedKeys.CopyTo(keys);
            return keys;
        }

        /// <summary>
        /// Client side: remember that a node is gone, and flatten it now if it already exists here.
        /// </summary>
        public static void MarkDepletedByKey(int key)
        {
            knownDepletedKeys.Add(key);
            if (TryGetByKey(key, out ResourceNode node)) node.ApplyNetworkState(0f, true);
        }

        public void Initialize(ResourceNodeData nodeData)
        {
            data = nodeData;
            currentHealth = MaxHealth;
        }

        private void Awake()
        {
            if (nodeCollider == null) nodeCollider = GetComponent<Collider>();
            if (visualRoot == null) visualRoot = transform;
            baseLocalPos = visualRoot.localPosition;
            if (data != null) currentHealth = data.maxHealth;

            RegisterNetKey();
        }

        /// <summary>
        /// Derives this node's shared key from its current position and makes it findable by that key.
        /// </summary>
        public void RegisterNetKey()
        {
            NetKey = NetKeys.PositionKey(transform.position);
            nodesByKey[NetKey] = this;
        }

        private void Start()
        {
            // The host may have reported this node as harvested before it was generated here.
            if (!isDepleted && knownDepletedKeys.Contains(NetKey))
            {
                ApplyNetworkState(0f, true);
            }
        }

        private void OnDestroy()
        {
            if (nodesByKey.TryGetValue(NetKey, out ResourceNode registered) && registered == this)
            {
                nodesByKey.Remove(NetKey);
            }
        }

        private void Update()
        {
            if (shakeTimer > 0f)
            {
                shakeTimer -= Time.deltaTime;
                Vector3 offset = new Vector3(
                    Mathf.Sin(Time.time * 55f) * 0.05f,
                    0f,
                    Mathf.Cos(Time.time * 48f) * 0.05f
                );
                visualRoot.localPosition = baseLocalPos + offset;
                if (shakeTimer <= 0f)
                {
                    visualRoot.localPosition = baseLocalPos;
                }
            }
        }

        public string GetPrompt()
        {
            if (isDepleted || data == null) return string.Empty;
            string toolHint = data.preferredTool == ToolType.Axe ? "Axe" : "Pickaxe";
            return $"[LMB ({toolHint})] Harvest {data.nodeName} ({Mathf.CeilToInt(currentHealth)}/{Mathf.CeilToInt(MaxHealth)})";
        }

        /// <summary>
        /// Damage one swing of this tool deals to the node (full power with the right tool,
        /// a quarter otherwise). Tells the player when they use the wrong tool.
        /// </summary>
        public float ComputeHarvestDamage(ToolItemData tool)
        {
            if (data == null || tool == null) return 0f;

            bool matchesWood = data.resourceType == ResourceType.Wood && tool.canHarvestWood;
            bool matchesOre = data.resourceType != ResourceType.Wood && tool.canHarvestOre;
            if (!matchesWood && !matchesOre)
            {
                string needed = data.resourceType == ResourceType.Wood ? "Axe" : "Pickaxe";
                EventBus.RaiseNotification($"Use {needed} for faster {data.nodeName} harvesting!");
                return tool.harvestPower * 0.25f;
            }
            return tool.harvestPower;
        }

        /// <summary>
        /// Authority only: removes health and reports the yield when the node breaks.
        /// Returns false if the node could not be hit.
        /// </summary>
        public bool ApplyHarvestDamage(float damage, out ResourceType yieldedType, out int yieldedAmount)
        {
            yieldedType = data != null ? data.resourceType : ResourceType.Wood;
            yieldedAmount = 0;
            if (isDepleted || data == null) return false;

            currentHealth = Mathf.Max(0f, currentHealth - Mathf.Max(0f, damage));
            shakeTimer = 0.16f;

            if (currentHealth <= 0f)
            {
                isDepleted = true;
                yieldedAmount = data.yieldAmount;
                knownDepletedKeys.Add(NetKey);
                DepleteVisual();
            }
            return true;
        }

        /// <summary>Offline / host path: one swing, applied immediately.</summary>
        public bool TakeHarvestHit(ToolItemData tool, out ResourceType yieldedType, out int yieldedAmount)
        {
            yieldedType = data != null ? data.resourceType : ResourceType.Wood;
            yieldedAmount = 0;

            if (isDepleted || data == null || tool == null) return false;

            float dmg = ComputeHarvestDamage(tool);
            return ApplyHarvestDamage(dmg, out yieldedType, out yieldedAmount);
        }

        /// <summary>Shake the node right away on the machine that swung, before the host answers.</summary>
        public void PlayHitFeedback()
        {
            if (!isDepleted) shakeTimer = 0.16f;
        }

        /// <summary>Client side: adopt the host's health for this node.</summary>
        public void ApplyNetworkState(float health, bool depleted)
        {
            if (isDepleted) return;

            currentHealth = Mathf.Clamp(health, 0f, MaxHealth);
            shakeTimer = 0.16f;
            if (depleted)
            {
                isDepleted = true;
                currentHealth = 0f;
                knownDepletedKeys.Add(NetKey);
                DepleteVisual();
            }
        }

        private void DepleteVisual()
        {
            if (nodeCollider != null) nodeCollider.enabled = false;
            Collider[] allCols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < allCols.Length; i++)
            {
                if (allCols[i] != null) allCols[i].enabled = false;
            }
            if (visualRoot == null) visualRoot = transform;
            // Shrink visual into a low stump / rubble pile
            visualRoot.localScale = new Vector3(visualRoot.localScale.x, visualRoot.localScale.y * 0.15f, visualRoot.localScale.z);
        }
    }
}
