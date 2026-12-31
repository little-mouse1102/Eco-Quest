using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The Garden Shop window that opens from the little stall under the player's avatar on Home.
    // The page is a garden shopfront with a floral wooden sign, the seed wallet, and a
    // display shelf with five places. Four places show Home's garden decorations (rainbow, pinwheel,
    // butterfly, flower) that can be exchanged for seeds; the fifth is kept for the fireworks, which
    // are the reward for clearing the new extra level (see GardenDecor.cs).
    // Everything is built at run time, so the Home scene file does not change.
    public class ShopShowcase : MonoBehaviour
    {
        // ---- layout (the page is 1920 x 1080; the shop card is 1740 x 970 in its middle) ----
        const float CardW = 1740f, CardH = 970f;
        const float SlotW = 236f, SlotH = 320f;
        const float SlotStep = 310f;
        const float PreviewY = 78f;

        // ---- colours, taken from the stall picture and the other Home pages ----
        static readonly Color Ink = new Color32(70, 100, 46, 255);
        static readonly Color HintInk = new Color32(95, 127, 62, 255);
        static readonly Color WarnInk = new Color32(184, 96, 52, 255);
        static readonly Color Cream = new Color32(255, 249, 236, 255);
        static readonly Color LeafBorder = new Color32(126, 190, 78, 255);
        static readonly Color WindowFill = new Color32(255, 247, 228, 255);
        static readonly Color WindowBorder = new Color32(233, 213, 173, 255);
        static readonly Color CardFill = new Color32(255, 254, 249, 255);
        static readonly Color CardBorder = new Color32(231, 211, 174, 255);
        static readonly Color OwnedFill = new Color32(255, 252, 240, 255);
        static readonly Color GoldBorder = new Color32(242, 193, 78, 255);
        static readonly Color LockedFill = new Color32(247, 242, 231, 255);
        static readonly Color LockedBorder = new Color32(221, 210, 188, 255);
        static readonly Color LockedInk = new Color32(155, 164, 143, 255);
        static readonly Color Wood = new Color32(232, 166, 92, 255);
        static readonly Color WoodBorder = new Color32(156, 90, 42, 255);
        static readonly Color PillFill = new Color32(255, 233, 190, 255);
        static readonly Color PillBorder = new Color32(236, 205, 150, 255);
        static readonly Color GoldText = new Color32(109, 77, 36, 255);
        static readonly Color GoldPill = new Color32(248, 205, 95, 255);
        static readonly Color GoldPillBorder = new Color32(214, 154, 51, 255);
        static readonly Color GreenOutline = new Color32(63, 122, 30, 255);
        static readonly Color BrownOutline = new Color32(94, 51, 21, 255);
        static readonly Color DisabledTint = new Color32(196, 205, 186, 255);

        const string HintDefault = "Spend your seeds on garden decorations for Home.";
        const string HintNoSeeds = "Not enough seeds yet - clear more levels to earn some!";
        const string HintLocked = "The fireworks are the reward for clearing the new level.";

        class Slot
        {
            public int item;
            public RectTransform root;
            public Vector2 home;
            public Image body;
            public Text name;
            public RectTransform preview, pricePill, button, ownedBadge;
            public Image priceFill, seedIcon, lockIcon, buttonArt, fireworks;
            public Text priceText, buttonLabel;
            public readonly List<Image> tinted = new List<Image>();
            public readonly List<Color> tintBase = new List<Color>();
            // pinwheel
            public RectTransform spinHead;
            public float spinAngle = -18f;
            // butterfly
            public RectTransform flyRoot, wingL, wingR;
            public float wingPhase = 1.3f;
            // fireworks
            public int burstIndex;
            public float burstTimer, burstPop;
        }

        Font font;
        Sprite seed, lockArt, btnGreen, closeArt;
        Sprite[] bursts;
        Sprite[] decorArt;
        CanvasGroup group;
        RectTransform cardRoot, wallet, hintRect;
        Text hint;
        SeedBalanceDisplay walletDisplay;
        readonly List<Slot> slots = new List<Slot>();
        float hintPop;

        // ---------------- opening ----------------
        public static GameObject Create(Transform canvas)
        {
            var page = new GameObject("ShopPage", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            page.transform.SetParent(canvas, false);
            var dim = page.GetComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, .45f);
            dim.rectTransform.sizeDelta = new Vector2(1920f, 1080f);
            dim.raycastTarget = true;
            var blocker = page.AddComponent<Button>();            // a click outside the stall closes the shop
            blocker.transition = Selectable.Transition.None;
            var nav = blocker.navigation; nav.mode = Navigation.Mode.None; blocker.navigation = nav;
            var shop = page.AddComponent<ShopShowcase>();
            blocker.onClick.AddListener(shop.Close);
            shop.Build();
            shop.Reopen();
            return page;
        }

        public static void Show(GameObject page)
        {
            if (page == null) return;
            page.transform.SetAsLastSibling();
            page.SetActive(true);
            page.GetComponent<ShopShowcase>().Reopen();
        }

        void Reopen()
        {
            StopAllCoroutines();
            ClearPayingSeeds();
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                s.root.localScale = Vector3.one * 1.18f;
                s.root.localRotation = Quaternion.identity;
                s.root.anchoredPosition = s.home;
            }
            hintPop = 0f;
            Refresh();
            if (group != null) group.alpha = 1f;
            if (cardRoot != null) cardRoot.localScale = Vector3.one;
            StartCoroutine(Appear());
        }

        void Close()
        {
            StopAllCoroutines();
            ClearPayingSeeds();
            gameObject.SetActive(false);
        }

        void ClearPayingSeeds()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child != null && child.name == "PayingSeed") Destroy(child.gameObject);
            }
        }

        // ---------------- building ----------------
        void Build()
        {
            font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            seed = Resources.Load<Sprite>("Victory/Seed");
            lockArt = Resources.Load<Sprite>("HomeShop/Decor_Lock");
            bursts = new[]
            {
                Resources.Load<Sprite>("HomeShop/Fireworks_01"),
                Resources.Load<Sprite>("HomeShop/Fireworks_02"),
                Resources.Load<Sprite>("HomeShop/Fireworks_03")
            };
            decorArt = new[]
            {
                Art("Rainbow"), Art("Pinwheel_1"), null, null, bursts[0]
            };
            btnGreen = SettingsPicture("Btn_Green");
            closeArt = SettingsPicture("Close");
            group = GetComponent<CanvasGroup>();

            // soft shadow under the stall card, then the cream card with its leaf-green frame
            NewBox(transform, "Shadow", new Vector2(0f, -16f), new Vector2(CardW + 8f, CardH + 8f), 64,
                new Color(0.10f, 0.18f, 0.05f, 0.30f), new Color(0, 0, 0, 0), 0f);
            cardRoot = NewBox(transform, "StallCard", Vector2.zero, new Vector2(CardW, CardH), 62,
                Cream, LeafBorder, 10f);
            cardRoot.GetComponent<Image>().raycastTarget = true;          // a click on the card does nothing
            var cardClick = cardRoot.gameObject.AddComponent<Button>();
            cardClick.transition = Selectable.Transition.None;
            var nav = cardClick.navigation; nav.mode = Navigation.Mode.None; cardClick.navigation = nav;

            // the seed wallet sits in the top-right corner, beside the awning
            walletDisplay = SeedBalanceDisplay.Create(cardRoot, new Vector2(670f, 330f), new Vector2(280f, 76f), 36);
            wallet = walletDisplay != null ? (RectTransform)walletDisplay.transform : null;

            // A framed garden shopfront, dressed with the same foliage as Home.
            NewBox(cardRoot, "HeaderShadow", new Vector2(0f, 289f), new Vector2(1630f, 272f), 44,
                new Color32(210, 192, 150, 120), Color.clear, 0f);
            NewBox(cardRoot, "HeaderInset", new Vector2(0f, 300f), new Vector2(1630f, 272f), 42,
                new Color32(239, 246, 219, 255), new Color32(196, 216, 162, 255), 4f);
            NewBox(cardRoot, "HeaderInner", new Vector2(0f, 300f), new Vector2(1598f, 240f), 32,
                new Color32(245, 250, 231, 255), new Color32(226, 235, 205, 255), 2f);

            // Short cords suspend a layered wooden sign.
            for (int i = 0; i < 2; i++)
                NewBox(cardRoot, "SignCord" + i, new Vector2(-354f + i * 488f, 386f),
                    new Vector2(8f, 65f), 4, WoodBorder, Color.clear, 0f);
            NewBox(cardRoot, "SignShadow", new Vector2(-110f, 314f), new Vector2(680f, 130f), 32,
                new Color32(154, 104, 54, 65), Color.clear, 0f);
            var sign = NewBox(cardRoot, "Sign", new Vector2(-110f, 322f), new Vector2(680f, 130f), 30,
                new Color32(234, 183, 112, 255), WoodBorder, 5f);
            NewBox(sign, "InnerRim", Vector2.zero, new Vector2(650f, 102f), 22,
                new Color32(243, 198, 135, 255), new Color32(255, 223, 172, 255), 3f);
            var title = NewText(sign, "Title", "Garden Shop", 66, Color.white,
                new Vector2(0f, 3f), new Vector2(610f, 105f));
            AddOutline(title, BrownOutline, 1.8f);
            NewText(cardRoot, "Welcome", "Little touches for a greener Home", 29, HintInk,
                new Vector2(-110f, 218f), new Vector2(800f, 48f));

            // Leaves and small daisies curl around the sign instead of an awning.
            NewImage(cardRoot, "SignDaisyLeft", Resources.Load<Sprite>("HomeShop/Shop_DaisyBare"),
                new Vector2(-438f, 366f), new Vector2(82f, 82f)).color = new Color32(225, 201, 250, 255);
            NewImage(cardRoot, "SignDaisyRight", Resources.Load<Sprite>("HomeShop/Shop_DaisyBare"),
                new Vector2(235f, 362f), new Vector2(72f, 72f)).color = new Color32(225, 201, 250, 255);

            // A small flower box sits on the left ledge.
            NewImage(cardRoot, "PlanterLeaves", Art("Leaf_1"), new Vector2(-660f, 308f), new Vector2(150f, 154f));
            NewImage(cardRoot, "PlanterYellow", Art("Bloom_Yellow"), new Vector2(-690f, 310f), new Vector2(64f, 144f));
            NewImage(cardRoot, "PlanterPink", Art("Bloom_Pink"), new Vector2(-628f, 296f), new Vector2(62f, 128f));
            NewBox(cardRoot, "Planter", new Vector2(-660f, 224f), new Vector2(200f, 67f), 15,
                new Color32(225, 175, 109, 255), WoodBorder, 3f);
            NewBox(cardRoot, "PlanterLip", new Vector2(-660f, 253f), new Vector2(216f, 20f), 7,
                new Color32(243, 202, 145, 255), WoodBorder, 2f);
            NewImage(cardRoot, "PlanterDaisy", VictoryArt("Flower_Yellow"),
                new Vector2(-660f, 225f), new Vector2(40f, 40f));
            NewText(cardRoot, "WalletLabel", "Your seeds", 29, HintInk,
                new Vector2(650f, 372f), new Vector2(290f, 45f));
            if (wallet != null) wallet.anchoredPosition = new Vector2(650f, 305f);

            // the display window with its wooden shelf
            NewBox(cardRoot, "Window", new Vector2(0f, -116f), new Vector2(1630f, 444f), 40, WindowFill, WindowBorder, 5f);
            NewBox(cardRoot, "Shelf", new Vector2(0f, -306f), new Vector2(1640f, 34f), 17, Wood, WoodBorder, 4f);

            NewBox(cardRoot, "WindowTopRail", new Vector2(0f, 129f), new Vector2(1640f, 22f), 10, Wood, WoodBorder, 3f);
            // the five places on the shelf: rainbow, pinwheel, butterfly, flower, fireworks
            for (int i = 0; i < GardenDecor.Count; i++)
                BuildSlot(i, new Vector2((i - 2) * SlotStep, -102f));

            NewBox(cardRoot, "Footer", new Vector2(0f, -402f), new Vector2(1630f, 128f), 27,
                new Color32(240, 245, 224, 255), new Color32(221, 231, 195, 255), 2f);
            NewImage(cardRoot, "FooterLeaf", Art("Sprout_1"), new Vector2(-742f, -399f), new Vector2(58f, 70f));
            hint = NewText(cardRoot, "Hint", HintDefault, 31, HintInk, new Vector2(-180f, -402f), new Vector2(1000f, 80f));
            hintRect = hint.rectTransform;

            if (wallet != null) wallet.SetAsLastSibling();
            BuildBackButton();

            // the red close button pinned on the top-right corner
            var closeGo = new GameObject("Close", typeof(RectTransform));
            var closeRt = (RectTransform)closeGo.transform;
            closeRt.SetParent(cardRoot, false);
            closeRt.sizeDelta = new Vector2(96f, 96f);
            closeRt.anchoredPosition = new Vector2(798f, 420f);
            var closeImg = NewImage(closeRt, "Art", closeArt, Vector2.zero, new Vector2(96f, 96f));
            closeImg.raycastTarget = true;
            var closeBtn = closeGo.AddComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            var closeNav = closeBtn.navigation; closeNav.mode = Navigation.Mode.None; closeBtn.navigation = closeNav;
            closeBtn.onClick.AddListener(Close);
            closeGo.AddComponent<ButtonJuice>().art = closeImg.rectTransform;
            closeGo.AddComponent<UiMouseClickSound>();
        }

        void HeaderSprig(Vector2 position, float angle, float direction)
        {
            var leaf = NewImage(cardRoot, "HeaderLeaves", Art("Leaf_1"), position, new Vector2(104f, 112f));
            leaf.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            leaf.rectTransform.localScale = new Vector3(direction, 1f, 1f);
        }

        void BuildBackButton()
        {
            var go = new GameObject("Back", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(cardRoot, false);
            rt.sizeDelta = new Vector2(310f, 106f);
            rt.anchoredPosition = new Vector2(610f, -402f);
            var art = NewImage(rt, "Art", btnGreen, Vector2.zero, new Vector2(310f, 106f));
            art.preserveAspect = false;
            art.raycastTarget = true;
            var label = NewText(art.transform, "Label", "Back", 44, Color.white, new Vector2(0f, 3f), new Vector2(290f, 98f));
            AddOutline(label, GreenOutline, 2.2f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = art;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            button.onClick.AddListener(Close);
            var juice = go.AddComponent<ButtonJuice>();
            juice.art = art.rectTransform;
            go.AddComponent<UiMouseClickSound>();
        }

        void BuildSlot(int item, Vector2 position)
        {
            var s = new Slot { item = item, home = position };
            s.root = (RectTransform)new GameObject("Slot_" + GardenDecor.Names[item], typeof(RectTransform)).transform;
            s.root.SetParent(cardRoot, false);
            s.root.sizeDelta = new Vector2(SlotW, SlotH);
            s.root.anchoredPosition = position;

            NewBox(s.root, "Shadow", new Vector2(0f, -7f), new Vector2(SlotW, SlotH), 30,
                new Color(0.25f, 0.18f, 0.08f, 0.14f), new Color(0, 0, 0, 0), 0f);
            s.body = NewBox(s.root, "Body", Vector2.zero, new Vector2(SlotW, SlotH), 30, CardFill, CardBorder, 4f).GetComponent<Image>();

            s.preview = (RectTransform)new GameObject("Preview", typeof(RectTransform)).transform;
            s.preview.SetParent(s.root, false);
            s.preview.sizeDelta = Vector2.zero;
            s.preview.anchoredPosition = new Vector2(0f, PreviewY);
            BuildPreview(s);

            s.name = NewText(s.root, "Name", GardenDecor.Names[item], 31, Ink, new Vector2(0f, -10f), new Vector2(220f, 36f));

            // price pill: a seed picture and the price, or "Level reward" for the fireworks
            s.pricePill = NewBox(s.root, "Price", new Vector2(0f, -52f), new Vector2(156f, 40f), 20, PillFill, PillBorder, 2f);
            s.priceFill = s.pricePill.GetComponent<Image>();
            s.seedIcon = NewImage(s.pricePill, "Seed", seed, new Vector2(-44f, 0f), new Vector2(26f, 26f));
            s.priceText = NewText(s.pricePill, "Value", GardenDecor.Prices[item].ToString(), 25, GoldText,
                new Vector2(16f, 0f), new Vector2(90f, 36f));

            // the green Exchange button
            var buttonGo = new GameObject("Exchange", typeof(RectTransform));
            s.button = (RectTransform)buttonGo.transform;
            s.button.SetParent(s.root, false);
            s.button.sizeDelta = new Vector2(204f, 82f);
            s.button.anchoredPosition = new Vector2(0f, -116f);
            s.buttonArt = NewImage(s.button, "Art", btnGreen, Vector2.zero, new Vector2(204f, 82f));
            s.buttonArt.preserveAspect = false;
            s.buttonArt.raycastTarget = true;
            s.buttonLabel = NewText(s.buttonArt.transform, "Label", "Exchange", 34, Color.white, new Vector2(0f, 2f), new Vector2(198f, 76f));
            AddOutline(s.buttonLabel, GreenOutline, 2f);
            var click = buttonGo.AddComponent<Button>();
            click.targetGraphic = s.buttonArt;
            var colors = click.colors;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.88f, 0.88f, 0.88f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.08f;
            click.colors = colors;
            var nav = click.navigation; nav.mode = Navigation.Mode.None; click.navigation = nav;
            int picked = item;
            click.onClick.AddListener(() => Exchange(picked));
            var juice = buttonGo.AddComponent<ButtonJuice>();
            juice.art = s.button;
            juice.hoverScale = 1.07f;
            juice.pressScale = 0.94f;
            buttonGo.AddComponent<UiMouseClickSound>();

            // the golden badge shown instead of price + button once the decoration is yours
            s.ownedBadge = NewBox(s.root, "OwnedBadge", new Vector2(0f, -96f), new Vector2(206f, 58f), 29, GoldPill, GoldPillBorder, 3f);
            var owned = NewText(s.ownedBadge, "Label", "Owned", 28, Color.white, new Vector2(0f, 2f), new Vector2(190f, 54f));
            AddOutline(owned, BrownOutline, 2f);

            slots.Add(s);
        }

        void BuildPreview(Slot s)
        {
            switch (s.item)
            {
                case GardenDecor.Rainbow:
                {
                    var bow = NewImage(s.preview, "Rainbow", decorArt[GardenDecor.Rainbow], Vector2.zero, new Vector2(190f, 98f));
                    Tint(s, bow);
                    break;
                }
                case GardenDecor.Pinwheel:
                {
                    var stick = NewImage(s.preview, "Stick", Art("PinwheelStick_1"), Vector2.zero, new Vector2(12f, 86f));
                    stick.rectTransform.pivot = new Vector2(0.5f, 0f);
                    stick.rectTransform.anchoredPosition = new Vector2(0f, -56f);
                    Tint(s, stick);
                    var head = NewImage(s.preview, "Head", decorArt[GardenDecor.Pinwheel], new Vector2(0f, 26f), new Vector2(90f, 90f));
                    Tint(s, head);
                    s.spinHead = head.rectTransform;
                    break;
                }
                case GardenDecor.Butterfly:
                {
                    var wing = Art("Butterfly_Pink_Wing");
                    var body = Art("Butterfly_Pink_Body");
                    s.flyRoot = (RectTransform)new GameObject("Butterfly", typeof(RectTransform)).transform;
                    s.flyRoot.SetParent(s.preview, false);
                    s.flyRoot.sizeDelta = Vector2.zero;
                    if (wing != null && body != null)
                    {
                        float k = 100f * 0.5f / wing.rect.width;        // the same proportions as on the lawn
                        s.wingL = Wing(s, "LeftWing", wing, k, 1f);
                        s.wingR = Wing(s, "RightWing", wing, k, 1f);
                        Wing(s, "Body", body, k, 0.5f);
                    }
                    break;
                }
                case GardenDecor.Flower:
                {
                    var shadow = NewImage(s.preview, "Shadow", Art("Shadow"), new Vector2(-2f, -48f), new Vector2(112f, 42f));
                    shadow.color = new Color(1f, 1f, 1f, .55f);
                    Tint(s, shadow);
                    var yellow = NewImage(s.preview, "TulipYellow", Art("Bloom_Yellow"), new Vector2(-25f, -52f), new Vector2(61f, 112f));
                    yellow.rectTransform.pivot = new Vector2(0.5f, 0f);
                    Tint(s, yellow);
                    var pink = NewImage(s.preview, "TulipPink", Art("Bloom_Pink"), new Vector2(26f, -52f), new Vector2(53f, 96f));
                    pink.rectTransform.pivot = new Vector2(0.5f, 0f);
                    Tint(s, pink);
                    break;
                }
                case GardenDecor.Fireworks:
                {
                    s.fireworks = NewImage(s.preview, "Burst", bursts[0], Vector2.zero, new Vector2(130f, 134f));
                    Tint(s, s.fireworks);
                    s.lockIcon = NewImage(s.preview, "Lock", lockArt, new Vector2(0f, 0f), new Vector2(48f, 64f));
                    break;
                }
            }
        }

        RectTransform Wing(Slot s, string name, Sprite sprite, float k, float pivotX)
        {
            var img = NewImage(s.flyRoot, name, sprite, Vector2.zero, new Vector2(sprite.rect.width * k, sprite.rect.height * k));
            img.rectTransform.pivot = new Vector2(pivotX, 0.5f);
            Tint(s, img);
            return img.rectTransform;
        }

        void Tint(Slot s, Image img)
        {
            s.tinted.Add(img);
            s.tintBase.Add(img.color);
        }

        // ---------------- states ----------------
        void Refresh()
        {
            var p = PlayerProfile.Current;
            int seeds = Mathf.Max(0, p.seeds);
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                bool owned = GardenDecor.Owned(s.item);
                bool reward = GardenDecor.IsReward(s.item);
                int price = GardenDecor.Prices[s.item];
                bool afford = seeds >= price;

                s.body.sprite = UiShapes.Box(30,
                    owned ? OwnedFill : reward ? LockedFill : CardFill,
                    owned ? GoldBorder : reward ? LockedBorder : CardBorder, 4f);

                // the fireworks stay grey and padlocked until the new level is cleared
                bool grey = reward && !owned;
                Color tint = grey ? new Color(0.60f, 0.62f, 0.58f, 1f) : Color.white;
                for (int k = 0; k < s.tinted.Count; k++)
                {
                    Color b = s.tintBase[k];
                    s.tinted[k].color = new Color(b.r * tint.r, b.g * tint.g, b.b * tint.b, grey ? b.a * 0.62f : b.a);
                }
                if (s.lockIcon != null) s.lockIcon.gameObject.SetActive(grey);
                s.name.color = owned ? Ink : grey ? LockedInk : Ink;

                s.pricePill.gameObject.SetActive(!owned);
                s.button.gameObject.SetActive(!owned);
                s.ownedBadge.gameObject.SetActive(owned);

                if (owned)
                {
                    if (reward && s.fireworks != null)
                    {
                        s.burstIndex = 0;
                        s.fireworks.sprite = bursts[0];
                        s.burstTimer = 1f;
                        s.burstPop = 0f;
                        s.fireworks.rectTransform.localScale = Vector3.one;
                        s.fireworks.rectTransform.localRotation = Quaternion.identity;
                    }
                    continue;
                }

                s.seedIcon.gameObject.SetActive(!reward);
                if (reward)
                {
                    s.priceText.text = "Level reward";
                    s.priceText.fontSize = 23;
                    s.priceText.color = LockedInk;
                    s.priceText.rectTransform.anchoredPosition = Vector2.zero;
                    s.priceText.rectTransform.sizeDelta = new Vector2(150f, 36f);
                    s.buttonLabel.text = "Locked";
                    s.buttonArt.color = DisabledTint;
                    s.buttonLabel.color = new Color(1f, 1f, 1f, 0.92f);
                }
                else
                {
                    s.priceText.text = price.ToString();
                    s.priceText.fontSize = 29;
                    s.priceText.color = afford ? GoldText : WarnInk;
                    s.priceText.rectTransform.anchoredPosition = new Vector2(16f, 0f);
                    s.priceText.rectTransform.sizeDelta = new Vector2(90f, 36f);
                    s.buttonLabel.text = "Exchange";
                    s.buttonArt.color = afford ? Color.white : DisabledTint;
                    s.buttonLabel.color = Color.white;
                }
            }
            if (hint != null)
            {
                hint.text = HintDefault;
                hint.color = HintInk;
            }
        }

        void Exchange(int item)
        {
            if (item < 0 || item >= slots.Count) return;
            var s = slots[item];
            if (GardenDecor.Owned(item)) return;
            if (GardenDecor.IsReward(item))
            {
                Say(HintLocked, true);
                StartCoroutine(Shake(s.root));
                return;
            }
            if (!GardenDecor.CanAfford(item))
            {
                Say(HintNoSeeds, true);
                StartCoroutine(Shake(s.root));
                return;
            }
            if (!GardenDecor.Buy(item)) return;

            Refresh();
            Say(GardenDecor.Names[item] + " is yours! Look for it on Home.", false);
            UiUnlockSound.Play();
            StartCoroutine(Bounce(s.root));
            StartCoroutine(PaySeeds(s.root));
        }

        void Say(string words, bool warning)
        {
            if (hint == null) return;
            hint.text = words;
            hint.color = warning ? WarnInk : HintInk;
            hintPop = 1f;
        }

        // ---------------- little animations ----------------
        void Update()
        {
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s.item == GardenDecor.Pinwheel && s.spinHead != null)
                {
                    s.spinAngle = Mathf.Repeat(s.spinAngle - 42f * dt, 360f);
                    s.spinHead.localRotation = Quaternion.Euler(0f, 0f, s.spinAngle);
                }
                else if (s.item == GardenDecor.Butterfly && s.flyRoot != null && s.wingL != null)
                {
                    s.wingPhase += Mathf.Lerp(8f, 15f, Mathf.PerlinNoise(t * 0.5f, 3.3f)) * dt;
                    float open = 0.5f + 0.5f * Mathf.Cos(s.wingPhase);
                    float wing = Mathf.Lerp(0.18f, 1f, open);
                    s.wingL.localScale = new Vector3(wing, 1f, 1f);
                    s.wingR.localScale = new Vector3(-wing, 1f, 1f);
                    s.flyRoot.anchoredPosition = new Vector2(Mathf.Sin(t * 0.9f + 1.2f) * 7f, Mathf.Sin(t * 1.6f) * 6f + (1f - open) * 2f);
                    s.flyRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.8f) * 4f);
                }
                else if (s.item == GardenDecor.Fireworks && s.fireworks != null && GardenDecor.Owned(GardenDecor.Fireworks))
                {
                    s.burstTimer -= dt;
                    if (s.burstTimer <= 0f)
                    {
                        s.burstTimer = 1.15f;
                        s.burstIndex = (s.burstIndex + 1) % bursts.Length;
                        if (bursts[s.burstIndex] != null) s.fireworks.sprite = bursts[s.burstIndex];
                        s.burstPop = 1f;
                    }
                    s.burstPop = Mathf.MoveTowards(s.burstPop, 0f, dt * 3.2f);
                    float pop = Mathf.Sin(s.burstPop * Mathf.PI) * 0.2f;
                    float breathe = 1f + 0.035f * Mathf.Sin(t * 2.2f);
                    s.fireworks.rectTransform.localScale = Vector3.one * (breathe + pop);
                    s.fireworks.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.1f) * 5f);
                }
            }
            if (hintPop > 0f && hintRect != null)
            {
                hintPop = Mathf.MoveTowards(hintPop, 0f, dt * 4f);
                hintRect.localScale = Vector3.one * (1f + Mathf.Sin(hintPop * Mathf.PI) * 0.05f);
            }
            if (Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        IEnumerator Appear()
        {
            if (group == null) yield break;
            group.alpha = 0f;
            for (float t = 0f; t < .22f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / .22f);
                float e = 1f - (1f - k) * (1f - k);
                group.alpha = e;
                if (cardRoot != null) cardRoot.localScale = Vector3.one * Mathf.Lerp(.94f, 1f, e);
                yield return null;
            }
            group.alpha = 1f;
            if (cardRoot != null) cardRoot.localScale = Vector3.one;
        }

        IEnumerator Bounce(RectTransform rt)
        {
            for (float t = 0f; t < .42f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / .42f);
                rt.localScale = Vector3.one * (1.18f + 0.10f * Mathf.Sin(k * Mathf.PI));
                yield return null;
            }
            rt.localScale = Vector3.one * 1.18f;
        }

        IEnumerator Shake(RectTransform rt)
        {
            Vector2 home = rt.anchoredPosition;
            for (float t = 0f; t < .3f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / .3f);
                rt.anchoredPosition = home + new Vector2(Mathf.Sin(k * Mathf.PI * 5f) * 9f * (1f - k), 0f);
                yield return null;
            }
            rt.anchoredPosition = home;
        }

        // a few seeds fly from the wallet to the new decoration, like a small payment
        IEnumerator PaySeeds(RectTransform target)
        {
            if (wallet == null) yield break;
            Vector2 from = transform.InverseTransformPoint(wallet.TransformPoint(Vector3.zero));
            Vector2 to = transform.InverseTransformPoint(target.TransformPoint(Vector3.zero));
            for (int i = 0; i < 4; i++)
            {
                StartCoroutine(FlySeed(from, to, i));
                yield return new WaitForSecondsRealtime(.07f);
            }
        }

        IEnumerator FlySeed(Vector2 from, Vector2 to, int index)
        {
            var go = new GameObject("PayingSeed", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            var img = go.GetComponent<Image>();
            img.sprite = seed;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.sizeDelta = new Vector2(30f, 30f);
            float side = index % 2 == 0 ? 1f : -1f;
            float dur = .44f + index * .04f;
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / dur);
                float arc = Mathf.Sin(k * Mathf.PI);
                rt.anchoredPosition = Vector2.Lerp(from, to, k) + new Vector2(side * 46f * arc, 86f * arc);
                rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-26f * side, 26f * side, k));
                float sc = Mathf.Lerp(1f, .55f, k);
                rt.localScale = new Vector3(sc, sc, 1f);
                yield return null;
            }
            Destroy(go);
        }

        // ---------------- small helpers ----------------
        static Sprite Art(string picture)
        {
            var s = Resources.Load<Sprite>("HomeGarden/Garden_" + picture);
            if (s == null) Debug.LogWarning("Shop picture missing: " + picture);
            return s;
        }

        static Sprite VictoryArt(string picture)
        {
            return Resources.Load<Sprite>("Victory/" + picture);
        }

        // Settings pictures (Close, Btn_Green) are plain textures in Resources, so make a sprite from them
        static Sprite SettingsPicture(string name)
        {
            var t = Resources.Load<Texture2D>("Settings/" + name);
            if (t == null) { Debug.LogWarning("Shop picture missing: " + name); return null; }
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100f);
        }

        static Image NewImage(Transform parent, string name, Sprite sprite, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = size;
            return image;
        }

        static RectTransform NewBox(Transform parent, string name, Vector2 position, Vector2 size, int radius, Color fill, Color border, float borderWidth)
        {
            var image = NewImage(parent, name, UiShapes.Box(radius, fill, border, borderWidth), position, size);
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
            return image.rectTransform;
        }

        Text NewText(Transform parent, string name, string words, int size, Color colour, Vector2 position, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.text = words;
            text.font = font;
            text.fontSize = size;
            text.color = colour;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.rectTransform.anchoredPosition = position;
            text.rectTransform.sizeDelta = box;
            return text;
        }

        void AddOutline(Text text, Color edge, float distance)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = edge;
            outline.effectDistance = new Vector2(distance, -distance);
        }
    }
}
