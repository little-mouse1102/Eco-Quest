using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest
{
    // The page after the snow level (scene NewYear_Victory): the view goes up from the snow hill, fireworks open in the
    // night sky, "Happy" and "New Year" light up behind them, then the leaderboard opens.
    // Everything you can see is an object in the scene, so it can be moved there. A firework opens at the place of its "Firework" object and is as big as it.
    public sealed class NewYearVictory : MonoBehaviour
    {
        [System.Serializable]
        public class Shot
        {
            public RectTransform place;      // where it opens, and how big
            public float time;               // when it opens (seconds)
            public Color outside = Color.white, inside = Color.white;
        }

        // a word written by sparks. Move its "Light" object in the scene to move the word.
        [System.Serializable]
        public class Word
        {
            public Image light;              // the soft colour inside the letters
            public TextAsset sparks;         // one spark a line: x, y, 1 = on the edge, red, green, blue
            public float time;               // when its firework opens
        }

        // "Happy" is one part, "New Year" is two: each part has its own firework
        class Part
        {
            public Spark[] list;
            public Image light;
            public Vector2 middle;
            public float time, half;
            public Color color;
        }

        public struct Spark
        {
            public Vector2 at;
            public bool edge;
            public Color color;
        }

        public RectTransform sky, ground, tayin, ashi, tayinShadow, ashiShadow;
        public Image dark;                   // covers the page at the start and at the end
        public SparkSheet behind, letters, snow, flakes;     // from back to front; the last two are in front of the hill
        public Word[] words;
        public Shot[] shots;
        public float fallTime = 7.2f, endTime = 8.7f;            // the words fall apart, the leaderboard opens
        public string nextScene = "leaderboard";

        const float Later = .65f;                // "Year" comes this much after "New"
        const float Flight = .8f, Pan = 1.7f;

        Vector2 skyHome, groundHome, tayinHome, ashiHome;
        float clock;
        readonly List<Part> parts = new List<Part>();

        const string SceneName = "NewYear_Victory";

        // called by the snow level when the player goes through the gate: a moment to cheer, then it gets dark and this page opens
        public static IEnumerator Enter()
        {
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime) yield return null;
            var cover = new GameObject("To New Year Victory", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            cover.renderMode = RenderMode.ScreenSpaceOverlay;
            cover.sortingOrder = 5000;
            var image = new GameObject("Dark", typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(cover.transform, false);
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            for (float t = 0f; t < .4f; t += Time.unscaledDeltaTime)
            {
                image.color = new Color32(12, 18, 58, (byte)(255f * t / .4f));
                yield return null;
            }
            image.color = new Color32(12, 18, 58, 255);
            SceneManager.LoadScene(SceneName);
        }

        void Awake()
        {
            Time.timeScale = 1f;             // the level stops the time at its end
            skyHome = sky.anchoredPosition;
            groundHome = ground.anchoredPosition;
            tayinHome = tayin.anchoredPosition;
            ashiHome = ashi.anchoredPosition;
            foreach (var word in words) Split(word);
            Draw();
        }

        IEnumerator Start()
        {
            yield return null;
            while (clock < endTime)
            {
                clock += Mathf.Min(Time.unscaledDeltaTime, .05f);      // no jump after the slow first frame
                Draw();
                yield return null;
            }
            if (Application.CanStreamedLevelBeLoaded(nextScene)) SceneManager.LoadScene(nextScene);
            else Debug.LogWarning("NewYear_Victory: the scene " + nextScene + " is not in the Build Settings.");
        }

        void Draw()
        {
            // the view goes up: the hill goes down a long way, the far sky only a little
            float up = 1f - Mathf.SmoothStep(0f, 1f, clock / Pan);
            ground.anchoredPosition = groundHome + Vector2.up * (250f * up);
            sky.anchoredPosition = skyHome + Vector2.up * (70f * up);

            Hop(tayin, tayinShadow, tayinHome, 20f, 0f);
            Hop(ashi, ashiShadow, ashiHome, 14f, .3f);

            var far = behind.Begin();
            Snow(far, 110, 1, 28f, 26f, 3f, 2.8f, .6f);
            foreach (var shot in shots) if (shot.place) Firework(far, shot);
            foreach (var part in parts) Open(far, part);
            behind.End();

            var text = letters.Begin();
            foreach (var part in parts) Write(text, part);
            letters.End();

            var near = snow.Begin();
            Snow(near, 75, 2, 52f, 34f, 6f, 5f, .85f);
            Snow(near, 26, 3, 96f, 46f, 11f, 7f, .95f);
            snow.End();

            var stars = flakes.Begin();
            Snow(stars, 15, 4, 46f, 30f, 17f, 12f, .9f, true);
            flakes.End();

            float cover = Mathf.Max(1f - clock / .45f, (clock - endTime + .5f) / .5f);
            var c = dark.color;
            c.a = Mathf.Clamp01(cover);
            dark.color = c;
        }

        // two small jumps when a word is written
        void Hop(RectTransform who, RectTransform shadow, Vector2 home, float height, float late)
        {
            float high = 0f;
            foreach (var part in parts)
            {
                float beat = (clock - part.time - .75f - late) / .42f;
                if (beat > 0f && beat < 2f) high = Mathf.Max(high, Mathf.Abs(Mathf.Sin(beat * Mathf.PI)));
            }
            who.anchoredPosition = home + Vector2.up * (height * high);
            shadow.localScale = Vector3.one * (1f - .2f * high);
        }

        static float Noise(int i)
        {
            return FireworkLook.Noise(i);
        }

        void Firework(List<SparkSheet.Dot> dots, Shot shot)
        {
            float age = clock - shot.time;
            if (age < -Flight || age > FireworkLook.Life) return;
            Vector2 at = shot.place.anchoredPosition;
            float radius = shot.place.rect.width * .5f;

            FireworkLook.Rocket(dots, new Vector2(at.x * .55f, -520f), at, (age + Flight) / Flight, shot.outside);
            FireworkLook.Burst(dots, at, radius, age, shot.outside, shot.inside, false);
        }

        // cuts a text at its space, so "New" and "Year" can light up one after the other
        void Split(Word word)
        {
            var all = Read(word.sparks);
            if (all.Length == 0) return;
            System.Array.Sort(all, (a, b) => a.at.x.CompareTo(b.at.x));
            int cut = 0;
            float widest = 45f;                                  // the letters are closer than this, a space is wider
            for (int i = 1; i < all.Length; i++)
            {
                float gap = all[i].at.x - all[i - 1].at.x;
                if (gap <= widest) continue;
                widest = gap;
                cut = i;
            }
            if (cut == 0)
            {
                Add(word, all, word.light, word.time);
                return;
            }

            // one half of the soft light for each part
            float width = word.light.rectTransform.rect.width;
            float share = .5f + .5f * (all[cut].at.x + all[cut - 1].at.x) / width;
            var second = Instantiate(word.light, word.light.transform.parent);
            second.transform.SetSiblingIndex(word.light.transform.GetSiblingIndex() + 1);
            Cut(word.light, Image.OriginHorizontal.Left, share);
            Cut(second, Image.OriginHorizontal.Right, 1f - share);
            var left = new Spark[cut];
            var right = new Spark[all.Length - cut];
            System.Array.Copy(all, 0, left, 0, cut);
            System.Array.Copy(all, cut, right, 0, right.Length);
            Add(word, left, word.light, word.time);
            Add(word, right, second, word.time + Later);
        }

        static void Cut(Image image, Image.OriginHorizontal side, float share)
        {
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)side;
            image.fillAmount = share;
        }

        void Add(Word word, Spark[] list, Image light, float time)
        {
            float from = list[0].at.x, to = list[list.Length - 1].at.x;
            parts.Add(new Part
            {
                list = list, light = light, time = time, half = (to - from) * .5f,
                middle = word.light.rectTransform.anchoredPosition + new Vector2((from + to) * .5f, 0f),
                color = list[list.Length / 2].color
            });
        }

        static Spark[] Read(TextAsset file)
        {
            var list = new List<Spark>();
            if (file)
                foreach (string line in file.text.Split('\n'))
                {
                    string[] n = line.Trim().Split(' ');
                    if (n.Length < 6) continue;
                    list.Add(new Spark
                    {
                        at = new Vector2(Number(n[0]), Number(n[1])),
                        edge = n[2] == "1",
                        color = new Color(Number(n[3]) / 255f, Number(n[4]) / 255f, Number(n[5]) / 255f)
                    });
                }
            return list.ToArray();
        }

        static float Number(string text)
        {
            return float.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        }

        // the big firework of a word, behind its letters
        void Open(List<SparkSheet.Dot> dots, Part part)
        {
            float age = clock - part.time;
            Vector2 middle = part.middle;
            if (age < -Flight) return;
            Color main = part.color, second = Color.Lerp(new Color(1f, .8f, .4f), part.color, .15f);
            if (part.color.b < .5f) second = new Color(1f, .55f, .74f);         // pink inside the golden one
            FireworkLook.Rocket(dots, new Vector2(middle.x * .55f, -520f), middle, (age + Flight) / Flight, main);
            if (age < 0f) return;
            if (age < .35f)
            {
                var flash = Color.Lerp(main, Color.white, .5f);
                flash.a = .7f * (1f - age / .35f);
                dots.Add(new SparkSheet.Dot(middle, 130f + 300f * age, flash));
            }
            FireworkLook.Ring(dots, middle, 215f, age * 1.45f, 30, 0f, main);
            FireworkLook.Ring(dots, middle, 135f, age * 1.45f, 20, .5f, second);
        }

        // A big firework opens, and while it goes out the word lights up at its place, from the middle to both ends.
        // The sparks of the word twinkle there. At the end they fall and go out.
        void Write(List<SparkSheet.Dot> dots, Part part)
        {
            float age = clock - part.time, fall = clock - fallTime;

            var glow = part.light.color;
            glow.a = Mathf.SmoothStep(0f, 1f, (age - .72f) / .55f) * (1f - Mathf.SmoothStep(0f, 1f, fall / .6f));
            part.light.color = glow;

            if (age < 0f) return;
            Vector2 home = part.light.rectTransform.anchoredPosition;
            for (int i = 0; i < part.list.Length; i++)
            {
                Spark spark = part.list[i];
                float on = (age - .5f - .5f * Mathf.Abs(home.x + spark.at.x - part.middle.x) / part.half - .12f * Noise(i + 71)) / .28f;
                if (on <= 0f) continue;
                float k = Mathf.Clamp01(on);
                Vector2 p = home + spark.at;

                float alpha = k * (spark.edge ? 1f : .65f + .35f * Noise(i + 44));
                float size = spark.edge ? 9.8f : 4.6f + 3.4f * Noise(i + 8);
                float white = spark.edge ? .9f : .62f;
                float blink = Mathf.Sin(clock * (3f + 4f * Noise(i + 15)) + i);
                if (k >= 1f)
                {
                    alpha *= .93f + .07f * blink;
                    if (spark.edge && blink > .9f) { white = 1f; size *= 1.16f; }
                }
                else white = 1f;

                if (fall > 0f)
                {
                    float t = fall - .45f * Noise(i + 120);
                    if (t > 0f)
                    {
                        p += new Vector2((Noise(i + 130) - .5f) * 70f * t, -190f * t * t);
                        alpha *= 1f - Mathf.SmoothStep(0f, 1f, t / (.55f + .35f * Noise(i + 140)));
                    }
                }
                if (alpha <= .01f) continue;
                var c = Color.Lerp(spark.color, Color.white, white);
                c.a = alpha;
                dots.Add(new SparkSheet.Dot(p, size * (1f + .7f * Mathf.Sin(k * Mathf.PI)), c));
                if (!spark.edge || i % 2 != 0 || (k >= 1f && fall < 0f)) continue;
                c = spark.color;
                c.a = .2f * alpha;
                dots.Add(new SparkSheet.Dot(p, 19f, c));
            }
        }

        // falling snow: every flake has its own speed and goes a little to the left and the right
        void Snow(List<SparkSheet.Dot> dots, int count, int layer, float speed, float more, float size, float bigger, float alpha, bool turn = false)
        {
            Rect r = snow.rectTransform.rect;
            for (int i = 0; i < count; i++)
            {
                int n = i + layer * 1000;
                float tall = r.height + 80f;
                float y = r.yMax + 40f - Mathf.Repeat(Noise(n + 200) * tall + (speed + more * Noise(n + 11)) * clock, tall);
                float sway = (12f + 26f * Noise(n + 7)) * Mathf.Sin(clock * (.6f + .9f * Noise(n)) + n);
                float x = r.xMin - 40f + Mathf.Repeat(Noise(n + 400) * (r.width + 80f) + 9f * layer * clock, r.width + 80f) + sway;
                var c = new Color(1f, 1f, 1f, alpha * (.6f + .4f * Noise(n + 50)));
                dots.Add(new SparkSheet.Dot(new Vector2(x, y), size + bigger * Noise(n + 300), c,
                    turn ? n + clock * (Noise(n + 90) - .5f) * 1.6f : 0f));
            }
        }
    }
}
