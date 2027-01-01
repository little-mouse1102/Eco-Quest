using UnityEngine;

namespace EcoQuest
{
    // The story after Level 2 (scene "After_Level2_Story"). It plays once for each account, after the medals on the
    // Victory page and before the Map opens:
    //   1. Tayin says hello to the forgotten park        2. the garbage disappears
    //   3. the dirty stream turns blue                   4. the dry fountain starts again
    //   5. the grass, the flowers and the big tree grow, the sky opens, and they turn round and jump
    // On the Map the same thing happens next: the litter of Level 2 disappears.
    //
    // The camera, the drawing and the Skip button are in TownStory.cs; the garbage and the moves are in CleanStory.cs.
    // The pictures are in Stories/After_Level2_Story; what every story uses is in Stories/Shared_Story.
    public class ParkCleanDirector : CleanStory
    {
        public const string SceneName = "After_Level2_Story";
        protected override float End { get { return 14.6f; } }
        const float CleanStart = 3.0f, CleanEnd = 5.0f;             // the garbage disappears
        const float GrowStart = 5.4f, GrowEnd = 11.4f;              // stream, fountain, plants, sky: the grow map has all of them
        const float WaterAt = 6.9f;                                 // the fountain starts
        const float TurnAt = 9.0f;                                  // Tayin and Ashi turn round to us

        protected override void MarkSeen(PlayerProfile p) { p.seenParkStory = true; }

        // ---------- set up ----------

        Bubble up, woof, open;
        Layer cleanPark;

        protected override void LoadPictures()
        {
            TX = 735f;                                              // the path is a little to the left
            LoadPoses();
            Share("Shared_Story", "Town_Dot");
            ShareAll("After_Level2_Story");
        }

        protected override void Prepare()
        {
            gameObject.AddComponent<ParkLevel2Sound>().after = true;
            cleanPark = NewGrowLayer("Park_Bright", "Park_Grow");
            LoadGarbage("After_Level2_Story", "Park_Litter", CleanStart, CleanEnd);
        }

        protected override void NewWords(Font font)
        {
            // the pivot is the point that touches the head; the words sit in the middle of the bubble
            up = NewBubble("Park_Up", new Vector2(277f, 95.3333f), new Vector2(0.4994f, 0.0245f), new Vector2(0f, 59f), "Park, wake up!", font);
            woof = NewBubble("Town_Say1", new Vector2(151f, 95.3f), new Vector2(0.4989f, 0.0245f), new Vector2(0f, 59f), "Woof!", font);
            open = NewBubble("Park_Open", new Vector2(406.3333f, 95.3333f), new Vector2(0.4996f, 0.0245f), new Vector2(0f, 59f), "The park is open again!", font);
        }

        // ---------- the story ----------

        static readonly Pose[] poses = { new Pose(2.8f, "Magic"), new Pose(5.1f, "Rest"), new Pose(5.4f, "Magic"), new Pose(6.95f, "Cheer"), new Pose(8.7f, "Rest"), new Pose(TurnAt, "Turn"), new Pose(TurnAt + 0.3f, "Happy") };
        static readonly Jump[] girlJumps = { new Jump(2.85f, 0.34f, 22f), new Jump(7.0f, 0.36f, 34f), new Jump(7.6f, 0.36f, 28f), new Jump(9.5f, 0.46f, 56f), new Jump(10.15f, 0.46f, 56f), new Jump(10.95f, 0.46f, 48f) };
        static readonly Jump[] dogJumps = { new Jump(7.25f, 0.32f, 28f), new Jump(7.65f, 0.3f, 20f), new Jump(9.65f, 0.36f, 34f), new Jump(10.3f, 0.36f, 34f), new Jump(11.05f, 0.34f, 26f) };

        protected override void Draw(float t)
        {
            // the camera starts near them and moves back to show the whole park
            LookAt(Mathf.Lerp(820f, 960f, Ease(t, 4.8f, 7.0f)), 700f, 1.22f - 0.22f * Ease(t, 4.8f, 10.0f));
            Page("Park_Dead", 1f);
            Grow(cleanPark, Part(t, GrowStart, GrowEnd));
            Water(t);
            AllGarbage(t);
            Girl(t, poses, girlJumps);
            Dog(t, TurnAt + 0.15f, dogJumps);

            float head = Ground - TH - 4f;
            Show(up, TX, head, Seen(t, 0.9f, 2.7f));
            Show(woof, AX + 62f * Size, Ground - 224f * Size, Seen(t, 7.2f, 8.3f));
            Show(open, TX, head - 6f, Seen(t, 11.5f, 13.8f));
            Cover("Story_Vignette", Color.white, 0.35f - 0.25f * Ease(t, 8.2f, 10.2f));                 // dark edges
        }

        // the picture already has water; these small drops and lights make it move
        const float MidX = 1441f, Nozzle = 497f, Bowl = 585f, Pool = 762f;
        static readonly float[] falls = { -146f, -128f, -73f, 58f, 108f, 148f };       // where the water runs over the edge of the bowl

        void Water(float t)
        {
            for (int i = 0; i < 11; i++)                                    // lights on the stream
            {
                float shine = Mathf.Sin(t * 2.1f + i * 1.9f), x = 965f + i * 92f;
                if (i >= 4 && i <= 7 || shine <= 0f || t < 6.0f + i * 0.1f) continue;
                Star(x + 14f * Mathf.Sin(i * 5f), 655f + (x - 965f) * 0.085f + 9f * Mathf.Sin(i * 3f), 20f, 0.8f * shine, 10f * i);
            }
            float on = Ease(t, WaterAt, WaterAt + 0.5f);
            if (on <= 0f) return;
            float splash = Hop(t, WaterAt, 0.9f, 1f);
            if (splash > 0f) Glow(MidX, 520f, 420f, 0.5f * splash);
            for (int i = 0; i < 26; i++)                                    // up out of the top and down into the bowl
            {
                float u = Mathf.Repeat(t * 1.15f + i * 0.381f, 1f), side = Mathf.Sin(i * 2.4f), high = 84f + 22f * Mathf.Sin(i * 1.3f);
                Drop(MidX + side * 72f * u, Nozzle - high * 4f * u * (1f - u) * on + (Bowl - Nozzle) * u * u, 6f, 10f, on * Mathf.Min(1f, 5f * (1f - u)));
            }
            on = Ease(t, WaterAt + 0.35f, WaterAt + 0.75f);
            for (int i = 0; i < falls.Length * 4; i++)                      // from the bowl down into the pool
            {
                float u = Mathf.Repeat(t * 1.3f + i * 0.271f, 1f);
                Drop(MidX + falls[i % falls.Length] + 3f * Mathf.Sin(i * 7f), Bowl + 10f + (Pool - Bowl - 10f) * u * u, 5f, 9f + 12f * u, on * Mathf.Min(1f, 6f * (1f - u)));
            }
            for (int i = 0; i < falls.Length; i++)                          // small rings where it falls into the pool
            {
                float u = Mathf.Repeat(t * 1.4f + i * 0.37f, 1f);
                Drop(MidX + falls[i], Pool + 4f, 14f + 34f * u, 4f + 5f * u, on * 0.6f * (1f - u));
            }
        }

        void Drop(float x, float y, float w, float h, float alpha)
        {
            if (alpha <= 0f) return;
            var r = Next("Town_Dot");
            Place(r, x, y, w, h, 0f);
            r.color = new Color(0.93f, 0.98f, 1f, 0.85f * alpha);
        }
    }
}
