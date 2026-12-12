using UnityEngine;
using UnityEngine.UI;

namespace Fuseblock
{
    /// <summary>Shows what a station is doing: glow, sparks, a moving tool, the input, and a progress bar.</summary>
    public class StationVisuals : MonoBehaviour
    {
        public Station station;
        [Tooltip("Switched on only while the station works.")]
        public GameObject[] workingOnly;
        public Light flickerLight;
        public ParticleSystem workingParticles;
        public AudioSource workingLoop;
        [Tooltip("The material being worked on appears here.")]
        public Transform inputSpot;
        [Tooltip("Optional tool that moves up and down, like the workbench press.")]
        public Transform movingTool;
        public float toolTravel = 0.25f;
        public float toolSpeed = 7f;

        [Header("Floating sign")]
        public Text statusText;
        public Image progressFill;
        public GameObject progressRoot;
        public Image outputIcon;

        RecipeDefinition shown;
        GameObject inputModel;
        Vector3 toolHome;
        float flickerBase;

        void Start()
        {
            if (movingTool != null) toolHome = movingTool.localPosition;
            if (flickerLight != null) flickerBase = flickerLight.intensity;
            Refresh();
        }

        void Update()
        {
            if (station.Current != shown) Refresh();
            statusText.text = station.StatusText;
            if (!station.IsWorking) return;

            progressFill.fillAmount = station.Progress;
            if (flickerLight != null)
                flickerLight.intensity = flickerBase * (0.8f + 0.3f * Mathf.PerlinNoise(Time.time * 9f, 0f));
            if (movingTool != null)
                movingTool.localPosition = toolHome + Vector3.down * (toolTravel * Mathf.Abs(Mathf.Sin(Time.time * toolSpeed)));
            if (inputModel != null)
                inputModel.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.55f, station.Progress);
        }

        void Refresh()
        {
            shown = station.Current;
            bool on = shown != null;
            foreach (var go in workingOnly) go.SetActive(on);
            progressRoot.SetActive(on);
            outputIcon.enabled = on;
            if (on) outputIcon.sprite = shown.output.item.icon;
            if (inputModel != null) Destroy(inputModel);
            if (on && inputSpot != null && shown.inputs[0].item.displayModel != null)
                inputModel = Instantiate(shown.inputs[0].item.displayModel, inputSpot.position, inputSpot.rotation, inputSpot);
            if (movingTool != null) movingTool.localPosition = toolHome;
            if (workingParticles != null) { if (on) workingParticles.Play(); else workingParticles.Stop(); }
            if (workingLoop != null) { if (on) workingLoop.Play(); else workingLoop.Stop(); }
        }
    }
}
