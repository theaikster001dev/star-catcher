using UnityEngine;

namespace Fuseblock
{
    public enum PlayMode { Walking, AtStation, Riding, Paused }

    /// <summary>Keeps track of what the player is doing, and whether the mouse pointer is free.</summary>
    [DefaultExecutionOrder(-90)]
    public class GameState : MonoBehaviour
    {
        public static GameState Instance { get; private set; }

        [Tooltip("Parts that fall out of the world come back here.")]
        public Transform partRecoveryPoint;

        public PlayMode Mode { get; private set; }
        PlayMode beforePause;
        int changedFrame = -1;

        /// <summary>True on the frame the mode changed, so one key press never does two things.</summary>
        public bool JustChanged => Time.frameCount == changedFrame;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            // Loose parts never trip the player up, and pass through the invisible walls around the stand.
            int part = LayerMask.NameToLayer("Part"), player = LayerMask.NameToLayer("Player");
            if (part >= 0 && player >= 0) Physics.IgnoreLayerCollision(part, player, true);
            SetMode(PlayMode.Walking);
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            if (Instance == this) Instance = null;
        }

        public void SetMode(PlayMode mode)
        {
            Mode = mode;
            changedFrame = Time.frameCount;
            ApplyCursor();
        }

        public void SetPaused(bool paused)
        {
            if (paused == (Mode == PlayMode.Paused)) return;
            if (paused) { beforePause = Mode; SetMode(PlayMode.Paused); }
            else SetMode(beforePause);
            Time.timeScale = paused ? 0f : 1f;
        }

        void OnApplicationFocus(bool focused) { if (focused) ApplyCursor(); }

        void ApplyCursor()
        {
            bool playing = Mode == PlayMode.Walking || Mode == PlayMode.Riding;
            Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !playing;
        }
    }
}
