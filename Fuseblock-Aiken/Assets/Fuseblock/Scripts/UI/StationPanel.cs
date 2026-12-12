using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fuseblock
{
    /// <summary>The window for choosing what a furnace or workbench should make.</summary>
    public class StationPanel : MonoBehaviour
    {
        public static StationPanel Instance { get; private set; }

        public GameInput input;
        public GameObject root;
        public Text title, purpose, status, message;
        public Image progressFill;
        public RectTransform list;
        public RecipeView cardPrefab;
        public Button collectButton;
        public Text collectLabel;
        public Button closeButton;

        readonly List<RecipeView> cards = new List<RecipeView>();
        Satchel satchel;
        float messageUntil;

        public Station Station { get; private set; }
        public bool IsOpen => root.activeSelf;
        public IReadOnlyList<RecipeView> Cards => cards;

        void Awake()
        {
            Instance = this;
            root.SetActive(false);
            closeButton.onClick.AddListener(Close);
            collectButton.onClick.AddListener(() => Station.tray.CollectInto(satchel));
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Open(Station station, Satchel bag)
        {
            Station = station;
            satchel = bag;
            title.text = station.stationName;
            purpose.text = station.purpose;
            message.text = "";
            foreach (var c in cards) Destroy(c.gameObject);
            cards.Clear();
            foreach (var r in station.recipes)
            {
                var card = Instantiate(cardPrefab, list);
                card.Bind(r, Make);
                cards.Add(card);
            }
            root.SetActive(true);
            GameState.Instance.SetMode(PlayMode.AtStation);
            GameAudio.PlayFlat(GameAudio.Instance.click, 0.6f);
            Refresh();
        }

        void Make(RecipeDefinition recipe)
        {
            if (Station.TryStart(recipe, satchel, out string why))
                Say(recipe.output.item.IsPart ? "Started. It will appear on the bench" : "Started");
            else { Say(why); GameAudio.PlayFlat(GameAudio.Instance.reject, 0.5f); }
        }

        void Say(string text) { message.text = text; messageUntil = Time.time + 3f; }

        public void Close()
        {
            root.SetActive(false);
            GameState.Instance.SetMode(PlayMode.Walking);
            GameAudio.PlayFlat(GameAudio.Instance.click, 0.5f);
        }

        void Update()
        {
            if (!IsOpen || GameState.Instance.Mode != PlayMode.AtStation) return;
            if (!GameState.Instance.JustChanged &&
                (input.Interact.WasPressedThisFrame() || input.Pause.WasPressedThisFrame())) { Close(); return; }
            Refresh();
        }

        void Refresh()
        {
            foreach (var c in cards) c.ShowStock(satchel);
            status.text = Station.StatusText;
            progressFill.fillAmount = Station.Progress;
            bool hasTray = Station.tray != null;
            collectButton.gameObject.SetActive(hasTray);
            if (hasTray)
            {
                collectButton.interactable = Station.tray.Total > 0;
                collectLabel.text = Station.tray.Total > 0 ? "Collect " + Station.tray.Summary : "Nothing to collect yet";
            }
            if (Time.time > messageUntil) message.text = "";
        }
    }
}
