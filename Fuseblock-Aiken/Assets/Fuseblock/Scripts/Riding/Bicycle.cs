using UnityEngine;

namespace Fuseblock
{
    /// <summary>
    /// A friendly arcade bicycle that cannot fall over. It carries the very frame the player built,
    /// with every fused part still attached.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class Bicycle : AimTarget
    {
        [Header("Feel")]
        public float maxSpeed = 7.8f;
        public float acceleration = 3.2f;
        public float braking = 8f;
        public float coasting = 0.7f;
        public float reverseSpeed = 1.6f;
        [Tooltip("Steering angle when slow, in degrees.")]
        public float steerSlow = 38f;
        [Tooltip("Steering angle at top speed. Smaller is steadier.")]
        public float steerFast = 9f;
        public float steerResponse = 6f;
        public float leanAmount = 0.35f;

        [Header("Shape")]
        public float wheelRadius = 0.4f;
        public float frontAxleZ = 0.62f;
        public float rearAxleZ = -0.58f;
        public float pedalRatio = 2.2f;

        [Header("Links")]
        public Transform visual;
        public Transform riderEye;
        public AudioSource rollingLoop;
        public LayerMask groundMask = 1;

        CharacterController body;
        BikeFrame frame;
        Quaternion steerRest, crankRest;
        float steer, verticalSpeed, wheelAngle, crankAngle, pitch, lean, visualHeight;
        bool ready;
        PlayerMotor rider;

        public float Speed { get; private set; }
        public float SteerAngle => steer;
        public float WheelAngle => wheelAngle;
        public float ViewPitch => pitch;
        public float ViewLean => lean;
        public bool HasRider => rider != null;
        public bool IsReady => ready;
        public BikeFrame Frame => frame;

        float WheelBase => frontAxleZ - rearAxleZ;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            body.enabled = false;
        }

        /// <summary>Take over the finished frame. Nothing is swapped or rebuilt.</summary>
        public void Adopt(FusePart finishedFrame)
        {
            frame = finishedFrame.GetComponent<BikeFrame>();
            finishedFrame.BecomeRideable(visual);
            frame.transform.localPosition = Vector3.zero;
            frame.transform.localRotation = Quaternion.identity;
            steerRest = frame.steerPivot.localRotation;
            crankRest = frame.crank.localRotation;
        }

        public void MakeReady()
        {
            body.enabled = true;
            visualHeight = transform.position.y;
            ready = true;
        }

        public override void Describe(PlayerHands hands, PromptList prompts)
        {
            if (ready && !HasRider) prompts.Add(PromptKey.Interact, "Ride the bicycle");
        }

        public override void Interact(PlayerHands hands)
        {
            if (!ready || HasRider || hands.Held != null) return;
            rider = hands.GetComponent<PlayerMotor>();
            rider.BeginRide(this);
            GameAudio.PlayAt(GameAudio.Instance.pickUp, transform.position);
            hands.hud.RideHelp(true);
        }

        void Update()
        {
            if (!ready) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector2 drive = Vector2.zero;
            bool brake = !HasRider; // a parked bicycle holds still
            if (HasRider && GameState.Instance.Mode == PlayMode.Riding)
            {
                drive = Vector2.ClampMagnitude(rider.input.Move.ReadValue<Vector2>(), 1f);
                drive.x = Mathf.Abs(rider.input.Move.ReadValue<Vector2>().x) > 0.5f ? Mathf.Sign(drive.x) : drive.x;
                brake = rider.input.Jump.IsPressed();
                if (rider.input.Interact.WasPressedThisFrame() && !GameState.Instance.JustChanged) TryDismount();
                if (!HasRider) { drive = Vector2.zero; brake = true; }
            }

            UpdateSpeed(drive.y, brake, dt);
            UpdateSteering(drive.x, dt);
            Roll(dt);
            FollowGround(dt);
            TurnParts(dt);
        }

        void UpdateSpeed(float throttle, bool brake, float dt)
        {
            if (brake) Speed = Mathf.MoveTowards(Speed, 0f, braking * dt);
            else if (throttle > 0.1f)
                Speed = Mathf.MoveTowards(Speed, maxSpeed * throttle, (Speed < 0f ? braking : acceleration) * dt);
            else if (throttle < -0.1f)
                Speed = Speed > 0.05f
                    ? Mathf.MoveTowards(Speed, 0f, braking * 0.8f * dt)
                    : Mathf.MoveTowards(Speed, -reverseSpeed, acceleration * dt);
            else Speed = Mathf.MoveTowards(Speed, 0f, coasting * dt);

            // Hills help going down and cost a little going up.
            if (!brake && Mathf.Abs(Speed) > 0.3f)
                Speed += Mathf.Sin(pitch * Mathf.Deg2Rad) * 3.2f * dt;
            Speed = Mathf.Clamp(Speed, -reverseSpeed, maxSpeed * 1.25f);
        }

        void UpdateSteering(float turn, float dt)
        {
            float limit = Mathf.Lerp(steerSlow, steerFast, Mathf.Clamp01(Mathf.Abs(Speed) / maxSpeed));
            steer = Mathf.Lerp(steer, turn * limit, 1f - Mathf.Exp(-steerResponse * dt));
            float turnRate = Speed * Mathf.Tan(steer * Mathf.Deg2Rad) / WheelBase; // radians per second
            transform.Rotate(0f, turnRate * Mathf.Rad2Deg * dt, 0f, Space.World);
            float wantedLean = -Mathf.Clamp(turnRate * Speed * leanAmount * 6f, -24f, 24f);
            lean = Mathf.Lerp(lean, wantedLean, 1f - Mathf.Exp(-7f * dt));
        }

