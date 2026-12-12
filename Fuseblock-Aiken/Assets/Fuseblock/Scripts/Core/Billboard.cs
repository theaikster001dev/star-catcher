using UnityEngine;

namespace Fuseblock
{
    /// <summary>Turns a label or icon to face the player.</summary>
    public class Billboard : MonoBehaviour
    {
        public bool stayUpright = true;

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 forward = transform.position - cam.transform.position;
            if (stayUpright) forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(forward);
        }
    }
}
