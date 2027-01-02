using UnityEngine;

namespace EcoQuest
{
    // The last story (scene "After_Level4_Story"). It plays once for each account, after the Victory page
    // of Level 4, and then the Ending opens. If the player left before it, the Next button on the Map plays it:
    //   1. the garbage disappears
    //   2. it gets dark, and three lights fall from the sky into her hands like shooting stars: they come from the three
    //      places that she cleaned (the town, the park and the sea). Her power is back (she lost it here in the opening story)
    //   3. she raises her hands, the same move as in the opening story: the bright colours come back, and the bare trees get
    //      their leaves, leaf by leaf
    //   4. the stones fly up around the heart and make the portal again, and the green hole opens
    //   5. Tayin jumps in, then Ashi, and it gets black. In the Ending they come out of the same portal, Tayin first again
    //
    // The camera, the drawing and the Skip button are in TownStory.cs; the moves are in CleanStory.cs; the stones are in
    // PortalStones.cs. The pictures are in Stories/After_Level4_Story.
    public class PortalCleanDirector : CleanStory
    {
        public const string SceneName = "After_Level4_Story";
        protected override float End { get { return 27.4f; } }
        const float CleanStart = 3.0f, CleanEnd = 5.0f;             // the garbage disappears
        const float FirstLight = 6.3f, NextLight = 0.7f, Fall = 0.95f;      // the three shooting stars
        const float CloseStart = 8.5f, CloseEnd = 11.6f;            // close to Tayin
        const float PowerAt = 11.9f;                                // she raises her hands
        const float GrowStart = 12.1f, GrowEnd = 16.6f;             // the grow map: ground, plants, sky
        const float LeafStart = 14.3f, LeafEnd = 17.6f;             // the trees and the bushes get their leaves
        const float RiseStart = 14.4f, RiseEnd = 18.3f;             // the stones fly up
        const float HoleAt = 18.5f;                                 // the green hole opens
        const float TayinJump = 24.3f, AshiJump = 25.2f, JumpTime = 1.05f;

        // ---------- when does the story play? ----------

        public static bool ShouldPlay()
        {
            var p = PlayerProfile.Current;
            if (p.seenPortalStory || p.levelsCleared < 4) return false;
            return Application.CanStreamedLevelBeLoaded(SceneName);
        }

        protected override void MarkSeen(PlayerProfile p) { p.seenPortalStory = true; }

        // black, and the Ending comes softly out of it
        protected override void OpenNext() { StoryFade.OpenFromBlack("Ending"); }

        // ---------- set up ----------

        Bubble bye, woof, back, woof2, worlds, go;
        Layer cleanPlace, leaves;

        protected override void LoadPictures()
        {
            TX = 882f;                                              // Tayin and Ashi are in the middle, under the portal
            Ground = 985f;
            LoadPoses();
            Share("Shared_Story", "Story_Tayin_Power");
            Share("Shared_Story", "Town_Bye");
            ShareAll("After_Level4_Story");
            PortalStones.AddPictures(pictures, "");
        }

        protected override void Prepare()
        {
            gameObject.AddComponent<StorySceneSound>().scene = StoryScene.PortalAfter;
            cleanPlace = NewGrowLayer("Portal_Bright", "Portal_Grow");
            leaves = NewGrowLayer("Portal_Leaves", "Portal_Leaves_Grow");
            leaves.picture.transform.position += Vector3.back * 0.01f;      // always on top of the meadow
            var sway = Picture("Portal_Leaves_Sway");
            if (leaves.material != null && sway != null) leaves.material.SetTexture("_SwayTex", sway.texture);
            LoadGarbage("After_Level4_Story", "Portal_Litter", CleanStart, CleanEnd);
        }

