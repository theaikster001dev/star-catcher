using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fuseblock
{
    /// <summary>Everything drawn on top of the world while playing.</summary>
    public class Hud : MonoBehaviour
    {
        [Header("Links")]
        public Satchel satchel;
        public PlayerHands hands;
        public PlayerMotor motor;
        public GameObject playingRoot;
        public GameObject crosshair;

        [Header("Prompts")]
        public PromptRow[] promptRows;
        public Sprite keyUse, keyInteract, keyDetach, keyPutDown, warningIcon;
        public Color normalColor = Color.white;
        public Color warningColor = new Color(1f, 0.72f, 0.4f);

        [Header("Satchel and held part")]
        public MaterialSlot[] slots;
        public GameObject heldRoot;
        public Image heldIcon;
        public Text heldName;

        [Header("Messages")]
        public PromptRow[] toastRows;
        public CanvasGroup bannerGroup;
        public Text bannerTitle, bannerText;

        [Header("Riding")]
        public GameObject rideRoot;
        public Text speedText;

        struct ToastLine { public string text; public Sprite icon; public float until; }
        readonly List<ToastLine> toasts = new List<ToastLine>();
        readonly HashSet<ItemDefinition> hinted = new HashSet<ItemDefinition>();
        float bannerUntil;

        void Start()
        {
            satchel.Changed += OnSatchelChanged;
            foreach (var s in slots) s.Refresh(satchel.Count(s.item), false);
            rideRoot.SetActive(false);
            Banner("Build a bicycle. Ride it over the hill.", "WASD walk   Mouse look   Left click use   E interact   Esc controls", 7f);
        }

        void OnDestroy() { if (satchel != null) satchel.Changed -= OnSatchelChanged; }

        void OnSatchelChanged(ItemDefinition item, int delta)
        {
            foreach (var s in slots) if (s.item == item) s.Refresh(satchel.Count(item), delta > 0);
            if (delta <= 0) return;
            Toast("+" + delta + " " + item.displayName, item.icon, 2.2f);
            if (!string.IsNullOrEmpty(item.firstTimeHint) && hinted.Add(item)) Toast(item.firstTimeHint, item.icon, 8f);
        }

        public void ShowPrompts(PromptList prompts)
        {
            for (int i = 0; i < promptRows.Length; i++)
            {
                if (i >= prompts.rows.Count) { promptRows[i].Hide(); continue; }
                var p = prompts.rows[i];
                promptRows[i].Show(SpriteFor(p), p.text, p.key == PromptKey.Warning ? warningColor : normalColor);
            }
        }

        Sprite SpriteFor(Prompt p)
        {
            switch (p.key)
            {
                case PromptKey.Use: return keyUse;
                case PromptKey.Interact: return keyInteract;
                case PromptKey.Detach: return keyDetach;
                case PromptKey.PutDown: return keyPutDown;
                case PromptKey.Warning: return warningIcon;
                default: return p.icon;
            }
        }

        public void Toast(string text, Sprite icon = null, float seconds = 3f)
        {
            if (toasts.Count >= toastRows.Length) toasts.RemoveAt(0);
            toasts.Add(new ToastLine { text = text, icon = icon, until = Time.unscaledTime + seconds });
        }

        public void Banner(string title, string text, float seconds = 5f)
        {
            bannerTitle.text = title;
            bannerText.text = text;
            bannerUntil = Time.unscaledTime + seconds;
        }

        public void RideHelp(bool riding)
        {
            rideRoot.SetActive(riding);
            if (riding) Banner("Off you go!", "W pedal   A/D steer   Space brake   S slow or reverse   E get off", 6f);
        }

        void Update()
        {
            var mode = GameState.Instance.Mode;
            bool show = mode == PlayMode.Walking || mode == PlayMode.Riding;
            if (playingRoot.activeSelf != show) playingRoot.SetActive(show);
            if (crosshair.activeSelf != (mode == PlayMode.Walking)) crosshair.SetActive(mode == PlayMode.Walking);

            var held = hands.Held;
            if (heldRoot.activeSelf != (held != null)) heldRoot.SetActive(held != null);
            if (held != null)
            {
                heldIcon.sprite = held.CurrentItem.icon;
                heldName.text = held.DisplayName;
            }

            toasts.RemoveAll(t => Time.unscaledTime > t.until);
            for (int i = 0; i < toastRows.Length; i++)
            {
                if (i < toasts.Count) toastRows[i].Show(toasts[i].icon, toasts[i].text, normalColor);
                else toastRows[i].Hide();
            }

            float left = bannerUntil - Time.unscaledTime;
            bannerGroup.alpha = Mathf.MoveTowards(bannerGroup.alpha, left > 0f ? 1f : 0f, Time.unscaledDeltaTime * 3f);

            if (motor.Riding != null) speedText.text = Mathf.RoundToInt(Mathf.Abs(motor.Riding.Speed) * 3.6f) + " km/h";
        }
    }
}
