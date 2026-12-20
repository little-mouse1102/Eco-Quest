using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest
{
    // Level map. The map unrolls from left to right like a paper scroll, then the four stops pop up.
    // Levels open one after another (PlayerProfile.levelsCleared). Locked stops are grey with a padlock.
    // Everything is drawn here at run time; the scene only holds this script and the pictures.
    public class MapMenu : MonoBehaviour
    {
        public Font font;
        public Sprite mapSprite, rollSprite, circle, lockIcon, goldButton, arrowSprite;
        public Sprite[] stopSprites = new Sprite[4];     // index 0..3 = level 1..4 (level 3 has none: it uses a pin)
        public string[] levelScenes = { "Level1_AFreshBeginning", "Level2_WaterwayCleanup", "Level3_TidalCavern", "Level4_Stoneworks" };
        public string homeScene = "Home";

        static readonly string[] Names = { "A Fresh Beginning", "The Forgotten Park", "The Plastic Tide", "The Heart of Nature" };
        // positions on the map picture (centre = 0,0; +y is up)
        static readonly Vector2[] Pos = { new Vector2(-630f, 120f), new Vector2(-110f, -70f), new Vector2(0f, -320f), new Vector2(600f, 240f) };
        static readonly float[] StopW = { 380f, 380f, 0f, 430f };
        // the dotted path (stops are control points 0, 2, 4 and 7)
        static readonly Vector2[] Ctrl = {
            new Vector2(-630f, 120f), new Vector2(-400f, -20f), new Vector2(-110f, -70f), new Vector2(-30f, -200f),
            new Vector2(0f, -320f), new Vector2(240f, -100f), new Vector2(370f, 110f), new Vector2(600f, 240f) };

        static readonly Color Navy = new Color(0.12f, 0.25f, 0.45f);
        static readonly Color Gold = new Color(1f, 0.82f, 0.25f);
        static readonly Color Green = new Color(0.55f, 0.85f, 0.45f);
        static readonly Color Grey = new Color(0.62f, 0.66f, 0.70f);

        RectTransform canvasRt, rootRt, maskRt, content, roll;
        RectTransform[] stops = new RectTransform[4];
        bool[] popped = new bool[4];
        bool[] open = new bool[4];
        int cleared;

        void Awake()
        {
            Time.timeScale = 1f;
            var cv = GetComponentInParent<Canvas>();
            canvasRt = cv.transform as RectTransform;
            rootRt = transform as RectTransform;
            var p = PlayerProfile.Current;
            cleared = p != null ? Mathf.Clamp(p.levelsCleared, 0, 4) : 0;

            var maskGo = new GameObject("Reveal", typeof(RectTransform), typeof(RectMask2D));
            maskGo.transform.SetParent(transform, false);
            maskRt = maskGo.transform as RectTransform;
            maskRt.anchorMin = Vector2.zero; maskRt.anchorMax = Vector2.one;
            maskRt.offsetMin = Vector2.zero; maskRt.offsetMax = Vector2.zero;

            var cGo = new GameObject("Content", typeof(RectTransform));
            cGo.transform.SetParent(maskRt, false);
            content = cGo.transform as RectTransform;
            content.anchorMin = new Vector2(0f, 0.5f); content.anchorMax = new Vector2(0f, 0.5f);
            content.pivot = new Vector2(0.5f, 0.5f); content.sizeDelta = new Vector2(1920f, 1080f);

            var bg = Img(content, "Map", mapSprite, Color.white);
            bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one;
            bg.rectTransform.offsetMin = Vector2.zero; bg.rectTransform.offsetMax = Vector2.zero;

            BuildPath();
            for (int i = 0; i < 4; i++) BuildStop(i);

            if (rollSprite != null)
            {
                var r = Img(transform, "Roll", rollSprite, Color.white);
                roll = r.rectTransform;
                roll.anchorMin = new Vector2(0f, 0.5f); roll.anchorMax = new Vector2(0f, 0.5f);
                roll.pivot = new Vector2(0.5f, 0.5f); roll.sizeDelta = new Vector2(170f, 1200f);
            }
            BuildBackButton();
            Layout(0f);
        }

        void Start() { StartCoroutine(Play()); }

        void Update()
        {
            Layout(-1f);
            // Home <-> Map link is disconnected for now (Esc no longer returns to Home).
        }

        float revealT;   // 0..1
        void Layout(float t)
        {
            if (t >= 0f) revealT = t;
            float cw = canvasRt.rect.width;
            float s = Mathf.Max(1f, cw / 1920f);
            content.localScale = new Vector3(s, s, 1f);
            content.anchoredPosition = new Vector2(cw * 0.5f, 0f);
            maskRt.offsetMax = new Vector2(-(1f - revealT) * cw, 0f);
            if (roll != null) roll.anchoredPosition = new Vector2(revealT * cw, 0f);
        }

        IEnumerator Play()
        {
            float dur = 1.9f, t = 0f;
            yield return null;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                revealT = e;
                CheckPops(e);
                yield return null;
            }
            revealT = 1f;
            CheckPops(2f);
            if (roll != null)
            {
                var im = roll.GetComponent<Image>();
                for (float f = 0f; f < 0.3f; f += Time.unscaledDeltaTime)
                {
                    im.color = new Color(1f, 1f, 1f, 1f - f / 0.3f);
                    yield return null;
                }
                roll.gameObject.SetActive(false);
            }
        }

        void CheckPops(float e)
        {
            float cw = canvasRt.rect.width;
            float s = Mathf.Max(1f, cw / 1920f);
            for (int i = 0; i < 4; i++)
            {
                if (popped[i]) continue;
                float sx = cw * 0.5f + Pos[i].x * s;
                if (e * cw > sx - 40f) { popped[i] = true; StartCoroutine(Pop(i)); }
            }
        }

        IEnumerator Pop(int i)
        {
            var rt = stops[i];
            for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.4f, c1 = 1.70158f, c3 = c1 + 1f;
                float v = 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
                rt.localScale = Vector3.one * Mathf.Max(0f, v);
                yield return null;
            }
            rt.localScale = Vector3.one;
            if (open[i]) StartCoroutine(Bob(rt));
        }

        IEnumerator Bob(RectTransform rt)
        {
            float t0 = Random.value * 3f;
            while (true)
            {
                float k = 1f + 0.035f * Mathf.Sin((Time.unscaledTime + t0) * 3.2f);
                rt.localScale = Vector3.one * k;
                yield return null;
            }
        }

        // ---------- building ----------

        void BuildPath()
        {
            var holder = new GameObject("Path", typeof(RectTransform)).transform as RectTransform;
            holder.SetParent(content, false);
            holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0.5f); holder.sizeDelta = Vector2.zero;
            float acc = 0f, next = 0f;
            Vector2 prev = Ctrl[0];
            for (int i = 0; i < Ctrl.Length - 1; i++)
            {
                Vector2 p0 = Ctrl[Mathf.Max(i - 1, 0)], p1 = Ctrl[i], p2 = Ctrl[i + 1], p3 = Ctrl[Mathf.Min(i + 2, Ctrl.Length - 1)];
                int stage = i < 2 ? 1 : (i < 4 ? 2 : 3);   // the path from level `stage` to level `stage+1`
                for (int k = 0; k <= 40; k++)
                {
                    float u = k / 40f;
                    Vector2 q = 0.5f * ((2f * p1) + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u * u + (-p0 + 3f * p1 - 3f * p2 + p3) * u * u * u);
                    acc += (q - prev).magnitude; prev = q;
                    if (acc >= next)
                    {
                        next += 36f;
                        bool done = cleared >= stage;
                        var d = Img(holder, "Dot", circle, done ? Gold : Color.white);
                        d.rectTransform.anchoredPosition = q; d.rectTransform.sizeDelta = new Vector2(20f, 20f);
                        var o = d.gameObject.AddComponent<Outline>();
                        o.effectColor = done ? new Color(0.6f, 0.4f, 0.05f) : new Color(0.28f, 0.42f, 0.14f); o.effectDistance = new Vector2(2f, -2f);
                    }
                }
            }
        }

        void BuildStop(int i)
        {
            int level = i + 1;
            bool isOpen = level <= cleared + 1;
            bool isDone = level <= cleared;
            open[i] = isOpen;

            var go = new GameObject("Stop" + level, typeof(RectTransform));
            go.transform.SetParent(content, false);
            var rt = go.transform as RectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Pos[i];
            stops[i] = rt;
            rt.localScale = Vector3.zero;

            float w = StopW[i], h = 100f;
            Image main;
            if (stopSprites[i] != null)
            {
                h = w * stopSprites[i].rect.height / stopSprites[i].rect.width;
                main = Img(rt, "Picture", stopSprites[i], isOpen ? Color.white : Grey);
                main.rectTransform.sizeDelta = new Vector2(w, h);
            }
            else
            {
                w = 110f; h = 110f;
                main = Img(rt, "Pin", circle, isOpen ? (isDone ? Green : Gold) : Grey);
                main.rectTransform.sizeDelta = new Vector2(w, h);
                var o = main.gameObject.AddComponent<Outline>(); o.effectColor = Navy; o.effectDistance = new Vector2(4f, -4f);
                Txt(rt, "No", level.ToString(), 56, Color.white, Vector2.zero, new Vector2(100f, 100f), true);
            }
            rt.sizeDelta = new Vector2(w, h);
            main.raycastTarget = true;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = main; btn.transition = Selectable.Transition.None;
            int idx = i;
            btn.onClick.AddListener(() => OnStop(idx));

            // number badge on the island (the pin already shows its number)
            if (stopSprites[i] != null)
            {
                var b = Img(rt, "Badge", circle, isOpen ? (isDone ? Green : Gold) : Grey);
                b.rectTransform.sizeDelta = new Vector2(74f, 74f);
                b.rectTransform.anchoredPosition = new Vector2(-w * 0.5f + 40f, h * 0.5f - 30f);
                var o = b.gameObject.AddComponent<Outline>(); o.effectColor = Navy; o.effectDistance = new Vector2(3f, -3f);
                Txt(b.transform, "No", level.ToString(), 44, Color.white, Vector2.zero, new Vector2(70f, 70f), true);
            }
            // name under the stop
            Txt(rt, "Name", Names[i], 34, Color.white, new Vector2(0f, -h * 0.5f - 26f), new Vector2(560f, 50f), true);
            // padlock on locked stops
            if (!isOpen && lockIcon != null)
            {
                var l = Img(rt, "Lock", lockIcon, Color.white);
                l.rectTransform.sizeDelta = new Vector2(96f, 96f);
                l.preserveAspect = true;
            }
            // arrow above the stop to play next
            if (isOpen && !isDone && arrowSprite != null)
            {
                var a = Img(rt, "Next", arrowSprite, Color.white);
                a.rectTransform.sizeDelta = new Vector2(120f, 48f);
                a.rectTransform.anchoredPosition = new Vector2(0f, h * 0.5f + 40f);
                a.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
        }

        void BuildBackButton()
        {
            var b = Img(transform, "Back", goldButton, Color.white);
            var rt = b.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(150f, -36f); rt.sizeDelta = new Vector2(230f, 92f);
            b.raycastTarget = true;
            Txt(rt, "Label", "Back", 40, Color.white, Vector2.zero, new Vector2(220f, 80f), true);
            var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = b;
            // Home <-> Map link is disconnected for now: the Back button is only a picture.
        }

        void OnStop(int i)
        {
            if (!open[i]) { StartCoroutine(Shake(stops[i])); return; }
            if (i == 0) return;   // Map <-> Level 1 link is disconnected for now
            string scene = levelScenes[i];
            if (Application.CanStreamedLevelBeLoaded("Loading")) LoadingScreen.Load(scene);
            else SceneManager.LoadScene(scene);
        }

        IEnumerator Shake(RectTransform rt)
        {
            Vector2 p = Pos[System.Array.IndexOf(stops, rt)];
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
            {
                rt.anchoredPosition = p + new Vector2(Mathf.Sin(t * 70f) * 10f * (1f - t / 0.35f), 0f);
                yield return null;
            }
            rt.anchoredPosition = p;
        }

        // ---------- small helpers ----------

        Image Img(Transform parent, string name, Sprite s, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var im = go.GetComponent<Image>();
            im.sprite = s; im.color = c; im.raycastTarget = false;
            var rt = im.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            return im;
        }

        Text Txt(Transform parent, string name, string text, int size, Color col, Vector2 pos, Vector2 box, bool outline)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text; t.font = font; t.fontSize = size; t.color = col; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            if (outline)
            {
                var o = go.AddComponent<Outline>();
                o.effectColor = Navy; o.effectDistance = size >= 36 ? new Vector2(3f, -3f) : new Vector2(2f, -2f);
            }
            return t;
        }
    }
}
