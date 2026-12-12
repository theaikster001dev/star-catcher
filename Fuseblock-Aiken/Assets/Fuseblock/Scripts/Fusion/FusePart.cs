using System;
using System.Collections;
using UnityEngine;

namespace Fuseblock
{
    public enum PartState
    {
        Loose,      // lying in the world with physics
        Displayed,  // resting still on a bench or crate
        Held,       // in the player's hands
        Fused,      // attached to an attachment point
        Riding      // the frame of a finished bicycle that has left the stand
    }

    /// <summary>A physical part that can be carried and fused to a matching attachment point.</summary>
    public class FusePart : MonoBehaviour
    {
        const float SnapSeconds = 0.14f;

        public ItemDefinition item;
        public PartType type;

        [Header("Parts that are built from other parts")]
        [Tooltip("What this becomes when all its points are filled. A rim with a tyre becomes a wheel.")]
        public PartType typeWhenFilled = PartType.None;
        public ItemDefinition itemWhenFilled;
        [Tooltip("Tick for the frame: its points only open up while it is on the stand.")]
        public bool pointsNeedStand;
        public AttachPoint[] points = new AttachPoint[0];

        [Header("How it looks in the hands and on the floor")]
        public Vector3 holdPosition = new Vector3(0.35f, -0.35f, 0.95f);
        public Vector3 holdEuler;
        public float holdScale = 0.8f;
        public Vector3 restEuler;
        public float restHeight = 0.1f;
        public float mass = 3f;

        public PartState State { get; private set; } = PartState.Loose;
        public AttachPoint AttachedTo { get; private set; }
        /// <summary>The bench slot this is resting on, if any.</summary>
        public Transform RestingOn { get; private set; }
        /// <summary>True while the short snap animation is still playing.</summary>
        public bool IsSnapping => snap != null;

        Rigidbody body;
        Coroutine snap;

        public bool AllPointsFilled
        {
            get
            {
                if (points.Length == 0) return false;
                foreach (var p in points) if (p.IsEmpty) return false;
                return true;
            }
        }

        public bool HasAnythingAttached
        {
            get
            {
                foreach (var p in points) if (!p.IsEmpty) return true;
                return false;
            }
        }

        bool ActsAsFilled => typeWhenFilled != PartType.None && AllPointsFilled;
        public PartType CurrentType => ActsAsFilled ? typeWhenFilled : type;
        public ItemDefinition CurrentItem => ActsAsFilled && itemWhenFilled != null ? itemWhenFilled : item;
        public string DisplayName => CurrentItem != null ? CurrentItem.displayName : CurrentType.ToString();
        public bool IsOnStand => State == PartState.Fused && AttachedTo != null && AttachedTo.Host == null;

        /// <summary>The outermost part this belongs to (itself when it is not attached to another part).</summary>
        public FusePart Root
        {
            get
            {
                var p = this;
                while (p.AttachedTo != null && p.AttachedTo.Host != null) p = p.AttachedTo.Host;
                return p;
            }
        }

        // ---------- moving between states ----------

        public void PickUp()
        {
            LeaveEverything();
            State = PartState.Held;
            RemoveBody();
            SetCollidersEnabled(false);
        }

        /// <summary>
        /// Fuse to a point. Nothing changes if the part does not fit, so a refused part is never lost.
        /// </summary>
        public bool TryFuseTo(AttachPoint point, out string reason, Action onSeated = null)
        {
            if (!point.CanAccept(this, out reason)) return false;

            LeaveEverything();
            RemoveBody();
            State = PartState.Fused;
            AttachedTo = point;
            point.Occupant = this;
            transform.SetParent(point.transform, true);
            SetCollidersEnabled(true);
            snap = StartCoroutine(SnapIntoPlace(point, onSeated));
            return true;
        }

        IEnumerator SnapIntoPlace(AttachPoint point, Action onSeated)
        {
            Vector3 fromPos = transform.localPosition, fromScale = transform.localScale;
            Quaternion fromRot = transform.localRotation, toRot = Quaternion.Euler(point.partLocalEuler);
            for (float t = 0f; t < SnapSeconds; t += Time.deltaTime)
            {
                float k = t / SnapSeconds;
                k *= k; // starts gently, arrives fast, so it lands with a clunk
                transform.localPosition = Vector3.Lerp(fromPos, point.partLocalPosition, k);
                transform.localRotation = Quaternion.Slerp(fromRot, toRot, k);
                transform.localScale = Vector3.Lerp(fromScale, Vector3.one, k);
                yield return null;
            }
            transform.localPosition = point.partLocalPosition;
            transform.localRotation = toRot;
            onSeated?.Invoke();

            // A tiny squash, then exactly full size again.
            for (float t = 0f; t < 0.16f; t += Time.deltaTime)
            {
                transform.localScale = Vector3.one * (1f + 0.07f * Mathf.Sin(t / 0.16f * Mathf.PI));
                yield return null;
            }
            transform.localScale = Vector3.one;
            snap = null;
        }

        /// <summary>Let go of the part so it lies in the world with normal physics.</summary>
        public void PutDown(Vector3 position, Quaternion rotation)
        {
            LeaveEverything();
            State = PartState.Loose;
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = Vector3.one;
            SetCollidersEnabled(true);
            AddBody();
        }

        /// <summary>Rest the part neatly on a bench slot, without physics.</summary>
        public void DisplayAt(Transform slot)
        {
            LeaveEverything();
            RemoveBody();
            State = PartState.Displayed;
            RestingOn = slot;
            transform.SetPositionAndRotation(slot.position, slot.rotation);
            transform.localScale = Vector3.one;
            SetCollidersEnabled(true);
        }

        /// <summary>Used when a finished bicycle leaves the stand.</summary>
        internal void BecomeRideable(Transform newParent)
        {
            LeaveEverything();
            State = PartState.Riding;
            transform.SetParent(newParent, true);
        }

        void LeaveEverything()
        {
            if (snap != null) { StopCoroutine(snap); snap = null; transform.localScale = Vector3.one; }
            if (AttachedTo != null) AttachedTo.Occupant = null;
            AttachedTo = null;
            RestingOn = null;
            transform.SetParent(null, true);
        }

        // ---------- physics helpers ----------

        void AddBody()
        {
            if (body != null) return;
            body = gameObject.AddComponent<Rigidbody>();
            body.mass = mass;
            body.linearDamping = 0.3f;
            body.angularDamping = 1.5f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        void RemoveBody()
        {
            if (body == null) return;
            body.isKinematic = true;
            Destroy(body);
            body = null;
        }

        void SetCollidersEnabled(bool on)
        {
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = on;
        }

        void FixedUpdate()
        {
            // Safety net: a part that falls out of the world comes back to the workshop.
            if (State != PartState.Loose || transform.position.y > -12f) return;
            var state = GameState.Instance;
            if (state == null || state.partRecoveryPoint == null) return;
            if (body != null) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            transform.position = state.partRecoveryPoint.position;
        }
    }
}
