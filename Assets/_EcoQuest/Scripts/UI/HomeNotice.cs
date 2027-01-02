using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The notice board on Home: a small wooden sign that hangs from the right edge of the screen, under the gear.
    // A click opens the notice page. It is open for every player from the start.
    // The page is a big New Year's Eve board (white frame, purple night sky) with a note. The Enter button opens the New Year story (see NewYearStoryDirector.cs).
    // After the first win of the snow level the board shows a present: two new decorations and some seeds to claim.
    // Then the button goes to the leaderboard, and from there the level can be played again without the story.
    // A red dot shows when there is something new. The first click removes it, and this is saved for each account.
    // HomeMenu adds this at runtime, so the Home scene file does not change.
    public class HomeNotice : MonoBehaviour
    {
        const float SignHeight = 240f;
        const float FromTop = 286f;        // top of the sign, from the top of the screen
        const float HiddenPart = 10f;      // end of the pole that stays outside the screen
        const float SwayAngle = 1.4f;      // degrees up / down
        const float SwaySpeed = 1.2f;      // radians per second

        const string NoticeTitle = "Happy New Year!";
        static readonly Color Purple = new Color32(112, 98, 190, 255);     // title edge, from the night sky on the board
        static readonly Color Heading = new Color32(112, 84, 176, 255);    // the small titles of the rules
        static readonly Color Ink = new Color(0.36f, 0.20f, 0.12f);        // dark brown, like the lines of the board

        // Add 1 when the board has something new (for example when the extra level is ready):
        // the red dot then comes back once for every account.
        const int NoticeVersion = 4;
        ScrollRect scroll;
        float textScale;

        // ---- the present for the first win of the snow level ----
        public const int GiftSeeds = 50;                        // as much as the fireworks cost in the shop
        public static bool OpenGift;                            // the leaderboard asks Home to open the board at once
        public static bool GiftReady { get { var p = PlayerProfile.Current; return p.newLevelCleared > 0 && p.newLevelGift == 0; } }
        GameObject gift;
        Text title, giftLine, seedCount;
        RectTransform seedPill, giftSeed, enter;
        float pillBounce;


        RectTransform sign, label, dot;
        public RectTransform Sign { get { return sign; } }      // for the new-player guide
        public bool Paused { get; set; }                        // true while the guide is open
        PageShow page;                                          // opens and closes like the shop
        bool opening;                                           // Enter was clicked

        // bookButton: the Garbage Book button. The sign goes next to it and copies the style of its words.
        public static void Create(Button bookButton, HomeMenu menu)
        {
            if (bookButton == null || FindObjectOfType<HomeNotice>() != null) return;
            var book = bookButton.transform;
            var go = new GameObject("NoticeButton", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(book.parent, false);
            rt.SetSiblingIndex(book.GetSiblingIndex() + 1);        // above the garden, under the pop-up pages
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(HiddenPart, -FromTop);
            var notice = go.AddComponent<HomeNotice>();
            notice.home = menu;
            notice.Build(bookButton.GetComponentInChildren<Text>(true));
        }

        void Build(Text labelStyle)
        {
            var root = (RectTransform)transform;
            var picture = Resources.Load<Sprite>("HomeGarden/Notice_Sign");
            if (picture == null) { Debug.LogWarning("Notice sign picture missing"); return; }
            var size = new Vector2(SignHeight * picture.rect.width / picture.rect.height, SignHeight);
            root.sizeDelta = size;

            var art = NewImage(root, "Art", picture, size);
            art.raycastTarget = true;
            sign = art.rectTransform;
            sign.anchorMin = sign.anchorMax = new Vector2(1f, 0.86f);
            sign.pivot = new Vector2(1f, 0.86f);                   // the end of the pole: it sways and grows from there
            sign.anchoredPosition = Vector2.zero;

            var button = gameObject.AddComponent<Button>();
            button.targetGraphic = art;
            button.onClick.AddListener(Open);
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            gameObject.AddComponent<ButtonJuice>().art = sign;
            gameObject.AddComponent<UiMouseClickSound>();

            // the words are part of the sign, like on the medal and the book: they grow and move with it
            if (labelStyle != null)
            {
                var words = Instantiate(labelStyle.gameObject, sign).GetComponent<Text>();
                words.name = "NoticeBoardLabel";
                words.text = "Notice Board";
                words.raycastTarget = false;
                label = words.rectTransform;
                label.anchorMin = label.anchorMax = new Vector2(0.495f, 0f);  // the middle of the board
                label.pivot = new Vector2(0.5f, 1f);
                label.anchoredPosition = new Vector2(0f, -2f);
                label.localScale = labelStyle.transform.localScale;           // same size as the other two
            }

            if (PlayerProfile.Current.noticeSeen < NoticeVersion || GiftReady) ShowDot();
            BuildPage(root.parent);
            if (OpenGift && GiftReady) StartCoroutine(OpenSoon());
            OpenGift = false;
        }

        void ShowDot()
        {
            if (dot != null) return;
            dot = NewImage(sign, "RedDot", Resources.Load<Sprite>("HomeGarden/Notice_Dot"), new Vector2(36f, 36f)).rectTransform;
            dot.anchorMin = dot.anchorMax = new Vector2(0.84f, 0.69f);    // top right corner of the board
            dot.anchoredPosition = Vector2.zero;
        }

        // after the loading page
        IEnumerator OpenSoon()
        {
            while (LoadingScreen.Busy) yield return null;
            yield return PagePause.Wait(.5f);
            if (FindObjectOfType<HomeTutorial>() == null && !LevelSavePrompt.HasPending) Open();
        }

        void BuildPage(Transform parent)
        {
            var font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            page = PageShow.Create(parent, "NoticePage", Close);   // only the Back button closes it

            var board = Resources.Load<Sprite>("HomeGarden/Notice_Board");
            if (board == null) Debug.LogWarning("Notice board picture missing");
            float w = 1380f, h = board != null ? w * board.rect.height / board.rect.width : 919f;      // about as big as the two books
            var card = NewImage(page.Room, "Board", board, new Vector2(w, h));
            card.rectTransform.anchoredPosition = new Vector2(0f, -48f);      // under the Back button

            // the paper is about 1045 x 652, its middle is 4 left and 27 under the middle of the board
            title = NewText(card.transform, "Title", NoticeTitle, font, 66, Color.white, new Vector2(-4f, 218f));
            var edge = title.gameObject.AddComponent<Outline>();
            edge.effectColor = Purple; edge.effectDistance = new Vector2(3f, -3f);
            var viewport = NewImage(card.transform, "Notice viewport", null, new Vector2(926f, 350f));
            viewport.color = Color.clear;
            viewport.raycastTarget = true;
            viewport.rectTransform.anchoredPosition = new Vector2(-11, -20);
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 96f;
            scroll.viewport = viewport.rectTransform;

            BuildMessage(font);
            ShopSlider.Attach(page.gameObject, scroll, 23f, 40f);      // the same slider and soft wheel as in the shop
            BuildGift(card.transform, font);
            BuildEnter(card.transform, font);
        }

        // the present, at the place of the rules
        void BuildGift(Transform board, Font font)
        {
            gift = new GameObject("Gift", typeof(RectTransform));
            gift.transform.SetParent(board, false);
            NewText(gift.transform, "Words", "Unlock two new decorations in the Shop!", font, 31, Ink, new Vector2(-4f, 150f));
            // the same pictures as on the shelves of the shop, so the player knows them there
            var card = GiftCard(GardenDecor.Names[GardenDecor.Fireworks], -215f, font);
            giftBurst = FireworkBurst.Create(card);
            card = GiftCard(GardenDecor.Names[GardenDecor.Night], 207f, font);
            giftMoon = GiftPart(card, "Moon", -4f, 30f, 122f);
            giftStars[0] = GiftPart(card, "Star", 60f, 72f, 44f);
            giftStars[1] = GiftPart(card, "Star", -84f, 68f, 30f);
            giftStars[2] = GiftPart(card, "Star", 88f, 6f, 26f);
            giftSeed = NewImage(gift.transform, "Seed", Resources.Load<Sprite>("Victory/Seed"), new Vector2(70f, 70f)).rectTransform;
            giftSeed.anchoredPosition = new Vector2(-58f, -174f);
            giftLine = NewText(gift.transform, "Seeds", "", font, 60, Ink, new Vector2(36f, -173f));

            // how many seeds the player has, top right: the same sign as in the shop
            seedPill = NewImage(page.transform, "Seed Counter", Resources.Load<Sprite>("HomeShop/Shop_Badge"), new Vector2(236f, 101.5f)).rectTransform;
            seedPill.anchorMin = seedPill.anchorMax = Vector2.one;
            seedPill.anchoredPosition = new Vector2(-145f, -68f);
            NewImage(seedPill, "Seed", Resources.Load<Sprite>("Victory/Seed"), new Vector2(64f, 64f)).rectTransform.anchoredPosition = new Vector2(-67f, 0f);
            seedCount = NewText(seedPill, "Count", "", font, 48, Color.white, new Vector2(34f, 0f));
            var line = seedCount.gameObject.AddComponent<Outline>();
            line.effectColor = new Color32(92, 42, 28, 255);
            line.effectDistance = new Vector2(2.5f, -2.5f);
        }

        FireworkBurst giftBurst;
        float giftWait;
        int giftNext;
        RectTransform giftMoon;
        readonly RectTransform[] giftStars = new RectTransform[3];

        // a paper card like the price tags of the shop
        Transform GiftCard(string name, float x, Font font)
        {
            var card = NewImage(gift.transform, name, UiShapes.Box(26, new Color32(255, 247, 222, 255), new Color32(92, 42, 28, 255), 4f), new Vector2(330f, 262f));
            card.type = Image.Type.Sliced;
            card.rectTransform.anchoredPosition = new Vector2(x, -4f);
            var line = NewImage(card.transform, "Line", UiShapes.Box(18, new Color32(255, 247, 222, 255), new Color32(236, 196, 140, 255), 2.5f), new Vector2(310f, 242f));
            line.type = Image.Type.Sliced;
            NewText(card.transform, "Name", name, font, 34, Ink, new Vector2(0f, -88f));
            return card.transform;
        }

        static RectTransform GiftPart(Transform card, string picture, float x, float y, float width)
        {
            var sprite = Resources.Load<Sprite>("HomeGarden/Garden_" + picture);
            var image = NewImage(card, picture, sprite, new Vector2(width, sprite != null ? width * sprite.rect.height / sprite.rect.width : width));
            image.rectTransform.anchoredPosition = new Vector2(x, y);
            return image.rectTransform;
        }

        // they move like in the shop
        void MoveGift()
        {
            float t = PagePause.Now;
            giftWait -= PagePause.Delta;
            if (giftWait <= 0f)
            {
                giftWait = 2.8f;
                giftBurst.Open(giftNext++, new Vector2(0f, 32f), 168f, 84f, .6f);
            }
            giftMoon.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.3f) * 6f);
            for (int i = 0; i < giftStars.Length; i++)
                giftStars[i].localScale = Vector3.one * (.86f + .2f * Mathf.Sin(t * 2.4f + i * 2.1f));
        }

        // what the board shows now: the present, or the rules
        void ShowGift(bool now)
        {
            gift.SetActive(now);
            seedPill.gameObject.SetActive(now);
            scroll.gameObject.SetActive(!now);
            title.text = now ? "You Did It!" : NoticeTitle;
            if (!now) return;
            scroll.content.sizeDelta = new Vector2(918, 0f);       // nothing to slide
            giftWait = .5f;
            giftBurst.Hide();
            giftSeed.gameObject.SetActive(true);
            giftLine.text = "+" + GiftSeeds;
            giftLine.fontSize = 60;
            giftLine.color = new Color32(226, 120, 30, 255);
            giftLine.rectTransform.anchoredPosition = new Vector2(36f, -173f);
            seedCount.text = PlayerProfile.Current.seeds.ToString();
        }

        void SetButton(string words, float width)
        {
            action.text = words;
            action.fontSize = width > 300f ? 44 : 46;
            enter.sizeDelta = new Vector2(width, width * enterShape);
        }

        // The seeds are saved first, then they fly to the counter. After that the button goes to the leaderboard.
        IEnumerator Claim()
        {
            opening = true;
            var p = PlayerProfile.Current;
            int before = p.seeds;
            p.seeds += GiftSeeds;
            p.newLevelGift = 1;
            p.Save();
            var sounds = GetComponent<SeedSounds>();                // the same sounds as on the seed page after Victory
            if (sounds == null) sounds = gameObject.AddComponent<SeedSounds>();
            giftSeed.gameObject.SetActive(false);
            giftLine.text = GiftSeeds + " seeds claimed!";
            giftLine.fontSize = 42;
            giftLine.color = new Color32(84, 150, 50, 255);
            giftLine.rectTransform.anchoredPosition = new Vector2(-4f, -173f);
            enter.gameObject.SetActive(false);

            const int many = 10;
            const float flight = .7f, gap = .07f;
            var seeds = new RectTransform[many];
            var picture = Resources.Load<Sprite>("Victory/Seed");
            for (int i = 0; i < many; i++)
            {
                seeds[i] = NewImage(page.transform, "Flying Seed", picture, new Vector2(54f, 54f)).rectTransform;
                seeds[i].gameObject.SetActive(false);
            }
            int arrived = 0, heard = 0;
            for (float t = 0f; arrived < many && page.IsOpen; t += PagePause.Delta)
            {
                Vector3 from = giftSeed.position, to = seedPill.GetChild(0).position;
                float up = page.transform.lossyScale.y;
                arrived = 0;
                for (int i = 0; i < many; i++)
                {
                    float k = (t - i * gap) / flight;
                    if (k >= 1f) arrived++;
                    seeds[i].gameObject.SetActive(k > 0f && k < 1f);
                    k = Mathf.SmoothStep(0f, 1f, k);
                    seeds[i].position = Vector3.Lerp(from, to, k) + Vector3.up * (up * (60f + 16f * (i % 4)) * Mathf.Sin(k * Mathf.PI));
                    seeds[i].localRotation = Quaternion.Euler(0f, 0f, 200f * k + i * 40f);
                }
                for (; heard < arrived; heard++) sounds.Pop(heard);
                string now = (before + GiftSeeds * arrived / many).ToString();
                if (seedCount.text != now) { seedCount.text = now; pillBounce = 1f; }
                yield return null;
            }
            foreach (var seed in seeds) Destroy(seed.gameObject);
            seedCount.text = (before + GiftSeeds).ToString();
            sounds.Done();

            SetButton("See Ranking", 330f);
            enter.gameObject.SetActive(true);
            opening = false;
            yield return PagePause.Wait(.4f);
            if (!page.IsOpen || opening || FindObjectOfType<HomeTutorial>() != null) yield break;
            var guide = new GameObject("Ranking Guide").AddComponent<HomeTutorial>();
            guide.Point(enter, "Click here to see the ranking", () => { });      // only a try: the next click really goes there
        }

        void SeeRanking()
        {
            if (opening || LoadingScreen.Busy) return;
            opening = true;
            LoadingScreen.Go("leaderboard");
        }

        // the button at the bottom of the paper
        void BuildEnter(Transform board, Font font)
        {
            var picture = Picture("Btn_Green");
            float w = 270f, h = picture != null ? 270f * picture.rect.height / picture.rect.width : 100f;
            var image = NewImage(board, "Enter", picture, new Vector2(w, h));
            image.rectTransform.anchoredPosition = new Vector2(-4f, -264f);
            enter = image.rectTransform;
            enterShape = h / w;
            var word = NewText(image.transform, "Label", "Enter", font, 46, Color.white, new Vector2(0f, 3f));
            action = word;
            var edge = word.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0.20f, 0.42f, 0.12f);
            edge.effectDistance = new Vector2(2f, -2f);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() =>
            {
                if (opening || LoadingScreen.Busy) return;
                if (GiftReady) { StartCoroutine(Claim()); return; }
                if (PlayerProfile.Current.newLevelCleared > 0) { SeeRanking(); return; }
                opening = true;
                if (resume) LoadingScreen.Go("level_new");
                else StoryFade.OpenFromBlack(NewYearStoryDirector.SceneName, 0.4f);
            });
        }

        void Open()
        {
            if (page == null || LoadingScreen.Busy) return;
            resume = LevelProgress.HasSavedRun("level_new");
            bool present = GiftReady;
            if (present) SetButton("Claim", 270f);
            else if (PlayerProfile.Current.newLevelCleared > 0) SetButton("See Ranking", 330f);
            else SetButton(resume ? "Continue" : "Enter", 270f);
            enter.gameObject.SetActive(true);
            page.Open();
            ShowGift(present);
            if (!present)
            {
                scroll.StopMovement();
                FitMessage();
                scroll.content.anchoredPosition = Vector2.zero;
            }
            if (dot == null) return;
            Destroy(dot.gameObject);
            dot = null;
            PlayerProfile.Current.noticeSeen = NoticeVersion;
            PlayerProfile.Current.Save();
        }

        void Close()
        {
            if (page != null) page.Close();
            if (GiftReady) ShowDot();              // the present is still there
        }

        // Keep the title and action fixed. Measure each paragraph at the current
        // canvas scale so the last line is reachable at every resolution.
        readonly System.Collections.Generic.List<Text> bodies = new System.Collections.Generic.List<Text>();
        Text intro, action;
        float enterShape;
        HomeMenu home;
        bool resume;

        void BuildMessage(Font font)
        {
            var content = (RectTransform)new GameObject("Event guide", typeof(RectTransform)).transform;
            content.SetParent(scroll.viewport, false);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, 1);
            content.sizeDelta = new Vector2(918, 350);
            content.anchoredPosition = Vector2.zero;
            scroll.content = content;
            intro = Paragraph(content, "Welcome", "Celebrate 2027 with Tayin and Ashi in the <color=#DE6030>Snowbound Challenge</color>! How much can you sort before the fireworks?", font, 914, 35);
            intro.rectTransform.anchoredPosition = new Vector2(4, 0);

            var lamp = Rule("Light up the snowfield",
                "Walk past the bushes and drop down. Press E at the lower lever to switch on the street lamps.", font);
            PictureAt(lamp, home.noticeLamp, 0, 0, 145, 165);

            var clock = Rule("Beat the clock",
                "The timer counts up from 00:00. Pause to stop it. Choose Home and then Yes to save your time and continue later.", font);
            // Reuse the clock face printed at the top of the leaderboard.
            var face = NewImage(clock, "Clock", Resources.Load<Sprite>("Victory/MaskCircle"), new Vector2(96,96));
            face.rectTransform.anchoredPosition = new Vector2(0,29);
            face.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var dial = new GameObject("Midnight", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            dial.transform.SetParent(face.transform, false);
            dial.raycastTarget = false;
            dial.texture = Resources.Load<Texture2D>("Leaderboard/leaderboard_bg");
            dial.uvRect = new Rect(1125f/2360,1473f/1690,110f/2360,110f/1690);
            dial.rectTransform.sizeDelta = new Vector2(96,96);
            var digits = ChallengeDigits.Create(clock, 142, new Color32(28,66,113,255));
            digits.rectTransform.anchoredPosition = new Vector2(0,-52);

            var tide = Rule("Watch the tide",
                "Water rises every 30 seconds. Watch Ashi for a warning. Press E to grab a crate, push it left or right and ride it when it floats.", font);
            PictureAt(tide, home.noticeCrate, 0, 13, 115, 115);
            PictureAt(tide, home.noticeWater, 0, -47, 163, 46, false);

            var search = Rule("Find the party leftovers",
                "Check bushes and look behind crates. Your bag holds four items. Select one and press E at the matching bin. The total is a secret!", font);
            PictureAt(search, home.noticeFirework, 0, 0, 163, 163);

            var gate = Rule("Choose when to finish",
                "Use the pressure plate and upper lever to move the rope platform. One correct deposit opens the gate. Press E there to stop the clock.", font);
            PictureAt(gate, home.noticeGate, 0, 0, 137, 156);

            var prize = Rule("Climb the leaderboard",
                "Sort more items correctly to rank higher. If two players tie, the faster run wins. Only your best run counts. Good luck!", font);
            PictureAt(prize, Resources.Load<Sprite>("HomeGarden/Ranking_Icon"), 0, 0, 158, 150);      // the steps of the leaderboard

            var rewards = Rule("Top 10 rewards",
                "Rankings lock at <color=#B64A20>11:59 PM on 14 Feb 2027</color>.\n" +
                "1st place wins 500 seeds, 2nd wins 300 and 3rd wins 100. Players in 4th to 10th place each win 50 seeds.\n" +
                "If you win, log in after the results are final to claim your seeds.", font);
            PictureAt(rewards, Resources.Load<Sprite>("Victory/Seed"), 0, 0, 134, 134);
        }

        static void PictureAt(Transform parent, Sprite sprite, float x, float y, float w, float h, bool fit = true)
        {
            var icon = NewImage(parent, "Illustration", sprite, new Vector2(w,h));
            icon.preserveAspect = fit;
            icon.rectTransform.anchoredPosition = new Vector2(x,y);
        }

        static Text Paragraph(Transform parent, string name, string words, Font font, float width, int size)
        {
            var text = NewText(parent, name, words, font, size, Ink, Vector2.zero);
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.lineSpacing = 1.06f;
            var rt = text.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.up;
            rt.sizeDelta = new Vector2(width, 80);
            return text;
        }

        RectTransform Rule(string heading, string words, Font font)
        {
            var row = (RectTransform)new GameObject(heading, typeof(RectTransform)).transform;
            row.SetParent(scroll.content, false);
            row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
            var divider = NewImage(row, "Divider", null, new Vector2(900, 2));
            divider.color = new Color32(179,131,88,72);
            divider.rectTransform.anchorMin = divider.rectTransform.anchorMax = new Vector2(.5f,1);
            var picture = (RectTransform)new GameObject("Art", typeof(RectTransform)).transform;
            picture.SetParent(row, false);
            picture.anchorMin = picture.anchorMax = new Vector2(0,.5f);
            picture.anchoredPosition = new Vector2(95,0);
            var title = Paragraph(row, "Heading", heading, font, 705, 38);
            title.color = Heading;
            title.rectTransform.anchoredPosition = new Vector2(200,-15);
            var body = Paragraph(row, "Rule", words, font, 705, 33);
            body.rectTransform.anchoredPosition = new Vector2(200,-67);
            bodies.Add(body);
            return picture;
        }

        void FitMessage()
        {
            textScale = intro.pixelsPerUnit;
            float y = Mathf.Ceil(intro.preferredHeight);
            intro.rectTransform.sizeDelta = new Vector2(914, y);
            y += 17;
            foreach (var body in bodies)
            {
                float h = Mathf.Ceil(body.preferredHeight);
                body.rectTransform.sizeDelta = new Vector2(705, h);
                var row = (RectTransform)body.transform.parent;
                row.anchoredPosition = Vector2.down*y;
                float height = Mathf.Max(200, 86 + h);
                if (body == bodies[0]) height = Mathf.Max(height, scroll.viewport.rect.height - y);
                row.sizeDelta = new Vector2(918, height);
                y += row.rect.height;
            }
            scroll.content.sizeDelta = new Vector2(918, y + 6);
        }

        void Update()
        {
            if (page && page.IsOpen && gift.activeSelf) MoveGift();
            if (pillBounce > 0f)
            {
                pillBounce = Mathf.MoveTowards(pillBounce, 0f, PagePause.Delta * 5f);
                seedPill.localScale = Vector3.one * (1f + .12f * Mathf.Sin(pillBounce * Mathf.PI));
            }
            if (page && page.IsOpen && scroll.gameObject.activeSelf && intro && !Mathf.Approximately(textScale, intro.pixelsPerUnit)) FitMessage();
            float move = Paused ? 0f : 1f;
            if (sign != null)
                sign.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(PagePause.Now * SwaySpeed) * SwayAngle * move);
            if (label != null) label.rotation = transform.rotation;           // the letters stay level
            if (dot != null) dot.localScale = Vector3.one * (1f + 0.09f * Mathf.Sin(PagePause.Now * 4f) * move);
        }

        // ---------- helpers ----------
        static Sprite Picture(string name)
        {
            var t = Resources.Load<Texture2D>("Settings/" + name);
            if (t == null) { Debug.LogWarning("Notice page picture missing: " + name); return null; }
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        }

        static void AddClick(Image image, UnityEngine.Events.UnityAction action)
        {
            image.raycastTarget = true;
            var b = image.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            if (action != null) b.onClick.AddListener(action);
        }

        static Image NewImage(Transform parent, string name, Sprite sprite, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = size;
            return image;
        }

        static Text NewText(Transform parent, string name, string words, Font font, int size, Color colour, Vector2 place)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = words; t.font = font; t.fontSize = size; t.color = colour;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.rectTransform.anchoredPosition = place;
            t.rectTransform.sizeDelta = new Vector2(620f, 80f);
            return t;
        }
    }
}
