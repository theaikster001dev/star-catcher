using System;
using UnityEngine;

namespace Fuseblock
{
    /// <summary>
    /// The heart of the game. Works out what the crosshair is on, carries one part at a time,
    /// shows the ghost preview, and fuses or detaches parts.
    /// </summary>
    public class PlayerHands : MonoBehaviour
    {
        public static PlayerHands Instance { get; private set; }

        public GameInput input;
        public Satchel satchel;
        public Hud hud;
        public GhostPreview ghost;
        public Transform handAnchor;
        public Transform toolModel;
        public BurstEffect fuseEffect;
        public BurstEffect completeEffect;
        public LayerMask aimMask = ~0;
        public float reach = 3.8f;
        [Tooltip("Held things are drawn smaller but closer. They look the same size, and do not poke into benches.")]
        public float handCloseness = 0.36f;
        [Tooltip("How near the crosshair must be to a thin part, such as a frame tube, to pick it up.")]
        public float aimHelp = 0.14f;
        public LayerMask partMask = 1 << 8;

        public FusePart Held { get; private set; }
        public Transform Eye => motor.eye.transform;
        public Vector3 AimPoint { get; private set; }
        /// <summary>The point the ghost is showing, if any.</summary>
        public AttachPoint Target { get; private set; }

        public event Action<FusePart, AttachPoint> Fused;
        public event Action<string> Refused;

        readonly PromptList prompts = new PromptList();
        PlayerMotor motor;
        float nextUse, shake, swing;

        void Awake()
        {
            Instance = this;
            motor = GetComponent<PlayerMotor>();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            prompts.Clear();
            Target = null;
            bool active = GameState.Instance.Mode == PlayMode.Walking;
            if (active)
            {
                var ray = new Ray(Eye.position, Eye.forward);
                bool hasHit = Physics.Raycast(ray, out RaycastHit hit, reach, aimMask, QueryTriggerInteraction.Ignore);
                AimPoint = hasHit ? hit.point : ray.GetPoint(reach);
                if (Held != null) WhileCarrying(ray, hasHit, hit);
                else WhileEmpty(ray, hasHit, hit);
            }
            if (Target == null) ghost.Hide();
            if (GameState.Instance.Mode != PlayMode.Walking) prompts.Clear();
            hud.ShowPrompts(prompts);
        }

        bool Pressed(UnityEngine.InputSystem.InputAction action) =>
            !GameState.Instance.JustChanged && action.WasPressedThisFrame();

        // ---------- carrying a part ----------

        void WhileCarrying(Ray ray, bool hasHit, RaycastHit hit)
        {
            AttachPoint best = null, nearestWrong = null;
            float bestScore = 1f, wrongScore = 0.3f;
            string wrongReason = null;

            foreach (var point in AttachPoint.All)
            {
                if (point.Host != null && point.Host.Root == Held) continue;
                float miss = MissDistance(ray, point.TargetPosition);
                if (miss < 0f) continue;
                if (point.CanAccept(Held, out string reason))
                {
                    // Nearest to the crosshair wins, so the player chooses between the two axles by aiming.
                    float score = miss / point.snapRadius;
                    if (score < bestScore) { bestScore = score; best = point; }
                }
                else if (miss < wrongScore) { wrongScore = miss; nearestWrong = point; wrongReason = reason; }
            }

            // Aiming right at a filled point means the player wants that one, not its neighbour.
            if (best != null && nearestWrong != null && !nearestWrong.IsEmpty && nearestWrong.expects == best.expects
                && nearestWrong.Host == best.Host && wrongScore < bestScore * best.snapRadius) best = null;

            FusePart looked = hasHit ? hit.collider.GetComponentInParent<FusePart>() : null;

            if (best != null)
            {
                Target = best;
                ghost.Show(Held, best);
                prompts.Add(PromptKey.Use, "Fuse " + Held.DisplayName.ToLower() + " to " + best.pointName.ToLower());
                if (Pressed(input.Use)) { FuseHeld(best); return; }
            }
            else if (TryFindReverse(looked, out AttachPoint mine))
            {
                prompts.Add(PromptKey.Use, "Fuse " + looked.DisplayName.ToLower() + " onto this " + Held.DisplayName.ToLower());
                if (Pressed(input.Use)) { FuseLooseOntoHeld(looked.Root, mine); return; }
            }
            else
            {
                if (wrongReason == null && looked != null)
                    wrongReason = Held.DisplayName + " does not fit there";
                if (wrongReason != null)
                {
                    prompts.Warn(wrongReason);
                    if (Pressed(input.Use)) Refuse(wrongReason);
                }
                else if (hasHit)
                {
                    var target = hit.collider.GetComponentInParent<AimTarget>();
                    if (target != null && !(target is GatherNode) && !(target is BikeStand))
                    {
                        target.Describe(this, prompts);
                        if (Pressed(input.Use) && target.UsableWhileCarrying) target.Use(this);
                        if (Pressed(input.Interact)) { target.Interact(this); return; }
                    }
                }
            }

            prompts.Add(PromptKey.PutDown, "Put down");
            if (Pressed(input.PutDown)) PutDownHeld();
        }

