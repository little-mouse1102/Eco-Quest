using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Picnic on the Home lawn. The four pictures tell a small loop:
    //   reading, dog asleep -> she blinks -> dog opens its eyes -> both smile -> dog settles back ->
    //   dog falls asleep -> she slowly dozes off -> she wakes and keeps reading.
    //
    // On top of the picture changes the scene is kept alive with soft motion:
    //   - breathing / head nod / tail wag of the girl and the dog (small UV warps in the PicnicBreathe shader)
    //   - a sleeping-dog twitch now and then
    //   - tapping the girl or the dog makes them react (the happy picture comes up)
    // The blanket / mat stays still: the whole group is never moved, turned or scaled.
    public class PicnicAnim : MonoBehaviour
    {
        // picture numbers: 0 = reading + dog asleep, 1 = dog eyes open, 2 = both happy, 3 = she is sleepy
        public Image[] frames;
        public RectTransform tail;          // the dog's tail (cut out of the happy picture); wags while that picture shows
        public float wagAngle = 8f;         // degrees each way
        public float wagSpeed = 2.5f;       // wags per second
        public int[]   order = { 0,    1,    2,    1,    0,    3,    0 };
        public float[] hold  = { 5.0f, 1.6f, 4.5f, 1.3f, 2.2f, 3.0f, 0.6f };   // seconds shown
        public float[] fade  = { 0.4f, 0.35f, 0.25f, 0.35f, 0.5f, 0.8f, 0.2f }; // seconds to change into it

        // --- extra life (tuning) ---
        public float twitchMin = 1.6f;      // seconds between random sleeping-dog twitches
        public float twitchMax = 3.6f;
        public float girlBlinkMin = 1.0f;   // seconds between the girl's blinks while she reads
        public float girlBlinkMax = 2.6f;
        public float dogBlinkMin = 0.5f;    // seconds between the awake dog's blinks
        public float dogBlinkMax = 1.3f;
        public bool  tapReactions = true;   // tapping the girl / the dog makes them react

        const int HappyFrame = 2;

        int shownFrame;
        bool jumpHappy;
        float twitchTimer;
        float girlBlinkTimer;
        float dogBlinkTimer;

        Material breathMat;
        float happyAmt;
        RectTransform rt;
        Image[] girlBlink;   // same picture, only the girl's eyes closed (loaded from Resources/PicnicBlink)
        Image[] dogBlink;    // same picture, only the dog's eyes closed

        void Awake()
        {
            rt = transform as RectTransform;
            ResetTwitch();
            SetupMaterial();
            BuildBlinkImages();
            if (tapReactions) AddHotspots();
        }

        void OnEnable()
        {
            if (frames != null && frames.Length > 0) StartCoroutine(Play());
        }

        void OnDestroy()
        {
            if (breathMat != null) Destroy(breathMat);
        }

        // ---------------- picture story ----------------
        IEnumerator Play()
        {
            if (frames == null || frames.Length == 0) yield break;
            if (order == null || order.Length == 0 || hold == null || hold.Length == 0 || fade == null || fade.Length == 0) yield break;
            int idx = 0;
            int cur = order[0];
            ShowOnly(cur);
            shownFrame = cur;
            ResetBlinkTimers();

            while (true)
            {
                float t = 0f;
                float holdTime = Mathf.Max(0f, hold[Mathf.Min(idx, hold.Length - 1)]);
                while (t < holdTime)
                {
                    float dt = Time.unscaledDeltaTime;
                    t += dt;

                    if (jumpHappy)
                    {
                        jumpHappy = false;
                        int h = HappyStep();
                        if (h >= 0)
                        {
                            int to = order[h];
                            if (cur != to)
                            {
                                yield return FadeTo(cur, to, Mathf.Max(0.05f, fade[Mathf.Min(h, fade.Length - 1)]));
                                cur = to;
                                shownFrame = cur;
                            }
                            idx = h;
                            t = 0f;
                            holdTime = Mathf.Max(0f, hold[Mathf.Min(idx, hold.Length - 1)]);
                            ResetBlinkTimers();
                            continue;
                        }
                    }

                    // small eye movements while a picture is held. The blink pictures are the same frame
                    // with only the eyes changed, so blinking never moves the rest of the picture.
                    if (frames.Length > 1 && holdTime - t > 0.35f)
                    {
                        if (cur == 0)
                        {
                            twitchTimer -= dt;
                            if (twitchTimer <= 0f)
                            {
                                yield return QuickFlash(cur, 1, 0.12f);   // sleeping dog: eyes open for a moment
                                ResetTwitch();
                                continue;
                            }
                        }
                        else if (cur == 1 || cur == 2)
                        {
                            dogBlinkTimer -= dt;
                            if (dogBlinkTimer <= 0f && dogBlink != null && cur < dogBlink.Length && dogBlink[cur] != null)
                            {
                                yield return DogBlink(cur);
                                dogBlinkTimer = Random.Range(Mathf.Min(dogBlinkMin, dogBlinkMax), Mathf.Max(dogBlinkMin, dogBlinkMax));
                                continue;
                            }
                        }

                        if (cur != 3 && girlBlink != null && cur < girlBlink.Length && girlBlink[cur] != null)
                        {
                            girlBlinkTimer -= dt;
                            if (girlBlinkTimer <= 0f)
                            {
                                yield return GirlBlink(cur);
                                girlBlinkTimer = Random.Range(Mathf.Min(girlBlinkMin, girlBlinkMax), Mathf.Max(girlBlinkMin, girlBlinkMax));
                                continue;
                            }
                        }
                    }
                    yield return null;
                }

                idx = (idx + 1) % order.Length;
                int nxt = order[idx];
                if (nxt != cur)
                {
                    yield return FadeTo(cur, nxt, Mathf.Max(0.01f, fade[Mathf.Min(idx, fade.Length - 1)]));
                    cur = nxt;
                    shownFrame = cur;
                    ResetBlinkTimers();
                }
            }
        }

        // briefly shows another picture, then goes straight back (used for blinks / twitches)
        IEnumerator QuickFlash(int cur, int other, float keep)
        {
            if (cur == other || frames[other] == null) yield break;
            yield return FadeTo(cur, other, 0.06f);
            yield return WaitReal(keep);
            yield return FadeTo(other, cur, 0.06f);
            shownFrame = cur;
        }

        // ---- blink pictures (same frame, only the eyes closed) ----
        void BuildBlinkImages()
        {
            if (rt == null || frames == null || frames.Length == 0) return;
            girlBlink = new Image[frames.Length];
            dogBlink = new Image[frames.Length];
            string[] g = { "Home_Picnic_1_GirlBlink", "Home_Picnic_2_GirlBlink", "Home_Picnic_3_GirlBlink", null };
            string[] d = { null, "Home_Picnic_2_DogBlink", "Home_Picnic_3_DogBlink", null };
            for (int i = 0; i < g.Length && i < frames.Length; i++)
            {
                if (g[i] != null) girlBlink[i] = MakeBlinkImage("PicnicBlink/" + g[i], "BlinkGirl" + i);
                if (d[i] != null) dogBlink[i] = MakeBlinkImage("PicnicBlink/" + d[i], "BlinkDog" + i);
            }
        }

        Image MakeBlinkImage(string resource, string name)
        {
            var sp = Resources.Load<Sprite>(resource);
            if (sp == null) return null;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var r = (RectTransform)go.transform;
            r.SetParent(transform, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
            var im = go.GetComponent<Image>();
            im.sprite = sp; im.raycastTarget = false; im.type = Image.Type.Simple;
            if (breathMat != null) im.material = breathMat;
            im.color = new Color(1f, 1f, 1f, 0f);
            return im;
        }

        // fades a blink picture in on top of the current frame and back out again
        IEnumerator FadeLids(Image v, float inT, float keep, float outT)
        {
            if (v == null) yield break;
            v.transform.SetAsLastSibling();
            SetA(v, 0f);
            float t = 0f;
            while (t < inT) { t += Time.unscaledDeltaTime; SetA(v, Mathf.Clamp01(t / inT)); yield return null; }
            yield return WaitReal(keep);
            t = 0f;
            while (t < outT) { t += Time.unscaledDeltaTime; SetA(v, 1f - Mathf.Clamp01(t / outT)); yield return null; }
            SetA(v, 0f);
        }

        // the girl's blink; sometimes a quick double blink (blink again right after opening the eyes)
        IEnumerator GirlBlink(int cur)
        {
            if (girlBlink == null || cur < 0 || cur >= girlBlink.Length || girlBlink[cur] == null) yield break;
            yield return FadeLids(girlBlink[cur], 0.06f, 0.10f, 0.08f);
            if (Random.value < 0.35f)
            {
                yield return WaitReal(0.07f);
                yield return FadeLids(girlBlink[cur], 0.05f, 0.09f, 0.08f);
            }
        }

        IEnumerator DogBlink(int cur)
        {
            if (dogBlink == null || cur < 0 || cur >= dogBlink.Length || dogBlink[cur] == null) yield break;
            yield return FadeLids(dogBlink[cur], 0.06f, 0.10f, 0.08f);
        }

        void ResetBlinkTimers()
        {
            girlBlinkTimer = Random.Range(Mathf.Min(girlBlinkMin, girlBlinkMax), Mathf.Max(girlBlinkMin, girlBlinkMax));
            dogBlinkTimer = Random.Range(Mathf.Min(dogBlinkMin, dogBlinkMax), Mathf.Max(dogBlinkMin, dogBlinkMax));
            ResetTwitch();
        }

        IEnumerator WaitReal(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        IEnumerator FadeTo(int from, int to, float dur)
        {
            if (frames[to] == null) yield break;
            frames[to].transform.SetAsLastSibling();   // the new picture fades in on top
            if (tail != null) tail.SetAsFirstSibling();  // tail sits behind the pictures (the dog's back covers its base)
            SetA(frames[to], 0f);
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                k = k * k * (3f - 2f * k);              // ease in and out
                SetA(frames[to], k);
                yield return null;
            }
            SetA(frames[to], 1f);
            if (frames[from] != null) SetA(frames[from], 0f);
        }

        void ShowOnly(int f)
        {
            for (int i = 0; i < frames.Length; i++)
                if (frames[i] != null) SetA(frames[i], i == f ? 1f : 0f);
            if (frames[f] != null) frames[f].transform.SetAsLastSibling();
            if (tail != null) tail.SetAsFirstSibling();
        }

        static void SetA(Image im, float a)
        {
            var c = im.color;
            c.a = a;
            im.color = c;
        }

        int HappyStep()
        {
            if (order == null) return -1;
            for (int i = 0; i < order.Length; i++)
                if (order[i] == HappyFrame) return i;
            return -1;
        }

        void ResetTwitch()
        {
            twitchTimer = Random.Range(Mathf.Min(twitchMin, twitchMax), Mathf.Max(twitchMin, twitchMax));
        }

        // ---------------- taps on the girl / the dog ----------------
        void AddHotspots()
        {
            // rectangles in the source picture (1300 x 862, y from the top):
            // girl = the whole girl, dog = the lying dog on the right
            float w = rt != null && rt.rect.width > 1f ? rt.rect.width : 700f;
            float h = rt != null && rt.rect.height > 1f ? rt.rect.height : 464.15f;

            Vector2 pos, size;

            FromSource(w, h, 110f, 15f, 730f, 800f, out pos, out size);
            var girl = MakeHotspot("TapGirl", pos, size);
            girl.onClick.AddListener(React);

            FromSource(w, h, 660f, 400f, 1260f, 800f, out pos, out size);
            var dog = MakeHotspot("TapDog", pos, size);
            dog.onClick.AddListener(React);
        }

        // source rectangle (x0,y0 top-left .. x1,y1 bottom-right in the 1300 x 862 picture)
        // -> (centre, size) in Picnic local space with pivot at bottom centre
        static void FromSource(float w, float h, float x0, float y0, float x1, float y1,
                               out Vector2 pos, out Vector2 size)
        {
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
            pos = new Vector2((cx / 1300f - 0.5f) * w, ((862f - cy) / 862f) * h);
            size = new Vector2((x1 - x0) / 1300f * w, (y1 - y0) / 862f * h);
        }

        Button MakeHotspot(string name, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            var r = (RectTransform)go.transform;
            r.SetParent(transform, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = size;
            r.anchoredPosition = pos;

            var img = go.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);     // invisible, but still catches the click
            img.raycastTarget = true;

            var b = go.GetComponent<Button>();
            b.transition = Selectable.Transition.None;
            var nav = b.navigation;
            nav.mode = Navigation.Mode.None;
            b.navigation = nav;
            return b;
        }

        void React()
        {
            if (shownFrame != HappyFrame) jumpHappy = true;
        }

        // ---------------- continuous life (shader only; the picture itself stays put) ----------------
        void SetupMaterial()
        {
            if (rt == null || frames == null || frames.Length == 0) return;
            Shader sh = Shader.Find("EcoQuest/PicnicBreathe");
            if (sh == null) return;
            breathMat = new Material(sh);
            breathMat.hideFlags = HideFlags.HideAndDontSave;
            for (int i = 0; i < frames.Length; i++)
                if (frames[i] != null) frames[i].material = breathMat;
        }

        // Freeze the whole Home picnic during the first-login guide: picture loop, blinks, tail and
        // the shader breathing/nodding must all stay completely still.
        public void PauseForTutorial()
        {
            StopAllCoroutines();
            enabled = false;
            if (breathMat != null)
            {
                breathMat.SetFloat("_Freeze", 1f);
                breathMat.SetFloat("_BreathAmp", 0f);
                breathMat.SetFloat("_Happy", 0f);
            }
        }

        public void ResumeAfterTutorial()
        {
            if (breathMat != null) breathMat.SetFloat("_Freeze", 0f);
            enabled = true;     // OnEnable starts the picture loop again
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;

            // material only: the girl and the dog breathe, nod and wag their tail inside the picture.
            // The blanket / mat itself never moves (no hop, no sway of the whole group).
            float targetHappy = shownFrame == HappyFrame ? 1f : 0f;
            happyAmt = Mathf.MoveTowards(happyAmt, targetHappy, dt * 3f);

            // tail: comes up from behind the dog's back as the happy picture fades in, then wags
            if (tail != null && frames != null && frames.Length > HappyFrame && frames[HappyFrame] != null)
            {
                float vis = frames[HappyFrame].color.a;
                var ti = tail.GetComponent<Image>();
                if (ti != null) { var c = ti.color; c.a = vis; ti.color = c; }
                float ang = Mathf.Sin(Time.unscaledTime * wagSpeed * 2f * Mathf.PI) * wagAngle * vis - (1f - vis) * 30f;   // lies down behind the back when hidden
                tail.localEulerAngles = new Vector3(0f, 0f, ang);
            }
            if (breathMat != null)
            {
                breathMat.SetFloat("_Happy", happyAmt);
                breathMat.SetFloat("_BreathAmp", shownFrame == 3 ? 1.25f : 1f);
            }
        }
    }
}
