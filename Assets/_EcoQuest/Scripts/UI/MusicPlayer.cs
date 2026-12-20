using UnityEngine;

namespace EcoQuest
{
    public sealed class MusicPlayer : MonoBehaviour
    {
        [SerializeField] private AudioClip clip;
        [SerializeField] private float volume = .35f;

        private AudioSource source;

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