        protected override void NewWords(Font font)
        {
            // the pivot is the point that touches the head; the words sit in the middle of the bubble
            bye = NewBubble("Town_Bye", new Vector2(344.3333f, 95.3333f), new Vector2(0.4995f, 0.0245f), new Vector2(0f, 59f), "Goodbye, garbage!", font);
            woof = NewBubble("Town_Say1", new Vector2(151f, 95.3f), new Vector2(0.4989f, 0.0245f), new Vector2(0f, 59f), "Woof!", font);
            woof2 = NewBubble("Town_Say1", new Vector2(151f, 95.3f), new Vector2(0.4989f, 0.0245f), new Vector2(0f, 59f), "Woof!", font);
            back = NewBubble("Portal_Power", new Vector2(373.6667f, 95.3333f), new Vector2(0.4996f, 0.0245f), new Vector2(0f, 59f), "My power... it is back!", font);
            worlds = NewBubble("Portal_Worlds", new Vector2(525f, 95.3333f), new Vector2(0.4997f, 0.0245f), new Vector2(0f, 59f), "Now our worlds are connected!", font);
            go = NewBubble("Portal_Go", new Vector2(265f, 95.3333f), new Vector2(0.4994f, 0.0245f), new Vector2(0f, 59f), "Let's go, Ashi!", font);
        }

        // ---------- the story ----------

        static readonly Pose[] poses = { new Pose(2.8f, "Magic"), new Pose(5.1f, "Rest") };
        static readonly Pose[] happyPoses = { new Pose(19.4f, "Happy"), new Pose(23.8f, "Turn"), new Pose(TayinJump - 0.25f, "Cheer") };
        static readonly Jump[] girlJumps = { new Jump(2.85f, 0.34f, 22f), new Jump(19.6f, 0.46f, 56f), new Jump(20.25f, 0.46f, 50f) };
        static readonly Jump[] dogJumps = { new Jump(5.75f, 0.32f, 24f), new Jump(13.3f, 0.32f, 28f), new Jump(13.7f, 0.3f, 20f), new Jump(19.3f, 0.36f, 34f), new Jump(19.8f, 0.36f, 34f), new Jump(20.4f, 0.34f, 26f), new Jump(22.8f, 0.32f, 24f), new Jump(24.6f, 0.3f, 22f) };

        protected override void Draw(float t)
        {
            float close = Ease(t, CloseStart, CloseStart + 0.8f) * (t < CloseEnd ? 1f : 0f);
            float wide = Ease(t, 4.6f, 6.2f);                                                           // then a cut to the whole place
            LookAt(Mathf.Lerp(PX, TX + 30f, close), Mathf.Lerp(700f, 780f, close), Mathf.Lerp(1.2f - 0.2f * wide, 2f, close));
            Page("Portal_Dead", 1f);
            Grow(cleanPlace, Part(t, GrowStart, GrowEnd));
            Grow(leaves, Part(t, LeafStart, LeafEnd));
            if (leaves.material != null)
            {
                leaves.material.SetFloat("_Wind", Ease(t, LeafEnd, LeafEnd + 1.5f));        // then they move softly in the wind
                leaves.material.SetFloat("_WindTime", t);
            }
            Hole(t);
            float colour = 0.45f + 0.55f * Ease(t, PowerAt, PowerAt + 1.6f);                            // the stones get their power back too
            GarbageAndStones(t, colour, Color.white, i => t < Rise(i));
            Dark(t);                                                                                   // the three lights are easier to see
            Stones(t, colour);
            Dog(t);
            Girl(t);
            ShootingStars(t);
            Flash(t);

            float head = Ground - TH - 4f;
            Show(bye, TX, head, Seen(t, 0.9f, 2.7f));
            Show(back, TX, head, Seen(t, 9.2f, 11.4f));
            Show(woof, AX + 62f * Size, Ground - 224f * Size, Seen(t, 13.2f, 14.2f));
            Show(woof2, AX + 62f * Size, Ground - 224f * Size, Seen(t, 19.2f, 20.3f));
            Show(worlds, TX, head - 6f, Seen(t, 20.4f, 22.5f));
            Show(go, TX, head - 6f, Seen(t, 22.6f, 23.9f));
            Cover("Story_Vignette", Color.white, 0.35f - 0.25f * Ease(t, 13f, 15f));                    // dark edges
        }

        // ---------- the three lights ----------

        static float Lands(int i) { return FirstLight + i * NextLight + Fall; }

        void Dark(float t)
        {
            float dark = Ease(t, 5.2f, 6.2f) * (1f - Ease(t, PowerAt, PowerAt + 0.8f));
            if (dark > 0f) Cover("Story_White", new Color(0.05f, 0.09f, 0.20f), 0.52f * dark);
        }

