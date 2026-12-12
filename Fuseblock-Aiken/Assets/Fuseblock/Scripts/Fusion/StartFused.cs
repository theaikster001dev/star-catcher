using UnityEngine;

namespace Fuseblock
{
    /// <summary>Fuses a part to a point when the scene starts. Used by the small fusion test scene.</summary>
    public class StartFused : MonoBehaviour
    {
        public FusePart part;
        public AttachPoint point;

        void Start()
        {
            if (!part.TryFuseTo(point, out string why)) Debug.LogWarning("Could not start fused: " + why, this);
        }
    }
}
