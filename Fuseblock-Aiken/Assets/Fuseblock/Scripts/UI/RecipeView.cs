using System;
using UnityEngine;
using UnityEngine.UI;

namespace Fuseblock
{
    /// <summary>Draws one recipe: inputs, arrow, output. Used in the station panel and on the wall boards.</summary>
    public class RecipeView : MonoBehaviour
    {
        public Image inputIcon;
        public Text inputText;
        public Image outputIcon;
        public Text outputText;
        [Header("Only in the station panel")]
        public Text description;
        public Text timeText;
        public Button makeButton;
        public Text makeLabel;

        static readonly Color Enough = new Color(0.72f, 0.9f, 0.6f);
        static readonly Color Short = new Color(1f, 0.6f, 0.45f);

        public RecipeDefinition Recipe { get; private set; }

        public void Bind(RecipeDefinition recipe, Action<RecipeDefinition> onMake = null)
        {
            Recipe = recipe;
            inputIcon.sprite = recipe.inputs[0].item.icon;
            inputText.text = recipe.inputs[0].count.ToString();
            outputIcon.sprite = recipe.output.item.icon;
            outputText.text = (recipe.output.count > 1 ? recipe.output.count + " " : "") + recipe.output.item.displayName;
            if (description != null) description.text = recipe.output.item.description;
            if (timeText != null) timeText.text = recipe.seconds.ToString("0.#") + " sec";
            if (makeButton != null)
            {
                makeButton.onClick.RemoveAllListeners();
                makeButton.onClick.AddListener(() => onMake(recipe));
            }
        }

        public void ShowStock(Satchel satchel)
        {
            var need = Recipe.inputs[0];
            int have = satchel.Count(need.item);
            bool enough = satchel.Has(Recipe.inputs);
            inputText.text = need.item.displayName + "\nneed " + need.count + ", have " + have;
            inputText.color = enough ? Enough : Short;
            makeButton.interactable = enough;
        }
    }
}
