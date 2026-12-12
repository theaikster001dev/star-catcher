using System;
using UnityEngine;

namespace Fuseblock
{
    [Serializable]
    public struct ItemAmount
    {
        public ItemDefinition item;
        [Min(1)] public int count;
    }

    /// <summary>One processing step. Edit these assets to change costs and times.</summary>
    [CreateAssetMenu(menuName = "Fuseblock/Recipe")]
    public class RecipeDefinition : ScriptableObject
    {
        public StationKind station;
        public ItemAmount[] inputs;
        public ItemAmount output;
        [Min(0.1f)] public float seconds = 3f;
        [Tooltip("What the station says while working, for example 'Smelting iron'.")]
        public string workingText = "Working";
    }
}
