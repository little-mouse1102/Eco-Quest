using UnityEngine;

namespace EcoQuest
{
    // What the stories before a level share: Tayin and Ashi come to a grey place, a little colour comes back, but the
    // garbage and the dead plants stay. It means the same as on the Map: colour = open, no garbage = clean.
    //   1. they walk in from the left              2. they stop and turn to look
    //   3. she thinks "..." and then the first words   4. the colour spreads from Tayin
    //   5. she sees what is still wrong, and wants to help
    // The camera, the drawing and the Skip button are in TownStory.cs.
    public abstract class ArriveStory : TownStory
    {
        // ---------- which story comes before a level? ----------

        // the level that opens after the story; the Map sets it. null = the story was opened by itself in Unity
        public static string LevelScene;

        // the player clicks this level (1-4) on the Map: the scene name of the story that has to play first, or null.
        // The story of Level 1 is not here: it plays before the Map opens (see HomeMenu.cs)
        public static string NextScene(int level)
        {
            var p = PlayerProfile.Current;
            string scene = null;
            if (level == 2 && p.levelsCleared == 1 && !p.seenParkStartStory) scene = ParkStoryDirector.SceneName;
            else if (level == 3 && p.levelsCleared == 2 && !p.seenBeachStartStory) scene = BeachStoryDirector.SceneName;
            else if (level == 4 && p.levelsCleared == 3 && !p.seenPortalStartStory) scene = PortalStoryDirector.SceneName;
            return scene != null && Application.CanStreamedLevelBeLoaded(scene) ? scene : null;
        }

        // ---------- the same for all of them ----------

        protected override float End { get { return 14.8f; } }
        protected const float ColourStart = 7.5f, ColourEnd = 10.1f;    // the colour spreads
        public const float WalkStart = .35f, WalkEnd = 3.45f;
        public const int WalkContactA = 3, WalkContactB = 9;

        Bubble thinking, woof;
        protected Bubble first, second, last;                           // the words of this story

        protected abstract void OwnWords(Font font);                    // makes first, second and last
        protected abstract void DrawPlace(float t);                     // the camera and the place

        protected void LoadWalk()
        {
            for (int i = 0; i < 12; i++) Share("Shared_Story", "Story_Tayin_Walk_" + i.ToString("00"));
            for (int i = 0; i < 16; i++) Share("Shared_Story", "Town_Ashi_Walk_" + i.ToString("00"));
            foreach (var n in new[] { "Town_Ashi_Body", "Town_Ashi_Tail", "Town_Tayin_Back", "Town_Think0", "Town_Say1", "Town_Dot" }) Share("Shared_Story", n);
        }

        protected override void NewWords(Font font)
        {
            // the pivot is the point that touches the head; the words sit in the middle of the bubble
            thinking = NewBubble("Town_Think0", new Vector2(174.3f, 124.7f), new Vector2(0.3958f, 0.0134f), new Vector2(18f, 79f), "", font);
            woof = NewBubble("Town_Say1", new Vector2(151f, 95.3f), new Vector2(0.4989f, 0.0245f), new Vector2(0f, 59f), "Woof!", font);
            OwnWords(font);
            thinking.dots = new RectTransform[3];
            for (int i = 0; i < 3; i++)
            {
                var dot = NewImage(thinking.box, "Dot" + i, Picture("Town_Dot"));
                dot.color = new Color(0.43f, 0.47f, 0.39f);
                dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = thinking.box.pivot;
                dot.rectTransform.sizeDelta = new Vector2(13f, 13f);
                dot.rectTransform.anchoredPosition = new Vector2(18f + (i - 1) * 24f, 78f);
                thinking.dots[i] = dot.rectTransform;
            }
        }

        // The walk picture advances once every 27 * 0.64 pixels. The frames 3 and 9 are the
        // two foot contacts; TownLevel1Sound uses WalkFrameAt so the step sound follows them.
        public static int WalkFrameAt(float t, float targetX = 915f)
        {
            float u = Part(t, WalkStart, WalkEnd);
            float way = (u < .86f ? u : .86f + (u - .86f) * (1f - .45f * (u - .86f) / .14f)) / .937f;
            float girl = Mathf.Lerp(-60f, targetX, way);
            return Mathf.FloorToInt((girl + 200f) / (27f * .64f)) % 12;
        }

        // ---------- the story ----------

        protected override void Draw(float t)
        {
            DrawPlace(t);
            tint = Color.Lerp(Dull, Color.white, Ease(t, ColourStart, ColourStart + 0.7f));

            float turn = Part(t, 3.68f, 3.92f), narrow = 1f - 0.3f * Mathf.Sin(turn * Mathf.PI);
            if (turn < 0.5f)
            {
                // 1. they walk in, and slow down a little at the end
                float u = Part(t, WalkStart, WalkEnd);
                float way = (u < 0.86f ? u : 0.86f + (u - 0.86f) * (1f - 0.45f * (u - 0.86f) / 0.14f)) / 0.937f;
                float girl = Mathf.Lerp(-60f, TX, way), dog = girl + AX - TX + 64f * Size * (1f - Ease(u, 0.55f, 1f));   // Ashi walks a little in front
                int step = u < 1f ? WalkFrameAt(t, TX) : 0;
                int paw = Mathf.FloorToInt((dog + 200f) / (15f * Size)) % 16;
                Shadow(girl, Ground - 1f, 210f * Size, 1f);
                Shadow(dog, Ground, 200f * Size, 1f);
                Stand("Story_Tayin_Walk_" + step.ToString("00"), girl, Ground, TH, narrow, 1f);
                Stand("Town_Ashi_Walk_" + paw.ToString("00"), dog, Ground + 1f, 240f * Size, narrow, 1f);
            }
            else
            {
                // 2. they look at the town
                Shadow(TX, Ground - 1f, 230f * Size, 1f);
                Stand("Town_Tayin_Back", TX, Ground, TH, narrow, 1f + 0.007f * Mathf.Sin(t * 2.4f));
                float happy = Ease(t, 8.5f, 8.8f) * (1f - 0.75f * Ease(t, 10.2f, 10.8f)) + 0.75f * Ease(t, 12.6f, 12.9f);
                Ashi(t, (Hop(t, 8.8f, 0.32f, 28f) + Hop(t, 9.2f, 0.3f, 20f)) * Size, happy);
            }

            // the words above their heads
            float head = Ground - TH - 4f;
            Show(thinking, TX, head, Seen(t, 4.3f, 5.75f));
            for (int i = 0; i < 3; i++)
            {
                thinking.dots[i].localScale = Vector3.one * Ease(t, 4.45f + 0.27f * i, 4.6f + 0.27f * i);
                var p = thinking.dots[i].anchoredPosition;
                p.y = 78f + 4f * Mathf.Sin(t * 6f - i * 0.9f);
                thinking.dots[i].anchoredPosition = p;
            }
            Show(first, TX, head, Seen(t, 5.7f, 7.6f));
            Show(woof, AX + 62f * Size, Ground - 224f * Size, Seen(t, 8.8f, 9.8f));
            Show(second, TX, head, Seen(t, 10.2f, 12.3f));
            Show(last, TX, head, Seen(t, 12.5f, 14.2f));

            Cover("Story_Vignette", Color.white, 0.35f);            // dark edges
        }
    }
}
