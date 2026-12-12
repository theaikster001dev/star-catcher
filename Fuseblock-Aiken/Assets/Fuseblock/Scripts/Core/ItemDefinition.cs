using UnityEngine;

namespace Fuseblock
{
    /// <summary>
    /// Describes one kind of thing in the game. Materials (ore, sand...) are counted in the satchel.
    /// Parts (frame, rim...) are real 3D objects the player carries.
    /// </summary>
    [CreateAssetMenu(menuName = "Fuseblock/Item")]
    public class ItemDefinition : ScriptableObject
    {
        public string displayName = "Item";
        public Sprite icon;
        [TextArea] public string description;

        [Header("Materials (counted in the satchel)")]
        [Tooltip("Small model shown on trays and inside machines.")]
        public GameObject displayModel;
        [Tooltip("Shown once, the first time the player gets this.")]
        [TextArea] public string firstTimeHint;

        [Header("Parts (carried in the hands)")]
        [Tooltip("Leave empty for materials. For parts, the prefab that gets built.")]
        public FusePart partPrefab;

        public bool IsPart => partPrefab != null;
    }
}
