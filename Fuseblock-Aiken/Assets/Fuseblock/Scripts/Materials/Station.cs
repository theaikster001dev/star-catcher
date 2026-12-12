using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fuseblock
{
    /// <summary>A bench space for one finished part.</summary>
    [Serializable]
    public class PartSlot
    {
        public Transform place;
        public PartType[] accepts;
        [NonSerialized] public bool reserved;
        [NonSerialized] public FusePart part;

        public bool IsFree => !reserved && (part == null || part.RestingOn != place);
    }

    /// <summary>The furnace or the workbench. Materials are only taken when a job is really accepted.</summary>
    public class Station : AimTarget
    {
        class Job { public RecipeDefinition recipe; public PartSlot slot; }

        public StationKind kind;
        public string stationName = "Furnace";
        [Tooltip("What this station does, in a few words.")]
        public string purpose = "Melts raw materials";
        public RecipeDefinition[] recipes;
        public int queueLimit = 8;
        [Tooltip("Where finished materials go.")]
        public MaterialTray tray;
        [Tooltip("Where finished parts go.")]
        public PartSlot[] slots;

        readonly List<Job> queue = new List<Job>();
        float elapsed;

        public bool IsWorking => queue.Count > 0;
        public RecipeDefinition Current => IsWorking ? queue[0].recipe : null;
        public float Progress => IsWorking ? Mathf.Clamp01(elapsed / Current.seconds) : 0f;
        public int Waiting => Mathf.Max(0, queue.Count - 1);

        public event Action Started;
        public event Action<RecipeDefinition> Finished;

        public string StatusText =>
            IsWorking ? Current.workingText + (Waiting > 0 ? "  (+" + Waiting + " waiting)" : "") : "Ready";

        public override void Describe(PlayerHands hands, PromptList prompts)
        {
            prompts.Add(PromptKey.Interact, "Use " + stationName.ToLower());
            foreach (var r in recipes)
                if (hands.satchel.Has(r.inputs))
                {
                    prompts.Info("You can make: " + r.output.item.displayName.ToLower(), r.output.item.icon);
                    return;
                }
            prompts.Info(purpose);
        }

        public override void Interact(PlayerHands hands) => StationPanel.Instance.Open(this, hands.satchel);

        /// <summary>Checks everything first. Only if the job can run are the inputs taken, once.</summary>
        public bool TryStart(RecipeDefinition recipe, Satchel satchel, out string message)
        {
            message = null;
            if (Array.IndexOf(recipes, recipe) < 0) { message = "This station cannot make that"; return false; }
            if (queue.Count >= queueLimit) { message = "The queue is full"; return false; }

            PartSlot slot = null;
            if (recipe.output.item.IsPart)
            {
                slot = FindFreeSlot(recipe.output.item.partPrefab.type);
                if (slot == null)
                {
                    message = "Take the finished " + recipe.output.item.displayName.ToLower() + " off the bench first";
                    return false;
                }
            }
            if (!satchel.TryTake(recipe.inputs))
            {
                message = "Not enough materials";
                return false;
            }

            if (slot != null) slot.reserved = true;
            queue.Add(new Job { recipe = recipe, slot = slot });
            if (queue.Count == 1) elapsed = 0f;
            GameAudio.PlayAt(GameAudio.Instance.stationStart, transform.position, 0.8f);
            Started?.Invoke();
            return true;
        }

        PartSlot FindFreeSlot(PartType type)
        {
            foreach (var s in slots)
                if (s.IsFree && Array.IndexOf(s.accepts, type) >= 0) return s;
            return null;
        }

        void Update()
        {
            if (!IsWorking) return;
            elapsed += Time.deltaTime;
            if (elapsed < Current.seconds) return;

            var job = queue[0];
            queue.RemoveAt(0);
            elapsed = 0f;
            Deliver(job);
        }

        void Deliver(Job job)
        {
            var output = job.recipe.output;
            if (job.slot != null)
            {
                var part = Instantiate(output.item.partPrefab);
                part.name = output.item.displayName;
                part.DisplayAt(job.slot.place);
                job.slot.part = part;
                job.slot.reserved = false;
            }
            else tray.Put(output.item, output.count);

            GameAudio.PlayAt(GameAudio.Instance.stationDone, transform.position, 0.9f, 0f);
            Finished?.Invoke(job.recipe);
        }
    }
}
