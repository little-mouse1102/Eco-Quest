using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EcoQuest
{
    // Everything that the stories with Tayin and Ashi share: the camera, the pictures, the words, the Skip button and the end.
    //   ArriveStory.cs   the stories before a level:  TownStoryDirector.cs (Level 1), ParkStoryDirector.cs (2), BeachStoryDirector.cs (3)
    //   CleanStory.cs    the stories after a level:   TownCleanDirector.cs (Level 1), ParkCleanDirector.cs (2), BeachCleanDirector.cs (3)
    //
    // How it works: "clock" is the time in seconds. Every frame, DrawStory(clock) places all the pictures for that
    // moment, from back to front. Positions are pixels of the town picture (x to the right, y down), and (x, y) of a
    // character is the place of its feet.
    public abstract class TownStory : MonoBehaviour
    {
        const float Begin = -0.6f;
        protected const float PageW = 1920f, PageH = 1012f;         // size of the town picture
        protected const float Size = 0.64f;                         // how big Tayin and Ashi are in the town (bigger number = bigger)
        protected const float Ground = 935f;                        // the height of their feet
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
            foreach (var n in new[] { "Shadow", "Smoke", "Glow", "Vignette", "White", "Skip" }) Share("Story", "Story_" + n);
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
            if (gone) LoadingScreen.Go(NextPage);
        }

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
            Draw(t);
            // black at the start, at the end and after Skip
            float black = Mathf.Max(1f - Ease(t, -0.5f, 0.4f), Ease(t, End - 0.7f, End - 0.1f));
            if (leaving >= 0f) black = Mathf.Max(black, Mathf.Clamp01(leaving / 0.35f));
            if (black > 0f) Cover("Story_White", Color.black, black);
            for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
        }

        // ---------- the garbage ----------

        class Litter { public string picture; public float x, y, w, h, start; public bool swims; }
        readonly List<Litter> litter = new List<Litter>();

        // the garbage disappears between second start and second end, first near Tayin and then far away
        protected void LoadGarbage(string folder, string name, float start, float end)
        {
            // all the garbage is on one sheet. Each line of the text file is one piece: its place on the sheet
            // (x, y, width, height) and the place of its top left corner in the town. A 1 at the end: it swims in the water
            var sheet = Picture(name);
            var places = Resources.Load<TextAsset>(folder + "/" + name + "_Places");
            if (sheet == null || places == null) return;
            foreach (var line in places.text.Split('\n'))
            {
                var n = line.Trim().Split(' ');
                if (n.Length < 6) continue;
                float w = int.Parse(n[2]), h = int.Parse(n[3]);
                var piece = new Litter { picture = "Litter" + litter.Count, w = w, h = h, x = int.Parse(n[4]) + w / 2f, y = int.Parse(n[5]) + h / 2f, swims = n.Length > 6 };
                pictures[piece.picture] = Sprite.Create(sheet.texture, new Rect(int.Parse(n[0]), sheet.texture.height - int.Parse(n[1]) - h, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                float dx = (piece.x - TX) / 1000f, dy = (piece.y - Ground) / 420f;
                piece.start = start + (end - start - 0.6f) * Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                litter.Add(piece);
            }
        }

        protected void AllGarbage(float t) { AllGarbage(t, Color.white); }
        protected void AllGarbage(float t, Color light) { foreach (var piece in litter) Garbage(piece, t, light); }

        // one piece of garbage: a small pop, then it gets smaller, goes up a little and is gone with a star
        void Garbage(Litter g, float t, Color light)
        {
            float u = Part(t, g.start, g.start + (g.w > 100f ? 0.6f : 0.45f));
            if (u < 1f)
            {
                float size = 1f + 0.16f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u / 0.4f)), left = 1f - Smooth(Part(u, 0.3f, 1f));
                var r = Next(g.picture);
                float swim = g.swims ? Mathf.Sin(t * 1.7f + g.x * 0.05f) : 0f;
                Place(r, g.x + 2f * swim, g.y + 3f * swim - 26f * (1f - left), g.w * size * left, g.h * size * left, 14f * (1f - left) + 4f * swim);
                r.color = new Color(light.r, light.g, light.b, Mathf.Min(1f, left * 1.6f));
            }
            float s = Part(t, g.start + 0.15f, g.start + 0.8f);
            if (s <= 0f || s >= 1f) return;
            float shine = Mathf.Sin(Mathf.PI * s), big = Mathf.Clamp(g.w * 0.8f, 26f, 90f);
            if (g.w > 100f)
            {
                Glow(g.x, g.y, g.w * 1.5f, 0.55f * shine);
                for (int i = 0; i < 4; i++) Star(g.x + g.w * 0.34f * Mathf.Cos(i * 1.7f + 0.6f), g.y + g.h * 0.32f * Mathf.Sin(i * 1.7f + 0.6f) - 30f * s, big * (0.45f + 0.15f * i % 0.4f), shine, 40f * s);
            }
            else Star(g.x, g.y - 26f * s, big, shine, 40f * s);
        }

        protected void Star(float x, float y, float size, float shine, float turn)
        {
            var r = Next("Town_Star");
            Place(r, x, y, size * shine, size * shine, turn);
            r.color = new Color(1f, 0.93f, 0.62f, shine);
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
