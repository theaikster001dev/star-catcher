using UnityEngine;

namespace Fuseblock
{
    /// <summary>A small celebration when the player rides through the arch at the end of the trail.</summary>
    public class TrailFinish : MonoBehaviour
    {
        public Hud hud;
        public BurstEffect effect;
        public Transform[] effectSpots;

        public bool Reached { get; private set; }

        void OnTriggerEnter(Collider other)
        {
            if (Reached) return;
            var bike = other.GetComponentInParent<Bicycle>();
            if (bike == null || !bike.HasRider) return;
            Reached = true;
            hud.Banner("First ride!", "Ore, rubber and sand, and now a bicycle you built");
            GameAudio.PlayFlat(GameAudio.Instance.finish);
            foreach (var s in effectSpots) Instantiate(effect, s.position, Quaternion.identity);
        }
    }
}
