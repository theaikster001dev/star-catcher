using UnityEngine;
using UnityEngine.UI;

namespace Fuseblock
{
    /// <summary>One line under the crosshair: a key picture and some words.</summary>
    public class PromptRow : MonoBehaviour
    {
        public Image key;
        public Text label;

        public void Show(Sprite sprite, string text, Color color)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            key.gameObject.SetActive(sprite != null);
            key.sprite = sprite;
            if (label.text != text) label.text = text;
            label.color = color;
        }

        public void Hide() { if (gameObject.activeSelf) gameObject.SetActive(false); }
    }
}
