using UnityEngine;
using UnityEngine.UI;

namespace Fuseblock
{
    /// <summary>One box in the satchel bar.</summary>
    public class MaterialSlot : MonoBehaviour
    {
        public ItemDefinition item;
        public Image icon;
        public Text count;
        float pop;

        public void Refresh(int amount, bool popNow)
        {
            count.text = amount.ToString();
            icon.color = amount > 0 ? Color.white : new Color(1f, 1f, 1f, 0.28f);
            count.color = amount > 0 ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            if (popNow) pop = 1f;
        }

        void Update()
        {
            pop = Mathf.Max(0f, pop - Time.unscaledDeltaTime * 4f);
            icon.transform.localScale = Vector3.one * (1f + 0.35f * Mathf.Sin(pop * Mathf.PI));
        }
    }
}
