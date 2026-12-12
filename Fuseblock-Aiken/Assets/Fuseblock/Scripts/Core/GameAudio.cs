using UnityEngine;

namespace Fuseblock
{
    /// <summary>All the sound effects in one place, with a small pool of speakers to play them.</summary>
    [DefaultExecutionOrder(-95)]
    public class GameAudio : MonoBehaviour
    {
        public static GameAudio Instance { get; private set; }

        public AudioClip step, hitStone, hitSoft, collect, pickUp, putDown;
        public AudioClip fuse, reject, detach, complete;
        public AudioClip stationStart, stationDone, click, finish;

        AudioSource[] pool;
        int next;

        void Awake()
        {
            Instance = this;
            pool = new AudioSource[10];
            for (int i = 0; i < pool.Length; i++)
            {
                var go = new GameObject("Speaker " + i);
                go.transform.SetParent(transform);
                pool[i] = go.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
                pool[i].minDistance = 2f;
                pool[i].maxDistance = 30f;
            }
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float pitchSpread = 0.06f)
            => Play(clip, position, volume, pitchSpread, 1f);

        public static void PlayFlat(AudioClip clip, float volume = 1f, float pitchSpread = 0f)
            => Play(clip, Vector3.zero, volume, pitchSpread, 0f);

        static void Play(AudioClip clip, Vector3 position, float volume, float pitchSpread, float spatial)
        {
            if (Instance == null || clip == null) return;
            var s = Instance.pool[Instance.next];
            Instance.next = (Instance.next + 1) % Instance.pool.Length;
            s.Stop();
            s.transform.position = position;
            s.spatialBlend = spatial;
            s.clip = clip;
            s.volume = volume;
            s.pitch = 1f + Random.Range(-pitchSpread, pitchSpread);
            s.Play();
        }
    }
}
