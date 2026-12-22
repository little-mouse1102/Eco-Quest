using UnityEngine;

namespace EcoQuest
{
    // Shared "achievement unlocked" notification for the Home pages: avatar unlock,
    // achievement unlock, and new Garbage Book entries.
    public static class UiUnlockSound
    {
        static AudioSource source;

        public static void Play()
        {
            if (source == null)
            {
                var go = new GameObject("UI Unlock Notification Audio");
                Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.volume = 0.65f;
            }
            if (source.clip == null) source.clip = Resources.Load<AudioClip>("UnlockNotification");
            if (source.clip != null) source.PlayOneShot(source.clip);
        }
    }
}
