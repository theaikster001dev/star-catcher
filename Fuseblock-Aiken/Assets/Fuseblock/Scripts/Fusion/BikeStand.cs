using System.Collections;
using UnityEngine;

namespace Fuseblock
{
    /// <summary>Holds a frame still while parts are fused to it, then lets the finished bicycle go.</summary>
    public class BikeStand : AimTarget
    {
        public AttachPoint framePoint;
        [Tooltip("Where the bicycle rolls to when it is released.")]
        public Transform exitPose;
        public Bicycle bicyclePrefab;
        public float releaseSeconds = 0.9f;

        public FusePart Frame => framePoint.Occupant;
        public bool IsComplete => Frame != null && Frame.AllPointsFilled;
        public Bicycle LastReleased { get; private set; }

        public override void Describe(PlayerHands hands, PromptList prompts)
        {
            if (IsComplete) prompts.Add(PromptKey.Interact, "Release the bicycle");
            else if (Frame == null) prompts.Info("Bicycle stand: needs a frame", framePoint.expectedItem != null ? framePoint.expectedItem.icon : null);
            else prompts.Info("Aim at a floating icon to see what is missing");
        }

        public override void Interact(PlayerHands hands) { if (IsComplete) Release(); }

        public void Release()
        {
            if (!IsComplete) return;
            foreach (var p in Frame.points) if (p.Occupant.IsSnapping) return;

            var frame = Frame;
            var bike = Instantiate(bicyclePrefab, frame.transform.position, frame.transform.rotation);
            bike.name = "Bicycle";
            bike.Adopt(frame);
            LastReleased = bike;
            GameAudio.PlayAt(GameAudio.Instance.detach, frame.transform.position);
            StartCoroutine(RollOff(bike));
        }

        IEnumerator RollOff(Bicycle bike)
        {
            Vector3 fromPos = bike.transform.position;
            Quaternion fromRot = bike.transform.rotation;
            for (float t = 0f; t < releaseSeconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / releaseSeconds);
                Vector3 pos = Vector3.Lerp(fromPos, exitPose.position, k);
                pos.y += Mathf.Sin(k * Mathf.PI) * 0.35f;
                bike.transform.SetPositionAndRotation(pos, Quaternion.Slerp(fromRot, exitPose.rotation, k));
                yield return null;
            }
            bike.transform.SetPositionAndRotation(exitPose.position, exitPose.rotation);
            bike.MakeReady();
            GameAudio.PlayAt(GameAudio.Instance.putDown, exitPose.position);
            PlayerHands.Instance.hud.Banner("Ready to ride", "Walk up to your bicycle and press E");
        }
    }
}
