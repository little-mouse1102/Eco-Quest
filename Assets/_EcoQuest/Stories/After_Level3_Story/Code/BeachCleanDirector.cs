using UnityEngine;

namespace EcoQuest
{
    // The story after Level 3 (scene "After_Level3_Story"). It plays once for each account, after the medals on the
    // Victory page and before the Map opens:
    //   1. Tayin calls the blue sea               2. the garbage on the sand and in the water disappears
    //   3. one big wave comes in and the dark sea turns clear and blue, then the sand turns golden
    //      after it, small and slow waves come in until the end
    //   4. the grass and the flowers grow, the sky opens, and they turn round and jump
    // On the Map the same thing happens next: the litter of Level 3 disappears.
    //
    // The camera, the drawing and the Skip button are in TownStory.cs; the moves are in CleanStory.cs.
    // The pictures are in Stories/After_Level3_Story; what every story uses is in Stories/Shared_Story.
    public class BeachCleanDirector : CleanStory
    {
        public const string SceneName = "After_Level3_Story";
        protected override float End { get { return 14.2f; } }
        const float CleanStart = 3.0f, CleanEnd = 5.0f;             // the garbage disappears
        const float GrowStart = 5.4f, GrowEnd = 11.4f;              // sea, sand, plants, sky: the grow map has all of them
        const float WaveStart = 5.6f, WaveIn = 7.3f;                // the big wave starts far away and reaches the beach
        const float TurnAt = 8.8f;                                  // Tayin and Ashi turn round to us

        protected override void MarkSeen(PlayerProfile p) { p.seenBeachStory = true; }

        // ---------- set up ----------

        Bubble come, woof, blue;
        Layer deadBeach, cleanBeach;

        protected override void LoadPictures()
        {
            TX = 820f;
            LoadPoses();
            ShareAll("After_Level3_Story");
        }

        protected override void Prepare()
        {
            gameObject.AddComponent<StorySceneSound>().scene = StoryScene.BeachAfter;
            deadBeach = NewBackBeach("Beach_Dead");
            cleanBeach = NewGrowLayer("Beach_Bright", "Beach_Grow");
            SeaMoves(cleanBeach);
            LoadGarbage("After_Level3_Story", "Beach_Litter", CleanStart, CleanEnd);
        }

        protected override void NewWords(Font font)
        {
            // the pivot is the point that touches the head; the words sit in the middle of the bubble
            come = NewBubble("Beach_Come", new Vector2(373.6667f, 95.3333f), new Vector2(0.4996f, 0.0245f), new Vector2(0f, 59f), "Come back, blue sea!", font);
            woof = NewBubble("Town_Say1", new Vector2(151f, 95.3f), new Vector2(0.4989f, 0.0245f), new Vector2(0f, 59f), "Woof!", font);
            blue = NewBubble("Beach_Blue", new Vector2(382.3333f, 95.3333f), new Vector2(0.4996f, 0.0245f), new Vector2(0f, 59f), "The sea is blue again!", font);
        }

        // ---------- the story ----------

        static readonly Pose[] poses = { new Pose(2.8f, "Magic"), new Pose(5.1f, "Rest"), new Pose(5.4f, "Magic"), new Pose(7.2f, "Cheer"), new Pose(8.5f, "Rest"), new Pose(TurnAt, "Turn"), new Pose(TurnAt + 0.3f, "Happy") };
        static readonly Jump[] girlJumps = { new Jump(2.85f, 0.34f, 22f), new Jump(7.25f, 0.36f, 34f), new Jump(7.8f, 0.36f, 28f), new Jump(9.3f, 0.46f, 56f), new Jump(9.95f, 0.46f, 56f), new Jump(10.7f, 0.46f, 48f) };
        static readonly Jump[] dogJumps = { new Jump(7.35f, 0.32f, 28f), new Jump(7.75f, 0.3f, 20f), new Jump(9.45f, 0.36f, 34f), new Jump(10.1f, 0.36f, 34f), new Jump(10.8f, 0.34f, 26f) };

        protected override void Draw(float t)
        {
            // the camera starts near them and moves back to show the whole beach
            LookAt(Mathf.Lerp(880f, 960f, Ease(t, 4.6f, 7.0f)), 700f, 1.22f - 0.22f * Ease(t, 4.6f, 9.6f));
            SeaTime(deadBeach, t);
            SeaTime(cleanBeach, t);
            Grow(cleanBeach, Part(t, GrowStart, GrowEnd));
            Lights(t);
            SmallWaves(t, -4f, WaveStart - 2f, new Color(0.86f, 0.83f, 0.75f, 1f - Ease(t, WaveStart - 0.2f, WaveStart + 0.7f)));      // until the big wave comes
            AllGarbage(t);
            Waves(t);
            Girl(t, poses, girlJumps);
            Dog(t, TurnAt + 0.15f, dogJumps);

            float head = Ground - TH - 4f;
            Show(come, TX, head, Seen(t, 0.9f, 2.7f));
            Show(woof, AX + 62f * Size, Ground - 224f * Size, Seen(t, 7.3f, 8.4f));
            Show(blue, TX, head - 6f, Seen(t, 11.1f, 13.4f));
            Cover("Story_Vignette", Color.white, 0.35f - 0.25f * Ease(t, 7.6f, 9.6f));                  // dark edges
        }

        // ---------- the sea ----------

        // one big wave cleans the sea. After it the sea is quiet again: mostly small, slow waves
        void Waves(float t)
        {
            SmallWaves(t, WaveIn + 0.2f, End, Color.white);
            OneWave(t, WaveStart, WaveIn, 1f, 0f, Color.white);
            // two longer waves follow the big one, one at a time. They become clear on their way to the beach, not at the horizon
            for (int n = 0; n < 2; n++)
            {
                float start = 7.5f + 2.9f * n;
                OneWave(t, start, start + 2.9f, 0.68f, 37f * n + 20f, new Color(1f, 1f, 1f, 0.9f * Ease(t, start + 0.5f, start + 1.5f)));
            }
        }

        // the clean sea shines in the sun
        void Lights(float t)
        {
            float on = Ease(t, WaveIn + 0.6f, WaveIn + 2f);
            if (on <= 0f) return;
            for (int i = 0; i < 22; i++)
            {
                float shine = Mathf.Sin(t * 2.2f + i * 1.9f), x = 640f + (i * 397f) % 1230f, y = 436f + (i * 53f) % 130f;
                if (shine > 0f && (y < 520f || x < 1620f)) Star(x, y, 12f + (y - 430f) * 0.11f, 0.85f * shine * on, 8f * i);
            }
        }
    }
}
