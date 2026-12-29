using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The notice board on Home: a small wooden sign that hangs from the right edge of the screen, under the gear.
    // A click opens the notice page. It is open for every player from the start.
    // The extra level is not ready yet, so the page only says "Coming soon".
    // A red dot shows when there is something new. The first click removes it, and this is saved for each account.
    // HomeMenu adds this at runtime, so the Home scene file does not change.
    public class HomeNotice : MonoBehaviour
    {
        const float SignHeight = 240f;
        const float FromTop = 286f;        // top of the sign, from the top of the screen
        const float HiddenPart = 10f;      // end of the pole that stays outside the screen
        const float SwayAngle = 1.4f;      // degrees up / down
        const float SwaySpeed = 1.2f;      // radians per second

        static readonly Color Green = new Color(0.36f, 0.62f, 0.22f);      // same title edge as the Settings panel
        static readonly Color Ink = new Color(0.25f, 0.33f, 0.20f);

        // Add 1 when the board has something new (for example when the extra level is ready):
        // the red dot then comes back once for every account.
        const int NoticeVersion = 1;

        RectTransform sign, label, dot;
        public RectTransform Sign { get { return sign; } }      // for the new-player guide
        public bool Paused { get; set; }                        // true while the guide is open
        GameObject page;

        // bookButton: the Garbage Book button. The sign goes next to it and copies the style of its words.
        public static void Create(Button bookButton)
        {
            if (bookButton == null || FindObjectOfType<HomeNotice>() != null) return;
            var book = bookButton.transform;
            var go = new GameObject("NoticeButton", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(book.parent, false);
            rt.SetSiblingIndex(book.GetSiblingIndex() + 1);        // above the garden, under the pop-up pages
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(HiddenPart, -FromTop);
            go.AddComponent<HomeNotice>().Build(bookButton.GetComponentInChildren<Text>(true));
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

            if (PlayerProfile.Current.noticeSeen < NoticeVersion)
            {
                dot = NewImage(sign, "RedDot", Resources.Load<Sprite>("HomeGarden/Notice_Dot"), new Vector2(36f, 36f)).rectTransform;
                dot.anchorMin = dot.anchorMax = new Vector2(0.84f, 0.69f);    // top right corner of the board
                dot.anchoredPosition = Vector2.zero;
            }
            BuildPage(root.parent);
        }

        void BuildPage(Transform parent)
        {
            var font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            page = new GameObject("NoticePage", typeof(RectTransform), typeof(Image));
            page.transform.SetParent(parent, false);
            var dim = page.GetComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.45f);
            var drt = dim.rectTransform;
            drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one;
            drt.offsetMin = Vector2.zero; drt.offsetMax = Vector2.zero;
            AddClick(dim, Close);                                  // a click outside the card closes it

            Sprite panel = Picture("Panel"), cross = Picture("Close");
            float w = 740f, h = panel != null ? w * panel.rect.height / panel.rect.width : 720f;
            var card = NewImage(page.transform, "Card", panel, new Vector2(w, h));
            AddClick(card, null);                                  // a click on the card does nothing

            var title = NewText(card.transform, "Title", "Notice Board", font, 58, Color.white, new Vector2(0f, 260f));
            var edge = title.gameObject.AddComponent<Outline>();
            edge.effectColor = Green; edge.effectDistance = new Vector2(3f, -3f);
            NewText(card.transform, "Message", "Coming soon!", font, 64, Ink, new Vector2(0f, 40f));
            NewText(card.transform, "Message2", "A new clean-up task is on its way.", font, 34, Ink, new Vector2(0f, -45f));

            var x = NewImage(card.transform, "Close", cross, new Vector2(78f, 78f));
            x.preserveAspect = true;
            x.rectTransform.anchoredPosition = new Vector2(322f, 312f);
            x.raycastTarget = true;
            var closeButton = x.gameObject.AddComponent<Button>();         // a normal button, so it grows and clicks like the Settings one
            closeButton.targetGraphic = x;
            closeButton.onClick.AddListener(Close);
            page.SetActive(false);
        }

        void Open()
        {
            if (page == null || LoadingScreen.Busy) return;
            page.transform.SetAsLastSibling();
            page.SetActive(true);
            if (dot == null) return;
            Destroy(dot.gameObject);
            dot = null;
            PlayerProfile.Current.noticeSeen = NoticeVersion;
            PlayerProfile.Current.Save();
        }

        void Close()
        {
            if (page != null) page.SetActive(false);
        }

        void Update()
        {
            float move = Paused ? 0f : 1f;
            if (sign != null)
                sign.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * SwaySpeed) * SwayAngle * move);
            if (label != null) label.rotation = transform.rotation;           // the letters stay level
            if (dot != null) dot.localScale = Vector3.one * (1f + 0.09f * Mathf.Sin(Time.unscaledTime * 4f) * move);
            if (page != null && page.activeSelf && Input.GetKeyDown(KeyCode.Escape)) Close();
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
