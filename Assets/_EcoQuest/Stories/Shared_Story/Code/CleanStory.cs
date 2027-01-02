using UnityEngine;

namespace EcoQuest
{
    // What the stories after a level share: which one is next, the plants that grow back,
    // and the moves of Tayin and Ashi. Every story is between the Victory page and the Map, once for each account.
    public abstract class CleanStory : TownStory
    {
        // ---------- which story comes before the Map? ----------

        // the scene name of the story that this account has to see now, or null
        public static string NextScene()
        {
            var p = PlayerProfile.Current;
            string scene = null;
            if (p.levelsCleared == 1 && !p.seenTownCleanStory) scene = TownCleanDirector.SceneName;
            else if (p.levelsCleared == 2 && !p.seenParkStory) scene = ParkCleanDirector.SceneName;
            else if (p.levelsCleared == 3 && !p.seenBeachStory) scene = BeachCleanDirector.SceneName;
            // the story after Level 4 is not here: it opens the Ending, not the Map (see VictoryScene.cs and PortalCleanDirector.cs)
            return scene != null && Application.CanStreamedLevelBeLoaded(scene) ? scene : null;
        }

        // ---------- the town or park grows back ----------

        // a clean picture that appears bit by bit. The grow map says when every spot appears (see StoryTownGrow.shader)
        protected Layer NewGrowLayer(string picture, string map)
        {
            var layer = NewLayer(picture, "Shared_Story/StoryTownGrow");
            var m = Picture(map);
            if (layer.material != null && m != null) layer.material.SetTexture("_GrowTex", m.texture);
            return layer;
        }

        // grow: 0 = nothing yet, 1 = everything is there
        protected void Grow(Layer layer, float grow)
        {
            ShowLayer(layer, grow > 0f, Smooth(grow));
            if (layer.material != null) layer.material.SetFloat("_Grow", 0.05f + 1.1f * grow);
        }

        // ---------- Tayin and Ashi ----------

        // the pictures of Tayin that every story after a level uses
        protected void LoadPoses()
        {
            foreach (var n in new[] { "Town_Ashi_Body", "Town_Ashi_Tail", "Town_Say1" }) Share("Shared_Story", n);
            foreach (var n in new[] { "Town_Star", "Town_Ashi_Happy" }) Share("Shared_Story", n);
            foreach (var n in new[] { "Rest", "Magic", "Cheer", "Turn", "Jump", "Happy" }) Share("Shared_Story", "Town_Tayin_" + n);
        }

        // from second "at" she has this pose: Rest, Magic (one hand up), Cheer (both hands up), Turn, Happy (looks at us)
        protected struct Pose { public float at; public string name; public Pose(float at, string name) { this.at = at; this.name = name; } }
        // one jump: when, how long and how high
        protected struct Jump { public float at, time, height; public Jump(float at, float time, float height) { this.at = at; this.time = time; this.height = height; } }

        protected float Lift(float t, Jump[] jumps)
        {
            float lift = 0f;
            foreach (var j in jumps) lift += Hop(t, j.at, j.time, j.height);
            return lift;
        }

        protected void Girl(float t, Pose[] poses, Jump[] jumps)
        {
            float lift = Lift(t, jumps), stretch = 1f;
            string pose = "Rest";
            foreach (var p in poses)
            {
                if (t >= p.at) pose = p.name;
                // a small stretch after every change of pose, so it does not jump from one picture to the next
                stretch -= 0.06f * Mathf.Sin(Mathf.PI * Part(t, p.at, p.at + 0.2f));
            }
            if (pose == "Happy" && lift > 16f) pose = "Jump";
            if (lift <= 0f) stretch += 0.007f * Mathf.Sin(t * 2.4f);
            float high = Mathf.Min(1f, lift / 56f);
            Shadow(TX, Ground - 1f, 230f * Size * (1f - 0.25f * high), 1f - 0.4f * high);
            // her pictures are 900 high; she is 812 of that, with 44 empty below her feet
            Stand("Town_Tayin_" + pose, TX, Ground + TH * 44f / 812f - lift * Size * 1.3f, TH * 900f / 812f, 1f, stretch);
        }

        // turnAt: he turns round to us
        protected void Dog(float t, float turnAt, Jump[] jumps)
        {
            float lift = Lift(t, jumps) * Size;
            float turn = Part(t, turnAt, turnAt + 0.3f), narrow = 1f - 0.45f * Mathf.Sin(turn * Mathf.PI);
            if (turn >= 0.5f)
            {
                Shadow(AX, Ground, 190f * Size, 1f - Mathf.Min(1f, lift / 120f));
                Stand("Town_Ashi_Happy", AX, Ground + 3f * Size - lift, 229f * Size, narrow, 1f + 0.009f * Mathf.Sin(t * 3.1f));
                return;
            }
            Ashi(t, lift, Ease(t, 2.9f, 3.3f), narrow);
        }
    }
}
