using UnityEngine;

namespace TrainSimulator.Core
{
    [CreateAssetMenu(fileName = "NewResourceNode", menuName = "TrainSimulator/Resource Node Data")]
    public class ResourceNodeData : ScriptableObject
    {
        public string nodeName;
        public ResourceType resourceType;
        public float maxHealth = 75f;
        public int yieldAmount = 3;
        public ToolType preferredTool = ToolType.Axe;
        public bool requiresPreferredTool = true;
    }
}
