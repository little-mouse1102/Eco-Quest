using UnityEngine;

namespace EcoQuest
{
    // The story at the broken portal (scene "Before_Level4_Story"). It plays once for each account, the first time the player
    // clicks Level 4 on the Map. At its end Level 4 opens.
    // Tayin and Ashi come back to the place where she fell to Earth (the opening story). A little colour comes back, but the
    // garbage stays, and the stones of her portal lie broken between it. Only the heart still floats in the air.
    // What happens when is in ArriveStory.cs. The pictures are in Stories/Before_Level4_Story; Portal_Dead and the garbage are
    // shared with the story after Level 4 (Stories/After_Level4_Story); the stones are in PortalStones.cs.
    public class PortalStoryDirector : ArriveStory
    {
        public const string SceneName = "Before_Level4_Story";
        protected override string NextPage { get { return LevelScene ?? "Level4_Stoneworks"; } }
        protected override void MarkSeen(PlayerProfile p) { p.seenPortalStartStory = true; }

        // ---------- set up ----------

        Layer colourPlace;

        protected override void LoadPictures()
        {
            TX = 882f;                                              // in the middle, at the same place as in the story after Level 4
            Ground = 985f;
            LoadWalk();
            PortalStones.AddPictures(pictures, "");
            ShareAll("Before_Level4_Story");
            foreach (var n in new[] { "Portal_Dead", "Portal_Litter" }) Share("After_Level4_Story", n);
        }

        protected override void Prepare()
        {
            gameObject.AddComponent<StorySceneSound>().scene = StoryScene.PortalBefore;
            colourPlace = NewLayer("Portal_Dead", "Shared_Story/StoryTownReveal");
            LoadGarbage("After_Level4_Story", "Portal_Litter", 1000f, 1001f);     // it stays: it disappears in the story after Level 4
        }

        protected override void OwnWords(Font font)
        {
            first = NewBubble("Portal_Know", new Vector2(366.6667f, 124.6667f), new Vector2(0.4509f, 0.0134f), new Vector2(18f, 79f), "I know this place...", font);
            second = NewBubble("Portal_Broken", new Vector2(444.6667f, 124.6667f), new Vector2(0.4595f, 0.0134f), new Vector2(18f, 79f), "My portal... it is broken.", font);
            last = NewBubble("Portal_Last", new Vector2(415f, 95.3333f), new Vector2(0.4996f, 0.0245f), new Vector2(0f, 59f), "One last place to clean!", font);
        }

        protected override void DrawPlace(float t)
        {
            LookAt(PX, 700f, 1f + 0.2f * Ease(t, 2.8f, 13.5f));   // the camera moves slowly closer
            Page("Portal_Grey", 1f);
            Spread(colourPlace, t, ColourStart, ColourEnd);
            // at first everything is grey, the same as in the opening story. Then the garbage gets its own colours back
            garbageColour = Ease(t, ColourStart + 0.3f, ColourStart + 1.5f);
            OpeningSmoke(t, 0.24f - 0.12f * garbageColour);
            float colour = 0.45f * Ease(t, ColourStart + 0.5f, ColourStart + 2f);              // grey, then a soft green
            GarbageAndStones(t, colour, Color.white, i => true);
            HeartInTheAir(t, colour, Color.white);
        }
    }
}
