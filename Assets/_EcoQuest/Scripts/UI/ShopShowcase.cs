using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EcoQuest
{
    // The Garden Shop, opened from the little stall under the player's avatar on Home.
    // It fills the whole screen, as if we stepped inside the stall, so no Home icon shows behind it.
    //   stays still : the garden (the Home background), the cabinet, and the roof with Back, the title and the seed counter
    //   slides      : the shelves (mouse wheel, dragging, or the small slider on the right post)
    // Every decoration starts with a lock. When its level is cleared the lock wobbles, and a click opens it.
    // A locked decoration is pale, with a little colour. When the lock is open it gets its full colours, and after the exchange it moves.
    // An owned decoration has a Use button. The choice goes to Home only after Save and Yes.
    // Back becomes Save as soon as the choice is different from what is on Home.
    //
    // To add a decoration later: give it a number, a name and a price in GardenDecor.cs, put the number
    // in OnShelves below, and draw it in BuildItem. Every three items make one more shelf by themselves.
    // Everything is built at run time, so the Home scene file does not change.
    public class ShopShowcase : MonoBehaviour
    {
        // the decorations on the shelves, cheapest first, and how many "Coming soon" places follow
        static readonly int[] OnShelves = { GardenDecor.Flower, GardenDecor.Butterfly, GardenDecor.Pinwheel, GardenDecor.Rainbow, GardenDecor.Fireworks, GardenDecor.Night };
        const int ComingSoon = 3;
        const int PerShelf = 3;

        // ---- layout: the picture is 1920 x 1080, and everything matters only in its middle 1500 ----
        const float PageW = 1920f, PageH = 1080f;
        const float Middle = 14f;            // the cabinet is a little right of the middle
        const float StepX = 349f;            // between two items
        const float FirstShelf = 457f;       // from the top of the screen to where the items stand
        const float StepY = 302f;            // between two shelves
        const float BelowLast = 140f;        // room under the last shelf
        const float WheelStep = 18f;         // how far one step of the mouse wheel slides (smaller = slower)
        const float WheelSmooth = 5f;        // how quickly it follows the wheel (smaller = softer)
        const float TrackY = -83f, TrackHalf = 234f;

        static readonly Color Brown = new Color32(96, 56, 34, 255);
        static readonly Color BadgeBrown = new Color32(92, 42, 28, 255);
        static readonly Color Paper = new Color32(255, 250, 234, 255);
        static readonly Color SoonInk = new Color32(150, 134, 112, 255);
        static readonly Color GreenEdge = new Color32(63, 122, 30, 255);
        static readonly Color WarnRed = new Color32(214, 48, 49, 255);       // "you cannot do this"
        static readonly Color GoodGreen = new Color32(63, 135, 40, 255);     // "it is yours"
        static readonly Color GreyEdge = new Color32(110, 120, 100, 255);

        const string TooMany = "You can use 4 decorations at most. Take one off first.";
        const string NoSeeds = "Not enough seeds yet. Clear more levels to earn some!";

        const float LockW = 76f, LockH = 91.2f;      // the yellow lock in front of a decoration
        const float ColourTime = 1.3f;       // seconds from pale to full colour after the lock is gone
        public const float Pale = .62f;      // how grey a locked decoration is (1 = only grey, 0 = full colour)

        class Slot
        {
            public GameObject hit;               // the click area over a locked decoration
            public RectTransform lockRoot, lockBow;
            public CanvasGroup lockFade;
            public Vector2 lockHome;
            public bool opening;                 // the lock is opening and fading now
            public int item;
            public RectTransform root;
            public Vector2 home;
            public GameObject button, use, inUse;
            public Image buttonArt;
            public Outline priceEdge;
            public bool owned;
            public readonly List<Image> parts = new List<Image>();       // every picture of the item ...
            public readonly List<Image> covers = new List<Image>();      // ... and the same picture in grey on top of it
            public bool colouring;               // the grey is fading away now
            public readonly List<RectTransform> sway = new List<RectTransform>();
            public RectTransform spin, fly, wingL, wingR, moon;
            public readonly List<RectTransform> stars = new List<RectTransform>();
            public ShopRainbow rainbow;       // the rainbow
            public GameObject still;             // the fireworks behind the lock: pale, then in colour, but not moving
            public FireworkBurst burst;          // the real ones
            public int nextBurst;
            public float phase, wait;
        }

        Font font;
        Sprite seed, btnGreen, btnGrey;
        CanvasGroup group;
        RectTransform room, content, knob, badge, toast;
        CanvasGroup toastGroup;
        Text seedCount, toastText;
        ScrollRect scroll;
        readonly List<Slot> slots = new List<Slot>();
        Image leaveArt;
        Sprite backArt, saveArt;
        GameObject ask;
        int saved, chosen;                   // the decorations on Home, and the ones chosen now (one bit for each)
        int shownSeeds = -1;
        float badgePulse, toastLeft, wheelLeft;
        bool closing;

        // ---------------- opening and closing ----------------
        public static GameObject Create(Transform canvas)
        {
            var page = new GameObject("ShopPage", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(CanvasGroup));
            page.transform.SetParent(canvas, false);
            var rt = (RectTransform)page.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var shop = page.AddComponent<ShopShowcase>();
            shop.Build();
            shop.Open();
            return page;
        }

        public static void Show(GameObject page)
        {
            if (page == null) return;
            page.SetActive(true);
            page.GetComponent<ShopShowcase>().Open();
        }

        void Open()
        {
            transform.SetAsLastSibling();
            var canvas = GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 3500;            // above Home and the settings gear (3000)
            StopAllCoroutines();
            closing = false;
            ask.SetActive(false);
            saved = chosen = GardenDecor.UsedMask;
            if (home != null) beside.sprite = home.sprite;      // day or night
            for (int i = 0; i < slots.Count; i++)
            {
                slots[i].wait = 0f;
                slots[i].opening = false;
                slots[i].colouring = false;
                ResetLock(slots[i]);
                if (slots[i].burst != null) slots[i].burst.Hide();
                if (slots[i].rainbow != null) slots[i].rainbow.Restart();
                slots[i].root.localScale = Vector3.one;
                slots[i].root.anchoredPosition = slots[i].home;
            }
            for (int i = room.childCount - 1; i >= 0; i--)
                if (room.GetChild(i).name == "PayingSeed") Destroy(room.GetChild(i).gameObject);
            toastLeft = 0f;
            wheelLeft = 0f;
            toastGroup.alpha = 0f;
            shownSeeds = -1;
            content.anchoredPosition = Vector2.zero;
            scroll.velocity = Vector2.zero;
            Refresh();
            StartCoroutine(Fade(true));
        }

        // for the new-player guide (see HomeTutorial.cs)
        public RectTransform SeedCounter { get { return badge; } }
        public RectTransform LeaveButton { get { return leaveArt.rectTransform; } }

        public void Close()
        {
            if (closing) return;
            closing = true;
            StartCoroutine(Fade(false));
        }

        // the button in the top-left corner: Back when nothing changed, Save when the choice is different
        void Leave()
        {
            if (closing) return;
            if (chosen == saved) Close();
            else ask.SetActive(true);
        }

        void SaveAndClose()
        {
            if (closing) return;
            GardenDecor.SaveUsed(chosen);
            Close();
        }

        IEnumerator Fade(bool open)
        {
            float time = open ? .28f : .18f;
            for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / time);
                if (!open) k = 1f - k;
                k = 1f - (1f - k) * (1f - k);
                group.alpha = k;
                room.localScale = Vector3.one * (Cover() * Mathf.Lerp(1.05f, 1f, k));      // a small step into the shop
                yield return null;
            }
            group.alpha = open ? 1f : 0f;
            room.localScale = Vector3.one * Cover();
            if (!open) gameObject.SetActive(false);
        }

        // on a very wide window the picture grows until it fills the screen
        float Cover()
        {
            return Mathf.Max(1f, ((RectTransform)transform).rect.width / PageW);
        }

        // ---------------- building ----------------
        void Build()
        {
            font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            seed = Resources.Load<Sprite>("Victory/Seed");
            btnGreen = Resources.Load<Sprite>("Victory/Btn_Green");
            btnGrey = Shop("Shop_Btn_Grey");
            group = GetComponent<CanvasGroup>();

            BuildGarden();
            room = Empty(transform, "Room", Vector2.zero, new Vector2(PageW, PageH));
            Picture(room, "Cabinet", Shop("Shop_Back"), Vector2.zero, new Vector2(PageW, PageH));

            BuildShelves();
            BuildSlider();

            // the roof covers the shelves that slide up under it
            var roof = Picture(room, "Roof", Shop("Shop_Roof"), new Vector2(0f, PageH * .5f - 95.6f), new Vector2(PageW, 191.25f));
            roof.raycastTarget = true;
            var title = Words(roof.transform, "Title", "Garden Shop", 78, Color.white, new Vector2(0f, 28f), new Vector2(640f, 110f));
            Edge(title, Brown, 3.5f);

            // the same Back button as on the Map: same picture, size and place (from the top-left corner of the screen)
            backArt = Shop("Shop_BackButton");
            saveArt = Shop("Shop_SaveButton");
            var leave = MakeButton(transform, "Leave", backArt, Vector2.zero, new Vector2(230f, 84.7f), Leave);
            leaveArt = leave.GetComponent<Image>();
            var corner = leaveArt.rectTransform;
            corner.anchorMin = corner.anchorMax = new Vector2(0f, 1f);
            corner.anchoredPosition = new Vector2(145f, -78.35f);

            badge = Picture(roof.transform, "Seeds", Shop("Shop_Badge"), new Vector2(624f, 32f), new Vector2(236f, 101.5f)).rectTransform;
            Picture(badge, "Seed", seed, new Vector2(-67f, 0f), new Vector2(64f, 64f));
            seedCount = Words(badge, "Count", "0", 48, Color.white, new Vector2(34f, 0f), new Vector2(130f, 70f));
            Edge(seedCount, BadgeBrown, 2.5f);

            // a short message at the bottom ("Not enough seeds yet ...")
            toast = Box(room, "Message", new Vector2(Middle, -470f), new Vector2(860f, 70f), 34, Color.white, WarnRed, 4f);
            toastText = Words(toast, "Text", "", 30, WarnRed, Vector2.zero, new Vector2(830f, 60f));
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;

            BuildAsk();
        }

        Image home, beside;                  // the picture of Home, and the same picture beside the cabinet

        // Beside the cabinet we see Home itself: the same picture, at the same size and place, without its icons.
        void BuildGarden()
        {
            var garden = Picture(transform, "Garden", null, Vector2.zero, Vector2.zero);
            garden.raycastTarget = true;                                  // nothing behind the shop can be clicked
            var rt = garden.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            var found = transform.parent.Find("Background");
            home = found != null ? found.GetComponent<Image>() : null;
            beside = garden;
            if (home == null)
            {
                Debug.LogWarning("Home background not found for the shop");
                garden.color = new Color32(196, 226, 130, 255);
                return;
            }
            garden.sprite = home.sprite;
            garden.color = home.color;
            var from = home.rectTransform;
            rt.anchorMin = from.anchorMin; rt.anchorMax = from.anchorMax; rt.pivot = from.pivot;
            rt.sizeDelta = from.sizeDelta;
            rt.anchoredPosition = from.anchoredPosition;
        }

        // "Save your garden?" with Yes and No, on the same blue card as the save question in the levels
        void BuildAsk()
        {
            var shade = Picture(transform, "AskSave", null, Vector2.zero, Vector2.zero);
            shade.rectTransform.anchorMin = Vector2.zero; shade.rectTransform.anchorMax = Vector2.one;
            shade.color = new Color(0f, 0f, 0f, .43f);
            shade.raycastTarget = true;
            ask = shade.gameObject;

            var paper = Resources.Load<Texture2D>("Settings/Panel_Blue");
            float height = paper != null ? 640f * paper.height / paper.width : 440f;
            var card = Picture(shade.transform, "Card", paper == null ? null : Sprite.Create(paper,
                new Rect(0f, 0f, paper.width, paper.height), new Vector2(.5f, .5f), 100f), Vector2.zero, new Vector2(640f, height));
            Edge(Words(card.transform, "Question", "Save your garden?", 50, Color.white, new Vector2(0f, 58f), new Vector2(560f, 80f)),
                new Color32(87, 135, 189, 255), 3f);
            var yes = MakeButton(card.transform, "Yes", btnGreen, new Vector2(-135f, -78f), new Vector2(220f, 83.75f), SaveAndClose);
            Edge(Words(yes.transform, "Label", "Yes", 46, Color.white, new Vector2(0f, 2f), new Vector2(200f, 70f)), GreenEdge, 2.5f);
            var no = MakeButton(card.transform, "No", Resources.Load<Sprite>("Victory/Btn_Blue"), new Vector2(135f, -78f), new Vector2(220f, 97.8f), Close);
            Edge(Words(no.transform, "Label", "No", 46, Color.white, new Vector2(0f, 3f), new Vector2(200f, 70f)), new Color32(52, 96, 150, 255), 2.5f);
            ask.SetActive(false);
        }

        void BuildShelves()
        {
            int places = OnShelves.Length + ComingSoon;
            int shelves = (places + PerShelf - 1) / PerShelf + 1;         // and one last shelf with the pots and the seed bag

            var view = Empty(room, "Shelves", Vector2.zero, new Vector2(PageW, PageH));
            var catcher = view.gameObject.AddComponent<Image>();          // catches the mouse for dragging and the wheel
            catcher.color = Color.clear;
            content = Empty(view, "Content", Vector2.zero, Vector2.zero);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, 1f);
            content.sizeDelta = new Vector2(PageW, FirstShelf + (shelves - 1) * StepY + BelowLast);
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = .08f;
            scroll.decelerationRate = .05f;
            scroll.scrollSensitivity = 0f;                                // the wheel is handled below: slow and smooth
            view.gameObject.AddComponent<ShopWheel>().turned = lines => wheelLeft = Mathf.Clamp(wheelLeft - lines * WheelStep, -90f, 90f);

            for (int i = 0; i < shelves; i++)
            {
                float y = ShelfY(i);
                Picture(content, "ShelfShade" + i, Shop("Shop_ShelfShade"), new Vector2(Middle, y - 101f), new Vector2(1112f, 120f));
                Picture(content, "Shelf" + i, Shop("Shop_Shelf"), new Vector2(Middle, y - 9f), new Vector2(1228f, 65.6f));
            }
            for (int i = 0; i < places; i++)
            {
                var at = new Vector2(Middle + (i % PerShelf - 1) * StepX, ShelfY(i / PerShelf));
                if (i < OnShelves.Length) BuildSlot(OnShelves[i], at);
                else BuildComingSoon(at);
            }
            var end = new Vector2(Middle, ShelfY(shelves - 1));
            Shade(content, end + new Vector2(0f, 2f), 270f);
            Picture(content, "Pots", Shop("Shop_Pots"), end + new Vector2(0f, 56f), new Vector2(263f, 119f));
        }

        // where the items of a shelf stand, measured from the top of the sliding part
        static float ShelfY(int shelf)
        {
            return -(FirstShelf + shelf * StepY);
        }

        void BuildSlider()
        {
            Box(room, "SliderTrack", new Vector2(626f, TrackY), new Vector2(16f, TrackHalf * 2f + 130f), 8, new Color32(120, 72, 36, 90), Color.clear, 0f);
            knob = Box(room, "SliderKnob", new Vector2(626f, TrackY + TrackHalf), new Vector2(28f, 130f), 14, Paper, Brown, 4f);
            knob.GetComponent<Image>().raycastTarget = true;
            var drag = knob.gameObject.AddComponent<ShopSliderKnob>();
            drag.moved = delta =>
            {
                float s = Mathf.Max(.01f, knob.lossyScale.y);
                scroll.velocity = Vector2.zero;
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + delta / s / (TrackHalf * 2f));
            };
        }

        void BuildComingSoon(Vector2 at)
        {
            var mark = Words(content, "SoonMark", "?", 120, new Color32(205, 180, 148, 255), at + new Vector2(0f, 88f), new Vector2(160f, 150f));
            Edge(mark, new Color32(255, 248, 232, 255), 2.5f);
            var tag = Tag(content, at + new Vector2(0f, -66f), 64f);
            Words(tag, "Name", "Coming soon", 27, SoonInk, Vector2.zero, new Vector2(186f, 50f));
        }

        void BuildSlot(int item, Vector2 at)
        {
            var s = new Slot { item = item, home = at, phase = slots.Count * 1.7f };
            s.root = Empty(content, "Item_" + GardenDecor.Names[item], at, Vector2.zero);
            BuildItem(s);

            BuildLock(s);

            // the paper tag under the shelf: the name, and below it the price or Use / In use
            var tag = Tag(s.root, new Vector2(0f, -86f), 104f);
            Words(tag, "Name", GardenDecor.Names[item], 31, Brown, new Vector2(0f, 24f), new Vector2(186f, 46f));

            int picked = item;
            var at2 = new Vector2(0f, -20f);
            var button = MakeButton(tag, "Exchange", btnGreen, at2, new Vector2(118f, 48f), () => Exchange(picked));
            s.button = button.gameObject;
            s.buttonArt = button.GetComponent<Image>();
            Picture(button.transform, "Seed", seed, new Vector2(-23f, 1f), new Vector2(30f, 30f));
            s.priceEdge = Edge(Words(button.transform, "Price", GardenDecor.Prices[item].ToString(), 29, Color.white,
                new Vector2(16f, 1f), new Vector2(70f, 44f)), GreenEdge, 1.7f);

            // after buying: Use (green), then In use (gold); a click changes one into the other
            var use = MakeButton(tag, "Use", btnGreen, at2, new Vector2(118f, 48f), () => Choose(picked));
            Edge(Words(use.transform, "Label", "Use", 29, Color.white, new Vector2(0f, 1f), new Vector2(110f, 44f)), GreenEdge, 1.7f);
            s.use = use.gameObject;
            var inUse = MakeButton(tag, "InUse", UiShapes.Box(23, new Color32(255, 205, 80, 255), new Color32(196, 120, 40, 255), 3.5f),
                at2, new Vector2(118f, 46f), () => Choose(picked));
            inUse.GetComponent<Image>().type = Image.Type.Sliced;
            Edge(Words(inUse.transform, "Label", "In use", 27, Color.white, new Vector2(0f, 1f), new Vector2(110f, 42f)), new Color32(140, 84, 30, 255), 1.6f);
            s.inUse = inUse.gameObject;
            slots.Add(s);
        }

        // The lock hangs in front of the decoration. The picture is used in two parts, so that the bow can spring open.
        void BuildLock(Slot s)
        {
            int picked = s.item;
            s.lockHome = new Vector2(0f, s.item == GardenDecor.Rainbow ? 60f : 76f);
            var area = MakeButton(s.root, "LockArea", null, new Vector2(0f, 84f), new Vector2(250f, 168f), () => TouchLock(picked));
            area.GetComponent<Image>().color = Color.clear;
            s.hit = area.gameObject;

            s.lockRoot = Empty(s.root, "Lock", s.lockHome, Vector2.zero);
            s.lockFade = s.lockRoot.gameObject.AddComponent<CanvasGroup>();
            s.lockFade.blocksRaycasts = false;
            var art = Empty(s.lockRoot, "Art", Vector2.zero, Vector2.zero);
            area.GetComponent<ButtonJuice>().art = art;                     // the lock grows under the mouse
            var sheet = Shop("Shop_Lock");                                  // three pictures side by side: the pale edge, the bow, the body
            if (sheet == null) return;
            LockPart(art, "Edge", sheet.texture, 0);
            s.lockBow = LockPart(art, "Bow", sheet.texture, 1).rectTransform;
            LockPart(art, "Body", sheet.texture, 2);
            s.lockBow.pivot = new Vector2(.69f, .479f);                     // it turns on its right leg
            s.lockBow.anchoredPosition = new Vector2(LockW * .19f, LockH * -.021f);
        }

        Image LockPart(Transform art, string name, Texture2D sheet, int place)
        {
            float w = sheet.width / 3f;
            return Picture(art, name, Sprite.Create(sheet, new Rect(w * place, 0f, w, sheet.height), new Vector2(.5f, .5f), 100f), Vector2.zero, new Vector2(LockW, LockH));
        }

        static void ResetLock(Slot s)
        {
            s.lockRoot.anchoredPosition = s.lockHome;
            s.lockRoot.localRotation = Quaternion.identity;
            s.lockFade.alpha = 1f;
            if (s.lockBow != null) s.lockBow.localRotation = Quaternion.identity;
        }

        // every item stands on (0, 0) = the shelf
        void BuildItem(Slot s)
        {
            switch (s.item)
            {
                case GardenDecor.Flower:
                    Shade(s.root, new Vector2(0f, 2f), 256f);
                    s.sway.Add(Stand(s, "Bloom_Pink", new Vector2(-62f, 2f), 82f));
                    s.sway.Add(Stand(s, "Bloom_Purple", new Vector2(62f, 2f), 82f));
                    s.sway.Add(Stand(s, "Bloom_Yellow", Vector2.zero, 96f));
                    break;
                case GardenDecor.Butterfly:
                    Shade(s.root, new Vector2(0f, 4f), 175f);
                    s.fly = Empty(s.root, "Butterfly", new Vector2(0f, 98f), Vector2.zero);
                    s.wingL = Part(s, s.fly, "Butterfly_Pink_Wing", Vector2.zero, 112f, new Vector2(1f, .5f));
                    s.wingR = Part(s, s.fly, "Butterfly_Pink_Wing", Vector2.zero, 112f, new Vector2(1f, .5f));
                    s.wingR.localScale = new Vector3(-1f, 1f, 1f);
                    Part(s, s.fly, "Butterfly_Pink_Body", Vector2.zero, 72.6f, new Vector2(.5f, .5f));
                    break;
                case GardenDecor.Pinwheel:
                    Shade(s.root, new Vector2(0f, 2f), 90f);
                    Part(s, s.root, "PinwheelStick_2", Vector2.zero, 30f, new Vector2(.5f, 0f));
                    s.spin = Part(s, s.root, "Pinwheel_2", new Vector2(0f, 136f), 186f, new Vector2(.5f, .5f));
                    break;
                case GardenDecor.Rainbow:
                    s.rainbow = ShopRainbow.Create(s.root, new Vector2(0f, 82f), 290f);
                    break;
                case GardenDecor.Fireworks:
                    var still = Picture(s.root, "Fireworks", Shop("Fireworks_01"), new Vector2(0f, 82f), new Vector2(146f, 150f));
                    s.still = still.gameObject;
                    s.parts.Add(still);
                    Cover(s, still, Shop("Grey_Fireworks_01"));
                    s.burst = FireworkBurst.Create(s.root);
                    break;
                case GardenDecor.Night:
                    s.moon = Part(s, s.root, "Moon", new Vector2(-4f, 84f), 122f, new Vector2(.5f, .5f));
                    s.stars.Add(Part(s, s.root, "Star", new Vector2(58f, 124f), 44f, new Vector2(.5f, .5f)));
                    s.stars.Add(Part(s, s.root, "Star", new Vector2(-82f, 122f), 30f, new Vector2(.5f, .5f)));
                    s.stars.Add(Part(s, s.root, "Star", new Vector2(84f, 62f), 26f, new Vector2(.5f, .5f)));
                    break;
            }
        }

        RectTransform Stand(Slot s, string picture, Vector2 at, float width)
        {
            return Part(s, s.root, picture, at, width, new Vector2(.5f, 0f));
        }

        RectTransform Part(Slot s, Transform parent, string picture, Vector2 at, float width, Vector2 pivot)
        {
            var colour = Resources.Load<Sprite>("HomeGarden/Garden_" + picture);
            var grey = Shop("Grey_" + picture);
            float height = colour != null ? width * colour.rect.height / colour.rect.width : width;
            var image = Picture(parent, picture, colour, at, new Vector2(width, height));
            image.rectTransform.pivot = pivot;
            image.rectTransform.anchoredPosition = at;
            s.parts.Add(image);
            Cover(s, image, grey != null ? grey : colour);
            return image.rectTransform;
        }

        // the grey picture lies on the coloured one and lets a little colour through
        void Cover(Slot s, Image part, Sprite grey)
        {
            var cover = Picture(part.transform, "GreyCover", grey, Vector2.zero, Vector2.zero);
            cover.rectTransform.anchorMin = Vector2.zero; cover.rectTransform.anchorMax = Vector2.one;
            s.covers.Add(cover);
        }

        static void SetPale(Slot s, float amount)
        {
            for (int i = 0; i < s.covers.Count; i++) s.covers[i].color = new Color(1f, 1f, 1f, amount);
        }

        // ---------------- what the player owns ----------------
        void Refresh()
        {
            int seeds = Mathf.Max(0, PlayerProfile.Current.seeds);
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                s.owned = GardenDecor.Owned(s.item);
                bool open = GardenDecor.Unlocked(s.item), bright = open && !s.opening;
                bool enough = bright && seeds >= GardenDecor.Prices[s.item];
                s.hit.SetActive(!open);
                s.lockRoot.gameObject.SetActive(!open || s.opening);
                if (!s.colouring) SetPale(s, bright ? 0f : Pale);
                s.button.SetActive(!s.owned);
                if (s.rainbow != null) s.rainbow.Set(bright, s.owned);
                bool on = (chosen & (1 << s.item)) != 0;
                s.use.SetActive(s.owned && !on);
                s.inUse.SetActive(s.owned && on);
                s.buttonArt.sprite = enough ? btnGreen : btnGrey;
                s.priceEdge.effectColor = enough ? GreenEdge : GreyEdge;
            }
            bool changed = chosen != saved;
            leaveArt.sprite = changed ? saveArt : backArt;
            leaveArt.rectTransform.sizeDelta = new Vector2(230f, changed ? 73f : 84.7f);
        }

        // Use <-> In use. Nothing is saved until the player says Yes.
        void Choose(int item)
        {
            if (closing || !GardenDecor.Owned(item)) return;
            int bit = 1 << item;
            if ((chosen & bit) == 0)
            {
                int count = 0;
                for (int i = 0; i < GardenDecor.Count; i++) if ((chosen & (1 << i)) != 0) count++;
                var s = slots.Find(x => x.item == item);
                if (count >= GardenDecor.MaxInUse) { Say(TooMany, true); StartCoroutine(Shake(s)); return; }
                StartCoroutine(Bounce(s));
            }
            chosen ^= bit;
            Refresh();
        }

        // A click on a locked decoration: when its level is cleared the lock opens, or else it only shakes.
        void TouchLock(int item)
        {
            if (closing) return;
            var s = slots.Find(x => x.item == item);
            if (s == null || s.opening || GardenDecor.Unlocked(item)) return;
            if (!GardenDecor.OpenLock(item))
            {
                int level = GardenDecor.UnlockLevel[item];
                Say("Locked! Clear " + (level > 0 ? "Level " + level : "the Snowbound Challenge") + " to unlock it.", true);
                StartCoroutine(Shake(s));
                return;
            }
            s.opening = true;                    // already saved; now the animation
            Refresh();
            StartCoroutine(Unlock(s));
        }

        // The lock rattles, opens and fades away; then the decoration slowly gets its full colours.
        IEnumerator Unlock(Slot s)
        {
            for (float t = 0f; t < .4f; t += Time.unscaledDeltaTime)
            {
                s.lockRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 48f) * 9f);
                yield return null;
            }
            s.lockRoot.localRotation = Quaternion.identity;
            UiUnlockSound.Play();
            for (float t = 0f; t < .35f; t += Time.unscaledDeltaTime)       // the bow springs open
            {
                if (s.lockBow != null) s.lockBow.localRotation = Quaternion.Euler(0f, 0f, -30f * Mathf.Clamp01(t / .14f));
                yield return null;
            }
            for (float t = 0f; t < .45f; t += Time.unscaledDeltaTime)       // and the lock fades away
            {
                s.lockFade.alpha = 1f - Mathf.SmoothStep(0f, 1f, t / .45f);
                yield return null;
            }
            s.opening = false;
            s.colouring = true;
            Refresh();
            ResetLock(s);
            var middle = s.lockHome + new Vector2(0f, 8f);
            GoldSparkles.Create(s.root, new List<Vector2> { middle + new Vector2(-55f, 0f), middle, middle + new Vector2(55f, 0f) }, 7, 52f, ColourTime * .6f);
            for (float t = 0f; t < ColourTime; t += Time.unscaledDeltaTime)
            {
                SetPale(s, Pale * (1f - Mathf.SmoothStep(0f, 1f, t / ColourTime)));
                yield return null;
            }
            s.colouring = false;
            SetPale(s, 0f);
            if (!s.owned) Say(GardenDecor.Names[s.item] + " is unlocked! Get it for " + GardenDecor.Prices[s.item] + " seeds.", false);
        }

        void Exchange(int item)
        {
            if (closing) return;
            var s = slots.Find(x => x.item == item);
            if (s == null || GardenDecor.Owned(item)) return;
            if (!GardenDecor.Unlocked(item)) { TouchLock(item); return; }       // locked: seeds alone are not enough
            if (!GardenDecor.CanAfford(item))
            {
                Say(NoSeeds, true);
                StartCoroutine(Shake(s));
                return;
            }
            if (!GardenDecor.Buy(item)) return;
            Refresh();
            Say(GardenDecor.Names[item] + " is yours! Click Use to put it on Home.", false);
            UiUnlockSound.Play();
            StartCoroutine(Bounce(s));
            StartCoroutine(PaySeeds(s));
        }

        // a white message with red words for a problem, and green words for good news
        void Say(string words, bool problem)
        {
            var colour = problem ? WarnRed : GoodGreen;
            toast.GetComponent<Image>().sprite = UiShapes.Box(34, Color.white, colour, 4f);
            toastText.color = colour;
            toastText.text = words;
            toastLeft = 2.4f;
        }

        // ---------------- little animations ----------------
        void Update()
        {
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                // the fireworks open as soon as the lock is gone: a firework that stands still looks broken
                bool alive = s.owned || (s.burst != null && !s.opening && !s.colouring && GardenDecor.Unlocked(s.item));
                if (s.still != null && s.still.activeSelf == alive) s.still.SetActive(!alive);
                if (alive) Move(s, t, dt);
                else if (!s.opening && s.hit.activeSelf)                   // a lock that can be opened wobbles now and then
                {
                    float beat = Mathf.Repeat(t + i * .35f, 2.4f);
                    bool ready = beat < .6f && GardenDecor.CanUnlock(s.item);
                    s.lockRoot.localRotation = Quaternion.Euler(0f, 0f, ready ? Mathf.Sin(beat * 31.4f) * 10f * (1f - beat / .6f) : 0f);
                }
            }

            int seeds = Mathf.Max(0, PlayerProfile.Current.seeds);
            if (seeds != shownSeeds)
            {
                if (shownSeeds >= 0) badgePulse = 1f;
                shownSeeds = seeds;
                seedCount.text = seeds.ToString();
                Refresh();                       // the price buttons turn green or grey
            }
            badgePulse = Mathf.MoveTowards(badgePulse, 0f, dt * 4f);
            badge.localScale = Vector3.one * (1f + Mathf.Sin(badgePulse * Mathf.PI) * .09f);

            toastLeft = Mathf.Max(0f, toastLeft - dt);
            toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, toastLeft > 0f ? 1f : 0f, dt * 6f);

            if (Mathf.Abs(wheelLeft) > .05f)
            {
                float step = wheelLeft * (1f - Mathf.Exp(-WheelSmooth * dt));
                wheelLeft -= step;
                float end = Mathf.Max(0f, content.rect.height - PageH), y = content.anchoredPosition.y;
                float next = Mathf.Clamp(y + step, 0f, end);
                if ((next <= 0f && step < 0f) || (next >= end && step > 0f)) wheelLeft = 0f;      // already at the end
                scroll.velocity = Vector2.zero;
                content.anchoredPosition = new Vector2(content.anchoredPosition.x, next);
            }

            float place = content.rect.height > PageH ? Mathf.Clamp01(scroll.verticalNormalizedPosition) : 1f;
            knob.anchoredPosition = new Vector2(626f, TrackY + Mathf.Lerp(-TrackHalf, TrackHalf, place));

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (ask.activeSelf) ask.SetActive(false);        // back to the shelves, nothing decided
                else Leave();
            }
        }

        static void Move(Slot s, float t, float dt)
        {
            for (int i = 0; i < s.sway.Count; i++)                         // tulips sway in the wind
                s.sway[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.5f + i * .9f) * 3.2f);
            if (s.spin != null) s.spin.Rotate(0f, 0f, -48f * dt);          // the pinwheel turns
            if (s.fly != null)                                             // the butterfly flaps its wings
            {
                s.phase += Mathf.Lerp(7f, 13f, Mathf.PerlinNoise(t * .5f, 3.3f)) * dt;
                float open = Mathf.Lerp(.35f, 1f, .5f + .5f * Mathf.Cos(s.phase));
                s.wingL.localScale = new Vector3(open, 1f, 1f);
                s.wingR.localScale = new Vector3(-open, 1f, 1f);
                s.fly.anchoredPosition = new Vector2(Mathf.Sin(t * .9f) * 8f, 102f + Mathf.Sin(t * 1.6f) * 7f);
                s.fly.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * .8f) * 4f);
            }
            if (s.moon != null) s.moon.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.3f) * 6f);      // the moon rocks
            for (int i = 0; i < s.stars.Count; i++)                        // and the stars twinkle
                s.stars[i].localScale = Vector3.one * (.86f + .2f * Mathf.Sin(t * 2.4f + i * 2.1f));
            if (s.burst != null)                                           // a firework opens every few seconds
            {
                s.wait -= dt;
                if (s.wait <= 0f)
                {
                    s.wait = 3.6f;
                    s.burst.Open(s.nextBurst++, new Vector2(0f, 82f), 150f, 74f, .7f);
                }
            }
        }

        IEnumerator Bounce(Slot s)
        {
            for (float t = 0f; t < .45f; t += Time.unscaledDeltaTime)
            {
                s.root.localScale = Vector3.one * (1f + .12f * Mathf.Sin(Mathf.Clamp01(t / .45f) * Mathf.PI));
                yield return null;
            }
            s.root.localScale = Vector3.one;
        }

        IEnumerator Shake(Slot s)
        {
            for (float t = 0f; t < .3f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / .3f);
                s.root.anchoredPosition = s.home + new Vector2(Mathf.Sin(k * Mathf.PI * 5f) * 9f * (1f - k), 0f);
                yield return null;
            }
            s.root.anchoredPosition = s.home;
        }

        // a few seeds fly from the counter to the new decoration, like a small payment
        IEnumerator PaySeeds(Slot s)
        {
            Vector2 from = room.InverseTransformPoint(badge.TransformPoint(new Vector3(-67f, 0f)));
            Vector2 to = room.InverseTransformPoint(s.root.TransformPoint(new Vector3(0f, 80f)));
            for (int i = 0; i < 5; i++)
            {
                StartCoroutine(FlySeed(from, to, i % 2 == 0 ? 1f : -1f));
                yield return new WaitForSecondsRealtime(.08f);
            }
        }

        IEnumerator FlySeed(Vector2 from, Vector2 to, float side)
        {
            var rt = Picture(room, "PayingSeed", seed, from, new Vector2(44f, 44f)).rectTransform;
            for (float t = 0f; t < .5f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / .5f), arc = Mathf.Sin(k * Mathf.PI);
                rt.anchoredPosition = Vector2.Lerp(from, to, k) + new Vector2(side * 40f * arc, 70f * arc);
                rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-26f, 26f, k) * side);
                rt.localScale = Vector3.one * Mathf.Lerp(1f, .6f, k);
                yield return null;
            }
            Destroy(rt.gameObject);
        }

        // ---------------- small helpers ----------------
        static Sprite Shop(string picture)
        {
            var sprite = Resources.Load<Sprite>("HomeShop/" + picture);
            if (sprite == null) Debug.LogWarning("Shop picture missing: " + picture);
            return sprite;
        }

        static RectTransform Empty(Transform parent, string name, Vector2 at, Vector2 size)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            // things on the sliding part are measured from its top edge
            if (name.StartsWith("Item_")) rt.anchorMin = rt.anchorMax = new Vector2(.5f, 1f);
            rt.sizeDelta = size;
            rt.anchoredPosition = at;
            return rt;
        }

        Image Picture(Transform parent, string name, Sprite sprite, Vector2 at, Vector2 size)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rt = image.rectTransform;
            rt.SetParent(parent, false);
            FromTop(rt, parent);
            image.sprite = sprite;
            image.raycastTarget = false;
            rt.sizeDelta = size;
            rt.anchoredPosition = at;
            return image;
        }

        void FromTop(RectTransform rt, Transform parent)
        {
            if (content != null && parent == content) rt.anchorMin = rt.anchorMax = new Vector2(.5f, 1f);
        }

        RectTransform Box(Transform parent, string name, Vector2 at, Vector2 size, int radius, Color fill, Color border, float width)
        {
            var image = Picture(parent, name, UiShapes.Box(radius, fill, border, width), at, size);
            image.type = Image.Type.Sliced;
            return image.rectTransform;
        }

        // a paper tag with a thin inner line and a green sprout on its corner
        RectTransform Tag(Transform parent, Vector2 at, float height)
        {
            var size = new Vector2(196f, height);
            Box(parent, "TagShade", at + new Vector2(3f, -6f), size, 22, new Color32(110, 60, 26, 60), Color.clear, 0f);
            var tag = Box(parent, "Tag", at, size, 22, new Color32(255, 247, 222, 255), Brown, 4f);
            Box(tag, "Line", Vector2.zero, size - new Vector2(18f, 18f), 14, new Color32(255, 247, 222, 255), new Color32(236, 196, 140, 255), 2.5f);
            Picture(tag, "Sprout", Resources.Load<Sprite>("HomeGarden/Garden_Sprout_1"), new Vector2(92f, height * .5f + 4f), new Vector2(40f, 36.8f));
            return tag;
        }

        void Shade(Transform parent, Vector2 at, float width)
        {
            Picture(parent, "Shade", Shop("Shop_ItemShade"), at, new Vector2(width, 30f));
        }

        Text Words(Transform parent, string name, string words, int size, Color colour, Vector2 at, Vector2 box)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            var rt = text.rectTransform;
            rt.SetParent(parent, false);
            FromTop(rt, parent);
            text.text = words;
            text.font = font;
            text.fontSize = size;
            text.color = colour;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            rt.sizeDelta = box;
            rt.anchoredPosition = at;
            return text;
        }

        static Outline Edge(Text text, Color colour, float width)
        {
            var edge = text.gameObject.AddComponent<Outline>();
            edge.effectColor = colour;
            edge.effectDistance = new Vector2(width, -width);
            return edge;
        }

        Button MakeButton(Transform parent, string name, Sprite sprite, Vector2 at, Vector2 size, UnityEngine.Events.UnityAction click)
        {
            var image = Picture(parent, name, sprite, at, size);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            button.onClick.AddListener(click);
            var juice = image.gameObject.AddComponent<ButtonJuice>();     // grows under the mouse
            juice.art = image.rectTransform;
            image.gameObject.AddComponent<UiMouseClickSound>();
            return button;
        }
    }

    // The mouse wheel over the shelves.
    public class ShopWheel : MonoBehaviour, IScrollHandler
    {
        public System.Action<float> turned;
        public void OnScroll(PointerEventData e) { if (turned != null) turned(Mathf.Clamp(e.scrollDelta.y, -1f, 1f)); }
    }

    // The small slider on the right post of the shop: drag it up or down to move the shelves.
    public class ShopSliderKnob : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        public System.Action<float> moved;
        public void OnBeginDrag(PointerEventData e) { }
        public void OnDrag(PointerEventData e) { if (moved != null) moved(e.delta.y); }
    }
}
