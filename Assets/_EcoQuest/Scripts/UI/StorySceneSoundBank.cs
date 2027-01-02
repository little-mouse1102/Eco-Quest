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
        public AudioClip shootingStar;
        // music
        public AudioClip beforeMusic, afterMusic;
        // the Level 3 and Level 4 stories each have their own tracks
        public AudioClip beachBeforeMusic, beachAfterMusic;
        public AudioClip portalBeforeMusic, portalAfterMusic;
        // the same action clips as Level 1 and Level 2
        public AudioClip softStep, jump, disappear, bubble, hmm, oh, grow, magic, sparkle, bark;
        public AudioClip sandStep;
        public AudioClip colorWhoosh, trashPop, lifeBells;
        // the light, happy voice of the first line in the after-story (Audio/StoryAfter/AfterYipee.mp3)
        public AudioClip cheer;
        // Quiet girl sigh for the first before-story line; shared with Before Level 2.
        public AudioClip softAww;
        // happy voices for the last two after-stories (Audio/StoryAfter: yay, woo hoo, wow)
        public AudioClip yay, woohoo, wow;
    }
}
