using UnityEngine;

namespace EcoQuest
{
    // The story after Level 1 (scene "Story_Town_Clean"). It plays once for each account, after the medals on the
    // Victory page and before the Map opens:
    //   1. Tayin and Ashi look at the town     2. the garbage disappears, first near them and then far away
    //   3. all the bright colours come back    4. the trees, the bushes and the flowers grow, and they turn round and jump
    // On the Map the same thing happens next: the litter of Level 1 disappears.
    //
    // The camera, the drawing and the Skip button are in TownStory.cs; the garbage and the moves are in
    // CleanStory.cs. The pictures are in Resources/StoryTownClean;
    // some are shared with Resources/StoryTown and Resources/Story.
    public class TownCleanDirector : CleanStory
    {
        public const string SceneName = "Story_Town_Clean";
        protected override float End { get { return 13.9f; } }
        const float CleanStart = 3.0f, CleanEnd = 5.2f;             // the garbage disappears
        const float ColourStart = 5.7f, ColourEnd = 7.7f;           // the bright colours spread
        const float GrowStart = 7.5f, GrowEnd = 10.6f;              // the trees grow
        const float TurnAt = 8.0f;                                  // Tayin and Ashi turn round to us

        protected override void MarkSeen(PlayerProfile p) { p.seenTownCleanStory = true; }

        // ---------- set up ----------

        Bubble bye, woof, alive;
        Layer bareTown, greenTown;

        protected override void LoadPictures()
        {
            LoadPoses();
            ShareAll("StoryTownClean");
        }

        protected override void Prepare()
        {
            bareTown = NewLayer("Town_Bare", "StoryTown/StoryTownReveal");
            greenTown = NewGrowLayer("Town_Bright", "Town_Grow");
            LoadGarbage("StoryTownClean", "Town_Litter", CleanStart, CleanEnd);
        }

        protected override void NewWords(Font font)
        {
            // the pivot is the point that touches the head; the words sit in the middle of the bubble
            bye = NewBubble("Town_Bye", new Vector2(344.3333f, 95.3333f), new Vector2(0.4995f, 0.0245f), new Vector2(0f, 59f), "Goodbye, garbage!", font);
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
            AllGarbage(t);
            Girl(t, poses, girlJumps);
            Dog(t, TurnAt + 0.15f, dogJumps);

            float head = Ground - TH - 4f;
            Show(bye, TX, head, Seen(t, 0.9f, 2.7f));
            Show(woof, AX + 62f * Size, Ground - 224f * Size, Seen(t, 6.3f, 7.4f));
            Show(alive, TX, head - 6f, Seen(t, 10.9f, 13.1f));
            Cover("Story_Vignette", Color.white, 0.35f - 0.25f * Ease(t, ColourStart, ColourEnd));      // dark edges
        }
    }
}
