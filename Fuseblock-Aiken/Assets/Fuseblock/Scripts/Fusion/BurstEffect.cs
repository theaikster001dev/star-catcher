using UnityEngine;

namespace Fuseblock
{
    /// <summary>A short flash: pixel sparks, a growing ring and a blink of light. Removes itself.</summary>
    public class BurstEffect : MonoBehaviour
    {
        public float life = 0.9f;
        public SpriteRenderer ring;
        public float ringSize = 0.9f;
        public Light flash;
        public float flashIntensity = 4f;

        float age;

        void Update()
        {
            age += Time.deltaTime;
            if (ring != null)
            {
                float k = Mathf.Clamp01(age / 0.28f);
                ring.transform.localScale = Vector3.one * Mathf.Lerp(0.1f, ringSize, 1f - (1f - k) * (1f - k));
                var c = ring.color; c.a = 1f - k; ring.color = c;
                if (Camera.main != null) ring.transform.rotation = Camera.main.transform.rotation;
            }
            if (flash != null) flash.intensity = flashIntensity * Mathf.Clamp01(1f - age / 0.22f);
            if (age > life) Destroy(gameObject);
        }
    }
}
