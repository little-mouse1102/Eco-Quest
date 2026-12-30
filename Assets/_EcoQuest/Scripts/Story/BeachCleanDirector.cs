using UnityEngine;

namespace EcoQuest
{
    // The story after Level 3 (scene "Story_Beach_Clean"). It plays once for each account, after the medals on the
    // Victory page and before the Map opens:
    //   1. Tayin calls the blue sea               2. the garbage on the sand and in the water disappears
    //   3. one big wave comes in and the dark sea turns clear and blue, then the sand turns golden
    //   4. the grass and the flowers grow, the sky opens, and they turn round and jump
    // On the Map the same thing happens next: the litter of Level 3 disappears.
    //
    // The camera, the drawing and the Skip button are in TownStory.cs; the moves are in CleanStory.cs.
    // The pictures are in Resources/StoryBeachClean; Tayin, Ashi and the words share Resources/StoryTownClean and StoryTown.
    public class BeachCleanDirector : CleanStory
    {
        public const string SceneName = "Story_Beach_Clean";
        protected override float End { get { return 14.2f; } }
        const float CleanStart = 3.0f, CleanEnd = 5.0f;             // the garbage disappears
        const float GrowStart = 5.4f, GrowEnd = 11.4f;              // sea, sand, plants, sky: the grow map has all of them
        const float WaveStart = 5.6f, WaveIn = 7.3f;                // the big wave starts far away and reaches the beach
        const float TurnAt = 8.8f;                                  // Tayin and Ashi turn round to us

        protected override void MarkSeen(PlayerProfile p) { p.seenBeachStory = true; }

        // ---------- set up ----------

        Bubble come, woof, blue;
        Layer cleanBeach;

        protected override void LoadPictures()
        {
            TX = 820f;
            LoadPoses();
            ShareAll("StoryBeachClean");
        }

        protected override void Prepare()
        {
            cleanBeach = NewGrowLayer("Beach_Bright", "Beach_Grow");
            LoadGarbage("StoryBeachClean", "Beach_Litter", CleanStart, CleanEnd);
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
            Page("Beach_Dead", 1f);
            Grow(cleanBeach, Part(t, GrowStart, GrowEnd));
            Lights(t);
            AllGarbage(t);
            Wave(t);
            Girl(t, poses, girlJumps);
            Dog(t, TurnAt + 0.15f, dogJumps);

            float head = Ground - TH - 4f;
            Show(come, TX, head, Seen(t, 0.9f, 2.7f));
            Show(woof, AX + 62f * Size, Ground - 224f * Size, Seen(t, 7.3f, 8.4f));
            Show(blue, TX, head - 6f, Seen(t, 11.1f, 13.4f));
            Cover("Story_Vignette", Color.white, 0.35f - 0.25f * Ease(t, 7.6f, 9.6f));                  // dark edges
        }

        // ---------- the sea ----------

        const float Horizon = 419f;
        static readonly float[] shoreX = { 141f, 188f, 309f, 525f, 703f, 938f, 1172f, 1500f, 1650f };
        static readonly float[] shoreY = { 536f, 572f, 609f, 639f, 661f, 677f, 689f, 698f, 702f };

        static float Shore(float x)
        {
            for (int i = 1; i < shoreX.Length; i++)
                if (x < shoreX[i]) return Mathf.Lerp(shoreY[i - 1], shoreY[i], (x - shoreX[i - 1]) / (shoreX[i] - shoreX[i - 1]));
            return shoreY[shoreY.Length - 1];
        }

        // the white top of the big wave. way: 0 = far away, 1 = at the beach. It runs a little up the sand and goes back
        void Wave(float t)
        {
            if (t < WaveStart || t > WaveIn + 1.4f) return;
            float way = t < WaveIn ? Mathf.Pow(Part(t, WaveStart, WaveIn), 1.5f) : 1f + 0.2f * Mathf.Sin(Mathf.PI * 0.5f * Part(t, WaveIn, WaveIn + 0.45f)) - 0.17f * Ease(t, WaveIn + 0.5f, WaveIn + 1.4f);
            float near = 0.22f + 0.78f * Mathf.Min(1f, way), seen = Ease(t, WaveStart, WaveStart + 0.3f) * (1f - Ease(t, WaveIn + 0.6f, WaveIn + 1.4f));
            for (int row = 1; row >= 0; row--)                              // a weaker line behind the big one
                for (int i = 0; i < 20; i++)
                {
                    float x = 130f + i * 92f + 40f * row, shore = Shore(x);
                    float y = Horizon + (shore - Horizon) * way + (5f * Mathf.Sin(x * 0.013f + t * 1.3f) + 3f * Mathf.Sin(i * 2.9f) - 22f * row) * near;
                    float left = y < 485f ? 620f : Mathf.Lerp(500f, 150f, (y - 485f) / 50f), right = y < 540f ? 1960f : Mathf.Lerp(1680f, 1500f, (y - 540f) / 150f);
                    float side = Mathf.Clamp01((x - left) / 90f) * Mathf.Clamp01((right - x) / 90f);
                    if (side <= 0f) continue;
                    float slope = Mathf.Atan2(-(Shore(x + 40f) - Shore(x - 40f)) * way, 80f) * Mathf.Rad2Deg;
                    bool second = i % 3 == 2;
                    float w = second ? 190f : 236f, h = (second ? 34f : 52f) * (0.35f + 0.65f * near) * (1f + 0.12f * Mathf.Sin(t * 4f + i * 2f));
                    var r = Next(second ? "Beach_Foam1" : "Beach_Foam0");
                    Place(r, x, y - h * 0.3f, i % 2 == 0 ? w : -w, h, slope);
                    r.color = new Color(1f, 1f, 1f, seen * side * (row == 0 ? 1f : 0.55f));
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
