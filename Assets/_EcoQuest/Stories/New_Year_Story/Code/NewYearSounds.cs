using UnityEngine;

namespace EcoQuest
{
    // The sound effects of the New Year film, one by one. Click the file New_Year_Sounds (in Stories/New_Year_Story/Resources)
    // and change them in the Inspector: every line is one sound. They are normal clips that the game already has.
    public sealed class NewYearSounds : ScriptableObject
    {
        [System.Serializable]
        public class Sound
        {
            public string name;
            [Tooltip("When it plays, in seconds of the film")] public float time;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 1f;
            [Tooltip("1 = normal, smaller = deeper, bigger = higher")] [Range(.5f, 2f)] public float pitch = 1f;
            [Tooltip("-1 = left, 0 = middle, 1 = right")] [Range(-1f, 1f)] public float side;
            [Tooltip("Leaves out this many seconds at the start of the clip (some clips start with silence)")] public float skip;
            [Tooltip("Stops after this many seconds. 0 = plays to the end")] public float length;
        }

        public Sound[] sounds;
    }
}
