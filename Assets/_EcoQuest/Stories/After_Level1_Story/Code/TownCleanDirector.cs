using UnityEngine;

namespace EcoQuest
{
    // The story after Level 1 (scene "After_Level1_Story"). It plays once for each account, after the medals on the
    // Victory page and before the Map opens:
    //   1. Tayin feels that a little power is back 2. the garbage disappears, first near them and then far away
    //   3. all the bright colours come back    4. the trees, the bushes and the flowers grow, and they turn round and jump
    //   5. the trees move softly in the wind and some leaves fall
    // On the Map the same thing happens next: the litter of Level 1 disappears.
    //
    // The camera, the drawing and the Skip button are in TownStory.cs; the garbage and the moves are in
    // CleanStory.cs. The pictures are in Stories/After_Level1_Story;
    // what every story uses is in Stories/Shared_Story.
    public class TownCleanDirector : CleanStory
    {
        public const string SceneName = "After_Level1_Story";
        protected override float End { get { return 14.9f; } }
        const float CleanStart = 3.0f, CleanEnd = 5.2f;             // the garbage disappears
        const float ColourStart = 5.7f, ColourEnd = 7.7f;           // the bright colours spread
        const float GrowStart = 7.5f, GrowEnd = 10.6f;              // the trees grow
        const float WindStart = 8.8f;                               // the trees move in the wind, and leaves fall
        const float TurnAt = 8.0f;                                  // Tayin and Ashi turn round to us

        protected override void MarkSeen(PlayerProfile p) { p.seenTownCleanStory = true; }

        // ---------- set up ----------

        Bubble little, woof, alive;
        Layer bareTown, greenTown;

        protected override void LoadPictures()
        {
            LoadPoses();
            ShareAll("After_Level1_Story");
        }

        protected override void Prepare()
        {
            gameObject.AddComponent<TownLevel1Sound>().after = true;
            bareTown = NewLayer("Town_Bare", "Shared_Story/StoryTownReveal");
            greenTown = NewGrowLayer("Town_Bright", "Town_Grow");
            var sway = Picture("Town_Sway");
            if (greenTown.material != null && sway != null) greenTown.material.SetTexture("_SwayTex", sway.texture);
            LoadGarbage("After_Level1_Story", "Town_Litter", CleanStart, CleanEnd);
        }

        protected override void NewWords(Font font)
        {
            // the pivot is the point that touches the head; the words sit in the middle of the bubble
            little = NewBubble("Town_Little", new Vector2(439f, 95.3333f), new Vector2(0.4996f, 0.0245f), new Vector2(0f, 59f), "Oh! A little power is back!", font);
            woof = NewBubble("Town_Say1", new Vector2(151f, 95.3f), new Vector2(0.4989f, 0.0245f), new Vector2(0f, 59f), "Woof!", font);
            alive = NewBubble("Town_Alive", new Vector2(412.3333f, 95.3333f), new Vector2(0.4996f, 0.0245f), new Vector2(0f, 59f), "The town is alive again!", font);
        }

        // ---------- the story ----------

        static readonly Pose[] poses = { new Pose(2.8f, "Magic"), new Pose(5.3f, "Rest"), new Pose(5.5f, "Cheer"), new Pose(7.6f, "Rest"), new Pose(TurnAt, "Turn"), new Pose(TurnAt + 0.3f, "Happy") };
        static readonly Jump[] girlJumps = { new Jump(2.85f, 0.34f, 22f), new Jump(5.55f, 0.36f, 34f), new Jump(6.15f, 0.36f, 28f), new Jump(8.5f, 0.46f, 56f), new Jump(9.15f, 0.46f, 56f), new Jump(9.95f, 0.46f, 48f) };
        static readonly Jump[] dogJumps = { new Jump(6.35f, 0.32f, 28f), new Jump(6.75f, 0.3f, 20f), new Jump(8.65f, 0.36f, 34f), new Jump(9.3f, 0.36f, 34f), new Jump(10.05f, 0.34f, 26f) };