        // they fall from the sky into her hands, each with a long tail
        void ShootingStars(float t)
        {
            float handX = TX + 52f, handY = Ground - TH * 0.53f;
            for (int i = 0; i < 3; i++)
            {
                float fromX = i == 0 ? 1640f : i == 1 ? 300f : 1400f, fromY = -70f, start = FirstLight + i * NextLight;
                float u = Part(t, start, start + Fall);
                if (u > 0f && u < 1f)
                {
                    float e = u * u * (1.6f - 0.6f * u), dx = handX - fromX, dy = handY - fromY, far = Mathf.Sqrt(dx * dx + dy * dy);
                    float x = fromX + dx * e, y = fromY + dy * e, turn = -Mathf.Atan2(dy, dx) * Mathf.Rad2Deg, tail = 640f * Mathf.Min(1f, u * 3f) * (1f - 0.5f * u);
                    dx /= far; dy /= far;
                    Streak(x - dx * tail * 0.46f, y - dy * tail * 0.46f, tail * 1.15f, 110f, turn, new Color(0.62f, 1f, 0.36f), 0.75f);
                    Streak(x - dx * tail * 0.34f, y - dy * tail * 0.34f, tail * 0.84f, 52f, turn, new Color(0.86f, 1f, 0.62f), 1f);
                    Streak(x - dx * tail * 0.18f, y - dy * tail * 0.18f, tail * 0.5f, 26f, turn, Color.white, 1f);
                    Light(x, y, 270f, 0.95f);
                    Streak(x, y, 100f, 100f, 0f, Color.white, 1f);
                    Star(x, y, 104f, 1f, t * 160f);
                    for (int k = 1; k < 9; k++)                             // small sparks stay behind
                    {
                        float back = tail * (0.25f + k * 0.17f), side = 16f * Mathf.Sin(k * 2.3f + i);
                        Star(x - dx * back - dy * side, y - dy * back + dx * side, 20f - 1.4f * k, 0.9f - 0.08f * k, 40f * k + t * 90f);
                    }
                }
                float hit = Part(t, start + Fall, start + Fall + 0.5f);     // it lands in her hands
                if (hit <= 0f || hit >= 1f) continue;
                Light(handX, handY, 420f * (0.35f + 0.65f * hit), 1f - hit);
                for (int k = 0; k < 8; k++)
                {
                    float a = k * 0.785f + i * 0.4f, r = 25f + 95f * hit * (2f - hit);
                    Star(handX + r * Mathf.Cos(a), handY + r * Mathf.Sin(a), 30f * (1f - 0.5f * hit), 1f - hit, 90f * hit);
                }
            }
        }

        void Streak(float x, float y, float w, float h, float turn, Color c, float alpha)
        {
            var r = Next("Story_Glow");
            Place(r, x, y, w, h, turn);
            r.color = new Color(c.r, c.g, c.b, alpha);
        }

        // ---------- Tayin ----------

        void Girl(float t)
        {
            if (t < 5.9f) Girl(t, poses, girlJumps);
            else if (t < PowerAt) PowerIsBack(t);
            else if (t < 19.4f) UsePower(t);
            else if (t < TayinJump) Girl(t, happyPoses, girlJumps);
            else IntoTheHole("Town_Tayin_Cheer", TX, Ground - TH * 0.5f, TH * 900f / 812f, Part(t, TayinJump, TayinJump + JumpTime), 0f);
        }

