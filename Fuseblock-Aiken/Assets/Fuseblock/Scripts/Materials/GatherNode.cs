using UnityEngine;

namespace Fuseblock
{
    /// <summary>A lump of ore, a sand pile or a rubber scrap. It grows back, so the player can never run out.</summary>
    public class GatherNode : AimTarget
    {
        public ItemDefinition gives;
        [Min(1)] public int amount = 1;
        [Min(1)] public int hitsNeeded = 3;
        public string verb = "Chip";
        public float regrowSeconds = 45f;
        public GameObject visual;
        public Collider hitCollider;
        public BurstEffect hitEffect;
        public bool soundsSoft;

        int hits;
        float regrowAt;
        float wobble;

        public bool IsAvailable { get; private set; } = true;
        public override bool UseRepeats => true;

        public override void Describe(PlayerHands hands, PromptList prompts)
        {
            string progress = hits > 0 ? "  " + hits + "/" + hitsNeeded : "";
            prompts.Add(PromptKey.Use, verb + " " + gives.displayName.ToLower() + progress);
        }

        public override void Use(PlayerHands hands)
        {
            if (!IsAvailable) return;
            hits++;
            wobble = 1f;
            hands.SwingTool();
            var audio = GameAudio.Instance;
            GameAudio.PlayAt(soundsSoft ? audio.hitSoft : audio.hitStone, transform.position, 0.8f, 0.12f);
            if (hitEffect != null) Instantiate(hitEffect, hands.AimPoint, Quaternion.identity);
            if (hits < hitsNeeded) return;

            hits = 0;
            IsAvailable = false;
            regrowAt = Time.time + regrowSeconds;
            visual.SetActive(false);
            hitCollider.enabled = false;
            hands.satchel.Add(gives, amount);
            GameAudio.PlayFlat(audio.collect, 0.7f, 0.05f);
        }

        void Update()
        {
            if (!IsAvailable && Time.time >= regrowAt)
            {
                IsAvailable = true;
                visual.SetActive(true);
                hitCollider.enabled = true;
                wobble = 1f;
            }
            if (wobble > 0f)
            {
                wobble = Mathf.Max(0f, wobble - Time.deltaTime * 5f);
                visual.transform.localScale = Vector3.one * (1f - 0.12f * wobble * Mathf.Cos(wobble * 9f));
            }
        }
    }
}
