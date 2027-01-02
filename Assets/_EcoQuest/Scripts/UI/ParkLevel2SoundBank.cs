using UnityEngine;

namespace EcoQuest
{
    // The clips of the Level 2 stories (Before_Level2_Story and After_Level2_Story).
    // ParkLevel2Sound reads them by name from Resources/ParkLevel2SoundBank, so no scene references are needed.
    // Footsteps, Ashi and magic share the game palette; dialogue adds park-specific concern and delight.
    public sealed class ParkLevel2SoundBank : ScriptableObject
    {
        public AudioClip wind, fountain, splash, birds, leaves;
        public AudioClip beforeMusic, afterMusic;
        public AudioClip concern, encourage, happy;
        public AudioClip childLaugh;
        public AudioClip beforeThought, beforeResolve;
        public AudioClip softStep, jump, disappear, bubble, hmm, oh, grow, magic, sparkle, bark;
        public AudioClip stoneStep;
        public AudioClip colorWhoosh, trashPop, lifeBells;
        // the light, happy voice of the first line in the after-story (Audio/StoryAfter/AfterYipee.mp3)
        public AudioClip cheer;
    }
}
