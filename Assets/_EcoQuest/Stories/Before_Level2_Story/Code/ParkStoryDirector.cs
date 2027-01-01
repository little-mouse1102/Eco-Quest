using UnityEngine;

namespace EcoQuest
{
    // The story in the forgotten park (scene "Before_Level2_Story"). It plays once for each account, the first time the player
    // clicks Level 2 on the Map. At its end Level 2 opens.
    // Tayin and Ashi walk into the grey park, a little colour comes back, but the garbage stays and the fountain is dry.
    // What happens when is in ArriveStory.cs. The pictures are in Stories/Before_Level2_Story; Park_Dead and the garbage are
    // shared with the story after Level 2 (Stories/After_Level2_Story).
    public class ParkStoryDirector : ArriveStory
    {
        public const string SceneName = "Before_Level2_Story";
        protected override string NextPage { get { return LevelScene ?? "Level2_WaterwayCleanup"; } }
        protected override void MarkSeen(PlayerProfile p) { p.seenParkStartStory = true; }

        // ---------- set up ----------

        Layer colourPark;

        protected override void LoadPictures()
        {
            TX = 735f;                                              // the path is a little to the left
            LoadWalk();
            ShareAll("Before_Level2_Story");
            foreach (var n in new[] { "Park_Dead", "Park_Litter" }) Share("After_Level2_Story", n);
        }

        protected override void Prepare()
        {
            gameObject.AddComponent<ParkLevel2Sound>();
            colourPark = NewLayer("Park_Dead", "Shared_Story/StoryTownReveal");
            LoadGarbage("After_Level2_Story", "Park_Litter", 1000f, 1001f);     // it stays: it disappears in the story after Level 2
        }

        protected override void OwnWords(Font font)
        {
            first = NewBubble("Park_Alone", new Vector2(535.3333f, 124.6667f), new Vector2(0.4664f, 0.0134f), new Vector2(18f, 79f), "Nobody plays here anymore...", font);
            second = NewBubble("Park_Dry", new Vector2(460.6667f, 124.6667f), new Vector2(0.4609f, 0.0134f), new Vector2(18f, 79f), "Even the fountain is dry.", font);
            last = NewBubble("Park_Wake", new Vector2(403f, 95.3333f), new Vector2(0.4996f, 0.0245f), new Vector2(0f, 59f), "Let's wake up the park!", font);
        }

        protected override void DrawPlace(float t)
        {
            LookAt(930f, 700f, 1f + 0.2f * Ease(t, 2.8f, 13.5f));   // the camera moves slowly closer
            Page("Park_Grey", 1f);
            Spread(colourPark, t, ColourStart, ColourEnd);
            AllGarbage(t, Color.Lerp(new Color(0.72f, 0.72f, 0.72f), Color.white, Ease(t, ColourStart + 0.3f, ColourStart + 1.5f)));
        }
    }
}
