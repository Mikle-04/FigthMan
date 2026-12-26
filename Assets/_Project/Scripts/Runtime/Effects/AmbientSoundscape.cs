using UnityEngine;

namespace PutMastera.Effects
{
    /// <summary>
    /// Звуки двора: петли ветра и шелеста листвы, изредка — птицы (случайный клип, громкость, высота и панорама).
    /// Звуки свои, синтезированы скриптом ArtSource/Tools/make_ambient_audio.py.
    /// </summary>
    public sealed class AmbientSoundscape : MonoBehaviour
    {
        [SerializeField] private AudioClip wind;
        [SerializeField] private AudioClip rustle;
        [SerializeField] private AudioClip[] birds = new AudioClip[0];

        [Range(0f, 1f)] [SerializeField] private float volume = 0.6f;
        [Range(0f, 1f)] [SerializeField] private float windVolume = 0.35f;
        [Range(0f, 1f)] [SerializeField] private float rustleVolume = 0.25f;
        [Range(0f, 1f)] [SerializeField] private float birdVolume = 0.3f;
        [Tooltip("Пауза между птицами, секунды (от и до).")]
        [SerializeField] private Vector2 birdInterval = new Vector2(5f, 14f);

        private AudioSource windSource, rustleSource, birdSource;
        private float nextBird;

        public float Volume
        {
            get => volume;
            set
            {
                volume = Mathf.Clamp01(value);
                ApplyVolumes();
            }
        }

        private void OnEnable()
        {
            windSource = Loop(wind);
            rustleSource = Loop(rustle);
            birdSource = gameObject.AddComponent<AudioSource>();
            birdSource.playOnAwake = false;
            ApplyVolumes();
            nextBird = Time.unscaledTime + Random.Range(1.5f, 4f);
        }

        private void OnDisable()
        {
            foreach (var s in new[] { windSource, rustleSource, birdSource })
            {
                if (s != null)
                    Destroy(s);
            }
        }

        private void Update()
        {
            if (birds.Length == 0 || Time.unscaledTime < nextBird)
                return;
            nextBird = Time.unscaledTime + Random.Range(birdInterval.x, birdInterval.y);
            birdSource.panStereo = Random.Range(-0.8f, 0.8f);
            birdSource.pitch = Random.Range(0.92f, 1.1f);
            birdSource.PlayOneShot(birds[Random.Range(0, birds.Length)], birdVolume * volume * Random.Range(0.5f, 1f));
        }

        private AudioSource Loop(AudioClip clip)
        {
            if (clip == null)
                return null;
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.playOnAwake = false;
            s.time = Random.Range(0f, clip.length);
            s.Play();
            return s;
        }

        private void ApplyVolumes()
        {
            if (windSource != null)
                windSource.volume = windVolume * volume;
            if (rustleSource != null)
                rustleSource.volume = rustleVolume * volume;
        }
    }
}