        void Roll(float dt)
        {
            // The body capsule is narrow, so look ahead to stop the front wheel poking into walls.
            if (Mathf.Abs(Speed) > 0.01f)
            {
                float side = Mathf.Sign(Speed);
                float nose = side > 0f ? frontAxleZ + wheelRadius : -rearAxleZ + wheelRadius;
                Vector3 from = transform.position + Vector3.up * 0.8f;
                if (Physics.Raycast(from, transform.forward * side, out RaycastHit wall, nose + 0.1f, groundMask, QueryTriggerInteraction.Ignore)
                    && wall.normal.y < 0.4f)
                    Speed = 0f;
            }

            verticalSpeed = body.isGrounded ? -4f : verticalSpeed - 20f * dt;
            Vector3 before = transform.position;
            body.Move((transform.forward * Speed + Vector3.up * verticalSpeed) * dt);

            // Bumping into something really slows the bicycle down.
            Vector3 moved = transform.position - before;
            float real = Vector3.Dot(moved, transform.forward) / dt;
            if (Mathf.Abs(real) < Mathf.Abs(Speed) * 0.6f) Speed = Mathf.Lerp(Speed, real, 1f - Mathf.Exp(-10f * dt));
            wheelAngle += real * dt / wheelRadius * Mathf.Rad2Deg;
            if (Speed > 0.1f && HasRider) crankAngle += real * dt / wheelRadius / pedalRatio * Mathf.Rad2Deg;

            if (transform.position.y < -12f) Recover();
        }

        void Recover()
        {
            body.enabled = false;
            transform.position = GameState.Instance.partRecoveryPoint.position;
            body.enabled = true;
            Speed = 0f;
        }

        void FollowGround(float dt)
        {
            float front = GroundHeight(frontAxleZ), rear = GroundHeight(rearAxleZ);
            float wantedPitch = -Mathf.Atan2(front - rear, WheelBase) * Mathf.Rad2Deg;
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(wantedPitch, -40f, 40f), 1f - Mathf.Exp(-14f * dt));

            float middle = Mathf.Lerp(rear, front, -rearAxleZ / WheelBase);
            float wantedHeight = body.isGrounded ? middle : Mathf.Max(middle, transform.position.y);
            visualHeight = Mathf.Lerp(visualHeight, wantedHeight, 1f - Mathf.Exp(-22f * dt));
            visualHeight = Mathf.Clamp(visualHeight, transform.position.y - 0.6f, transform.position.y + 0.6f);
            visual.localPosition = new Vector3(0f, visualHeight - transform.position.y, 0f);
            visual.localRotation = Quaternion.Euler(pitch, 0f, lean);
        }

        float GroundHeight(float z)
        {
            Vector3 from = transform.position + transform.forward * z + Vector3.up * 0.9f;
            return Physics.Raycast(from, Vector3.down, out RaycastHit hit, 2.2f, groundMask, QueryTriggerInteraction.Ignore)
                ? hit.point.y : transform.position.y;
        }

        void TurnParts(float dt)
        {
            frame.steerPivot.localRotation = steerRest * Quaternion.Euler(0f, steer, 0f);
            frame.crank.localRotation = crankRest * Quaternion.Euler(crankAngle, 0f, 0f);
            Spin(frame.frontAxle);
            Spin(frame.rearAxle);
            if (rollingLoop != null)
            {
                float v = Mathf.Clamp01(Mathf.Abs(Speed) / maxSpeed);
                rollingLoop.volume = Mathf.Lerp(rollingLoop.volume, v * 0.5f, 1f - Mathf.Exp(-8f * dt));
                rollingLoop.pitch = 0.6f + v * 0.7f;
            }
        }

        void Spin(AttachPoint axle)
        {
            if (axle.Occupant != null)
                axle.Occupant.transform.localRotation = Quaternion.Euler(axle.partLocalEuler) * Quaternion.Euler(wheelAngle, 0f, 0f);
        }

        void TryDismount()
        {
            var hud = PlayerHands.Instance.hud;
            if (Mathf.Abs(Speed) > 2.5f) { hud.Toast("Brake first: hold Space"); return; }

            var capsule = rider.GetComponent<CharacterController>();
            Vector3[] sides = { -transform.right, transform.right, -transform.forward * 1.7f, transform.forward * 1.9f };
            foreach (var side in sides)
            {
                Vector3 spot = transform.position + side * 0.95f;
                if (!Physics.Raycast(spot + Vector3.up * 1.2f, Vector3.down, out RaycastHit ground, 2.4f, groundMask, QueryTriggerInteraction.Ignore)) continue;
                Vector3 feet = ground.point + Vector3.up * 0.06f;
                Vector3 low = feet + Vector3.up * (capsule.radius + 0.05f);
                Vector3 high = feet + Vector3.up * (capsule.height - capsule.radius);
                if (Physics.CheckCapsule(low, high, capsule.radius * 0.95f, groundMask, QueryTriggerInteraction.Ignore)) continue;

                Speed = 0f;
                var leaving = rider;
                rider = null;
                leaving.EndRide(feet);
                hud.RideHelp(false);
                GameAudio.PlayAt(GameAudio.Instance.putDown, transform.position, 0.7f);
                return;
            }
            hud.Toast("No room to get off here");
        }
    }
}