        // she opens her hands and the lights fall into them
        void PowerIsBack(float t)
        {
            float handX = TX + 52f, handY = Ground - TH * 0.53f, glow = 0f, s = 1f - 0.05f * Mathf.Sin(Mathf.PI * Part(t, 5.9f, 6.15f)) + 0.007f * Mathf.Sin(t * 2.6f);
            for (int i = 0; i < 3; i++)
            {
                glow += Ease(t, Lands(i), Lands(i) + 0.3f) / 3f;
                s -= 0.035f * Mathf.Sin(Mathf.PI * Part(t, Lands(i), Lands(i) + 0.22f));
            }
            float lift = Hop(t, 9.25f, 0.4f, 26f) * Size;
            Shadow(TX, Ground - 1f, 230f * Size, 1f);
            if (glow > 0f) Light(TX, Ground - TH * 0.5f, 640f, 0.75f * glow);
            Stand("Portal_Tayin_Back", TX, Ground - lift, TH, 1f / s, s);
            if (glow <= 0f) return;
            Light(handX + 2f, handY - 22f - lift, 150f + 12f * Mathf.Sin(t * 6f), 0.85f * glow);
            Streak(handX + 2f, handY - 22f - lift, 46f + 5f * Mathf.Sin(t * 6f), 46f + 5f * Mathf.Sin(t * 6f), 0f, Color.white, 0.95f * glow);
            for (int i = 0; i < 12; i++)                                    // small stars go up from her hands
            {
                float u = Mathf.Repeat(t * 0.6f + i * 0.083f, 1f);
                Star(handX + 80f * Mathf.Sin(i * 2.4f) * (0.4f + u), handY - 30f - 130f * u, 20f, glow * Mathf.Sin(Mathf.PI * u), 60f * u);
            }
        }

        // the same move as in the opening story, but this time it works
        void UsePower(float t)
        {
            float j = Part(t, PowerAt, PowerAt + 0.3f), s = 1f + 0.09f * Mathf.Sin(j * Mathf.PI * 2f) * (1f - j) + 0.006f * Mathf.Sin(t * 20f);
            float power = Ease(t, PowerAt, PowerAt + 0.4f) * (1f - Ease(t, 18.9f, 19.4f)), ring = Part(t, PowerAt + 0.1f, PowerAt + 1.3f);
            if (ring > 0f && ring < 1f) Light(TX, Ground - TH * 0.5f, 500f + 2600f * ring, 0.8f * (1f - ring));      // one big wave of light
            Shadow(TX, Ground - 1f, 230f * Size, 1f);
            Light(TX, Ground - TH * 0.5f, 620f, 0.6f * power);
            Stand("Story_Tayin_Power", TX, Ground, TH * 1.02f, 1f / s, s);
        }

        // ---------- Ashi ----------

        void Dog(float t)
        {
            if (t >= AshiJump) IntoTheHole("Town_Ashi_Happy", AX, Ground - 115f * Size, 229f * Size, Part(t, AshiJump, AshiJump + JumpTime), 1f);
            else Dog(t, 18.9f, dogJumps);
        }

