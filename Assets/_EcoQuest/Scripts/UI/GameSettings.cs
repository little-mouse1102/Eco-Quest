using UnityEngine;

namespace EcoQuest
{
    // Saved sound settings (the same for every account). Volume = everything, Music = background music only.
    public static class GameSettings
    {
        const string VolumeKey = "EcoQuest.Volume";
        const string MusicKey = "EcoQuest.Music";

        public static float Volume
        {
            get { return PlayerPrefs.GetFloat(VolumeKey, 1f); }
            set { value = Mathf.Clamp01(value); PlayerPrefs.SetFloat(VolumeKey, value); AudioListener.volume = value; }
        }

        public static float Music
        {
            get { return PlayerPrefs.GetFloat(MusicKey, 1f); }
            set { PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value)); }
        }

        public static void Apply() { AudioListener.volume = Volume; }
    }
}
