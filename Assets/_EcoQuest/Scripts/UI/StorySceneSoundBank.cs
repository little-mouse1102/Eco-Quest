using UnityEngine;

namespace EcoQuest
{
    // The clips of the Level 3 (beach) and Level 4 (broken portal) stories.
    // StorySceneSound reads them by name from Resources/StorySceneSoundBank, so no scene references are needed.
    // The action clips are the same files as Level 1 and Level 2, so the characters sound the same in every story.
    public sealed class StorySceneSoundBank : ScriptableObject
    {
        // beds
        public AudioClip sea, gulls, wind, birds;
        // waves
        public AudioClip wash, splash;
        // the portal
        public AudioClip meteor, stones, portalOut, bigJump;
        // music
        public AudioClip beforeMusic, afterMusic;
        // the same action clips as Level 1 and Level 2
        public AudioClip softStep, jump, disappear, bubble, hmm, oh, grow, magic, sparkle, bark;
        // the light, happy voice of the first line in the after-story (Audio/StoryAfter/AfterYipee.mp3)
        public AudioClip cheer;
        // the soft, warm first two lines of the before-stories (Audio/StoryBefore: disappointed "aww", girl sigh)
        public AudioClip softAww, softSigh;
    }
}
