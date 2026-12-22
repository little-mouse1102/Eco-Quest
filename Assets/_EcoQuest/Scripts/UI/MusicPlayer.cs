using UnityEngine;

namespace EcoQuest
{
    public sealed class MusicPlayer : MonoBehaviour
    {
        [SerializeField] private AudioClip clip;
        [SerializeField] private float volume = .35f;

        private AudioSource source;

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
            var player = host.AddComponent<MusicPlayer>();
            player.Configure(Resources.Load<AudioClip>("ForestBirdsAmbience"), .32f);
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
            source.volume = volume * GameSettings.Music;
            source.spatialBlend = 0f;
            source.playOnAwake = false;
            source.Play();
        }

        private void Update()
        {
            if (source != null) source.volume = volume * GameSettings.Music;   // follows the Music slider in Settings
        }
    }
}
