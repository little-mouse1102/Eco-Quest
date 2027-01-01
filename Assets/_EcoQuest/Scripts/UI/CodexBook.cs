using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace EcoQuest
{
    // Garbage Book: two opening guide pages followed by two garbage cards per page.
    // Found cards show the item, its bin, material and story; locked cards show the grey locked silhouette.
    public class CodexBook : MonoBehaviour
    {
        public Font font;
        public Sprite round;      // rounded square (sliced), used for the turning page
        public Sprite circle;
        public Sprite bookSprite, ribbonSprite, arrowSprite, cardFound, cardUnknown, discSprite;
        public Sprite cardBlank;
        public Sprite lockBadge;
        public Sprite introGirl;
        public Sprite[] categoryBins = new Sprite[0];
        public string[] categoryDescriptions = new string[0];
        public TrashData[] items = new TrashData[0];

        const int PerPage = 2;
        const int IntroPages = 2;
        // page areas measured on Codex_Book.png (shown 1440 x 957, centre y = -30)
        const float BookW = 1440f, BookH = 957f, BookY = -30f;
        const float PageW = 635f, PageH = 800f, PageY = -12f;
        const float CardW = 560f, CardH = 338f;
        static readonly Color Navy = new Color(0.12f, 0.25f, 0.45f);
        static readonly Color Paper = new Color(0.99f, 0.965f, 0.905f);
        static readonly Color PaperShade = new Color(0.86f, 0.80f, 0.66f);
        static readonly Color Ink = new Color(0.30f, 0.22f, 0.14f);
        static readonly Color Grey = new Color(0.45f, 0.41f, 0.38f);
        static readonly Color Dark = new Color(0.14f, 0.16f, 0.24f);     // same as the names under "Made by" on Login
        static readonly Color Green = new Color(0.36f, 0.62f, 0.22f);    // same as the "Made by" title on Login
        static readonly Color Gold = new Color(1f, 0.84f, 0.18f);
        static readonly string[] CategoryNames =
        {
            "Paper",
            "Plastic",
            "Glass, fabric & aluminium",
            "Food & other",
            "Hazardous"
        };
        // shown when categoryDescriptions is left empty in the Home scene
        static readonly string[] DefaultDescriptions =
        {
            "Newspapers, boxes and paper bags.",
            "Plastic bottles, bags and jugs.",
            "Glass bottles, clothes and cans.",
            "Banana peels and fish bones.",
            "Batteries and chemical bottles."
        };

        readonly List<GameObject> unlockFx = new List<GameObject>();
        readonly List<RectTransform> fxCards = new List<RectTransform>();

        PageShow show;          // opens and closes like the shop
        GameObject root;        // everything on the page
        RectTransform leftPage, rightPage, flip;
        Image flipBg;
        Text countText;
        Button prevBtn, nextBtn;
        int spread;
        bool busy;

        int PageCount { get { return IntroPages + Mathf.CeilToInt(items.Length / (float)PerPage); } }
        int SpreadCount { get { return Mathf.CeilToInt(PageCount / 2f); } }

        void Awake() { Build(); }

        void Update()
        {
            if (show == null || !show.IsOpen) return;
            if (Input.GetKeyDown(KeyCode.LeftArrow)) Prev();
            if (Input.GetKeyDown(KeyCode.RightArrow)) Next();
        }

        public void Open()
        {
            if (root == null) Build();
            spread = 0; busy = false;
            flip.gameObject.SetActive(false);
            show.Open();
            Refresh();
            ShowNewCardsOnPages(leftPage, rightPage);
        }

        public void Close()
        {
            if (show == null || !show.IsOpen) return;
            StopNewCardEffect();
            StopAllCoroutines();
            busy = false;
            show.Close();
        }

        // ---------------------------------------------------------------- new entry effect
        // Every garbage type collected since the book was last opened plays its "new entry" effect
        // the next time that page is shown (all pending entries show together; the computer remembers
        // what has already been shown, so it never repeats).
        void ShowNewCardsOnPages(params RectTransform[] pages)
        {
            var cards = new List<RectTransform>();
            foreach (var page in pages)
            {
                if (page == null) continue;
                for (int i = 0; i < page.childCount; i++)
                {
                    var info = page.GetChild(i).GetComponent<CodexCardInfo>();
                    if (info == null || info.data == null || !TrashCodex.IsNew(info.data)) continue;
                    cards.Add(page.GetChild(i) as RectTransform);
                }
            }
            if (cards.Count == 0) return;
            UiUnlockSound.Play();
            foreach (var page in pages)
            {
                if (page == null) continue;
                for (int i = 0; i < page.childCount; i++)
                {
                    var info = page.GetChild(i).GetComponent<CodexCardInfo>();
                    if (info != null && info.data != null && TrashCodex.IsNew(info.data)) TrashCodex.MarkNotified(info.data);
                }
            }
            StartCoroutine(NewCardsRoutine(cards));
        }

        void StopNewCardEffect()
        {
            for (int i = 0; i < fxCards.Count; i++) if (fxCards[i] != null) fxCards[i].localScale = Vector3.one;
            for (int i = 0; i < unlockFx.Count; i++) if (unlockFx[i] != null) Destroy(unlockFx[i]);
            unlockFx.Clear();
            fxCards.Clear();
        }

        IEnumerator NewCardsRoutine(List<RectTransform> cards)
        {
            Sprite glowSprite = circle != null ? circle : round;
            Text banner = null;
            for (int i = 0; i < unlockFx.Count; i++)
                if (unlockFx[i] != null && unlockFx[i].name == "UnlockBanner") banner = unlockFx[i].GetComponent<Text>();
            if (banner == null)
            {
                banner = Txt(root.transform, "UnlockBanner", "New entries in the Garbage Book!", 32, Gold, TextAnchor.MiddleCenter, new Vector2(0f, 405f), new Vector2(860f, 46f), true);
                unlockFx.Add(banner.gameObject);
            }
            var glows = new Image[cards.Count];
            var tags = new Text[cards.Count];
            for (int i = 0; i < cards.Count; i++)
            {
                var rt = cards[i];
                if (rt == null) continue;
                fxCards.Add(rt);
                var parent = rt.parent;
                Vector2 pos = rt.anchoredPosition;
                var glow = Img(parent, "UnlockGlow", glowSprite, new Color(1f, 0.85f, 0.30f, 0f));
                Place(glow.rectTransform, pos, new Vector2(CardW + 30f, CardH + 30f));
                glow.transform.SetSiblingIndex(rt.GetSiblingIndex());
                glows[i] = glow;
                var tag = Txt(parent, "UnlockNew", "NEW!", 28, Gold, TextAnchor.MiddleCenter, pos + new Vector2(0f, CardH * 0.5f + 22f), new Vector2(150f, 34f), true);
                tags[i] = tag;
                unlockFx.Add(glow.gameObject);
                unlockFx.Add(tag.gameObject);
            }
            const float dur = 0.95f;
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / dur);
                float s = k < 0.45f
                    ? Mathf.Lerp(1f, 1.16f, EaseOutCubic(k / 0.45f))
                    : Mathf.Lerp(1.16f, 1f, EaseOutCubic((k - 0.45f) / 0.55f));
                float ga = Mathf.Sin(k * Mathf.PI) * 0.60f;
                float ta = k < 0.18f ? k / 0.18f : (k > 0.78f ? (1f - k) / 0.22f : 1f);
                for (int i = 0; i < cards.Count; i++)
                {
                    if (cards[i] != null) cards[i].localScale = new Vector3(s, s, 1f);
                    if (glows[i] != null) glows[i].color = new Color(1f, 0.85f, 0.30f, Mathf.Clamp01(ga));
                    if (tags[i] != null) tags[i].color = new Color(Gold.r, Gold.g, Gold.b, Mathf.Clamp01(ta));
                }
                yield return null;
            }
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] != null) cards[i].localScale = Vector3.one;
                if (glows[i] != null) Destroy(glows[i].gameObject);
                if (tags[i] != null) Destroy(tags[i].gameObject);
                unlockFx.Remove(glows[i] != null ? glows[i].gameObject : null);
                unlockFx.Remove(tags[i] != null ? tags[i].gameObject : null);
            }
            fxCards.Clear();
            unlockFx.Remove(banner.gameObject);
            Destroy(banner.gameObject);
        }

        static float EaseOutCubic(float x) { return 1f - Mathf.Pow(1f - x, 3f); }

        void Prev() { if (!busy && spread > 0 && show.IsOpen) StartCoroutine(Turn(-1)); }
        void Next() { if (!busy && spread < SpreadCount - 1 && show.IsOpen) StartCoroutine(Turn(1)); }

        // ---------- building ----------
        void Build()
        {
            if (root != null) return;
            show = PageShow.Create(transform, "BookPanel", Close, 0.94f, 8f);
            root = show.Room.gameObject;

            if (bookSprite != null)
            {
                var book = Img(root.transform, "Book", bookSprite, Color.white);
                Place(book.rectTransform, new Vector2(0f, BookY), new Vector2(BookW, BookH));
            }
            else
            {
                var cover = Img(root.transform, "Cover", round, new Color(0.33f, 0.52f, 0.36f));
                cover.type = Image.Type.Sliced;
                Place(cover.rectTransform, new Vector2(0f, PageY), new Vector2(PageW * 2f + 70f, PageH + 70f));
            }

            Color pageCol = bookSprite != null ? Color.clear : Paper;
            leftPage = Page("LeftPage", new Vector2(1f, 0.5f), new Vector2(-4f, PageY), pageCol);
            rightPage = Page("RightPage", new Vector2(0f, 0.5f), new Vector2(4f, PageY), pageCol);

            flip = Page("Flip", new Vector2(0f, 0.5f), new Vector2(4f, PageY), Paper);
            flipBg = flip.GetComponent<Image>();
            flip.gameObject.SetActive(false);

            if (ribbonSprite != null)
            {
                var rib = Img(root.transform, "Ribbon", ribbonSprite, Color.white);
                rib.raycastTarget = false;
                Place(rib.rectTransform, new Vector2(0f, 450f), new Vector2(760f, 172f));
                // letters follow the arch of the ribbon (measured on Codex_Ribbon.png)
                CurvedTitle("Garbage Book", 54, new Vector2(0f, 477f), 1765f, 3f);
            }
            else Txt(root.transform, "Title", "Garbage Book", 52, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 470f), new Vector2(560f, 70f), true);
            countText = Txt(root.transform, "Count", "", 44, Color.white, TextAnchor.MiddleCenter, new Vector2(520f, 462f), new Vector2(200f, 70f), true);

            // only the Back button closes the book

            // under the pages, on the bottom edge of the book (stays on screen in narrow Game windows)
            prevBtn = Arrow("Prev", new Vector2(-130f, -498f), false, Prev);
            nextBtn = Arrow("Next", new Vector2(130f, -498f), true, Next);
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

        RectTransform Page(string name, Vector2 pivot, Vector2 pos, Color col)
        {
            var im = Img(root.transform, name, round, col);
            im.type = Image.Type.Sliced;
            im.raycastTarget = false;
            var rt = im.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(PageW, PageH);
            return rt;
        }

        // blue arrow picture; the right one is the same picture mirrored
        Button Arrow(string name, Vector2 pos, bool mirror, UnityAction click)
        {
            if (arrowSprite == null)
                return Btn(name, mirror ? ">" : "<", pos, new Vector2(130f, 76f), new Color(0.5f, 0.76f, 0.97f), click);

            // root carries the mirror + the button; the child "Art" is what ButtonJuice scales,
            // so hover scaling no longer overwrites the mirrored left / right arrow direction.
            var rootGo = new GameObject(name, typeof(RectTransform));
            // arrows live inside the book panel, so they hide together with the Garbage Book
            // (not on the Home page underneath it)
            rootGo.transform.SetParent(root.transform, false);
            var rt = rootGo.transform as RectTransform;
            Place(rt, pos, new Vector2(180f, 72f));
            if (mirror) rt.localScale = new Vector3(-1f, 1f, 1f);

            var im = Img(rootGo.transform, "Art", arrowSprite, Color.white);
            im.preserveAspect = true;
            im.raycastTarget = true;
            Stretch(im.rectTransform);

            var b = rootGo.AddComponent<Button>();
            b.targetGraphic = im;
            var cb = b.colors;
            cb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
            b.colors = cb;
            b.onClick.AddListener(click);
            var juice = rootGo.AddComponent<ButtonJuice>();
            juice.art = im.rectTransform;
            return b;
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
            Debug.Log("[GarbageBook] " + got + " / " + items.Length + " found (" + TrashCodex.Count + " saved unlock keys)");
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
            if (pageIdx == 0) FillIntroPage(page);
            else if (pageIdx == 1) FillOverviewPage(page);
            else
            {
                int itemPage = pageIdx - IntroPages;
                for (int k = 0; k < PerPage; k++)
                {
                    int idx = itemPage * PerPage + k;
                    if (idx >= items.Length) break;
                    Card(page, items[idx], new Vector2(0f, k == 0 ? 187f : -162f));
                }
            }
            Txt(page, "PageNo", (pageIdx + 1).ToString(), 28, new Color(Ink.r, Ink.g, Ink.b, 0.55f), TextAnchor.MiddleCenter, new Vector2(0f, -PageH / 2f + 30f), new Vector2(120f, 40f), false);
        }

        void FillIntroPage(RectTransform page)
        {
            // full-page picture, same place and size as the one in the Achievements book
            Sprite picture = IntroPicture();
            if (picture != null)
            {
                var pic = Img(page, "IntroPicture", picture, Color.white);
                pic.raycastTarget = false;
                Place(pic.rectTransform, new Vector2(-15.5f, 2f), new Vector2(668f, 826f));
                return;
            }
            if (introGirl == null) return;
            var backdrop = Img(page, "IntroBackdrop", circle != null ? circle : round, new Color(0.87f, 0.92f, 0.82f, 0.9f));
            backdrop.raycastTarget = false;
            Place(backdrop.rectTransform, new Vector2(0f, 5f), new Vector2(500f, 500f));
            var girl = Img(page, "IntroGirl", introGirl, Color.white);
            girl.preserveAspect = true;
            girl.raycastTarget = false;
            Place(girl.rectTransform, new Vector2(0f, -10f), new Vector2(360f, 560f));
        }

        Sprite introPicture;
        Sprite IntroPicture()
        {
            if (introPicture == null)
            {
                var tex = Resources.Load<Texture2D>("Codex/Intro");
                if (tex != null) introPicture = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            return introPicture;
        }

        // same text styles as "How to earn trophies" in the Achievements book
        void FillOverviewPage(RectTransform page)
        {
            var title = Txt(page, "OverviewTitle", "Five kinds of trash", 54, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 300f), new Vector2(600f, 80f), true);
            title.fontStyle = FontStyle.Bold;
            title.GetComponent<Outline>().effectColor = Green;
            for (int i = 0; i < 5; i++)
            {
                float y = 192f - i * 122f;
                if (categoryBins != null && i < categoryBins.Length && categoryBins[i] != null)
                {
                    var bin = Img(page, "Bin" + i, categoryBins[i], Color.white);
                    bin.preserveAspect = true;
                    bin.raycastTarget = false;
                    Place(bin.rectTransform, new Vector2(-212f, y), new Vector2(66f, 77f));
                }
                Txt(page, "CategoryName" + i, CategoryNames[i], 30, Color.white, TextAnchor.MiddleLeft, new Vector2(65f, y + 24f), new Vector2(430f, 44f), true);
                bool custom = categoryDescriptions != null && i < categoryDescriptions.Length && !string.IsNullOrWhiteSpace(categoryDescriptions[i]);
                var desc = Txt(page, "CategoryDesc" + i, custom ? categoryDescriptions[i] : DefaultDescriptions[i], 24, Navy, TextAnchor.UpperLeft, new Vector2(65f, y - 32f), new Vector2(430f, 66f), false);
                desc.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
        }

        // The green / grey card frames are tall pictures. They are cut into nine parts here, so the
        // corners and the edge keep their shape on the wide cards.
        Sprite foundFrame, unknownFrame;
        static Sprite Frame(Sprite source, ref Sprite cache)
        {
            if (cache == null && source != null)
            {
                Rect full = new Rect(0f, 0f, source.texture.width, source.texture.height);
                float b = full.width * 0.15f;
                cache = Sprite.Create(source.texture, full, new Vector2(0.5f, 0.5f), full.width * 0.425f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            }
            return cache;
        }

        RectTransform Card(RectTransform page, TrashData d, Vector2 pos)
        {
            bool found = TrashCodex.IsUnlocked(d);
            Sprite frame = found ? Frame(cardFound, ref foundFrame) : Frame(cardUnknown, ref unknownFrame);
            Color plain = found ? new Color(1f, 0.985f, 0.95f, 0.98f) : new Color(0.82f, 0.79f, 0.72f, 0.92f);
            Image bg = Img(page, "Card", frame != null ? frame : round, frame != null ? Color.white : plain);
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = false;
            Place(bg.rectTransform, pos, new Vector2(CardW, CardH));
            bg.gameObject.AddComponent<CodexCardInfo>().data = d;
            var t = bg.transform;

            bool silhouette = !found && !d.LockedIcon && d.Icon && lockBadge;
            Sprite pic = found || silhouette ? d.Icon : d.LockedIcon;
            if (pic != null)
            {
                var im = Img(t, "Icon", pic, Color.white);
                im.preserveAspect = true;
                im.raycastTarget = false;
                PlacePicture(im.rectTransform, pic, new Vector2(-190f, found ? BodyY : 0f));
                if (silhouette)
                {
                    im.color = new Color32(60, 55, 54, 184);
                    var padlock = Img(t, "Lock", lockBadge, Color.white);
                    padlock.raycastTarget = false;
                    Place(padlock.rectTransform, new Vector2(-190f, 0f), new Vector2(132, 132));
                }
            }
            else if (!found)
            {
                var c = Img(t, "Unknown", discSprite != null ? discSprite : circle, discSprite != null ? Color.white : new Color(0.72f, 0.69f, 0.62f));
                c.raycastTarget = false;
                Place(c.rectTransform, new Vector2(-190f, 0f), new Vector2(108f, 108f));
                Txt(c.transform, "Q", "?", 72, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 3f), new Vector2(108f, 108f), true);
            }

            if (!found)
            {
                Txt(t, "UnknownName", "???", 50, Grey, TextAnchor.MiddleCenter, new Vector2(85f, 38f), new Vector2(340f, 70f), false);
                Txt(t, "UnknownNote", "Not found yet.", 32, Grey, TextAnchor.MiddleCenter, new Vector2(85f, -34f), new Vector2(340f, 50f), false);
                return bg.rectTransform;
            }

            // name in the middle at the top like a title, bin in the top right corner,
            // then Material and Story one under another
            Txt(t, "Name", d.displayName, 40, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 128f), new Vector2(400f, 54f), true);
            Sprite binSprite = BinFor(d.category);
            if (binSprite != null)
            {
                var bin = Img(t, "Bin", binSprite, Color.white);
                bin.preserveAspect = true;
                bin.raycastTarget = false;
                Place(bin.rectTransform, new Vector2(236f, 116f), new Vector2(66f, 78f));
            }
            const float labelH = 37f, gap = 8f;
            var material = CardText(t, "Material", TrashCodex.MaterialNote(d));
            var story = CardText(t, "Note", TrashCodex.Note(d));
            float mh = material.preferredHeight, sh = story.preferredHeight;
            // centred next to the picture, so a short text does not leave a big empty space below it
            float y = BodyY + (labelH + mh + gap + labelH + sh) / 2f;
            y = Section(t, "MaterialLabel", "Material", material, mh, labelH, y) - gap;
            Section(t, "StoryLabel", "Story", story, sh, labelH, y);
            return bg.rectTransform;
        }

        // Every piece of trash looks about equally big: tall ones (can, bottle) are not larger than
        // flat ones. Some pictures have empty space around them, so only the drawn part is measured.
        static void PlacePicture(RectTransform rt, Sprite pic, Vector2 centre)
        {
            float w = pic.rect.width, h = pic.rect.height, ppu = pic.pixelsPerUnit;
            Vector2 min = new Vector2(-w / 2f, -h / 2f), max = new Vector2(w / 2f, h / 2f);
            Vector2[] mesh = pic.vertices;
            if (mesh != null && mesh.Length > 2)
            {
                min = max = mesh[0];
                for (int i = 1; i < mesh.Length; i++)
                {
                    min = Vector2.Min(min, mesh[i]);
                    max = Vector2.Max(max, mesh[i]);
                }
                // from the pivot of the picture to its centre, in picture pixels
                Vector2 toCentre = new Vector2(pic.pivot.x - w / 2f, pic.pivot.y - h / 2f);
                min = min * ppu + toCentre;
                max = max * ppu + toCentre;
            }
            Vector2 drawn = max - min;
            float k = Mathf.Min(104f / Mathf.Sqrt(drawn.x * drawn.y), Mathf.Min(132f / drawn.x, 122f / drawn.y));
            Place(rt, centre - (min + max) * (k / 2f), new Vector2(w * k, h * k));
        }

        const float BodyY = -28f;                    // middle of the card under the name
        const float TextX = 72.5f, TextW = 355f;     // text column on a card (starts right of the picture)

        Text CardText(Transform card, string name, string words)
        {
            var t = Txt(card, name, words, 22, Dark, TextAnchor.UpperLeft, new Vector2(TextX, 0f), new Vector2(TextW, 100f), false);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        // green heading with its text under it; returns the bottom of the text
        float Section(Transform card, string name, string heading, Text body, float bodyH, float labelH, float top)
        {
            Txt(card, name, heading, 30, Green, TextAnchor.MiddleLeft, new Vector2(TextX, top - labelH / 2f), new Vector2(TextW, labelH), false);
            Place(body.rectTransform, new Vector2(TextX, top - labelH - bodyH / 2f), new Vector2(TextW, bodyH));
            return top - labelH - bodyH;
        }

        Sprite BinFor(TrashCategory category)
        {
            int i = (int)category;
            if (categoryBins == null || i < 0 || i >= categoryBins.Length) return null;
            return categoryBins[i];
        }

        // ---------- page turn ----------
        void FlipTo(bool rightSide)
        {
            flip.pivot = rightSide ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
            flip.anchoredPosition = new Vector2(rightSide ? 4f : -4f, PageY);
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
            ShowNewCardsOnPages(leftPage, rightPage);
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

    // remembers which garbage type a card on the page belongs to (used by the "new entry" effect)
    public class CodexCardInfo : MonoBehaviour
    {
        public TrashData data;
    }
}
