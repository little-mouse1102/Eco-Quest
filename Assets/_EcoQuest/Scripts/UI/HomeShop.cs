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
            if (LoadingScreen.Busy) return;
            if (shopPage == null) shopPage = ShopShowcase.Create(transform.parent);
            else ShopShowcase.Show(shopPage);
        }

        // the new-player guide opens the shop too (see HomeTutorial.cs)
        public ShopShowcase OpenForGuide()
        {
            OpenShop();
            return shopPage != null ? shopPage.GetComponent<ShopShowcase>() : null;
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
