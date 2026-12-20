using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Achievements page: the same open book as the Garbage Book.
    // Left page = Level 1 and 2, right page = Level 3 and 4, each with three trophies (blue Clear, red Perfect Sort, purple No Respawn).
    // Trophies not earned yet are dark grey with a small padlock.
    public class AchievementsPanel : MonoBehaviour
    {
        public Font font;
        public Sprite round, frame;
        public Sprite bookSprite, ribbonSprite;
        public Sprite badgeClear, badgePerfect, badgeNoFail;

        const float BookW = 1440f, BookH = 957f, BookY = -30f;
        static readonly Color Navy = new Color(0.12f, 0.25f, 0.45f);
        static readonly Color Ink = new Color(0.30f, 0.22f, 0.14f);
        static readonly Color Locked = new Color(0.36f, 0.36f, 0.38f, 0.9f);

        struct Slot { public Image badge; public GameObject padlock; public Achievements.Kind kind; public int level; }

        GameObject root;
        Text countText;
        readonly List<Slot> slots = new List<Slot>();
        readonly List<GameObject> unlockFx = new List<GameObject>();
        Coroutine unlockRoutine;
        static readonly Color Gold = new Color(1f, 0.84f, 0.18f);

        void Awake() { Build(); }

        void Update()
        {
            if (root != null && root.activeSelf && Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        public void Open()
        {
            if (root == null) Build();
            root.SetActive(true);
            Refresh();
            StartUnlockEffectIfNeeded();
        }

        public void Close()
        {
            StopUnlockEffect();
            if (root != null) root.SetActive(false);
        }

        // ---------------------------------------------------------------- new achievement effect
        // Achievements earned since the last time this page was opened all play their "new" effect
        // together the next time the page opens (and the computer remembers this, so it plays only once).
        static int Bit(int level, Achievements.Kind kind) { return 1 << ((level - 1) * 3 + (int)kind); }

        void StartUnlockEffectIfNeeded()
        {
            var p = PlayerProfile.Current;
            var pending = new List<Slot>();
            foreach (var s in slots)
            {
                if (!Achievements.Has(s.kind, s.level)) continue;
                if ((p.achievementSeenMask & Bit(s.level, s.kind)) != 0) continue;
                pending.Add(s);
            }
            if (pending.Count == 0) return;
            foreach (var s in pending) p.achievementSeenMask |= Bit(s.level, s.kind);
            p.Save();
            StopUnlockEffect();
            unlockRoutine = StartCoroutine(UnlockRoutine(pending));
        }

        void StopUnlockEffect()
        {
            if (unlockRoutine != null) { StopCoroutine(unlockRoutine); unlockRoutine = null; }
            foreach (var s in slots) if (s.badge != null) s.badge.rectTransform.localScale = Vector3.one;
            for (int i = 0; i < unlockFx.Count; i++) if (unlockFx[i] != null) Destroy(unlockFx[i]);
            unlockFx.Clear();
            Refresh();
        }

        IEnumerator UnlockRoutine(List<Slot> pending)
        {
            Sprite glowSprite = round != null ? round : circleLike();
            var banner = Txt(root.transform, "UnlockBanner", "New achievements unlocked!", 34, Gold, TextAnchor.MiddleCenter, new Vector2(0f, 412f), new Vector2(820f, 48f), true);
            unlockFx.Add(banner.gameObject);
            var glows = new Image[pending.Count];
            var tags = new Text[pending.Count];
            for (int i = 0; i < pending.Count; i++)
            {
                var rt = pending[i].badge.rectTransform;
                var parent = rt.parent;
                Vector2 pos = rt.anchoredPosition;
                var glow = Img(parent, "UnlockGlow", glowSprite, new Color(1f, 0.85f, 0.30f, 0f));
                Place(glow.rectTransform, pos, new Vector2(185f, 185f));
                glow.transform.SetSiblingIndex(rt.GetSiblingIndex());
                glows[i] = glow;
                var tag = Txt(parent, "UnlockNew", "NEW!", 26, Gold, TextAnchor.MiddleCenter, pos + new Vector2(0f, 72f), new Vector2(140f, 32f), true);
                tags[i] = tag;
                unlockFx.Add(glow.gameObject);
                unlockFx.Add(tag.gameObject);
            }
            const float dur = 1.05f;
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / dur);
                float s = k < 0.45f
                    ? Mathf.Lerp(1f, 1.22f, EaseOutCubic(k / 0.45f))
                    : Mathf.Lerp(1.22f, 1f, EaseOutCubic((k - 0.45f) / 0.55f));
                float ga = Mathf.Sin(k * Mathf.PI) * 0.65f;
                float ta = k < 0.18f ? k / 0.18f : (k > 0.78f ? (1f - k) / 0.22f : 1f);
                for (int i = 0; i < pending.Count; i++)
                {
                    pending[i].badge.rectTransform.localScale = new Vector3(s, s, 1f);
                    if (glows[i] != null) glows[i].color = new Color(1f, 0.85f, 0.30f, Mathf.Clamp01(ga));
                    if (tags[i] != null) tags[i].color = new Color(Gold.r, Gold.g, Gold.b, Mathf.Clamp01(ta));
                }
                yield return null;
            }
            for (int i = 0; i < pending.Count; i++)
            {
                pending[i].badge.rectTransform.localScale = Vector3.one;
                if (glows[i] != null) Destroy(glows[i].gameObject);
                if (tags[i] != null) Destroy(tags[i].gameObject);
                unlockFx.Remove(glows[i] != null ? glows[i].gameObject : null);
                unlockFx.Remove(tags[i] != null ? tags[i].gameObject : null);
            }
            unlockFx.Remove(banner.gameObject);
            Destroy(banner.gameObject);
            unlockRoutine = null;
        }

        Sprite circleLike() { return frame != null ? frame : round; }
        static float EaseOutCubic(float x) { return 1f - Mathf.Pow(1f - x, 3f); }

        void Build()
        {
            if (root != null) return;
            root = new GameObject("AchievementsBook", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            Stretch(root.GetComponent<RectTransform>());

            var dim = Img(root.transform, "Dim", null, new Color(0f, 0f, 0f, 0.6f));
            Stretch(dim.rectTransform);
            dim.gameObject.AddComponent<Button>().onClick.AddListener(Close);

            var book = Img(root.transform, "Book", bookSprite, bookSprite != null ? Color.white : new Color(0.33f, 0.52f, 0.36f));
            book.raycastTarget = false;
            Place(book.rectTransform, new Vector2(0f, BookY), new Vector2(BookW, BookH));

            if (ribbonSprite != null)
            {
                var rib = Img(root.transform, "Ribbon", ribbonSprite, Color.white);
                rib.raycastTarget = false;
                Place(rib.rectTransform, new Vector2(0f, 450f), new Vector2(760f, 170f));
                CurvedTitle("Achievements", 50, new Vector2(0f, 477f), 1765f, 2f);
            }
            else Txt(root.transform, "Title", "Achievements", 52, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 470f), new Vector2(560f, 70f), true);
            countText = Txt(root.transform, "Count", "", 44, Color.white, TextAnchor.MiddleCenter, new Vector2(520f, 462f), new Vector2(200f, 70f), true);

            // no close (X) button on the book: tap outside the book or press Esc to close it

            // four level blocks
            // the page centres measured on the book picture; the blocks stay clear of the ribbon and the corner flowers
            float[] cx = { -360f, -360f, 337f, 337f };
            float[] cy = { 152f, -157f, 152f, -157f };
            for (int i = 0; i < Achievements.Levels; i++) LevelBlock(i + 1, new Vector2(cx[i], cy[i]));

            root.SetActive(false);
        }

        void LevelBlock(int level, Vector2 c)
        {
            bool fr = frame != null;
            var back = Img(root.transform, "Block" + level, fr ? frame : round, fr ? Color.white : new Color(1f, 1f, 1f, 0.45f));
            back.type = Image.Type.Sliced; back.raycastTarget = false;
            Place(back.rectTransform, c, new Vector2(520f, 287f));
            Color tc = fr ? Navy : Color.white;
            Txt(root.transform, "Level" + level, "Level " + level, 40, Color.white, TextAnchor.MiddleCenter, c + new Vector2(0f, 110f), new Vector2(300f, 50f), true);
            string[] names = { "Clear", "Perfect Sort", "No Respawn" };
            Sprite[] pics = { badgeClear, badgePerfect, badgeNoFail };
            for (int k = 0; k < 3; k++)
            {
                var p = c + new Vector2(-165f + k * 165f, -10f);
                var b = Badge(p, 160f, pics[k]);
                slots.Add(new Slot { badge = b.Key, padlock = b.Value, kind = (Achievements.Kind)k, level = level });
                Txt(root.transform, "Cap" + level + k, names[k], 22, tc, TextAnchor.MiddleCenter, p + new Vector2(0f, -100f), new Vector2(170f, 30f), !fr);
            }
        }

        KeyValuePair<Image, GameObject> Badge(Vector2 pos, float size, Sprite pic)
        {
            var im = Img(root.transform, "Badge", pic, Color.white);
            im.preserveAspect = true; im.raycastTarget = false;
            Place(im.rectTransform, pos, new Vector2(size, size));
            return new KeyValuePair<Image, GameObject>(im, null);
        }

        void Refresh()
        {
            foreach (var s in slots)
            {
                bool got = Achievements.Has(s.kind, s.level);
                s.badge.color = got ? Color.white : Locked;
                if (s.padlock != null) s.padlock.SetActive(!got);
            }
            countText.text = Achievements.Count + " / " + Achievements.Total;
        }

        // one Text per letter, placed and turned along a circle so the title bends with the ribbon
        void CurvedTitle(string s, int size, Vector2 top, float radius, float spacing)
        {
            font.RequestCharactersInTexture(s, size, FontStyle.Normal);
            var adv = new float[s.Length];
            float total = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                CharacterInfo ci;
                adv[i] = (font.GetCharacterInfo(s[i], out ci, size, FontStyle.Normal) ? ci.advance : size * 0.5f) + spacing;
                total += adv[i];
            }
            float x = -total / 2f;
            for (int i = 0; i < s.Length; i++)
            {
                float mid = x + adv[i] / 2f;
                x += adv[i];
                if (s[i] == ' ') continue;
                float th = mid / radius;
                var pos = top + new Vector2(radius * Mathf.Sin(th), radius * Mathf.Cos(th) - radius);
                var t = Txt(root.transform, "Title_" + i, s[i].ToString(), size, Color.white, TextAnchor.MiddleCenter, pos, new Vector2(size * 1.4f, size * 1.4f), true);
                t.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -th * Mathf.Rad2Deg);
            }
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
                o.effectColor = Navy; o.effectDistance = size >= 36 ? new Vector2(3f, -3f) : new Vector2(2f, -2f);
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