        /// <summary>How far the crosshair line passes from a position, or -1 if it is out of reach.</summary>
        float MissDistance(Ray ray, Vector3 position)
        {
            float along = Vector3.Dot(position - ray.origin, ray.direction);
            if (along < 0.2f || along > reach) return -1f;
            return Vector3.Distance(position, ray.GetPoint(along));
        }

        /// <summary>Holding a rim and looking at a loose tyre also works: the tyre jumps onto the rim.</summary>
        bool TryFindReverse(FusePart looked, out AttachPoint mine)
        {
            mine = null;
            if (looked == null || Held.pointsNeedStand) return false;
            var root = looked.Root;
            if (root.State != PartState.Loose && root.State != PartState.Displayed) return false;
            foreach (var p in Held.points)
                if (p.CanAccept(root, out _)) { mine = p; return true; }
            return false;
        }

        void FuseHeld(AttachPoint point)
        {
            var part = Held;
            if (!part.TryFuseTo(point, out string reason, () => OnSeated(part, point))) { Refuse(reason); return; }
            Held = null;
            Target = null;
        }

        void FuseLooseOntoHeld(FusePart part, AttachPoint point)
        {
            if (!part.TryFuseTo(point, out string reason, () => OnSeated(part, point))) { Refuse(reason); return; }
            foreach (var c in Held.GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        void OnSeated(FusePart part, AttachPoint point)
        {
            var audio = GameAudio.Instance;
            GameAudio.PlayAt(audio.fuse, part.transform.position, 1f, 0.03f);
            Instantiate(fuseEffect, point.TargetPosition, Quaternion.identity);
            var host = point.Host;
            if (host != null && host.AllPointsFilled)
            {
                if (host.pointsNeedStand)
                {
                    Instantiate(completeEffect, host.transform.position + Vector3.up * 0.6f, Quaternion.identity);
                    GameAudio.PlayFlat(audio.complete, 0.9f);
                    hud.Banner("Bicycle complete!", "Look at it and press E to release it from the stand");
                }
                else if (host.itemWhenFilled != null)
                    hud.Toast(host.itemWhenFilled.displayName + " made", host.itemWhenFilled.icon);
            }
            Fused?.Invoke(part, point);
        }

        /// <summary>A refused fusion never drops or uses up the part. It just shakes in the hand.</summary>
        void Refuse(string reason)
        {
            shake = 1f;
            GameAudio.PlayFlat(GameAudio.Instance.reject, 0.6f);
            Refused?.Invoke(reason);
        }

        void PutDownHeld()
        {
            var part = Held;
            var ray = new Ray(Eye.position, Eye.forward);
            Quaternion facing = Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * Quaternion.Euler(part.restEuler);
            Vector3 place;
            if (Physics.Raycast(ray, out RaycastHit hit, 2.8f, aimMask, QueryTriggerInteraction.Ignore))
                place = hit.normal.y > 0.5f
                    ? hit.point + Vector3.up * (part.restHeight + 0.03f)
                    : hit.point + hit.normal * 0.6f + Vector3.up * 0.1f;
            else place = ray.GetPoint(1.4f);

            Held = null;
            part.PutDown(place, facing);
            GameAudio.PlayAt(GameAudio.Instance.putDown, place, 0.8f);
        }

        // ---------- empty hands ----------

        void WhileEmpty(Ray ray, bool hasHit, RaycastHit hit)
        {
            FusePart part = hasHit ? hit.collider.GetComponentInParent<FusePart>() : null;
            if (part != null && part.Root.State != PartState.Riding) { LookAtPart(ray, part, hit.distance); return; }

            var target = hasHit ? hit.collider.GetComponentInParent<AimTarget>() : null;

            // Frames and rims are full of gaps, so a near miss still counts as aiming at the part.
            if (part == null && !(target is GatherNode) && !(target is MaterialTray)
                && Physics.SphereCast(ray, aimHelp, out RaycastHit near, reach, partMask, QueryTriggerInteraction.Ignore)
                && (!hasHit || near.distance < hit.distance + 0.1f))
            {
                var close = near.collider.GetComponentInParent<FusePart>();
                if (close != null && close.Root.State != PartState.Riding)
                {
                    LookAtPart(ray, close, near.distance);
                    if (target is Station station && Held == null)
                    {
                        prompts.Add(PromptKey.Interact, "Use " + station.stationName.ToLower());
                        if (Pressed(input.Interact)) station.Interact(this);
                    }
                    return;
                }
                if (close != null) target = close.GetComponentInParent<AimTarget>();
            }

            // An empty point can float in open space inside the frame, so check those before the wall behind.
            if (DescribeEmptyPoint(ray, hasHit ? hit.distance : reach)) return;
            if (target == null) return;
            target.Describe(this, prompts);
            bool use = Pressed(input.Use) || (target.UseRepeats && input.Use.IsPressed() && !GameState.Instance.JustChanged);
            if (use && Time.time >= nextUse) { nextUse = Time.time + 0.3f; target.Use(this); }
            if (Pressed(input.Interact)) target.Interact(this);
        }

        void LookAtPart(Ray ray, FusePart part, float distance)
        {
            var root = part.Root;
            if (root.State == PartState.Loose || root.State == PartState.Displayed)
            {
                prompts.Add(PromptKey.Use, "Pick up " + root.DisplayName.ToLower());
                if (Pressed(input.Use)) Take(root, GameAudio.Instance.pickUp);
                return;
            }
            if (!root.IsOnStand) return;

            var stand = root.AttachedTo.GetComponentInParent<BikeStand>();
            if (stand != null && stand.IsComplete)
            {
                prompts.Add(PromptKey.Interact, "Release the bicycle");
                if (Pressed(input.Interact)) { stand.Release(); return; }
            }

            // A tyre on a rim on the frame: the piece to remove is the whole wheel.
            var piece = part;
            while (piece != root && piece.AttachedTo.Host != root) piece = piece.AttachedTo.Host;

            if (piece != root)
            {
                prompts.Add(PromptKey.Detach, "Detach " + piece.DisplayName.ToLower() + " from " + piece.AttachedTo.pointName.ToLower());
                if (Pressed(input.Detach)) Take(piece, GameAudio.Instance.detach);
            }
            else
            {
                if (DescribeEmptyPoint(ray, distance + 0.3f)) return;
                if (root.AllPointsFilled) return;
                if (root.HasAnythingAttached) prompts.Info(root.DisplayName + " on the stand");
                else
                {
                    prompts.Add(PromptKey.Detach, "Lift the frame off the stand");
                    if (Pressed(input.Detach)) Take(root, GameAudio.Instance.detach);
                }
            }
        }

        bool DescribeEmptyPoint(Ray ray, float furthest)
        {
            AttachPoint best = null;
            float bestMiss = 0.17f;
            foreach (var p in AttachPoint.All)
            {
                if (!p.IsEmpty || !p.HostIsReady) continue;
                float miss = MissDistance(ray, p.transform.position);
                if (miss < 0f || miss > bestMiss) continue;
                if (Vector3.Distance(ray.origin, p.transform.position) > furthest + 0.4f) continue;
                bestMiss = miss;
                best = p;
            }
            if (best == null) return false;
            prompts.Info(best.pointName + " needs a " + best.ExpectedName, best.expectedItem != null ? best.expectedItem.icon : null);
            return true;
        }

        void Take(FusePart part, AudioClip sound)
        {
            part.PickUp();
            Held = part;
            part.transform.SetParent(handAnchor, true);
            GameAudio.PlayAt(sound, Eye.position, 0.8f);
        }

        // ---------- what the hands look like ----------

        public void SwingTool() => swing = 1f;

        void LateUpdate()
        {
            shake = Mathf.Max(0f, shake - Time.deltaTime * 3.5f);
            swing = Mathf.Max(0f, swing - Time.deltaTime * 4.5f);

            if (Held != null)
            {
                var t = Held.transform;
                float k = 1f - Mathf.Exp(-16f * Time.deltaTime);
                Vector3 goal = (Held.holdPosition + Vector3.right * (Mathf.Sin(Time.time * 60f) * 0.04f * shake)) * handCloseness;
                // Lean the part towards the point it is about to join.
                if (Target != null) goal = Vector3.Lerp(goal, handAnchor.InverseTransformPoint(Target.TargetPosition) * handCloseness, 0.15f);
                t.localPosition = Vector3.Lerp(t.localPosition, goal, k);
                t.localRotation = Quaternion.Slerp(t.localRotation, Quaternion.Euler(Held.holdEuler), k);
                t.localScale = Vector3.Lerp(t.localScale, Vector3.one * (Held.holdScale * handCloseness), k);
            }

            bool showTool = Held == null && GameState.Instance.Mode == PlayMode.Walking;
            if (toolModel.gameObject.activeSelf != showTool) toolModel.gameObject.SetActive(showTool);
            if (showTool)
                toolModel.localRotation = Quaternion.Euler(Mathf.Sin(swing * Mathf.PI) * 55f, 0f, 0f);
        }
    }
}
