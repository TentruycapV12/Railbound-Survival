using System.Collections.Generic;
using UnityEngine;

namespace TrainSimulator.Core
{
    [CreateAssetMenu(fileName = "NewRecipe", menuName = "TrainSimulator/Crafting Recipe")]
    public class CraftingRecipeData : ScriptableObject
    {
        public string recipeId;
        public string displayName;
        public StationType stationType = StationType.Workbench;
        public int tierRequired = 1;
        public List<ResourceAmount> ingredients = new List<ResourceAmount>();
        public bool outputsResource;
        public ResourceType outputResource;
        public int outputResourceAmount = 1;
        public ToolItemData outputTool;
        public string description;
    }
}
