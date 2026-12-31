using UnityEngine;

namespace EcoQuest
{
    // The story in the grey town (scene "Before_Level1_Story"). It plays once for each account, the first time the player
    // clicks Map and before Level 1:
    // Tayin and Ashi walk into the grey town, the colour comes back, but the garbage and the dead trees stay.
    // What happens when is in ArriveStory.cs. The pictures are in Stories/Before_Level1_Story; what every story uses is in Stories/Shared_Story.
    public class TownStoryDirector : ArriveStory
    {
        public const string SceneName = "Before_Level1_Story";

        // ---------- when does the story play? ----------

        // only before Level 1, and only until it has been seen (or skipped) once
        public static bool ShouldPlay()
        {
            var p = PlayerProfile.Current;
            if (p.seenTownStory || p.levelsCleared > 0) return false;
            return Application.CanStreamedLevelBeLoaded(SceneName);
        }

        protected override void MarkSeen(PlayerProfile p) { p.seenTownStory = true; }

        // ---------- set up ----------

        Layer colourTown;

        protected override void LoadPictures()
        {
            LoadWalk();
            foreach (var n in new[] { "Town_Grey", "Town_Front", "Town_Colour", "Town_Think1", "Town_Still", "Town_Clean" }) Share("Before_Level1_Story", n);
        }

        protected override void Prepare() { gameObject.AddComponent<TownLevel1Sound>(); colourTown = NewLayer("Town_Colour", "Shared_Story/StoryTownReveal"); }

        protected override void OwnWords(Font font)
        {
            first = NewBubble("Town_Think1", new Vector2(464f, 124.7f), new Vector2(0.4612f, 0.0134f), new Vector2(18f, 79f), "The whole town is grey...", font);
            second = NewBubble("Town_Still", new Vector2(517.3333f, 124.6667f), new Vector2(0.4652f, 0.0134f), new Vector2(18f, 79f), "But the garbage is still here.", font);
            last = NewBubble("Town_Clean", new Vector2(305f, 95.3333f), new Vector2(0.4995f, 0.0245f), new Vector2(0f, 59f), "Let's clean it up!", font);
        }

        protected override void DrawPlace(float t)
        {
            // the town, with smoke behind the houses. The camera moves slowly closer
            LookAt(970f, 700f, 1f + 0.28f * Ease(t, 2.8f, 13.5f));
            Page("Town_Grey", 1f);
            Smoke(t * 26f, 520f, 0.34f);
            Smoke(900f - t * 13f, 430f, 0.22f);
            Page("Town_Front", 1f);
            Spread(colourTown, t, ColourStart, ColourEnd);          // the colour spreads from Tayin over the whole town
        }
    }
}
