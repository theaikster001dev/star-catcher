using System.Collections.Generic;
using UnityEngine;

namespace Fuseblock
{
    /// <summary>
    /// A named place where one type of part can be fused, such as "Front axle".
    /// The part ends up at this object's position, plus the local pose below.
    /// </summary>
    public class AttachPoint : MonoBehaviour
    {
        /// <summary>Every attachment point currently in the scene.</summary>
        public static readonly List<AttachPoint> All = new List<AttachPoint>();

        public string pointName = "Front axle";
        public PartType expects = PartType.Wheel;
        [Tooltip("Used for the icon and the name of the missing part.")]
        public ItemDefinition expectedItem;
        [Tooltip("Where the part sits, measured from this point.")]
        public Vector3 partLocalPosition;
        public Vector3 partLocalEuler;
        [Tooltip("How far the crosshair can be from the point and still snap. Bigger is easier.")]
        public float snapRadius = 0.5f;
        [Tooltip("Optional floating icon shown while the point is empty.")]
        public SpriteRenderer marker;

        /// <summary>The part this point belongs to. Empty for the bicycle stand.</summary>
        public FusePart Host { get; private set; }
        public FusePart Occupant { get; internal set; }

        public bool IsEmpty => Occupant == null;
        public Vector3 TargetPosition => transform.TransformPoint(partLocalPosition);
        public Quaternion TargetRotation => transform.rotation * Quaternion.Euler(partLocalEuler);
        public string ExpectedName => expectedItem != null ? expectedItem.displayName.ToLower() : expects.ToString().ToLower();

        void Awake() => Host = GetComponentInParent<FusePart>(true);
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Frame points only work while the frame is on the stand.</summary>
        public bool HostIsReady
        {
            get
            {
                if (Host == null) return true;
                if (Host.State == PartState.Riding) return false;
                return !Host.pointsNeedStand || Host.IsOnStand;
            }
        }

        /// <summary>Would this part fit here? If not, 'reason' says why in plain words.</summary>
        public bool CanAccept(FusePart part, out string reason)
        {
            reason = null;
            if (part == null) { reason = "Nothing to fuse"; return false; }
            if (Host == part) { reason = "A part cannot fuse to itself"; return false; }
            if (!IsEmpty)
            {
                reason = pointName + " already has a " + Occupant.DisplayName.ToLower();
                return false;
            }
            if (!HostIsReady)
            {
                reason = "Put the " + Host.DisplayName.ToLower() + " on the stand first";
                return false;
            }
            if (part.CurrentType != expects)
            {
                reason = part.CurrentType == PartType.Rim && expects == PartType.Wheel
                    ? "This rim needs a tyre before it fits the " + pointName.ToLower()
                    : part.CurrentType == PartType.Tyre && expects == PartType.Wheel
                        ? "Fuse this tyre to a rim first to make a wheel"
                        : pointName + " needs a " + ExpectedName + ", not a " + part.DisplayName.ToLower();
                return false;
            }
            return true;
        }

        void LateUpdate()
        {
            if (marker == null) return;
            var hands = PlayerHands.Instance;
            bool show = IsEmpty && HostIsReady && hands != null && hands.isActiveAndEnabled
                        && (Host == null || Host.State != PartState.Held)
                        && (hands.transform.position - transform.position).sqrMagnitude < 36f
                        && (hands.Held == null || hands.Held.CurrentType == expects);
            if (marker.enabled != show) marker.enabled = show;
            if (!show) return;
            float pulse = 1f + 0.15f * Mathf.Sin(Time.time * 5f);
            marker.transform.localScale = Vector3.one * (hands.Held != null ? 0.2f * pulse : 0.13f);
            marker.transform.rotation = Quaternion.LookRotation(marker.transform.position - hands.Eye.position);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = IsEmpty ? Color.cyan : Color.green;
            Gizmos.DrawWireSphere(transform.position, 0.06f);
        }
    }
}
