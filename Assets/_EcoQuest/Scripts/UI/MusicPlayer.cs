using UnityEngine;

namespace EcoQuest
{
    public sealed class MusicPlayer : MonoBehaviour
    {
        [SerializeField] private AudioClip clip;
        [SerializeField] private float volume = .35f;

        private AudioSource source;
        private bool held;               // true = wait for FadeIn() instead of playing at scene start
        private float fade = 1f;         // 0..1, multiplies the volume while fading in
        private float fadeTime;

        // Lets Home / Map add a background loop at runtime without changing their scene files.
        public void Configure(AudioClip newClip, float newVolume)
        {
            clip = newClip;
            volume = newVolume;
            if (source != null && clip != null)
            {
                source.clip = clip;
                source.volume = volume * GameSettings.Music;
                source.Play();
            }
        }

        // Home and Map share the forest-birds ambience. Add it only when no MusicPlayer is already here.
        public static void EnsureForestAmbience(GameObject host)
        {
            if (host == null || host.GetComponent<MusicPlayer>() != null) return;
            var birds = host.AddComponent<MusicPlayer>();
            birds.Configure(Resources.Load<AudioClip>("ForestBirdsAmbience"), .14f);

            var piano = host.AddComponent<MusicPlayer>();
            piano.Configure(Resources.Load<AudioClip>("003_Vaporware"), .24f);
        }

        // Call from Awake(): the music stays silent until FadeIn() is called (used by the Ending).
        public void Hold()
        {
            held = true;
            fade = 0f;
        }

        // Start the held music and raise it slowly to its normal volume.
        public void FadeIn(float seconds)
        {
            held = false;
            fadeTime = seconds;
            if (seconds <= 0f) fade = 1f;
            if (source != null && !source.isPlaying) source.Play();
        }

        // Stop the current background loop (used when the Victory page replaces the level music).
        public void Stop()
        {
            if (source != null) source.Stop();
        }

        private void Start()
        {
            if (clip == null) return;
            source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = volume * fade * GameSettings.Music;
            source.spatialBlend = 0f;
            source.playOnAwake = false;
            if (!held) source.Play();
        }

        private void Update()
        {
            if (!held && fade < 1f) fade = Mathf.MoveTowards(fade, 1f, Time.deltaTime / fadeTime);
            if (source != null) source.volume = volume * fade * GameSettings.Music;   // follows the Music slider in Settings
        }
    }
}