        protected override void Draw(float t)
        {
            LookAt(970f, 700f, 1.26f - 0.26f * Ease(t, 4.6f, 10.2f));      // the camera moves back to show the whole town
            Page("Town_Soft", 1f);
            Spread(bareTown, t, ColourStart, ColourEnd);
            Grow(greenTown, Part(t, GrowStart, GrowEnd));
            if (greenTown.material != null)
            {
                greenTown.material.SetFloat("_Wind", Ease(t, WindStart, WindStart + 1.5f));
                greenTown.material.SetFloat("_WindTime", t);
            }
            AllGarbage(t);
            Leaves(t, false);
            Girl(t, poses, girlJumps);
            Dog(t, TurnAt + 0.15f, dogJumps);
            Leaves(t, true);

            float head = Ground - TH - 4f;
            Show(little, TX, head, Seen(t, 0.9f, 2.7f));
            Show(woof, AX + 62f * Size, Ground - 224f * Size, Seen(t, 6.3f, 7.4f));
            Show(alive, TX, head - 6f, Seen(t, 10.9f, 13.1f));
            Cover("Story_Vignette", Color.white, 0.35f - 0.25f * Ease(t, ColourStart, ColourEnd));      // dark edges
        }

        // ---------- the leaves ----------

        // where a leaf leaves its tree (x, y), how far the wind takes it to the side, where it lands, when it starts, how long it falls
        struct Leaf { public float x, y, side, land, start, time; public Leaf(float x, float y, float side, float land, float start, float time) { this.x = x; this.y = y; this.side = side; this.land = land; this.start = start; this.time = time; } }
        static readonly Leaf[] leaves =
        {
            new Leaf(665f, 640f, 70f, 850f, 9.4f, 2.0f), new Leaf(430f, 105f, 260f, 890f, 10.0f, 4.1f), new Leaf(1500f, 80f, -190f, 860f, 10.1f, 4.2f),
            new Leaf(300f, 190f, 90f, 930f, 10.3f, 3.8f), new Leaf(1610f, 185f, -110f, 940f, 10.5f, 3.8f), new Leaf(380f, 95f, 480f, 800f, 10.7f, 4.4f),
            new Leaf(1560f, 100f, -420f, 830f, 10.9f, 4.4f), new Leaf(455f, 60f, 130f, 960f, 11.2f, 4.3f), new Leaf(1480f, 60f, -60f, 900f, 11.4f, 4.2f),
            new Leaf(640f, 600f, 60f, 860f, 11.6f, 2.2f), new Leaf(330f, 170f, 330f, 870f, 11.8f, 4.2f), new Leaf(1640f, 190f, -260f, 950f, 12.0f, 4.0f),
            new Leaf(420f, 90f, 220f, 900f, 12.4f, 4.2f), new Leaf(1530f, 90f, -300f, 880f, 12.6f, 4.2f),
        };

        // front: every third leaf falls in front of Tayin and Ashi, the others behind them
        void Leaves(float t, bool front)
        {
            for (int i = 0; i < leaves.Length; i++)
            {
                var leaf = leaves[i];
                float u = (t - leaf.start) / leaf.time;
                if (u <= 0f || u >= 1.25f || i % 3 == 0 != front) continue;
                float fall = Mathf.Min(1f, u), swing = leaf.time * fall * 2.6f + i * 1.3f;            // it swings from side to side and lands
                float x = leaf.x + leaf.side * fall + 34f * Mathf.Sin(swing) * Mathf.Min(1f, 4f * fall), y = Mathf.Lerp(leaf.y, leaf.land, fall) + 9f * Mathf.Cos(2f * swing);
                float size = 44f + 5f * (i % 4), turn = 0.55f + 0.45f * Mathf.Cos(swing * 1.4f + i);
                var r = Next("Town_Leaf");
                Place(r, x, y, size * 0.8f * turn, size, 50f * Mathf.Cos(swing) + 40f * i);
                r.color = new Color(0.74f, 0.86f, 0.62f, Mathf.Min(1f, u * 8f) * (1f - Part(u, 1.02f, 1.25f)));
            }
        }
    }
}
