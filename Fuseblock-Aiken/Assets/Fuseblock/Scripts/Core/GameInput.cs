using UnityEngine;
using UnityEngine.InputSystem;

namespace Fuseblock
{
    /// <summary>Reads the Fuseblock controls asset so other scripts can just ask for "Use" or "Move".</summary>
    [DefaultExecutionOrder(-100)]
    public class GameInput : MonoBehaviour
    {
        public InputActionAsset controls;
        [Tooltip("Degrees turned per pixel of mouse movement.")]
        public float mouseSensitivity = 0.11f;

        public InputAction Move { get; private set; }
        public InputAction Look { get; private set; }
        public InputAction Jump { get; private set; }
        public InputAction Sprint { get; private set; }
        public InputAction Use { get; private set; }
        public InputAction Interact { get; private set; }
        public InputAction Detach { get; private set; }
        public InputAction PutDown { get; private set; }
        public InputAction Pause { get; private set; }

        InputActionMap map;

        void Awake()
        {
            map = controls.FindActionMap("Player", true);
            Move = map.FindAction("Move", true);
            Look = map.FindAction("Look", true);
            Jump = map.FindAction("Jump", true);
            Sprint = map.FindAction("Sprint", true);
            Use = map.FindAction("Use", true);
            Interact = map.FindAction("Interact", true);
            Detach = map.FindAction("Detach", true);
            PutDown = map.FindAction("PutDown", true);
            Pause = map.FindAction("Pause", true);
        }

        void OnEnable() => map.Enable();
        void OnDisable() => map.Disable();

        /// <summary>How many degrees the view should turn this frame.</summary>
        public Vector2 LookDegrees => Look.ReadValue<Vector2>() * mouseSensitivity;
    }
}
