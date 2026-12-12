using UnityEngine;

namespace Fuseblock
{
    /// <summary>A wall board that lists what a station can make. It reads the recipes, so it is always right.</summary>
    public class RecipeBoard : MonoBehaviour
    {
        public Station station;
        public RecipeView rowPrefab;
        public RectTransform rows;

        void Start()
        {
            foreach (var r in station.recipes) Instantiate(rowPrefab, rows).Bind(r);
        }
    }
}
