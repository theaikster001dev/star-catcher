using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Fuseblock
{
    /// <summary>Esc opens this: the list of controls, resume and restart.</summary>
    [DefaultExecutionOrder(50)]
    public class PauseMenu : MonoBehaviour
    {
        public GameInput input;
        public GameObject root;
        public Button resumeButton, restartButton;

        void Awake()
        {
            root.SetActive(false);
            resumeButton.onClick.AddListener(() => Set(false));
            restartButton.onClick.AddListener(Restart);
        }

        void Update()
        {
            var state = GameState.Instance;
            if (state.JustChanged || state.Mode == PlayMode.AtStation || !input.Pause.WasPressedThisFrame()) return;
            Set(state.Mode != PlayMode.Paused);
        }

        void Set(bool paused)
        {
            GameState.Instance.SetPaused(paused);
            root.SetActive(paused);
        }

        void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
