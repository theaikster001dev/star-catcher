using UnityEngine;

namespace Fuseblock
{
    /// <summary>First-person walking, looking and jumping. Also places the camera while riding.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        public GameInput input;
        public Camera eye;
        public float walkSpeed = 4.2f;
        public float sprintSpeed = 6.6f;
        public float jumpHeight = 1.1f;
        public float gravity = 22f;
        public float eyeHeight = 1.6f;
        public float fieldOfView = 68f;
        [Tooltip("The player is put back here if they ever leave the world.")]
        public Transform spawnPoint;

        CharacterController body;
        Vector3 planarVelocity;
        float verticalSpeed, pitch, yaw, stepOffsetView, stepDistance, lastGroundY;
        float rideLookYaw, lookIdle;

        public Bicycle Riding { get; private set; }
        public float Pitch => pitch;
        public bool IsGrounded => body.isGrounded;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            yaw = transform.eulerAngles.y;
            eye.fieldOfView = fieldOfView;
            lastGroundY = transform.position.y;
        }

        void Update()
        {
            var mode = GameState.Instance.Mode;
            if (mode == PlayMode.Walking) Look();
            if (mode == PlayMode.Walking || mode == PlayMode.AtStation) Walk(mode == PlayMode.Walking);
            if (transform.position.y < -15f && Riding == null) Teleport(spawnPoint.position, spawnPoint.eulerAngles.y);
        }

        void Look()
        {
            Vector2 look = input.LookDegrees;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -86f, 86f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        void Walk(bool hasControl)
        {
            Vector2 move = hasControl ? Vector2.ClampMagnitude(input.Move.ReadValue<Vector2>(), 1f) : Vector2.zero;
            float speed = input.Sprint.IsPressed() ? sprintSpeed : walkSpeed;
            Vector3 wanted = (transform.right * move.x + transform.forward * move.y) * speed;
            planarVelocity = Vector3.Lerp(planarVelocity, wanted, 1f - Mathf.Exp(-14f * Time.deltaTime));

            if (body.isGrounded)
            {
                verticalSpeed = -3f;
                if (hasControl && input.Jump.WasPressedThisFrame() && !GameState.Instance.JustChanged)
                    verticalSpeed = Mathf.Sqrt(2f * gravity * jumpHeight);
            }
            verticalSpeed -= gravity * Time.deltaTime;

            bool wasGrounded = body.isGrounded;
            var flags = body.Move((planarVelocity + Vector3.up * verticalSpeed) * Time.deltaTime);
            if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;

            // Walking up a block is instant for the body, so the view glides to catch up.
            float y = transform.position.y;
            if (body.isGrounded)
            {
                float jump = y - lastGroundY;
                if (wasGrounded && Mathf.Abs(jump) > 0.08f) stepOffsetView -= jump;
                lastGroundY = y;

                stepDistance += new Vector2(body.velocity.x, body.velocity.z).magnitude * Time.deltaTime;
                if (stepDistance > 2.1f)
                {
                    stepDistance = 0f;
                    GameAudio.PlayAt(GameAudio.Instance.step, transform.position, 0.35f, 0.15f);
                }
            }
            else lastGroundY = y;
            stepOffsetView = Mathf.Lerp(stepOffsetView, 0f, 1f - Mathf.Exp(-12f * Time.deltaTime));
        }

        void LateUpdate()
        {
            if (Riding != null) RideView();
            else
            {
                eye.transform.localPosition = new Vector3(0f, eyeHeight + Mathf.Clamp(stepOffsetView, -1f, 1f), 0f);
                eye.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                eye.fieldOfView = Mathf.Lerp(eye.fieldOfView, fieldOfView, 1f - Mathf.Exp(-6f * Time.deltaTime));
            }
        }

        // ---------- riding ----------

        public void BeginRide(Bicycle bike)
        {
            Riding = bike;
            body.enabled = false;
            pitch = 14f;
            rideLookYaw = 0f;
            planarVelocity = Vector3.zero;
            GameState.Instance.SetMode(PlayMode.Riding);
        }

        void RideView()
        {
            if (GameState.Instance.Mode == PlayMode.Riding)
            {
                Vector2 look = input.LookDegrees;
                rideLookYaw = Mathf.Clamp(rideLookYaw + look.x, -120f, 120f);
                pitch = Mathf.Clamp(pitch - look.y, -60f, 70f);
                lookIdle = look.sqrMagnitude > 0.0001f ? 0f : lookIdle + Time.deltaTime;
                // After a moment without moving the mouse, the view drifts back to the road.
                if (lookIdle > 1.2f && Mathf.Abs(Riding.Speed) > 1f)
                {
                    float k = 1f - Mathf.Exp(-2.5f * Time.deltaTime);
                    rideLookYaw = Mathf.Lerp(rideLookYaw, 0f, k);
                    pitch = Mathf.Lerp(pitch, 14f, k);
                }
            }
            Transform seat = Riding.riderEye;
            yaw = Riding.transform.eulerAngles.y;
            transform.SetPositionAndRotation(Riding.transform.position, Quaternion.Euler(0f, yaw, 0f));
            eye.transform.position = seat.position;
            eye.transform.rotation = Quaternion.Euler(0f, yaw, 0f) *
                                     Quaternion.Euler(Riding.ViewPitch * 0.6f, 0f, Riding.ViewLean * 0.4f) *
                                     Quaternion.Euler(0f, rideLookYaw, 0f) * Quaternion.Euler(pitch, 0f, 0f);
            float fov = fieldOfView + 9f * Mathf.Clamp01(Mathf.Abs(Riding.Speed) / Riding.maxSpeed);
            eye.fieldOfView = Mathf.Lerp(eye.fieldOfView, fov, 1f - Mathf.Exp(-4f * Time.deltaTime));
        }

        public void EndRide(Vector3 position)
        {
            float facing = yaw + rideLookYaw;
            Riding = null;
            Teleport(position, facing);
            GameState.Instance.SetMode(PlayMode.Walking);
        }

        public void Teleport(Vector3 position, float facing)
        {
            body.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, facing, 0f));
            body.enabled = true;
            yaw = facing;
            verticalSpeed = 0f;
            stepOffsetView = 0f;
            planarVelocity = Vector3.zero;
            lastGroundY = position.y;
        }
    }
}
