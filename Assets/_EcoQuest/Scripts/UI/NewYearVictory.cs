using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest
{
    // The page after the snow level (scene NewYear_Victory): a light flies up from the gate and the camera
    // goes up with it, it opens as a firework in the night sky, "Happy", "New" and "Year" light up, then the leaderboard opens.
    // Everything you can see is an object in the scene, so it can be moved there.
    // A firework opens at the place of its "Firework" object and is as big as it.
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
        public Image dark;                   // covers the page at the start
        public SparkSheet behind, letters, snow, flakes;     // from back to front; the last two are in front of the hill
        public Word[] words;
        public Shot[] shots;
        public float fallTime = 7.2f, endTime = 8.7f;            // the words fall apart, the leaderboard opens
        public string nextScene = "leaderboard";

        const float Later = .65f;                // "Year" comes this much after "New"
        const float Flight = .8f, Pan = 1.7f;

        Vector2 skyHome, groundHome, tayinHome, ashiHome;
        float clock;
        Image skyImage;
        Transform tail;                      // the tail of Ashi, a child of his picture
        readonly List<Part> parts = new List<Part>();

        const string SceneName = "NewYear_Victory";

        // ---- from the snow level: this scene opens on top of the level. A light flies up from the gate, the camera goes
        // up with it, the level stays below, and the light opens as the firework of "Happy".
        const float Begin = -1f, RiseFrom = -.65f, RiseTo = 1.35f, SnowFrom = 2f;     // clock times of the way up
        static Camera fromCamera;
        static Vector2 fromGate;
        bool fromLevel, levelGone;
        float snowing = 1f;                  // how strong the snow is: 0 = none
        Camera levelCamera, myCamera;
        AudioListener myEars;
        Vector3 cameraStart, backStart;
        Transform levelBack;
        Vector2 gatePlace;
        readonly List<AudioSource> levelMusic = new List<AudioSource>();

        // called by the snow level when the player goes through the gate
        public static IEnumerator Enter(Camera camera, SpriteRenderer gate)
        {
            Vector3 at = gate != null ? camera.WorldToViewportPoint(gate.bounds.center) : new Vector3(.29f, .9f, 0f);
            for (float t = 0f; t < .6f; t += Time.unscaledDeltaTime)                         // a moment to cheer
            {
                yield return null;
                Time.timeScale = 1f;                                                        // the snow of the level goes on falling
            }
            fromCamera = camera;
            fromGate = new Vector2((at.x - .5f) * 1810f, (at.y - .5f) * 1280f);
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
        }

        void TakeOver()
        {
            fromLevel = fromCamera != null;
            levelCamera = fromCamera;
            gatePlace = fromGate;
            fromCamera = null;
            if (!fromLevel) return;

            clock = Begin;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                var cam = root.GetComponent<Camera>();
                if (cam == null) continue;
                myCamera = cam;
                myEars = root.GetComponent<AudioListener>();
            }
            if (myCamera != null) myCamera.enabled = false;              // the level is still to be seen
            if (myEars != null) myEars.enabled = false;
            cameraStart = levelCamera.transform.position;
            foreach (var root in levelCamera.gameObject.scene.GetRootGameObjects())
            {
                if (root.name == "Animated Snowfall Background") levelBack = root.transform;
                foreach (var player in root.GetComponentsInChildren<MusicPlayer>())
                    levelMusic.AddRange(player.GetComponents<AudioSource>());
            }
            if (levelBack != null) backStart = levelBack.position;
            levelCamera.backgroundColor = new Color32(10, 13, 44, 255);         // the same dark blue above the picture of the sky
        }

        static float Rise(float at)
        {
            return Mathf.SmoothStep(0f, 1f, (at - RiseFrom) / (RiseTo - RiseFrom));
        }

        // The level and this page have the same night sky. Here it is 330 lower, so both skies go down together and
        // this one takes over, while everything in front of them goes down much faster.
        void GoUp()
        {
            float k = Rise(clock), cover = Mathf.SmoothStep(0f, 1f, (k - .5f) / .38f);
            sky.anchoredPosition = skyHome + Vector2.up * (330f * (1f - k));
            var c = skyImage.color;
            c.a = cover;
            skyImage.color = c;
            behind.canvasRenderer.SetAlpha(cover);
            // while the camera moves only the snow of the level falls; the snow of this page starts when everything stands still
            snowing = Mathf.SmoothStep(0f, 1f, (clock - SnowFrom) / 1.3f);
            // at the top the camera comes down a little, and the snow hill with Tayin and Ashi comes into view
            ground.anchoredPosition = groundHome + Vector2.down * (620f * (1f - Mathf.SmoothStep(0f, 1f, (clock - .85f) / 1.15f)));

            if (levelGone) return;
            if (levelCamera != null)
            {
                float tall = 2f * levelCamera.orthographicSize;
                levelCamera.transform.position = cameraStart + Vector3.up * (tall * 1.15f * k);
                if (levelBack != null) levelBack.position = backStart + Vector3.up * (tall * (1.15f - 330f / 1280f) * k);
            }
            if (k < 1f) return;
            levelGone = true;                                            // now nothing of the level can be seen
            if (myCamera != null) myCamera.enabled = true;
            if (myEars != null) myEars.enabled = true;
            if (levelCamera == null) return;
            var level = levelCamera.gameObject.scene;
            SceneManager.SetActiveScene(gameObject.scene);
            SceneManager.UnloadSceneAsync(level);
        }

        public AudioClip finaleMusic, finaleEffects;
        AudioSource score, effects;
        const float Early = .75f;            // the leaderboard comes in this much before endTime, while the last sparks fall
        AsyncOperation loading;              // the leaderboard, loaded and waiting
        readonly List<Object> ready = new List<Object>();      // its pictures and sounds
        bool opening;

        AudioSource PlayFinale(AudioClip clip, float gain)
        {
            if (!clip) return null;
            var player = new GameObject(clip.name);                    // on its own, so the music can go on in the leaderboard
            SceneManager.MoveGameObjectToScene(player, gameObject.scene);
            var source = player.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = clip;
            source.volume = gain;
            // Direct scene previews skip the one-second gate introduction.
            source.time = clock - Begin;
            source.Play();
            return source;
        }

        void SyncFinale(AudioSource source, float gain)
        {
            if (!source || !source.isPlaying) return;
            source.volume = gain;
            if (opening) return;                                       // no jump in the sound when the new page opens
            float position = clock - Begin;
            if (position >= source.clip.length) source.Stop();
            else if (Mathf.Abs(source.time - position) > .12f) source.time = position;
        }

        void LateUpdate()
        {
            SyncFinale(score, .68f * GameSettings.Music);
            SyncFinale(effects, 1.25f);
            if (!fromLevel || levelGone) return;
            foreach (var music in levelMusic) if (music != null) music.volume *= 1f - Rise(clock);
        }

        // the light from the gate to the place of the first firework, with a long tail that stays behind
        void GateLight(List<SparkSheet.Dot> dots, Part first)
        {
            float from = Begin + .1f, time = first.time - from, now = (clock - from) / time;
            if (now < 0f) return;
            for (int i = 0; i < 64; i++)
            {
                float ago = i * .011f, k = now - ago / time;
                if (k < 0f || k > 1f) continue;
                // the camera is faster at first, so the light is lower on the screen for a while, but it always flies up
                var p = new Vector2(Mathf.Lerp(gatePlace.x, first.middle.x, Mathf.SmoothStep(0f, 1f, k)), 0f);
                p.y = k < .6f ? Mathf.Lerp(gatePlace.y, 90f, Mathf.SmoothStep(0f, 1f, k / .6f))
                    : Mathf.Lerp(90f, first.middle.y, Mathf.SmoothStep(0f, 1f, (k - .6f) / .4f));
                p.y -= 1472f * (Rise(clock) - Rise(clock - ago)) + 90f * ago * ago;       // the camera goes up, the old lights stay
                p.x += (Noise(i * 3 + Mathf.FloorToInt(clock * 24f)) - .5f) * (2f + 15f * ago);
                float old = i / 64f;
                var c = Color.Lerp(Color.white, first.color, Mathf.Clamp01(i / 7f));
                c.a = (1f - old) * (1f - old) * Mathf.Clamp01(now * 9f);
                dots.Add(new SparkSheet.Dot(p, i == 0 ? 19f : 13f * (1f - .75f * old), c));
                if (i % 6 != 0) continue;
                c = first.color;
                c.a = .22f * (1f - old);
                dots.Add(new SparkSheet.Dot(p, 46f * (1f - .5f * old), c));
            }
        }

        void Awake()
        {
            Time.timeScale = 1f;             // the level stops the time at its end
            skyHome = sky.anchoredPosition;
            groundHome = ground.anchoredPosition;
            tayinHome = tayin.anchoredPosition;
            ashiHome = ashi.anchoredPosition;
            foreach (var word in words) Split(word);
            skyImage = sky.GetComponent<Image>();
            tail = ashi.Find("Tail");
            TakeOver();
            Draw();
        }

        IEnumerator Start()
        {
            yield return null;
            var newMusic = Resources.Load<AudioClip>("NewYearVictoryMusic");
            if (newMusic != null) finaleMusic = newMusic;
            var newFirework = Resources.Load<AudioClip>("NewYearVictoryFireworks");
            if (newFirework != null) finaleEffects = newFirework;
            score = PlayFinale(finaleMusic, .68f * GameSettings.Music);
            effects = PlayFinale(finaleEffects, 1.25f);
            StartCoroutine(Prepare());
            while (clock < fallTime - .5f) { Go(); yield return null; }
            if (!Application.CanStreamedLevelBeLoaded(nextScene))
            {
                Debug.LogWarning("NewYear_Victory: the scene " + nextScene + " is not in the Build Settings.");
                yield break;
            }

            // The leaderboard has the same night sky. It is put together unseen while the words still stand, and it
            // fades in while their last sparks fall. So nothing stops and the screen is never empty.
            while (loading == null || loading.progress < .9f) { Go(); yield return null; }
            opening = true;
            var mine = new HashSet<GameObject>(gameObject.scene.GetRootGameObjects());
            if (score != null)                                           // the same music simply goes on there
            {
                mine.Remove(score.gameObject);
                score.loop = true;
                LeaderboardScene.Music = score;
                score = null;
            }
            LeaderboardScene.OnTop = LeaderboardScene.Hold = true;
            loading.allowSceneActivation = true;
            while (!loading.isDone) { Go(); yield return null; }
            var next = SceneManager.GetSceneByName(nextScene);
            var late = new List<Canvas>();
            foreach (var root in gameObject.scene.GetRootGameObjects())      // the music, the gear and the mouse of the new page stay with it
            {
                if (mine.Contains(root)) continue;
                SceneManager.MoveGameObjectToScene(root, next);
                var canvas = root.GetComponent<Canvas>();
                if (canvas == null || !canvas.enabled) continue;
                canvas.enabled = false;                                  // the gear is shown together with the page
                late.Add(canvas);
            }
            foreach (var root in mine)
            {
                if (root == null) continue;
                var cam = root.GetComponent<Camera>();
                if (cam == null) continue;
                cam.enabled = false;
                var ears = root.GetComponent<AudioListener>();
                if (ears != null) ears.enabled = false;
            }
            SceneManager.SetActiveScene(next);

            while (clock < endTime - Early) { Go(); yield return null; }
            LeaderboardScene.Hold = false;
            foreach (var canvas in late) if (canvas != null) canvas.enabled = true;
            float from = clock;
            while (clock < from + LeaderboardScene.FadeIn + .1f) { Go(); yield return null; }
            foreach (var root in mine)                                   // nothing of this page can be seen now
            {
                var canvas = root != null ? root.GetComponent<Canvas>() : null;
                if (canvas != null) canvas.enabled = false;
            }
            while (clock < from + 2.2f)                                  // it is removed when the three steps stand still
            {
                clock += Mathf.Min(Time.unscaledDeltaTime, .05f);
                yield return null;
            }
            SceneManager.UnloadSceneAsync(gameObject.scene);
        }

        // Loads the leaderboard little by little while the words are written. It waits there until Start() opens it.
        IEnumerator Prepare()
        {
            while (clock < 3.9f || (fromLevel && !levelGone)) yield return null;
            foreach (string file in LeaderboardScene.Pictures)
            {
                var picture = Resources.LoadAsync<Sprite>(file);
                yield return picture;
                ready.Add(picture.asset);
            }
            foreach (string file in LeaderboardScene.Sounds)
            {
                var sound = Resources.LoadAsync<AudioClip>(file);
                yield return sound;
                ready.Add(sound.asset);
            }
            if (!Application.CanStreamedLevelBeLoaded(nextScene)) yield break;
            loading = SceneManager.LoadSceneAsync(nextScene, LoadSceneMode.Additive);
            loading.allowSceneActivation = false;
        }

        void OnDestroy()
        {
            LeaderboardScene.Hold = false;
        }

        void Go()
        {
            clock += Mathf.Min(Time.unscaledDeltaTime, .05f);
            Draw();
        }

        void Draw()
        {
            // the view goes up: the hill goes down a long way, the far sky only a little
            if (fromLevel) GoUp();
            else
            {
                float up = 1f - Mathf.SmoothStep(0f, 1f, clock / Pan);
                ground.anchoredPosition = groundHome + Vector2.up * (250f * up);
                sky.anchoredPosition = skyHome + Vector2.up * (70f * up);
            }

            Hop(tayin, tayinShadow, tayinHome, 20f, 0f);
            Hop(ashi, ashiShadow, ashiHome, 14f, .3f);

            Wag();

            var far = behind.Begin();
            Snow(far, 110, 1, 28f, 26f, 3f, 2.8f, .6f);
            foreach (var shot in shots) if (shot.place) Firework(far, shot);
            foreach (var part in parts) Open(far, part);
            behind.End();

            var text = letters.Begin();
            if (fromLevel) GateLight(text, parts[0]);
            foreach (var part in parts) Write(text, part);
            letters.End();

            var near = snow.Begin();
            Snow(near, 75, 2, 52f, 34f, 6f, 5f, .85f);
            Snow(near, 26, 3, 96f, 46f, 11f, 7f, .95f);
            snow.End();

            var stars = flakes.Begin();
            Snow(stars, 15, 4, 46f, 30f, 17f, 12f, .9f, true);
            flakes.End();

            float cover = fromLevel ? 0f : 1f - clock / .45f;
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

        // the tail of Ashi wags softly, and wider and quicker once the fireworks open
        void Wag()
        {
            if (tail == null) return;
            float since = Mathf.Max(0f, clock - words[0].time), happy = Mathf.Clamp01(since);
            tail.localRotation = Quaternion.Euler(0f, 0f, (5f + 7f * happy) * Mathf.Sin(clock * 4f + since * 6f));
        }

        static float Noise(int i)
        {
            return FireworkLook.Noise(i);
        }

        void Firework(List<SparkSheet.Dot> dots, Shot shot)
        {
            float age = clock - shot.time;
            if (fromLevel && shot.time < parts[0].time) age -= .95f;       // the light from the gate opens first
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
            if (!fromLevel || part != parts[0])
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
            if (snowing <= 0f) return;
            alpha *= snowing;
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
