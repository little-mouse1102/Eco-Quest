using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EcoQuest
{
    // Everything that the stories with Tayin and Ashi share: the camera, the pictures, the words, the Skip button and the end.
    //   ArriveStory.cs   the stories before a level:  TownStoryDirector.cs (Level 1), ParkStoryDirector.cs (2), BeachStoryDirector.cs (3), PortalStoryDirector.cs (4)
    //   CleanStory.cs    the stories after a level:   TownCleanDirector.cs (Level 1), ParkCleanDirector.cs (2), BeachCleanDirector.cs (3), PortalCleanDirector.cs (4)
    //
    // How it works: "clock" is the time in seconds. Every frame, DrawStory(clock) places all the pictures for that
    // moment, from back to front. Positions are pixels of the town picture (x to the right, y down), and (x, y) of a
    // character is the place of its feet.
    public abstract class TownStory : MonoBehaviour
    {
        const float Begin = -0.6f;
        protected const float PageW = 1920f, PageH = 1012f;         // size of the town picture
        protected const float Size = 0.64f;                         // how big Tayin and Ashi are in the town (bigger number = bigger)
        protected float Ground = 935f;                              // the height of their feet
        protected float TX = 915f;                                  // where Tayin stands
        protected float AX { get { return TX + 246f * Size; } }     // where Ashi sits
        protected const float TH = 440f * Size;                     // Tayin's height: a little smaller than a door
        protected static readonly Color Dull = new Color(0.86f, 0.85f, 0.83f);    // in the grey town the characters are a little grey too

        // ---------- what every story brings ----------

        protected abstract float End { get; }                       // length in seconds
        protected virtual string NextPage { get { return "Map"; } }  // the scene that opens at the end
        protected abstract void LoadPictures();
        protected abstract void Prepare();                          // town layers and other things that are made once
        protected abstract void NewWords(Font font);
        protected abstract void Draw(float t);
        protected abstract void MarkSeen(PlayerProfile p);

        // ---------- set up ----------

        protected class Bubble { public RectTransform box; public CanvasGroup group; public RectTransform[] dots; }

        protected readonly Dictionary<string, Sprite> pictures = new Dictionary<string, Sprite>();
        readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        int used, frames;
        Camera cam;
        Canvas canvas;
        CanvasGroup skipGroup;
        float clock = Begin, leaving = -1f;             // leaving: seconds since the end (or Skip), -1 = not yet
        bool gone;
        protected Color tint = Color.white;
        float cx, cy, halfW, halfH;                     // the camera, in pixels of the town picture

        void Awake()
        {
            Time.timeScale = 1f;
            GameSettings.Apply();
            foreach (var n in new[] { "Shadow", "Smoke", "Glow", "Vignette", "White", "Skip" }) Share("Shared_Story", "Story_" + n);
            // The after-stories use the same gold sparkle that Home uses when a decoration is removed.
            Share("HomeGarden", "Gold_Sparkle");
            LoadPictures();

            cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            var bars = new GameObject("Black bars").AddComponent<Camera>();      // clears the part of the window outside the story
            bars.depth = cam.depth - 1f;
            bars.cullingMask = 0;
            bars.clearFlags = CameraClearFlags.SolidColor;
            bars.backgroundColor = Color.black;

            Prepare();
            BuildWords();
            DrawStory(clock);
        }

        protected void ShareAll(string folder) { foreach (var s in Resources.LoadAll<Sprite>(folder)) pictures[s.name] = s; }

        protected void Share(string folder, string name)
        {
            var s = Resources.Load<Sprite>(folder + "/" + name);
            if (s != null) pictures[name] = s;
        }

        void Update()
        {
            frames++;
            if (gone || frames < 3) return;                         // let the scene finish loading first
            float step = Mathf.Min(Time.deltaTime, 0.1f);
            clock = Mathf.Min(clock + step, End);
            if (leaving < 0f && clock >= End) Leave();
            if (leaving >= 0f)
            {
                leaving += step;
                if (leaving >= 0.4f) gone = true;
            }
            DrawStory(clock);
            if (gone) OpenNext();
        }

        protected virtual void OpenNext() { LoadingScreen.Go(NextPage); }

        // the end of the story, or the player pressed Skip. Both count as seen.
        void Leave()
        {
            if (leaving >= 0f) return;
            leaving = 0f;
            skipGroup.interactable = skipGroup.blocksRaycasts = false;
            MarkSeen(PlayerProfile.Current);
            PlayerProfile.Current.Save();
        }

        void DrawStory(float t)
        {
            used = 0;
            ShowSkip(leaving >= 0f ? Mathf.Clamp01(1f - leaving / 0.25f) : Ease(t, 0.8f, 1.8f));
            var storySound = GetComponent<TownLevel1Sound>();
            if (storySound != null) storySound.Tick(t, leaving);
            var parkSound = GetComponent<ParkLevel2Sound>();
            if (parkSound != null) parkSound.Tick(t, leaving);
            var sceneSound = GetComponent<StorySceneSound>();
            if (sceneSound != null) sceneSound.Tick(t, leaving);
            Draw(t);
            // black at the start, at the end and after Skip
            float black = Mathf.Max(1f - Ease(t, -0.5f, 0.4f), Ease(t, End - 0.7f, End - 0.1f));
            if (leaving >= 0f) black = Mathf.Max(black, Mathf.Clamp01(leaving / 0.35f));
            if (black > 0f) Cover("Story_White", Color.black, black);
            for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
        }

        // ---------- the garbage ----------

        class Litter { public int number; public string picture; public float x, y, w, h, start, ground; public bool swims, heap, soil; }
        readonly List<Litter> litter = new List<Litter>();
        readonly List<Litter> scraps = new List<Litter>();          // the single pieces: they also fly off the big heaps

        // the garbage disappears between second start and second end, first near Tayin and then far away
        protected void LoadGarbage(string folder, string name, float start, float end)
        {
            // all the garbage is on one sheet. Each line of the text file is one piece: its place on the sheet
            // (x, y, width, height) and the place of its top left corner in the town. Then: 1 = it swims in the water,
            // and the height of the ground under it
            var sheet = Picture(name);
            var greySheet = pictures.ContainsKey(name + "_Grey") ? Picture(name + "_Grey") : null;    // the same garbage without colour (only Level 4)
            var places = Resources.Load<TextAsset>(folder + "/" + name + "_Places");
            if (sheet == null || places == null) return;
            foreach (var line in places.text.Split('\n'))
            {
                var n = line.Trim().Split(' ');
                if (n.Length < 6) continue;
                float w = int.Parse(n[2]), h = int.Parse(n[3]);
                var piece = new Litter { number = litter.Count, picture = "Litter" + litter.Count, w = w, h = h, x = int.Parse(n[4]) + w / 2f, y = int.Parse(n[5]) + h / 2f, swims = n.Length > 6 && n[6] == "1" };
                piece.ground = n.Length > 7 ? int.Parse(n[7]) : piece.y + h / 2f;
                pictures[piece.picture] = Sprite.Create(sheet.texture, new Rect(int.Parse(n[0]), sheet.texture.height - int.Parse(n[1]) - h, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                if (greySheet != null) pictures[piece.picture + "_Grey"] = Sprite.Create(greySheet.texture, new Rect(int.Parse(n[0]), greySheet.texture.height - int.Parse(n[1]) - h, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                float dx = (piece.x - TX) / 1000f, dy = (piece.y - Ground) / 420f;
                piece.start = start + Mathf.Max(0f, end - start - 1f) * Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                litter.Add(piece);
                bool level4 = n.Length > 7;                                     // its pieces are bigger, and some are painted together with the soil
                piece.soil = level4 && piece.ground <= 0f;
                piece.heap = piece.soil || (level4 ? w >= 150f || h > 200f : w > 100f);
                if (!piece.heap && Mathf.Max(w, h) <= (level4 ? 155f : 60f)) scraps.Add(piece);
            }
        }

        protected void AllGarbage(float t) { AllGarbage(t, Color.white); }
        protected void AllGarbage(float t, Color light)
        {
            foreach (var piece in litter) Garbage(piece, t, light);
            foreach (var piece in litter) Stars(piece, t);
        }

        protected float garbageColour = 1f;                         // 0 = grey (needs a grey sheet, see LoadGarbage), 1 = its own colours

        const float Flight = 1.35f;                                 // how long the wind carries one piece

        static float Random01(int n) { return Mathf.Repeat(Mathf.Sin(n * 12.9898f) * 43758.5453f, 1f); }

        // the way of one piece in the wind: to the right and up, a little different for each one. u: 0 = on the ground, 1 = gone
        static Vector2 InTheWind(float x, float y, int seed, float u)
        {
            float a = Random01(seed + 1), b = Random01(seed + 41);
            return new Vector2(x + (170f + 150f * a) * Mathf.Pow(u, 1.7f), y - (70f + 90f * b) * Mathf.Pow(u, 1.2f) - 14f * Mathf.Sin(u * 8f + a * 6f) * u);
        }

        // grey, and its colour on top of it
        void Piece(Litter g, float x, float y, float w, float h, float turn, float alpha, Color light)
        {
            for (int layer = garbageColour < 1f ? 0 : 1; layer < 2; layer++)
            {
                if (layer == 1 && garbageColour <= 0f) break;
                var r = Next(layer == 0 ? g.picture + "_Grey" : g.picture);
                Place(r, x, y, w, h, turn);
                r.color = new Color(light.r, light.g, light.b, alpha * (layer == 0 ? 1f : garbageColour));
            }
        }

        // the wind takes one piece: it turns, gets a little smaller and fades away
        void Blow(Litter g, float x, float y, float bigger, int seed, float t, float start, Color light)
        {
            float u = (t - start) / Flight;
            if (u <= 0f || u >= 1f) return;
            float a = Random01(seed + 1), size = bigger * (1f - 0.25f * Ease(u, 0.3f, 1f));
            var p = InTheWind(x, y, seed, u);
            float turn = -(40f + 90f * a) * Mathf.Pow(u, 1.4f) + 14f * Mathf.Sin(u * 9f + a * 6f) * u;
            Piece(g, p.x, p.y, g.w * size, g.h * size, turn, 1f - Ease(u, 0.45f, 1f), light);
        }

        // The garbage flies away with the wind. A small piece goes as it is. A big heap sinks down while small pieces fly off it.
        void Garbage(Litter g, float t, Color light)
        {
            float swim = g.swims ? Mathf.Sin(t * 1.7f + g.x * 0.05f) : 0f;
            if (t <= g.start)
            {
                Piece(g, g.x + 2f * swim, g.y + 3f * swim, g.w, g.h, 4f * swim, 1f, light);
                return;
            }
            if (!g.heap || scraps.Count == 0)
            {
                Blow(g, g.x + 2f * swim, g.y + 3f * swim, 1f, g.number, t, g.start, light);
                return;
            }
            float left = 1f - Ease(t, g.start, g.start + 1f);
            if (left > 0f)
            {
                float flat = g.soil ? 1f : left, h = g.h * (0.35f + 0.65f * flat);           // the soil only fades
                Piece(g, g.x + 2f * swim, g.y + g.h / 2f - h / 2f + 3f * swim, g.w * (0.8f + 0.2f * flat), h, 0f, Mathf.Min(1f, left * 1.5f), light);
            }
            int count = g.soil ? (int)(g.w / 60f) : Mathf.Clamp((int)(g.w * g.h / 2200f), 6, 16);
            for (int i = 0; i < count; i++)
            {
                int seed = g.number * 31 + i * 3;
                float side = (Random01(seed + 5) - 0.5f) * 0.75f;                // from the whole heap: high in the middle, low at the sides
                float y = g.y + g.h * (0.45f - 0.8f * Random01(seed + 9) * (1f - Mathf.Abs(side) * 1.6f));
                var scrap = scraps[(g.number * 5 + i * 7) % scraps.Count];
                Blow(scrap, g.x + side * g.w, y, Mathf.Min(1.25f, 58f / Mathf.Max(scrap.w, scrap.h)), seed, t, g.start + 0.75f * i / count, light);
            }
        }

        // the gold stars of Home stay behind on the way of the garbage, float up and twinkle
        void Stars(Litter g, float t)
        {
            if (t <= g.start || t > g.start + Flight + 1.4f) return;
            int count = g.heap && g.w > 100f ? Mathf.Clamp((int)(g.w / 9f), 8, 26) : 4;
            for (int i = 0; i < count; i++)
            {
                float way = 0.15f + 0.8f * i / count, a = Random01(g.number * 7 + i + 3), b = Random01(g.number * 5 + i + 90);
                float k = (t - g.start - way * Flight) / (0.8f + 0.6f * a);
                if (k <= 0f || k >= 1f) continue;
                float twinkle = 0.72f + 0.28f * Mathf.Sin((t + i) * 13f), rise = 1f - (1f - k) * (1f - k), shine = Mathf.Sin(k * Mathf.PI);
                var p = InTheWind(g.x, g.y, g.number, way);
                p.x += (a - 0.5f) * Mathf.Max(36f, g.w * 0.8f) + 20f * rise;
                p.y += (b - 0.5f) * Mathf.Max(30f, g.h * 0.8f) - (45f + 60f * b) * rise;
                float size = (22f + 20f * a) * (0.6f + 0.4f * shine) * twinkle;
                var r = Next("Gold_Sparkle");
                Place(r, p.x, p.y, size, size, (b - 0.5f) * 120f * k);
                r.color = new Color(1f, 1f, 1f, Mathf.Min(1f, 1.5f * shine) * twinkle);
            }
        }

        protected void Star(float x, float y, float size, float shine, float turn)
        {
            var r = Next("Town_Star");
            Place(r, x, y, size * shine, size * shine, turn);
            r.color = new Color(1f, 0.93f, 0.62f, shine);
        }

        // ---------- the broken portal ----------

        // The stories of Level 4 play at the place of the opening story. Their picture is the middle part of that picture:
        protected static float FromMeadowX(float x) { return (x - 390f) * 0.7814f; }
        protected static float FromMeadowY(float y) { return y * 0.7814f; }

        // the same thin smoke over the whole place as in the opening story
        protected void OpeningSmoke(float t, float alpha)
        {
            var r = Next("Story_Smoke");
            float w = halfW * 2f, whole = w * 2.5f, left = cx - halfW - Mathf.Repeat(t * 17f, 700f) * w / 560f;
            Place(r, left + whole / 2f, cy, whole, halfH * 2f, 0f);
            r.color = new Color(0.78f, 0.78f, 0.77f, alpha);
        }

        // one stone of the portal. colour: 0 = grey, without its power, 1 = as green as in the Ending
        protected void StonePicture(PortalStones.Stone s, float x, float y, float h, float turn, float colour, Color light)
        {
            var picture = Picture(s.picture);
            if (picture == null) return;
            float w = h * picture.bounds.size.x / picture.bounds.size.y;
            if (colour < 1f)
            {
                var grey = Next(s.picture + "_Grey");
                Place(grey, x, y, w, h, turn);
                grey.color = light;
            }
            if (colour <= 0f) return;
            var r = Next(s.picture);
            Place(r, x, y, w, h, turn);
            r.color = new Color(light.r, light.g, light.b, Mathf.Min(1f, colour));
        }

        protected void StoneOnGround(PortalStones.Stone s, float colour, Color light)
        {
            float x = FromMeadowX(s.x), y = FromMeadowY(s.y), h = s.h * 0.7814f;
            Shadow(x, y, h * 1.1f, 0.6f);
            StonePicture(s, x, y - h / 2f, h, s.turn, colour, light);
        }

        // the garbage and the stones lie on the same ground: what is nearer to us is drawn later.
        // lies: does this stone still lie there?
        protected void GarbageAndStones(float t, float colour, Color light, System.Func<int, bool> lies)
        {
            var stones = PortalStones.FarToNear;
            int k = 0;
            foreach (var piece in litter)
            {
                for (; k < stones.Length && FromMeadowY(PortalStones.All[stones[k]].y) < piece.ground; k++)
                    if (lies(stones[k])) StoneOnGround(PortalStones.All[stones[k]], colour, light);
                Garbage(piece, t, light);
            }
            for (; k < stones.Length; k++)
                if (lies(stones[k])) StoneOnGround(PortalStones.All[stones[k]], colour, light);
            foreach (var piece in litter) Stars(piece, t);
        }

        // the middle of the portal, and one unit of the Ending in pixels of this picture
        protected const float PX = 961f, PY = 395f, Unit = 78f;

        // a stone in the air, at its place in the portal. It moves like the stones of the Ending
        protected static Vector3 InTheAir(int i, float t)          // x, y, turn
        {
            var s = PortalStones.All[i];
            float a = t * 1.6f + i * 1.7f;
            return new Vector3(PX + s.px * Unit + (i == 0 ? 0f : 9f * Mathf.Sin(a * 0.6f)), PY - s.py * Unit - (i == 0 ? 9f : 16f) * Mathf.Sin(a), s.pturn + (i == 0 ? 0f : 10f * Mathf.Sin(a * 0.7f)));
        }

        // the heart does not fall down: it floats where the portal was
        protected void HeartInTheAir(float t, float colour, Color light)
        {
            var p = InTheAir(0, t);
            StonePicture(PortalStones.All[0], p.x, p.y, PortalStones.All[0].ph * Unit / 100f, 0f, colour, light);
        }

        // ---------- the sea of Level 3 ----------

        const float Horizon = 419f;
        static readonly float[] shoreX = { 141f, 188f, 309f, 525f, 703f, 938f, 1172f, 1500f, 1650f };
        static readonly float[] shoreY = { 536f, 572f, 609f, 639f, 661f, 677f, 689f, 698f, 702f };

        static float Shore(float x)
        {
            for (int i = 1; i < shoreX.Length; i++)
                if (x < shoreX[i]) return Mathf.Lerp(shoreY[i - 1], shoreY[i], (x - shoreX[i - 1]) / (shoreX[i] - shoreX[i - 1]));
            return shoreY[shoreY.Length - 1];
        }

        // the white top of one wave. way: 0 = far away, 1 = at the beach. It runs a little up the sand and goes back.
        // power: 1 = the big wave. light: its colour. shift: moves the pieces to the side, so that no two waves look the same
        protected void OneWave(float t, float start, float arrive, float power, float shift, Color light)
        {
            if (t < start || t > arrive + 1.4f) return;
            float way = t < arrive ? Mathf.Pow(Part(t, start, arrive), Mathf.Lerp(1.1f, 1.5f, power)) : 1f + 0.2f * power * Mathf.Sin(Mathf.PI * 0.5f * Part(t, arrive, arrive + 0.45f)) - 0.17f * power * Ease(t, arrive + 0.5f, arrive + 1.4f);
            float near = 0.22f + 0.78f * Mathf.Min(1f, way), seen = Ease(t, start, start + 0.3f) * (1f - Ease(t, arrive + 0.6f, arrive + 1.4f)) * Mathf.Lerp(0.55f, 1f, power);
            for (int row = 1; row >= 0; row--)                              // a weaker line behind the big one
                for (int i = 0; i < 20; i++)
                {
                    float x = 130f + i * 92f + 40f * row + shift, shore = Shore(x);
                    float y = Horizon + (shore - Horizon) * way + (5f * Mathf.Sin(x * 0.013f + t * 1.3f + shift) + 3f * Mathf.Sin(i * 2.9f + shift) - 22f * row) * near;
                    float left = y < 485f ? 620f : Mathf.Lerp(500f, 150f, (y - 485f) / 50f), right = y < 540f ? 1960f : Mathf.Lerp(1680f, 1500f, (y - 540f) / 150f);
                    float side = Mathf.Clamp01((x - left) / 90f) * Mathf.Clamp01((right - x) / 90f);
                    if (side <= 0f) continue;
                    float slope = Mathf.Atan2(-(Shore(x + 40f) - Shore(x - 40f)) * way, 80f) * Mathf.Rad2Deg;
                    bool second = i % 3 == 2;
                    float w = second ? 190f : 236f, h = (second ? 34f : 52f) * power * (0.35f + 0.65f * near) * (1f + 0.12f * Mathf.Sin(t * 4f + i * 2f));
                    var r = Next(second ? "Beach_Foam1" : "Beach_Foam0");
                    Place(r, x, y - h * 0.3f, i % 2 == 0 ? w : -w, h, slope);
                    r.color = new Color(light.r, light.g, light.b, light.a * seen * side * (row == 0 ? 1f : 0.55f));
                }
        }

        // the painted water moves too: the waves of the picture go slowly to the beach and back. The sway map says where the water is
        protected void SeaMoves(Layer beach)
        {
            var sway = Picture("Beach_Sway");
            if (beach.material == null || sway == null) return;
            beach.material.SetTexture("_SwayTex", sway.texture);
            beach.material.SetFloat("_Sea", 1f);
            beach.material.SetFloat("_Wind", 1f);
        }
        protected void SeaTime(Layer beach, float t) { if (beach.material != null) beach.material.SetFloat("_WindTime", t); }

        // the beach at the very back, under everything else
        protected Layer NewBackBeach(string picture)
        {
            var layer = NewLayer(picture, "Shared_Story/StoryTownGrow");
            if (layer.material != null) layer.material.SetFloat("_Grow", 3f);             // everything is there from the start
            layer.picture.sortingOrder = -2;
            SeaMoves(layer);
            return layer;
        }

        // the everyday sea: small, slow waves. There are never more than two or three. Each one starts as a short, thin line in
        // the water, gets longer on its way to the beach, runs a little up the sand and is gone.
        // from: when the first one starts. until: no new one starts after this second
        protected void SmallWaves(float t, float from, float until, Color light)
        {
            const float between = 2.7f, travel = 4.2f, away = 1.6f;
            if (light.a <= 0f) return;
            for (int n = 0; from + n * between < until; n++)
            {
                float start = from + n * between + 0.4f * Mathf.Sin(n * 2.4f), u = (t - start) / travel, back = Part(t, start + travel, start + travel + away);
                if (u <= 0f || back >= 1f) continue;
                u = Mathf.Min(1f, u);
                float way = 0.46f + 0.54f * u * (0.6f + 0.4f * u) + 0.07f * Mathf.Sin(Mathf.PI * 0.75f * back);
                float middle = 640f + (n * 430f) % 900f, half = Mathf.Lerp(230f, 760f, u * u), seen = Smooth(Mathf.Min(1f, u * 2.2f)) * (1f - Smooth(back));
                for (int i = 0; i < 17; i++)
                {
                    float x = 130f + i * 96f + 31f * (n % 3), shore = Shore(x);
                    float y = Horizon + (shore - Horizon) * way + (7f * Mathf.Sin(x * 0.009f + n * 1.9f + t * 0.5f) + 3f * Mathf.Sin(i * 2.9f + n)) * way;
                    float left = Mathf.Lerp(500f, 150f, (y - 485f) / 50f), right = Mathf.Lerp(1680f, 1500f, (y - 540f) / 150f);
                    float side = Mathf.Clamp01((x - left) / 120f) * Mathf.Clamp01((right - x) / 120f) * Smooth(Mathf.Clamp01((half - Mathf.Abs(x - middle)) / 200f));
                    float thick = 0.62f + 0.38f * Mathf.Sin(i * 1.7f + n * 2.3f);           // some parts are thin, so the line is not even
                    if (side <= 0f) continue;
                    float slope = Mathf.Atan2(-(Shore(x + 40f) - Shore(x - 40f)) * way, 80f) * Mathf.Rad2Deg;
                    float h = Mathf.Lerp(12f, 31f, u) * (0.7f + 0.3f * thick);
                    var r = Next((i + n) % 3 == 2 ? "Beach_Foam1" : "Beach_Foam0");
                    Place(r, x, y - h * 0.3f, (i + n) % 2 == 0 ? 230f : -230f, h, slope);
                    r.color = new Color(light.r, light.g, light.b, light.a * seen * side * thick * Mathf.Lerp(0.75f, 1f, u));
                }
            }
        }

        // ---------- other pieces that the stories share ----------

        // a second town that opens in a soft circle around Tayin, with a golden edge (StoryTownReveal.shader)
        protected void Spread(Layer town, float t, float start, float end)
        {
            float u = Part(t, start, end);
            float light = Ease(t, start - 0.5f, start + 0.2f) * (1f - Ease(t, start + 0.6f, start + 1.4f));
            ShowLayer(town, u > 0f, Smooth(u));
            if (town.material != null)
            {
                town.material.SetVector("_Centre", new Vector4(TX, PageH - (Ground - TH * 0.45f), 0f, 0f));
                town.material.SetFloat("_Radius", -200f + 1900f * Mathf.Pow(u, 1.7f));
                town.material.SetFloat("_Edge", u < 1f ? 1f - 0.5f * u : 0f);
            }
            if (light > 0f) Glow(TX, Ground - TH * 0.5f, 620f * (0.92f + 0.08f * Mathf.Sin(t * 7f)), 0.75f * light);
        }

        protected void Glow(float x, float y, float size, float alpha)
        {
            var g = Next("Story_Glow");
            Place(g, x, y, size, size, 0f);
            g.color = new Color(1f, 0.95f, 0.66f, alpha);
        }

        // a whole town picture with its own shader
        protected class Layer { public SpriteRenderer picture; public Material material; }

        protected Layer NewLayer(string picture, string shaderPath)
        {
            var shader = Resources.Load<Shader>(shaderPath);
            var layer = new Layer { picture = new GameObject(picture).AddComponent<SpriteRenderer>() };
            layer.picture.transform.SetParent(transform, false);
            layer.picture.sprite = Picture(picture);
            Place(layer.picture, PageW / 2f, PageH / 2f, PageW, PageH, 0f);
            if (shader != null) { layer.material = new Material(shader); layer.picture.sharedMaterial = layer.material; }
            return layer;
        }

        // above everything drawn so far in this frame, under everything drawn later
        protected void ShowLayer(Layer town, bool on, float alphaWithoutShader)
        {
            town.picture.enabled = on;
            town.picture.sortingOrder = used * 2 - 1;
            if (town.material == null) town.picture.color = new Color(1f, 1f, 1f, alphaWithoutShader);
        }

        // Ashi sits with his back to us. wag: 0 = the tail moves softly, 1 = he is happy
        protected void Ashi(float t, float lift, float wag, float narrow = 1f)
        {
            const float w = 169f * Size, h = 234f * Size;                         // size of his picture in the town
            const float rootX = 392f / 780f, rootY = 945f / 1080f;  // the root of the tail in his picture
            float breath = 1f + 0.009f * Mathf.Sin(t * 3.1f + 1f), feet = Ground + 5f * Size - lift;
            Shadow(AX, Ground, 190f * Size, 1f - Mathf.Min(1f, lift / 120f));
            var body = Next("Town_Ashi_Body");
            Place(body, AX, feet - h * breath / 2f, w * narrow, h * breath, 0f);
            body.color = tint;

            float a = Mathf.Lerp(0.06f * Mathf.Sin(t * 2f), 0.24f * Mathf.Sin(t * 15f), wag);     // turns around its root
            float dx = (0.5f - rootX) * w, dy = (0.5f - rootY) * h, c = Mathf.Cos(a), s = Mathf.Sin(a);
            float px = AX + (rootX - 0.5f) * w, py = feet - (1f - rootY) * h * breath;
            var tail = Next("Town_Ashi_Tail");
            Place(tail, AX + (px - AX + c * dx - s * dy) * narrow, py + s * dx + c * dy, w * narrow, h, -a * Mathf.Rad2Deg);
            tail.color = tint;
        }

        // ---------- drawing ----------

        // the camera. It never shows the edge of the picture
        protected void LookAt(float x, float y, float z)
        {
            // made for 16:9. A narrower window shows a little less at the sides; very narrow or very wide windows get black bars
            float screen = (float)Screen.width / Mathf.Max(1, Screen.height), shape = Mathf.Clamp(screen, 1.32f, 1.7778f);
            cam.rect = screen < shape ? new Rect(0f, 0.5f - screen / shape / 2f, 1f, screen / shape) : new Rect(0.5f - shape / screen / 2f, 0f, shape / screen, 1f);
            halfH = 505f / z; halfW = halfH * shape;
            cx = Mathf.Clamp(x, halfW, PageW - halfW);
            cy = Mathf.Clamp(y, halfH, PageH - halfH);
            cam.orthographicSize = halfH / 100f;
            cam.transform.position = new Vector3(cx / 100f, -cy / 100f, -10f);
        }

        protected void Page(string picture, float alpha)
        {
            var r = Next(picture);
            Place(r, PageW / 2f, PageH / 2f, PageW, PageH, 0f);
            r.color = new Color(1f, 1f, 1f, alpha);
        }

        // the smoke picture is twice as wide as the town and repeats, so it can move without an end
        protected void Smoke(float move, float height, float alpha)
        {
            var r = Next("Story_Smoke");
            Place(r, PageW - Mathf.Repeat(move, PageW), height / 2f - 20f, PageW * 2f, height, 0f);
            r.color = new Color(0.36f, 0.35f, 0.34f, alpha);
        }

        protected void Stand(string picture, float x, float feet, float h, float sx, float sy)
        {
            var r = Next(picture);
            if (r.sprite == null) return;
            var size = r.sprite.bounds.size;
            Place(r, x, feet - h * sy / 2f, h * size.x / size.y * sx, h * sy, 0f);
            r.color = tint;
        }

        protected void Shadow(float x, float y, float w, float strength)
        {
            var r = Next("Story_Shadow");
            Place(r, x, y - 3f, w * 1.1f, w * 0.23f, 0f);
            r.color = new Color(0f, 0f, 0f, 0.45f * strength);
        }

        protected void Cover(string picture, Color c, float alpha)
        {
            var r = Next(picture);
            Place(r, cx, cy, halfW * 2f + 4f, halfH * 2f + 4f, 0f);
            r.color = new Color(c.r, c.g, c.b, alpha);
        }

        protected Sprite Picture(string name)
        {
            Sprite s;
            if (pictures.TryGetValue(name, out s)) return s;
            pictures[name] = null;
            Debug.LogWarning("Town story picture missing: " + name);
            return null;
        }

        // the next free picture; later ones lie on top of earlier ones
        protected SpriteRenderer Next(string picture)
        {
            if (used == pool.Count)
            {
                var go = new GameObject("Picture" + used);
                go.transform.SetParent(transform, false);
                var n = go.AddComponent<SpriteRenderer>();
                n.sortingOrder = used * 2;             // the odd numbers are free for the coloured town
                pool.Add(n);
            }
            var r = pool[used++];
            r.enabled = true;
            r.sprite = Picture(picture);
            return r;
        }

        // x, y = the middle of the picture
        protected static void Place(SpriteRenderer r, float x, float y, float w, float h, float turn)
        {
            if (r.sprite == null) return;
            var size = r.sprite.bounds.size;
            r.transform.position = new Vector3(x / 100f, -y / 100f, 0f);
            r.transform.localRotation = Quaternion.Euler(0f, 0f, turn);
            r.transform.localScale = new Vector3(w / 100f / size.x, h / 100f / size.y, 1f);
        }

        // ---------- words ----------

        void BuildWords()
        {
            var font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            var go = new GameObject("Words", typeof(RectTransform));
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            NewWords(font);
            BuildSkip(go, font);
        }

        protected Bubble NewBubble(string picture, Vector2 size, Vector2 pivot, Vector2 middle, string words, Font font)
        {
            var image = NewImage(canvas.transform, picture, Picture(picture));
            var b = new Bubble { box = image.rectTransform, group = image.gameObject.AddComponent<CanvasGroup>() };
            b.box.anchorMin = b.box.anchorMax = Vector2.zero;
            b.box.pivot = pivot;
            b.box.sizeDelta = size;
            b.group.alpha = 0f;
            b.group.interactable = b.group.blocksRaycasts = false;
            if (words.Length > 0)
            {
                var t = NewText(b.box, font, 33, new Color(0.24f, 0.26f, 0.22f), middle);
                t.rectTransform.anchorMin = t.rectTransform.anchorMax = pivot;
                t.rectTransform.anchoredPosition = middle;
                t.text = words;
            }
            return b;
        }

        // x, y = the top of the head in the town. seen: 0 = hidden, 1 = open
        protected void Show(Bubble b, float x, float y, float seen)
        {
            b.group.alpha = Mathf.Min(1f, seen * 1.6f);
            if (seen <= 0f) return;
            Vector3 p = cam.WorldToScreenPoint(new Vector3(x / 100f, -y / 100f, 0f));
            float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f, k = Smooth(seen);
            b.box.anchoredPosition = new Vector2(p.x / scale, p.y / scale);
            b.box.localScale = Vector3.one * (0.55f + 0.45f * k + 0.10f * Mathf.Sin(Mathf.PI * k));      // pops up
        }

        // the Skip button, top right: the same one as in the first story
        void BuildSkip(GameObject parent, Font font)
        {
            parent.AddComponent<GraphicRaycaster>();
            if (FindObjectOfType<EventSystem>() == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            var picture = Picture("Story_Skip");
            var root = new GameObject("SkipButton", typeof(RectTransform));
            root.transform.SetParent(parent.transform, false);
            var rt = (RectTransform)root.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-18f, -12f);
            rt.sizeDelta = new Vector2(116f, 62f);

            var image = NewImage(root.transform, "Art", picture);
            image.raycastTarget = true;
            image.rectTransform.anchorMin = Vector2.zero; image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = Vector2.zero; image.rectTransform.offsetMax = Vector2.zero;
            var word = NewText(image.transform, font, 27, Color.white, new Vector2(1f, -1.5f));
            word.text = "Skip";
            var edge = word.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0.12f, 0.25f, 0.45f); edge.effectDistance = new Vector2(2f, -2f);

            var button = root.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(Leave);
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            skipGroup = root.AddComponent<CanvasGroup>();
            root.AddComponent<ButtonJuice>().art = image.rectTransform;       // grows under the mouse, like the other buttons
        }

        void ShowSkip(float alpha)
        {
            skipGroup.alpha = alpha;
            skipGroup.interactable = skipGroup.blocksRaycasts = alpha > 0.5f && leaving < 0f;
        }

        protected static Image NewImage(Transform parent, string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        static Text NewText(Transform parent, Font font, int size, Color colour, Vector2 place)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.color = colour;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.rectTransform.anchoredPosition = place;
            return t;
        }

        // ---------- time ----------

        // 0 before second a, 1 after second b, and a straight line between them
        protected static float Part(float t, float a, float b) { return Mathf.Clamp01((t - a) / (b - a)); }
        protected static float Smooth(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }
        protected static float Ease(float t, float a, float b) { return Smooth(Part(t, a, b)); }
        // opens at second a, closed again at second b
        protected static float Seen(float t, float a, float b) { return t <= a || t >= b ? 0f : Mathf.Min(Part(t, a, a + 0.28f), 1f - Part(t, b - 0.2f, b)); }
        // one jump that starts at second a
        protected static float Hop(float t, float a, float time, float height) { float u = (t - a) / time; return u > 0f && u < 1f ? height * 4f * u * (1f - u) : 0f; }
    }
}
