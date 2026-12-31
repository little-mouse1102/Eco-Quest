using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The shop button on Home: a small seed stall under the player's avatar.
    // It grows under the mouse and makes the same click sound as the medal, the book and the notice board.
    // The balance is shown inside the shop, never on Home.
    // HomeMenu adds this at runtime, so the Home scene file does not change.
    public class HomeShop : MonoBehaviour
    {
        const float IconWidth = 150f;
        const float Middle = 140f;         // the middle of the round avatar, from the left edge of the screen
        const float FromTop = 296f;        // top of the stall, from the top of the screen

        public RectTransform Icon { get; private set; }     // the stall with its word, for the new-player guide

        // bookButton: the Garbage Book button. The stall copies the style of its words.
        public static void Create(Button bookButton)
        {
            if (bookButton == null || FindObjectOfType<HomeShop>() != null) return;
            var picture = Resources.Load<Sprite>("HomeShop/Shop_Icon");
            if (picture == null) { Debug.LogWarning("Shop icon picture missing"); return; }
            var book = bookButton.transform;
            var go = new GameObject("ShopButton", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(book.parent, false);
            rt.SetSiblingIndex(book.GetSiblingIndex() + 1);        // above the garden, under the pop-up pages
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(Middle, -FromTop);
            rt.sizeDelta = new Vector2(IconWidth, IconWidth * picture.rect.height / picture.rect.width);
            go.AddComponent<HomeShop>().Build(picture, bookButton.GetComponentInChildren<Text>(true));
        }

        GameObject shopPage;

        void OpenShop()
        {
            if (shopPage != null) { shopPage.SetActive(true); shopPage.transform.SetAsLastSibling(); return; }
            var shade = SeedRewardPage.Box(transform.parent, "ShopPage", Vector2.zero,
                new Vector2(1920f, 1080f), new Color(0f, 0f, 0f, .45f));
            shade.GetComponent<Image>().raycastTarget = true;
            shopPage = shade.gameObject;
            var panel = SeedRewardPage.Box(shade, "ShopPanel", Vector2.zero,
                new Vector2(960f, 700f), new Color32(239, 250, 215, 255));
            ShopText(panel, "Garden Shop", new Vector2(0f, 285f), 52);
            SeedBalanceDisplay.Create(panel);
            var close = SeedRewardPage.Box(panel, "Close", new Vector2(0f, -270f),
                new Vector2(220f, 70f), new Color32(188, 220, 123, 255));
            close.GetComponent<Image>().raycastTarget = true;
            close.gameObject.AddComponent<Button>().onClick.AddListener(() => shopPage.SetActive(false));
            ShopText(close, "Back", Vector2.zero, 32);
            close.gameObject.AddComponent<UiMouseClickSound>();
        }

        static void ShopText(Transform parent, string text, Vector2 position, int size)
        {
            var go = new GameObject(text, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var label = go.GetComponent<Text>();
            label.text = text;
            label.font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            if (label.font == null) label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size;
            label.color = new Color32(70, 100, 46, 255);
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.rectTransform.sizeDelta = new Vector2(850f, 80f);
            label.rectTransform.anchoredPosition = position;
        }

        void Build(Sprite picture, Text labelStyle)
        {
            var root = (RectTransform)transform;
            var go = new GameObject("Art", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
            var art = go.GetComponent<Image>();
            art.sprite = picture;
            art.rectTransform.sizeDelta = root.sizeDelta;
            Icon = art.rectTransform;

            var button = gameObject.AddComponent<Button>();
            button.targetGraphic = art;
            button.onClick.AddListener(OpenShop);
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            gameObject.AddComponent<ButtonJuice>().art = art.rectTransform;       // grows under the mouse
            gameObject.AddComponent<UiMouseClickSound>();                         // the click sound

            // the word is part of the stall: it grows with it, like on the medal and the book
            if (labelStyle == null) return;
            var words = Instantiate(labelStyle.gameObject, art.transform).GetComponent<Text>();
            words.name = "ShopLabel";
            words.text = "Shop";
            words.raycastTarget = false;
            var label = words.rectTransform;
            label.anchorMin = label.anchorMax = new Vector2(0.5f, 0f);
            label.pivot = new Vector2(0.5f, 1f);
            label.anchoredPosition = new Vector2(0f, -2f);
            label.localScale = labelStyle.transform.localScale;                   // same size as the other words
        }
    }
}
