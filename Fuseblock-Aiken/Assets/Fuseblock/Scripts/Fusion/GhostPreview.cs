using UnityEngine;

namespace Fuseblock
{
    /// <summary>A see-through copy of the held part, shown where it will end up.</summary>
    public class GhostPreview : MonoBehaviour
    {
        public Material ghostMaterial;

        Transform copyRoot;
        FusePart copiedPart;
        PartType copiedType;
        Material runtimeMaterial;

        public bool IsShowing => copyRoot != null && copyRoot.gameObject.activeSelf;
        public AttachPoint ShownAt { get; private set; }

        public void Show(FusePart part, AttachPoint point)
        {
            if (copiedPart != part || copiedType != part.CurrentType || copyRoot == null) Rebuild(part);
            if (!copyRoot.gameObject.activeSelf) copyRoot.gameObject.SetActive(true);
            ShownAt = point;
            copyRoot.SetPositionAndRotation(point.TargetPosition, point.TargetRotation);
            var c = ghostMaterial.GetColor("_BaseColor");
            c.a *= 0.75f + 0.25f * Mathf.Sin(Time.time * 7f);
            runtimeMaterial.SetColor("_BaseColor", c);
        }

        public void Hide()
        {
            ShownAt = null;
            if (copyRoot != null && copyRoot.gameObject.activeSelf) copyRoot.gameObject.SetActive(false);
        }

        void Rebuild(FusePart part)
        {
            if (copyRoot != null) Destroy(copyRoot.gameObject);
            if (runtimeMaterial == null) runtimeMaterial = new Material(ghostMaterial);
            copyRoot = new GameObject("Ghost preview").transform;
            copyRoot.SetParent(transform, false);
            copiedPart = part;
            copiedType = part.CurrentType;

            foreach (var filter in part.GetComponentsInChildren<MeshFilter>())
            {
                var source = filter.GetComponent<MeshRenderer>();
                if (source == null || !source.enabled) continue;
                var go = new GameObject("Ghost mesh");
                go.transform.SetParent(copyRoot, false);
                Matrix4x4 m = part.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                go.transform.localPosition = m.GetColumn(3);
                go.transform.localRotation = m.rotation;
                go.transform.localScale = m.lossyScale * 1.01f;
                go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                var mats = new Material[source.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = runtimeMaterial;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        void OnDestroy() { if (runtimeMaterial != null) Destroy(runtimeMaterial); }
    }
}
