using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace EcoQuest
{
    // Garbage Book: an open book drawn in code. Two pages show 4 garbage items each, and the pages turn with a flip.
    // Found items are shown in colour with their note; items not found yet are a grey "?" card.
    public class CodexBook : MonoBehaviour
    {
        public Font font;
        public Sprite round;      // rounded square (sliced)
        public Sprite circle;
        public TrashData[] items = new TrashData[0];

        const int PerPage = 4;
        const float PageW = 690f, PageH = 780f, PageY = -20f;
        static readonly Color Navy = new Color(0.12f, 0.25f, 0.45f);
        static readonly Color Paper = new Color(0.99f, 0.96f, 0.87f);
        static readonly Color PaperShade = new Color(0.86f, 0.80f, 0.66f);
        static readonly Color Ink = new Color(0.30f, 0.22f, 0.14f);

        GameObject root;
        RectTransform leftPage, rightPage, flip;
        Image flipBg;
        Text countText;
        Button prevBtn, nextBtn;
        int spread;
        bool busy;

        int PageCount { get { return Mathf.Max(2, Mathf.CeilToInt(items.Length / (float)PerPage)); } }
        int SpreadCount { get { return Mathf.CeilToInt(PageCount / 2f); } }

        void Awake() { Build(); }

        void Update()
        {
            if (root == null || !root.activeSelf) return;
            if (Input.GetKeyDown(KeyCode.Escape)) Close();
            if (Input.GetKeyDown(KeyCode.LeftArrow)) Prev();
            if (Input.GetKeyDown(KeyCode.RightArrow)) Next();
        }

        public void Open()
        {
            if (root == null) Build();
            spread = 0; busy = false;
            flip.gameObject.SetActive(false);
            root.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            StopAllCoroutines();
            busy = false;
            if (root != null) root.SetActive(false);
        }

        void Prev() { if (!busy && spread > 0) StartCoroutine(Turn(-1)); }
        void Next() { if (!busy && spread < SpreadCount - 1) StartCoroutine(Turn(1)); }

        // ---------- building ----------
        void Build()
        {
            if (root != null) return;
            root = new GameObject("BookPanel", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            Stretch(root.GetComponent<RectTransform>());

            var dim = Img(root.transform, "Dim", null, new Color(0f, 0f, 0f, 0.6f));
            Stretch(dim.rectTransform);
            dim.gameObject.AddComponent<Button>().onClick.AddListener(Close);

            var cover = Img(root.transform, "Cover", round, new Color(0.33f, 0.52f, 0.36f));
            cover.type = Image.Type.Sliced;
            Place(cover.rectTransform, new Vector2(0f, PageY), new Vector2(PageW * 2f + 70f, PageH + 70f));

            leftPage = Page("LeftPage", new Vector2(1f, 0.5f), new Vector2(-3f, PageY));
            rightPage = Page("RightPage", new Vector2(0f, 0.5f), new Vector2(3f, PageY));

            var spine = Img(root.transform, "Spine", null, PaperShade);
            spine.raycastTarget = false;
            Place(spine.rectTransform, new Vector2(0f, PageY), new Vector2(8f, PageH));

            flip = Page("Flip", new Vector2(0f, 0.5f), new Vector2(3f, PageY));
            flipBg = flip.GetComponent<Image>();
            flip.gameObject.SetActive(false);

            var title = Txt(root.transform, "Title", "Garbage Book", 60, Color.white, TextAnchor.MiddleCenter, new Vector2(-120f, 455f), new Vector2(600f, 80f), true);
            countText = Txt(root.transform, "Count", "", 44, Color.white, TextAnchor.MiddleCenter, new Vector2(230f, 455f), new Vector2(240f, 70f), true);

            var close = Btn("Close", "X", new Vector2(700f, 440f), new Vector2(84f, 84f), new Color(0.9f, 0.38f, 0.32f), Close);
            prevBtn = Btn("Prev", "<", new Vector2(-110f, -492f), new Vector2(130f, 76f), new Color(0.5f, 0.76f, 0.97f), Prev);
            nextBtn = Btn("Next", ">", new Vector2(110f, -492f), new Vector2(130f, 76f), new Color(0.5f, 0.76f, 0.97f), Next);

            root.SetActive(false);
        }

        RectTransform Page(string name, Vector2 pivot, Vector2 pos)
        {
            var im = Img(root.transform, name, round, Paper);
            im.type = Image.Type.Sliced;
            im.raycastTarget = false;
            var rt = im.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(PageW, PageH);
            return rt;
        }

        Button Btn(string name, string label, Vector2 pos, Vector2 size, Color col, UnityAction click)
        {
            var im = Img(root.transform, name, round, col);
            im.type = Image.Type.Sliced;
            Place(im.rectTransform, pos, size);
            var b = im.gameObject.AddComponent<Button>();
            b.targetGraphic = im;
            b.onClick.AddListener(click);
            var t = Txt(im.transform, "Label", label, 50, Color.white, TextAnchor.MiddleCenter, Vector2.zero, size, true);
            Stretch(t.rectTransform);
            return b;
        }

        // ---------- pages ----------
        void Refresh()
        {
            Fill(leftPage, spread * 2);
            Fill(rightPage, spread * 2 + 1);
            int got = 0;
            foreach (var d in items) if (TrashCodex.IsUnlocked(d)) got++;
            countText.text = got + " / " + items.Length;
            UpdateButtons();
        }

        void UpdateButtons()
        {
            prevBtn.interactable = spread > 0;
            nextBtn.interactable = spread < SpreadCount - 1;
        }

        void Fill(RectTransform page, int pageIdx)
        {
            for (int i = page.childCount - 1; i >= 0; i--)
            {
                var c = page.GetChild(i);
                c.SetParent(null);
                Destroy(c.gameObject);
            }
            if (pageIdx >= PageCount) return;
            for (int k = 0; k < PerPage; k++)
            {
                int idx = pageIdx * PerPage + k;
                if (idx >= items.Length) break;
                Card(page, items[idx], new Vector2(k % 2 == 0 ? -165f : 165f, k / 2 == 0 ? 175f : -190f));
            }
            Txt(page, "PageNo", (pageIdx + 1).ToString(), 30, new Color(Ink.r, Ink.g, Ink.b, 0.6f), TextAnchor.MiddleCenter, new Vector2(0f, -PageH / 2f + 30f), new Vector2(120f, 40f), false);
        }

        void Card(RectTransform page, TrashData d, Vector2 pos)
        {
            bool found = TrashCodex.IsUnlocked(d);
            var bg = Img(page, "Card", round, found ? new Color(1f, 1f, 1f, 0.75f) : new Color(0.82f, 0.78f, 0.68f, 0.55f));
            bg.type = Image.Type.Sliced; bg.raycastTarget = false;
            Place(bg.rectTransform, pos, new Vector2(310f, 340f));
            var t = bg.transform;
            if (found)
            {
                if (d.Icon != null)
                {
                    var ic = Img(t, "Icon", d.Icon, Color.white);
                    ic.preserveAspect = true; ic.raycastTarget = false;
                    Place(ic.rectTransform, new Vector2(0f, 95f), new Vector2(140f, 130f));
                }
                Txt(t, "Name", d.displayName, 30, Navy, TextAnchor.MiddleCenter, new Vector2(0f, -5f), new Vector2(300f, 44f), false);
                var note = Txt(t, "Note", TrashCodex.Note(d), 19, Ink, TextAnchor.UpperCenter, new Vector2(0f, -95f), new Vector2(280f, 130f), false);
                note.horizontalOverflow = HorizontalWrapMode.Wrap;
                note.verticalOverflow = VerticalWrapMode.Truncate;
            }
            else
            {
                var c = Img(t, "Unknown", circle, new Color(0.72f, 0.69f, 0.62f));
                c.raycastTarget = false;
                Place(c.rectTransform, new Vector2(0f, 80f), new Vector2(130f, 130f));
                Txt(c.transform, "Q", "?", 84, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(130f, 130f), true);
                Txt(t, "Name", "???", 30, new Color(0.5f, 0.47f, 0.4f), TextAnchor.MiddleCenter, new Vector2(0f, -5f), new Vector2(300f, 44f), false);
                Txt(t, "Note", "Not found yet.", 19, new Color(0.5f, 0.47f, 0.4f), TextAnchor.UpperCenter, new Vector2(0f, -95f), new Vector2(280f, 60f), false);
            }
        }

        // ---------- page turn ----------
        void FlipTo(bool rightSide)
        {
            flip.pivot = rightSide ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
            flip.anchoredPosition = new Vector2(rightSide ? 3f : -3f, PageY);
        }

        IEnumerator Turn(int dir)
        {
            busy = true;
            int from = spread, to = spread + dir;
            flip.gameObject.SetActive(true);
            if (dir > 0)
            {
                FlipTo(true); Fill(flip, from * 2 + 1); Fill(rightPage, to * 2 + 1);
            }
            else
            {
                FlipTo(false); Fill(flip, from * 2); Fill(leftPage, to * 2);
            }
            yield return StartCoroutine(Scale(1f, 0f, 0.24f));
            if (dir > 0)
            {
                FlipTo(false); Fill(flip, to * 2);
            }
            else
            {
                FlipTo(true); Fill(flip, to * 2 + 1);
            }
            yield return StartCoroutine(Scale(0f, 1f, 0.24f));
            if (dir > 0) Fill(leftPage, to * 2); else Fill(rightPage, to * 2 + 1);
            flip.gameObject.SetActive(false);
            spread = to;
            busy = false;
            UpdateButtons();
        }

        IEnumerator Scale(float a, float b, float time)
        {
            float e = 0f;
            while (e < time)
            {
                e += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(e / time);
                k = k * k * (3f - 2f * k);
                float s = Mathf.Lerp(a, b, k);
                flip.localScale = new Vector3(Mathf.Max(0.001f, s), 1f, 1f);
                flipBg.color = Color.Lerp(PaperShade, Paper, s);
                yield return null;
            }
            flip.localScale = new Vector3(Mathf.Max(0.001f, b), 1f, 1f);
            flipBg.color = Color.Lerp(PaperShade, Paper, b);
        }

        // ---------- small helpers ----------
        Image Img(Transform parent, string name, Sprite sprite, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var im = go.GetComponent<Image>();
            im.sprite = sprite; im.color = col;
            return im;
        }

        Text Txt(Transform parent, string name, string text, int size, Color col, TextAnchor anchor, Vector2 pos, Vector2 box, bool outline)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text; t.font = font; t.fontSize = size; t.color = col; t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            Place(t.rectTransform, pos, box);
            if (outline)
            {
                var o = go.AddComponent<Outline>();
                o.effectColor = Navy; o.effectDistance = new Vector2(3f, -3f);
            }
            return t;
        }

        static void Place(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }
    }
}
