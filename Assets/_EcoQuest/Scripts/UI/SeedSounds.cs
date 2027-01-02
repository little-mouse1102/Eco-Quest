using UnityEngine;

namespace EcoQuest
{
    // The sounds when the player gets seeds: the seed page after Victory and the gift on the notice board use the same ones.
    public sealed class SeedSounds : MonoBehaviour
    {
        const float PopVolume = .93f, DoneVolume = .65f;
        static readonly float[] Notes = { 1f, 1.122f, 1.26f, 1.498f, 1.682f };      // five seeds go up in pitch, then it starts again
        readonly AudioSource[] pops = new AudioSource[Notes.Length];
        AudioSource done;

        void Awake()
        {
            var pop = Resources.Load<AudioClip>("Victory/SeedPop");
            for (int i = 0; i < pops.Length; i++) pops[i] = NewSource(pop, PopVolume, Notes[i]);
            done = NewSource(Resources.Load<AudioClip>("Victory/SeedsDone"), DoneVolume, 1f);
        }

        AudioSource NewSource(AudioClip clip, float volume, float pitch)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            return source;
        }

        // seed number n (0, 1, 2 ...) has landed
        public void Pop(int n) { pops[n % pops.Length].Play(); }

        // all the seeds are there
        public void Done() { done.Play(); }
    }
}
