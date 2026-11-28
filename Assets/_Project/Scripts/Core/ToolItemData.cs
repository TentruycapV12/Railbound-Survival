using UnityEngine;

namespace TrainSimulator.Core
{
    [CreateAssetMenu(fileName = "NewToolItem", menuName = "TrainSimulator/Tool Item Data")]
    public class ToolItemData : ScriptableObject
    {
        public ToolType toolType;
        public string displayName;
        public int tier = 1;
        public float damage = 20f;
        public float harvestPower = 25f;
        public float repairAmount = 25f;
        public float swingCooldown = 0.45f;
        public float range = 3.2f;
        public bool canHarvestWood;
        public bool canHarvestOre;
        public bool canRepairTrain;
        public bool isWeapon;
        public bool isRanged;
        public Color visualColor = new Color(0.7f, 0.7f, 0.75f);
    }
}
