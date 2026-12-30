using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EcoQuest
{
    // The story in the grey town (scene "Story_Town"). It plays once for each account, the first time the player
    // clicks Map and before Level 1:
    //   1. Tayin and Ashi walk in from the left     2. they stop and turn to look at the grey town
    //   3. she thinks "..." and then the words      4. the colour comes back, but the garbage and the dead trees stay
    //   5. she wants to clean it up, and the Map opens
    // It means the same as on the Map: colour = the place is open, no garbage = the place is clean.
    //
    // How it works: "clock" is the time in seconds. Every frame, DrawStory(clock) places all the pictures for that
    // moment, from back to front. Positions are pixels of the town picture (x to the right, y down), and (x, y) of a
    // character is the place of its feet. The pictures are in Resources/StoryTown; a few are shared with Resources/Story.
    public class TownStoryDirector : MonoBehaviour
    {
        public const string SceneName = "Story_Town";
        const float Begin = -0.6f, End = 14.8f;
        const float PageW = 1920f, PageH = 1012f;                   // size of the town picture
        const float Size = 0.64f;                                   // how big Tayin and Ashi are in the town (bigger number = bigger)
        const float TX = 915f, AX = TX + 246f * Size, Ground = 935f;    // where Tayin and Ashi stand
        const float TH = 440f * Size;                               // Tayin's height: a little smaller than a door
        const float ColourStart = 7.5f, ColourEnd = 10.1f;          // the colour spreads over the town
        static readonly Color Dull = new Color(0.86f, 0.85f, 0.83f);   // the characters are a little grey too


        // ---------- when does the story play? ----------

        // only before Level 1, and only until it has been seen (or skipped) once
        public static bool ShouldPlay()
        {
            var p = PlayerProfile.Current;
            if (p.seenTownStory || p.levelsCleared > 0) return false;
            return Application.CanStreamedLevelBeLoaded(SceneName);
        }

        // ---------- set up ----------

        class Bubble { public RectTransform box; public CanvasGroup group; public RectTransform[] dots; }

        readonly Dictionary<string, Sprite> pictures = new Dictionary<string, Sprite>();
        readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        int used, frames;
        Camera cam;
        Canvas canvas;
        CanvasGroup skipGroup;
        Bubble thinking, grey, woof, still, clean;
        SpriteRenderer colourTown;                      // the town in colour, opened by the shader
        Material reveal;
        float clock = Begin, leaving = -1f;             // leaving: seconds since the end (or Skip), -1 = not yet
        bool gone;
        Color tint = Dull;
        float cx, cy, halfW, halfH;                     // the camera, in pixels of the town picture

        void Awake()
        {
            Time.timeScale = 1f;
            GameSettings.Apply();
            foreach (var s in Resources.LoadAll<Sprite>("StoryTown")) pictures[s.name] = s;
            foreach (var n in new[] { "Shadow", "Smoke", "Glow", "Vignette", "White", "Skip" }) Share("Story_" + n);
            for (int i = 0; i < 12; i++) Share("Story_Tayin_Walk_" + i.ToString("00"));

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


            var shader = Resources.Load<Shader>("StoryTown/StoryTownReveal");
            colourTown = new GameObject("Colour town").AddComponent<SpriteRenderer>();
            colourTown.transform.SetParent(transform, false);
            colourTown.sprite = Picture("Town_Colour");
            Place(colourTown, PageW / 2f, PageH / 2f, PageW, PageH, 0f);
            if (shader != null) { reveal = new Material(shader); colourTown.sharedMaterial = reveal; }

            BuildWords();
            DrawStory(clock);
        }

        void Share(string name)
        {
            var s = Resources.Load<Sprite>("Story/" + name);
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
            if (gone) LoadingScreen.Go("Map");
        }

        // the end of the story, or the player pressed Skip. Both count as seen.
        void Leave()
        {
            if (leaving >= 0f) return;
            leaving = 0f;
            skipGroup.interactable = skipGroup.blocksRaycasts = false;
            PlayerProfile.Current.seenTownStory = true;
            PlayerProfile.Current.Save();
        }

        // ---------- the story ----------

        void DrawStory(float t)
        {
            used = 0;
            ShowSkip(leaving >= 0f ? Mathf.Clamp01(1f - leaving / 0.25f) : Ease(t, 0.8f, 1.8f));

            // the town, with smoke behind the houses. The camera moves slowly closer
            LookAt(970f, 700f, 1f + 0.28f * Ease(t, 2.8f, 13.5f));
            Page("Town_Grey", 1f);
            Smoke(t * 26f, 520f, 0.34f);
            Smoke(900f - t * 13f, 430f, 0.22f);
            Page("Town_Front", 1f);
            Colour(t);
            tint = Color.Lerp(Dull, Color.white, Ease(t, ColourStart, ColourStart + 0.7f));

            float turn = Part(t, 3.68f, 3.92f), narrow = 1f - 0.3f * Mathf.Sin(turn * Mathf.PI);
            if (turn < 0.5f)
            {
                // 1. they walk in, and slow down a little at the end
                float u = Part(t, 0.35f, 3.45f);
                float way = (u < 0.86f ? u : 0.86f + (u - 0.86f) * (1f - 0.45f * (u - 0.86f) / 0.14f)) / 0.937f;
                float girl = Mathf.Lerp(-60f, TX, way), dog = girl + AX - TX + 64f * Size * (1f - Ease(u, 0.55f, 1f));   // Ashi walks a little in front
                int step = u < 1f ? Mathf.FloorToInt((girl + 200f) / (27f * Size)) % 12 : 0;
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
            Show(grey, TX, head, Seen(t, 5.7f, 7.6f));
            Show(woof, AX + 62f * Size, Ground - 224f * Size, Seen(t, 8.8f, 9.8f));
            Show(still, TX, head, Seen(t, 10.2f, 12.3f));
            Show(clean, TX, head, Seen(t, 12.5f, 14.2f));

            // dark edges; black at the start, at the end and after Skip
            Cover("Story_Vignette", Color.white, 0.35f);
            float black = Mathf.Max(1f - Ease(t, -0.5f, 0.4f), Ease(t, 14.1f, 14.7f));
            if (leaving >= 0f) black = Mathf.Max(black, Mathf.Clamp01(leaving / 0.35f));
            if (black > 0f) Cover("Story_White", Color.black, black);
            for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
        }

        // the colour spreads from Tayin over the whole town
        void Colour(float t)
        {
            float u = Part(t, ColourStart, ColourEnd);
            float light = Ease(t, ColourStart - 0.5f, ColourStart + 0.2f) * (1f - Ease(t, ColourStart + 0.6f, ColourStart + 1.4f));
            colourTown.enabled = u > 0f;
            colourTown.sortingOrder = used * 2 - 1;                 // above the grey town, under the characters
            if (reveal != null)
            {
                reveal.SetVector("_Centre", new Vector4(TX, PageH - (Ground - TH * 0.45f), 0f, 0f));
                reveal.SetFloat("_Radius", -200f + 1900f * Mathf.Pow(u, 1.7f));
                reveal.SetFloat("_Edge", u < 1f ? 1f - 0.5f * u : 0f);
            }
            else colourTown.color = new Color(1f, 1f, 1f, Smooth(u));
            if (light <= 0f) return;
            var g = Next("Story_Glow");                             // a soft light around her just before
            float size = 620f * (0.92f + 0.08f * Mathf.Sin(t * 7f));
            Place(g, TX, Ground - TH * 0.5f, size, size, 0f);
            g.color = new Color(1f, 0.95f, 0.66f, 0.75f * light);
        }

        // Ashi sits with his back to us. wag: 0 = the tail moves softly, 1 = he is happy
        void Ashi(float t, float lift, float wag)
        {
            const float w = 169f * Size, h = 234f * Size;                         // size of his picture in the town
            const float rootX = 392f / 780f, rootY = 945f / 1080f;  // the root of the tail in his picture
            float breath = 1f + 0.009f * Mathf.Sin(t * 3.1f + 1f), feet = Ground + 5f * Size - lift;
            Shadow(AX, Ground, 190f * Size, 1f - Mathf.Min(1f, lift / 120f));
            var body = Next("Town_Ashi_Body");
            Place(body, AX, feet - h * breath / 2f, w, h * breath, 0f);
            body.color = tint;

            float a = Mathf.Lerp(0.06f * Mathf.Sin(t * 2f), 0.24f * Mathf.Sin(t * 15f), wag);     // turns around its root
            float dx = (0.5f - rootX) * w, dy = (0.5f - rootY) * h, c = Mathf.Cos(a), s = Mathf.Sin(a);
            float px = AX + (rootX - 0.5f) * w, py = feet - (1f - rootY) * h * breath;
            var tail = Next("Town_Ashi_Tail");
            Place(tail, px + c * dx - s * dy, py + s * dx + c * dy, w, h, -a * Mathf.Rad2Deg);
            tail.color = tint;
        }

        // ---------- drawing ----------

        // the camera. It never shows the edge of the picture
        void LookAt(float x, float y, float z)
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

        void Page(string picture, float alpha)
        {
            var r = Next(picture);
            Place(r, PageW / 2f, PageH / 2f, PageW, PageH, 0f);
            r.color = new Color(1f, 1f, 1f, alpha);
        }

        // the smoke picture is twice as wide as the town and repeats, so it can move without an end
        void Smoke(float move, float height, float alpha)
        {
            var r = Next("Story_Smoke");
            Place(r, PageW - Mathf.Repeat(move, PageW), height / 2f - 20f, PageW * 2f, height, 0f);
            r.color = new Color(0.36f, 0.35f, 0.34f, alpha);
        }

        void Stand(string picture, float x, float feet, float h, float sx, float sy)
        {
            var r = Next(picture);
            if (r.sprite == null) return;
            var size = r.sprite.bounds.size;
            Place(r, x, feet - h * sy / 2f, h * size.x / size.y * sx, h * sy, 0f);
            r.color = tint;
        }

        void Shadow(float x, float y, float w, float strength)
        {
            var r = Next("Story_Shadow");
            Place(r, x, y - 3f, w * 1.1f, w * 0.23f, 0f);
            r.color = new Color(0f, 0f, 0f, 0.45f * strength);
        }

        void Cover(string picture, Color c, float alpha)
        {
            var r = Next(picture);
            Place(r, cx, cy, halfW * 2f + 4f, halfH * 2f + 4f, 0f);
            r.color = new Color(c.r, c.g, c.b, alpha);
        }

        Sprite Picture(string name)
        {
            Sprite s;
            if (pictures.TryGetValue(name, out s)) return s;
            pictures[name] = null;
            Debug.LogWarning("Town story picture missing: " + name);
            return null;
        }

        // the next free picture; later ones lie on top of earlier ones
        SpriteRenderer Next(string picture)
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
        static void Place(SpriteRenderer r, float x, float y, float w, float h, float turn)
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

            // the pivot is the point that touches the head; the words sit in the middle of the bubble
            thinking = NewBubble("Town_Think0", new Vector2(174.3f, 124.7f), new Vector2(0.3958f, 0.0134f), new Vector2(18f, 79f), "", font);
            grey = NewBubble("Town_Think1", new Vector2(464f, 124.7f), new Vector2(0.4612f, 0.0134f), new Vector2(18f, 79f), "The whole town is grey...", font);
            woof = NewBubble("Town_Say1", new Vector2(151f, 95.3f), new Vector2(0.4989f, 0.0245f), new Vector2(0f, 59f), "Woof!", font);
            still = NewBubble("Town_Still", new Vector2(517.3333f, 124.6667f), new Vector2(0.4652f, 0.0134f), new Vector2(18f, 79f), "But the garbage is still here.", font);
            clean = NewBubble("Town_Clean", new Vector2(305f, 95.3333f), new Vector2(0.4995f, 0.0245f), new Vector2(0f, 59f), "Let's clean it up!", font);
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
            BuildSkip(go, font);
        }

        Bubble NewBubble(string picture, Vector2 size, Vector2 pivot, Vector2 middle, string words, Font font)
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
        void Show(Bubble b, float x, float y, float seen)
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

        static Image NewImage(Transform parent, string name, Sprite sprite)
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
        static float Part(float t, float a, float b) { return Mathf.Clamp01((t - a) / (b - a)); }
        static float Smooth(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }
        static float Ease(float t, float a, float b) { return Smooth(Part(t, a, b)); }
        // opens at second a, closed again at second b
        static float Seen(float t, float a, float b) { return t <= a || t >= b ? 0f : Mathf.Min(Part(t, a, a + 0.28f), 1f - Part(t, b - 0.2f, b)); }
        // one jump that starts at second a
        static float Hop(float t, float a, float time, float height) { float u = (t - a) / time; return u > 0f && u < 1f ? height * 4f * u * (1f - u) : 0f; }
    }
}
