using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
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
        static readonly Color Paper = new Color(0.99f, 0.965f, 0.905f);
        static readonly Color PaperShade = new Color(0.86f, 0.80f, 0.66f);

        struct Slot { public Image badge; public GameObject padlock; public Achievements.Kind kind; public int level; }

        GameObject root;
        Text countText;
        RectTransform levelsRoot, introRoot;
        RectTransform levelsLeft, levelsRight, introLeft, introRight;
        CanvasGroup introLeftGroup, introRightGroup, levelsLeftGroup, levelsRightGroup;
        Button prevBtn, nextBtn;
        Image flip;
        GameObject flipCopyA, flipCopyB;
        CanvasGroup flipGroupA, flipGroupB;
        int spread;
        bool busy;
        Coroutine turnRoutine;
        Sprite arrowSprite, playSprite;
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
            StopTurn();
            root.SetActive(true);
            spread = 0;             // always open on the new playing illustration page
            Refresh();
            PrepareFlipCopies(introRight, levelsLeft);   // ready before any page turn starts
            ShowSpread();
        }

        public void Close()
        {
            StopTurn();
            StopUnlockEffect();
            if (root != null) root.SetActive(false);
        }

        void StopTurn()
        {
            if (turnRoutine != null) { StopCoroutine(turnRoutine); turnRoutine = null; }
            busy = false;
            ClearFlipCopies();
            if (flip != null) flip.gameObject.SetActive(false);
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
            UiUnlockSound.Play();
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

            // load the new intro-page art from Resources (no Home scene changes needed)
            if (arrowSprite == null) arrowSprite = LoadSprite("Achievements/Arrow");
            if (playSprite == null) playSprite = LoadSprite("Achievements/Play");

            // four level blocks live on the second spread, split into left / right page roots
            var levelsGo = new GameObject("LevelsPage", typeof(RectTransform));
            levelsGo.transform.SetParent(root.transform, false);
            levelsRoot = levelsGo.transform as RectTransform;
            Stretch(levelsRoot);
            OwnCanvas(levelsGo);
            levelsLeft = PageRoot("LevelsLeft", levelsRoot, new Vector2(-337f, -10f));
            levelsRight = PageRoot("LevelsRight", levelsRoot, new Vector2(337f, -10f));
            levelsLeftGroup = levelsLeft.gameObject.AddComponent<CanvasGroup>();
            levelsRightGroup = levelsRight.gameObject.AddComponent<CanvasGroup>();
            LevelBlock(1, new Vector2(-23f, 162f), levelsLeft);
            LevelBlock(2, new Vector2(-23f, -147f), levelsLeft);
            LevelBlock(3, new Vector2(0f, 162f), levelsRight);
            LevelBlock(4, new Vector2(0f, -147f), levelsRight);
            AddPageNumber(levelsLeft, "3");
            AddPageNumber(levelsRight, "4");

            // first spread: playing illustration on the left, "How to earn trophies" on the right
            var introGo = new GameObject("IntroPage", typeof(RectTransform));
            introGo.transform.SetParent(root.transform, false);
            introRoot = introGo.transform as RectTransform;
            Stretch(introRoot);
            OwnCanvas(introGo);
            introLeft = PageRoot("IntroLeft", introRoot, new Vector2(-337f, -10f));
            introRight = PageRoot("IntroRight", introRoot, new Vector2(337f, -10f));
            introLeftGroup = introLeft.gameObject.AddComponent<CanvasGroup>();
            introRightGroup = introRight.gameObject.AddComponent<CanvasGroup>();
            BuildIntroPage(introLeft, introRight);
            AddPageNumber(introLeft, "1");
            AddPageNumber(introRight, "2");

            // page-turn sheet, like the Garbage Book
            flip = Img(root.transform, "Flip", round, Paper);
            flip.type = Image.Type.Sliced; flip.raycastTarget = false;
            flip.rectTransform.sizeDelta = new Vector2(668f, 826f);
            OwnCanvas(flip.gameObject);   // only this small canvas redraws while the page turns
            flip.gameObject.SetActive(false);

            // page arrows, the same blue left/right arrows as the Garbage Book
            prevBtn = Arrow("Prev", new Vector2(-150f, -465f), false, PrevPage);
            nextBtn = Arrow("Next", new Vector2(150f, -465f), true, NextPage);

            root.SetActive(false);
        }

        // A nested canvas: moving or fading what is inside it only redraws this part, not the whole
        // screen, so the page turn stays smooth even with many outlined texts on the book.
        static void OwnCanvas(GameObject go)
        {
            if (go.GetComponent<Canvas>() != null) return;
            var c = go.AddComponent<Canvas>();
            c.overrideSorting = false;
            go.AddComponent<GraphicRaycaster>();
        }

        RectTransform PageRoot(string name, Transform parent, Vector2 center)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            OwnCanvas(go);       // each page is its own canvas, so hiding/fading one page is cheap
            var rt = go.transform as RectTransform;
            Place(rt, center, new Vector2(668f, 826f));
            return rt;
        }

        void AddPageNumber(Transform page, string number)
        {
            Txt(page, "PageNo", number, 28, new Color(Ink.r, Ink.g, Ink.b, 0.55f),
                TextAnchor.MiddleCenter, new Vector2(0f, -390f), new Vector2(120f, 40f), false);
        }

        void BuildIntroPage(Transform left, Transform right)
        {
            // ---- left page: Tayin and Ashi playing ----
            if (playSprite != null)
            {
                // no frame: the taller picture has soft, transparent corners baked into the PNG
                // so its sky, grass and characters melt into the book page
                var pic = Img(left, "PlayPicture", playSprite, Color.white);
                // stretch the picture to the full left page and let its soft alpha edge dissolve
                pic.preserveAspect = false; pic.raycastTarget = false;
                Place(pic.rectTransform, Vector2.zero, new Vector2(668f, 826f));
            }

            // ---- right page: text only (no green frame) ----
            // title centred at the top, then three rows: trophy on the left, name + how-to on the right
            Vector2 pc = new Vector2(0f, 2f);       // page-local (page centre is 10 px below book centre)
            Color edgeGreen = new Color(0.36f, 0.62f, 0.22f, 1f);
            var title = Txt(right, "HowTitle", "How to earn trophies", 56, Color.white,
                TextAnchor.MiddleCenter, pc + new Vector2(0f, 275f), new Vector2(600f, 84f), true);
            title.fontStyle = FontStyle.Bold;
            var titleOutline = title.GetComponent<Outline>();
            if (titleOutline != null)
            {
                titleOutline.effectColor = edgeGreen;
                titleOutline.effectDistance = new Vector2(3f, -3f);
            }

            string[] heads = { "Level Clear", "Perfect Sort", "No Respawn" };
            string[] bodies =
            {
                "Clear all the trash in the level.",
                "Sort every item without ever trying the wrong bin.",
                "Finish the level without respawning."
            };
            Sprite[] pics = { badgeClear, badgePerfect, badgeNoFail };
            float iconX = pc.x - 207f;      // left column
            float textX = pc.x + 68f;       // right column centre; left edge clears the trophies
            for (int i = 0; i < 3; i++)
            {
                float ry = pc.y + 115f - i * 164f;
                if (pics[i] != null)
                {
                    var icon = Img(right, "HowIcon" + i, pics[i], Color.white);
                    icon.preserveAspect = true; icon.raycastTarget = false;
                    Place(icon.rectTransform, new Vector2(iconX, ry), new Vector2(115f, 115f));
                }
                // same style as the Garbage Book item cards: name = 30 / white with navy outline,
                // description = navy, no outline, wrapping
                Txt(right, "HowHead" + i, heads[i], 30, Color.white, TextAnchor.MiddleLeft,
                    new Vector2(textX, ry + 28f), new Vector2(390f, 44f), true);

                var body = Txt(right, "HowBody" + i, bodies[i], 24, Navy, TextAnchor.UpperLeft,
                    new Vector2(textX, ry - 42f), new Vector2(390f, 78f), false);
                body.horizontalOverflow = HorizontalWrapMode.Wrap;
                body.verticalOverflow = VerticalWrapMode.Truncate;
            }
        }

        void ShowSpread()
        {
            // keep all pages alive at all times (no SetActive hitch during a page turn);
            // only toggle each page's CanvasGroup / nested canvas
            bool intro = spread == 0;
            SetGroup(introLeftGroup, intro);
            SetGroup(introRightGroup, intro);
            SetGroup(levelsLeftGroup, !intro);
            SetGroup(levelsRightGroup, !intro);
            UpdatePageButtons();
        }

        static void SetGroup(CanvasGroup group, bool on)
        {
            if (group == null) return;
            group.alpha = on ? 1f : 0f;
            group.interactable = on;
            group.blocksRaycasts = on;
            var c = group.GetComponent<Canvas>();
            if (c != null) c.enabled = on;   // the hidden spread is not drawn at all
        }

        void UpdatePageButtons()
        {
            if (busy)
            {
                if (prevBtn != null) prevBtn.interactable = false;
                if (nextBtn != null) nextBtn.interactable = false;
                return;
            }
            if (prevBtn != null) prevBtn.interactable = spread > 0;
            if (nextBtn != null) nextBtn.interactable = spread < 1;
        }

        void NextPage()
        {
            if (busy || spread >= 1) return;
            turnRoutine = StartCoroutine(Turn(1));
        }

        void PrevPage()
        {
            if (busy || spread <= 0) return;
            if (unlockRoutine != null) StopUnlockEffect();
            turnRoutine = StartCoroutine(Turn(-1));
        }

        void FlipTo(bool rightSide)
        {
            if (flip == null) return;
            flip.rectTransform.pivot = rightSide ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
            flip.rectTransform.anchoredPosition = new Vector2(rightSide ? 3f : -3f, -10f);
            flip.rectTransform.sizeDelta = new Vector2(668f, 826f);
        }

        void PrepareFlipCopies(RectTransform first, RectTransform second)
        {
            ClearFlipCopies();
            if (flip == null) return;
            flipCopyA = MakeFlipCopy(first, 1f, out flipGroupA);
            flipCopyB = MakeFlipCopy(second, 0f, out flipGroupB);
        }

        GameObject MakeFlipCopy(RectTransform page, float alpha, out CanvasGroup group)
        {
            group = null;
            if (page == null) return null;
            var go = Instantiate(page.gameObject, flip.transform, false);
            go.SetActive(true);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(668f, 826f);
            rt.localScale = Vector3.one;
            group = go.GetComponent<CanvasGroup>();
            if (group == null) group = go.AddComponent<CanvasGroup>();
            var canvas = go.GetComponent<Canvas>();
            if (canvas != null) canvas.enabled = true;   // the source page may currently be hidden
            group.alpha = alpha;
            group.interactable = false;
            group.blocksRaycasts = false;
            return go;
        }

        void ClearFlipCopies()
        {
            if (flipCopyA != null) { flipCopyA.SetActive(false); Destroy(flipCopyA); flipCopyA = null; }
            if (flipCopyB != null) { flipCopyB.SetActive(false); Destroy(flipCopyB); flipCopyB = null; }
            flipGroupA = null; flipGroupB = null;
        }

        // the Garbage Book page turn: 0.24s fold + 0.24s unfold, with real page content.
        // Both flip-page copies are built before the animation, and the spread is swapped with
        // CanvasGroup alpha (no Instantiate / SetActive work in the middle of the turn).
        IEnumerator Turn(int dir)
        {
            busy = true;
            UpdatePageButtons();
            if (flip != null)
            {
                flip.gameObject.SetActive(true);
                flip.color = Paper;
                flip.rectTransform.localScale = Vector3.one;
            }

            if (flipCopyA == null || flipCopyB == null)
                PrepareFlipCopies(introRight, levelsLeft);

            bool forward = dir > 0;
            // While the leaf is turning, the page underneath keeps the OLD left picture (the girl)
            // until the whole turn has finished; the target left page only exists on the turning leaf.
            SetGroup(introLeftGroup, true);
            SetGroup(levelsLeftGroup, false);
            SetGroup(introRightGroup, false);
            SetGroup(levelsRightGroup, true);

            // A is the How-to page (right), B is the levels left page; pick the page that folds.
            if (flipGroupA != null) flipGroupA.alpha = forward ? 1f : 0f;
            if (flipGroupB != null) flipGroupB.alpha = forward ? 0f : 1f;
            FlipTo(forward);
            yield return StartCoroutine(ScalePage(1f, 0f, 0.24f));

            if (flipGroupA != null) flipGroupA.alpha = forward ? 0f : 1f;
            if (flipGroupB != null) flipGroupB.alpha = forward ? 1f : 0f;
            FlipTo(!forward);
            yield return StartCoroutine(ScalePage(0f, 1f, 0.24f));

            if (flip != null) flip.gameObject.SetActive(false);
            spread += dir;
            ShowSpread();       // left switches to trophies (or back) only after the turn completes
            busy = false;
            turnRoutine = null;
            UpdatePageButtons();
            if (spread == 1) StartUnlockEffectIfNeeded();
        }

        IEnumerator ScalePage(float a, float b, float time)
        {
            float e = 0f;
            while (e < time)
            {
                e += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(e / time);
                k = k * k * (3f - 2f * k);
                float s = Mathf.Lerp(a, b, k);
                if (flip != null)
                {
                    flip.rectTransform.localScale = new Vector3(Mathf.Max(0.001f, s), 1f, 1f);
                    flip.color = Color.Lerp(PaperShade, Paper, s);
                }
                yield return null;
            }
        }

        Button Arrow(string name, Vector2 pos, bool mirror, UnityAction click)
        {
            if (arrowSprite == null) return null;
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(root.transform, false);
            var rt = go.transform as RectTransform;
            Place(rt, pos, new Vector2(180f, 72f));
            if (mirror) rt.localScale = new Vector3(-1f, 1f, 1f);   // root mirrors, child Art scales

            var art = Img(go.transform, "Art", arrowSprite, Color.white);
            art.preserveAspect = true; art.raycastTarget = true;
            Stretch(art.rectTransform);

            var b = go.AddComponent<Button>();
            b.targetGraphic = art;
            var cb = b.colors;
            cb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
            b.colors = cb;
            b.onClick.AddListener(click);
            var juice = go.AddComponent<ButtonJuice>();
            juice.art = art.rectTransform;
            return b;
        }

        static Sprite LoadSprite(string path)
        {
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex == null) return null;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        void LevelBlock(int level, Vector2 c, Transform parent)
        {
            bool fr = frame != null;
            var back = Img(parent, "Block" + level, fr ? frame : round, fr ? Color.white : new Color(1f, 1f, 1f, 0.45f));
            back.type = Image.Type.Sliced; back.raycastTarget = false;
            Place(back.rectTransform, c, new Vector2(520f, 287f));
            Color tc = fr ? Navy : Color.white;
            Txt(parent, "Level" + level, "Level " + level, 40, Color.white, TextAnchor.MiddleCenter, c + new Vector2(0f, 110f), new Vector2(300f, 50f), true);
            string[] names = { "Clear", "Perfect Sort", "No Respawn" };
            Sprite[] pics = { badgeClear, badgePerfect, badgeNoFail };
            for (int k = 0; k < 3; k++)
            {
                var p = c + new Vector2(-165f + k * 165f, -10f);
                var b = Badge(parent, p, 160f, pics[k]);
                slots.Add(new Slot { badge = b.Key, padlock = b.Value, kind = (Achievements.Kind)k, level = level });
                Txt(parent, "Cap" + level + k, names[k], 22, tc, TextAnchor.MiddleCenter, p + new Vector2(0f, -100f), new Vector2(170f, 30f), !fr);
            }
        }

        KeyValuePair<Image, GameObject> Badge(Transform parent, Vector2 pos, float size, Sprite pic)
        {
            var im = Img(parent, "Badge", pic, Color.white);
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
