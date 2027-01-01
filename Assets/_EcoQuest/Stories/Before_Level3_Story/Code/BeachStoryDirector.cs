using UnityEngine;

namespace EcoQuest
{
    // The story in the polluted beach (scene "Before_Level3_Story"). It plays once for each account, the first time the player
    // clicks Level 3 on the Map. At its end Level 3 opens.
    // Tayin and Ashi walk into the grey beach, a little colour comes back, but the garbage stays and the sea is full of plastic.
    // What happens when is in ArriveStory.cs. The pictures are in Stories/Before_Level3_Story; Beach_Dead and the garbage are
    // shared with the story after Level 3 (Stories/After_Level3_Story).
    public class BeachStoryDirector : ArriveStory
    {
        public const string SceneName = "Before_Level3_Story";
        protected override string NextPage { get { return LevelScene ?? "Level3_TidalCavern"; } }
        protected override void MarkSeen(PlayerProfile p) { p.seenBeachStartStory = true; }

        // ---------- set up ----------

        Layer greyBeach, colourBeach;

        protected override void LoadPictures()
        {
            TX = 820f;
            LoadWalk();
            ShareAll("Before_Level3_Story");
            foreach (var n in new[] { "Beach_Dead", "Beach_Litter", "Beach_Foam0", "Beach_Foam1", "Beach_Sway" }) Share("After_Level3_Story", n);
        }

        protected override void Prepare()
        {
            gameObject.AddComponent<StorySceneSound>().scene = StoryScene.BeachBefore;
            greyBeach = NewBackBeach("Beach_Grey");
            colourBeach = NewLayer("Beach_Dead", "Shared_Story/StoryTownReveal");
            SeaMoves(colourBeach);
            LoadGarbage("After_Level3_Story", "Beach_Litter", 1000f, 1001f);     // it stays: it disappears in the story after Level 3
        }

        protected override void OwnWords(Font font)
        {
            first = NewBubble("Beach_Sad", new Vector2(426.6667f, 124.6667f), new Vector2(0.4578f, 0.0134f), new Vector2(18f, 79f), "The sea looks so sad...", font);
            second = NewBubble("Beach_Plastic", new Vector2(496f, 124.6667f), new Vector2(0.4637f, 0.0134f), new Vector2(18f, 79f), "The water is full of plastic.", font);
            last = NewBubble("Beach_Save", new Vector2(335f, 95.3333f), new Vector2(0.4995f, 0.0245f), new Vector2(0f, 59f), "Let's save the sea!", font);
        }

        protected override void DrawPlace(float t)
        {
            LookAt(930f, 700f, 1f + 0.2f * Ease(t, 2.8f, 13.5f));   // the camera moves slowly closer
            SeaTime(greyBeach, t);
            SeaTime(colourBeach, t);
            Spread(colourBeach, t, ColourStart, ColourEnd);
            SmallWaves(t, -4f, End, Color.Lerp(new Color(0.74f, 0.74f, 0.73f), new Color(0.86f, 0.83f, 0.75f), Ease(t, ColourStart + 0.3f, ColourStart + 1.5f)));      // under the garbage in the water
            AllGarbage(t, Color.Lerp(new Color(0.72f, 0.72f, 0.72f), Color.white, Ease(t, ColourStart + 0.3f, ColourStart + 1.5f)));
        }
    }
}
