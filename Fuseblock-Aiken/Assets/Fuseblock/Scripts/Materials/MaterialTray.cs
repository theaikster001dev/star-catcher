using System.Collections.Generic;
using UnityEngine;

namespace Fuseblock
{
    /// <summary>Where finished ingots and glass pile up, waiting to be collected.</summary>
    public class MaterialTray : AimTarget
    {
        [Tooltip("Places for the small models, filled in order.")]
        public Transform[] spots;

        readonly List<ItemDefinition> contents = new List<ItemDefinition>();
        readonly List<GameObject> models = new List<GameObject>();

        public int Total => contents.Count;
        public override bool UsableWhileCarrying => true;

        public string Summary
        {
            get
            {
                var names = new List<string>();
                var seen = new HashSet<ItemDefinition>();
                foreach (var i in contents)
                    if (seen.Add(i)) names.Add(contents.FindAll(x => x == i).Count + " x " + i.displayName.ToLower());
                return string.Join(", ", names);
            }
        }

        public void Put(ItemDefinition item, int count)
        {
            for (int i = 0; i < count; i++)
            {
                contents.Add(item);
                if (models.Count < spots.Length && item.displayModel != null)
                {
                    var spot = spots[models.Count];
                    models.Add(Instantiate(item.displayModel, spot.position, spot.rotation, spot));
                }
            }
        }

        public void CollectInto(Satchel satchel)
        {
            if (contents.Count == 0) return;
            var seen = new HashSet<ItemDefinition>();
            var copy = new List<ItemDefinition>(contents);
            contents.Clear();
            foreach (var m in models) Destroy(m);
            models.Clear();
            foreach (var i in copy)
                if (seen.Add(i)) satchel.Add(i, copy.FindAll(x => x == i).Count);
            GameAudio.PlayFlat(GameAudio.Instance.collect, 0.8f);
        }

        public override void Describe(PlayerHands hands, PromptList prompts)
        {
            if (Total > 0) prompts.Add(PromptKey.Use, "Collect " + Summary);
            else prompts.Info("Finished materials land here");
        }

        public override void Use(PlayerHands hands) => CollectInto(hands.satchel);
    }
}
