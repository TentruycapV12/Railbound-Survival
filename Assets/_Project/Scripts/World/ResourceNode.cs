using UnityEngine;
using TrainSimulator.Core;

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

        public ResourceNodeData Data => data;
        public float CurrentHealth => currentHealth;
        public float MaxHealth => data != null ? data.maxHealth : 75f;
        public bool IsDepleted => isDepleted;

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

        public bool TakeHarvestHit(ToolItemData tool, out ResourceType yieldedType, out int yieldedAmount)
        {
            yieldedType = data != null ? data.resourceType : ResourceType.Wood;
            yieldedAmount = 0;

            if (isDepleted || data == null || tool == null) return false;

            bool matchesWood = data.resourceType == ResourceType.Wood && tool.canHarvestWood;
            bool matchesOre = data.resourceType != ResourceType.Wood && tool.canHarvestOre;

            float dmg = (matchesWood || matchesOre) ? tool.harvestPower : tool.harvestPower * 0.25f;
            if (!matchesWood && !matchesOre)
            {
                string needed = data.resourceType == ResourceType.Wood ? "Axe" : "Pickaxe";
                EventBus.RaiseNotification($"Use {needed} for faster {data.nodeName} harvesting!");
            }

            currentHealth = Mathf.Max(0f, currentHealth - dmg);
            shakeTimer = 0.16f;

            if (currentHealth <= 0f)
            {
                isDepleted = true;
                yieldedAmount = data.yieldAmount;
                DepleteVisual();
                return true;
            }

            return true;
        }

        private void DepleteVisual()
        {
            if (nodeCollider != null) nodeCollider.enabled = false;
            Collider[] allCols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < allCols.Length; i++)
            {
                if (allCols[i] != null) allCols[i].enabled = false;
            }
            // Shrink visual into a low stump / rubble pile
            visualRoot.localScale = new Vector3(visualRoot.localScale.x, visualRoot.localScale.y * 0.15f, visualRoot.localScale.z);
        }
    }
}