        // a big jump into the hole: they get smaller and turn
        void IntoTheHole(string picture, float x, float y, float h, float u, float turn)
        {
            if (u >= 1f) return;
            float e = u * u * (3f - 2f * u), small = Mathf.Lerp(1f, 0.10f, Mathf.Pow(u, 1.6f));
            var p = Picture(picture);
            if (p == null) return;
            if (u < 0.5f) Shadow(x, Ground - 1f, 230f * Size * (1f - u), 1f - 2f * u);
            var r = Next(picture);
            Place(r, Mathf.Lerp(x, PX, e), Mathf.Lerp(y, PY, e) - 190f * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.8f)), h * small * p.bounds.size.x / p.bounds.size.y, h * small, -(200f + 160f * turn) * u * u);
            r.color = new Color(1f, 1f, 1f, 1f - Part(u, 0.9f, 1f));
        }

        // ---------- the portal ----------

        // the small pieces fly first, then the big stones
        static float Rise(int i) { return Mathf.Lerp(RiseStart, RiseEnd - 1.25f, 1f - i / (float)PortalStones.All.Length); }

        void Stones(float t, float colour)
        {
            var all = PortalStones.All;
            var heart = InTheAir(0, t);
            float call = Ease(t, PowerAt + 0.4f, PowerAt + 1.4f), ready = Hop(t, RiseEnd - 0.1f, 0.6f, 1f);
            Light(heart.x, heart.y, 330f, 0.55f * call + 0.4f * ready);
            for (int i = all.Length - 1; i > 0; i--)                        // first all the light, then the stones on top of it
            {
                float u = Part(t, Rise(i), Rise(i) + 1.25f);
                if (u >= 1f || call <= 0f) continue;
                var p = Fly(i, t, u);
                Light(p.x, p.y, p.z * 1.9f, call * (u <= 0f ? 0.22f + 0.18f * Mathf.Sin(t * 5f + i) : 0.6f * (1f - u)));
            }
            for (int i = all.Length - 1; i > 0; i--)
            {
                float u = Part(t, Rise(i), Rise(i) + 1.25f);
                if (u <= 0f) continue;
                bool extra = i >= PortalStones.InPortal;
                if (u >= 1f && extra) continue;                             // the smallest pieces are a part of the heart now
                var p = Fly(i, t, u);
                float side = i % 2 == 0 ? 1f : -1f, turn = Mathf.Lerp(all[i].turn, InTheAir(i, t).z + side * 360f, Smooth(u));
                StonePicture(all[i], p.x, p.y, p.z, turn, 1f, Color.white);
                float land = Part(t, Rise(i) + 1.1f, Rise(i) + 1.6f);
                if (land > 0f && land < 1f && !extra) Star(p.x, p.y, 20f + p.z * 0.5f, Mathf.Sin(Mathf.PI * land), 40f * land);
            }
            StonePicture(all[0], heart.x, heart.y, all[0].ph * Unit / 100f * (1f + 0.12f * ready + 0.05f * call * Mathf.Sin(t * 3.2f)), 0f, colour, Color.white);
        }

        // x, y = the middle of a stone on its way from the ground (u = 0) to the portal (u = 1), z = its height
        Vector3 Fly(int i, float t, float u)
        {
            var s = PortalStones.All[i];
            bool extra = i >= PortalStones.InPortal;
            float h0 = s.h * 0.7814f, h1 = extra ? 4f : s.ph * Unit / 100f, e = Smooth(u), side = i % 2 == 0 ? 1f : -1f, curve = Mathf.Sin(Mathf.PI * u);
            var to = InTheAir(extra ? 0 : i, t);
            return new Vector3(Mathf.Lerp(FromMeadowX(s.x), to.x, e) + side * 90f * curve, Mathf.Lerp(FromMeadowY(s.y) - h0 / 2f, to.y, e) - 40f * curve, Mathf.Lerp(h0, h1, extra ? u * u : e));
        }

        // the green hole behind the stones: the same picture as on the Login page
        void Hole(float t)
        {
            float before = Ease(t, 16.4f, HoleAt) * (1f - Ease(t, HoleAt, HoleAt + 0.6f)), u = Part(t, HoleAt, HoleAt + 0.95f);
            if (before > 0f) Light(PX, PY, 900f * before, 0.55f * before);
            if (u <= 0f) return;
            float k = 1f - (1f - u) * (1f - u), size = 720f * Unit * 3.06f / 264f * (k + 0.12f * Mathf.Sin(Mathf.PI * u)) * (1f + 0.012f * Mathf.Sin(t * 3f));
            Light(PX, PY, size * 1.35f, 0.5f);
            var r = Next("Portal_Hole");
            float spin = 1f - Part(t, HoleAt, HoleAt + 2.6f);                 // it spins and stops at the same place as in the Ending
            Place(r, PX, PY, size, size, 420f * spin * spin * spin);
            r.color = new Color(1f, 1f, 1f, Mathf.Min(1f, u * 3f));
        }

        void Flash(float t)
        {
            float a = Hop(t, HoleAt - 0.1f, 0.6f, 0.75f);                    // the hole opens
            if (a > 0f) Cover("Story_White", new Color(0.95f, 1f, 0.8f), a);
            foreach (float at in new[] { AshiJump + JumpTime, TayinJump + JumpTime })
            {
                float u = Part(t, at - 0.12f, at + 0.45f);
                if (u > 0f && u < 1f) Light(PX, PY, 700f * (0.4f + 0.6f * u), Mathf.Sin(Mathf.PI * u));
            }
        }

        void Light(float x, float y, float size, float alpha)
        {
            if (alpha <= 0f) return;
            var g = Next("Story_Glow");
            Place(g, x, y, size, size, 0f);
            g.color = new Color(0.82f, 1f, 0.55f, Mathf.Min(1f, alpha));
        }
    }
}
