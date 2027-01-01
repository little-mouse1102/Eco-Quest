using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The notice board on Home: a small wooden sign that hangs from the right edge of the screen, under the gear.
    // A click opens the notice page. It is open for every player from the start.
    // The page is a big New Year's Eve board (green frame, blue sky) with a note. The words come later. The Enter button opens the New Year story (see NewYearStoryDirector.cs).
    // A red dot shows when there is something new. The first click removes it, and this is saved for each account.
    // HomeMenu adds this at runtime, so the Home scene file does not change.
    public class HomeNotice : MonoBehaviour
    {
        const float SignHeight = 240f;
        const float FromTop = 286f;        // top of the sign, from the top of the screen
        const float HiddenPart = 10f;      // end of the pole that stays outside the screen
        const float SwayAngle = 1.4f;      // degrees up / down
        const float SwaySpeed = 1.2f;      // radians per second

        // ---- the words on the board: write them here (empty = nothing is shown) ----
        const string NoticeTitle = "";
        const string NoticeText = "";

        static readonly Color TitleBlue = new Color(0.20f, 0.52f, 0.78f);  // title edge, close to the sky on the board
        static readonly Color Ink = new Color(0.36f, 0.20f, 0.12f);        // dark brown, like the lines of the board

        // Add 1 when the board has something new (for example when the extra level is ready):
        // the red dot then comes back once for every account.
        const int NoticeVersion = 1;

        RectTransform sign, label, dot;
        public RectTransform Sign { get { return sign; } }      // for the new-player guide
        public bool Paused { get; set; }                        // true while the guide is open
        GameObject page;
        bool opening;                                           // Enter was clicked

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

            var board = Resources.Load<Sprite>("HomeGarden/Notice_Board");
            if (board == null) Debug.LogWarning("Notice board picture missing");
            float w = 1340f, h = board != null ? w * board.rect.height / board.rect.width : 848f;
            var card = NewImage(page.transform, "Board", board, new Vector2(w, h));
            AddClick(card, null);                                  // a click on the board does nothing

            // the paper is about 965 x 535, its middle is 5 right and 36 under the middle of the board
            var title = NewText(card.transform, "Title", NoticeTitle, font, 66, Color.white, new Vector2(5f, 155f));
            var edge = title.gameObject.AddComponent<Outline>();
            edge.effectColor = TitleBlue; edge.effectDistance = new Vector2(3f, -3f);
            var message = NewText(card.transform, "Message", NoticeText, font, 40, Ink, new Vector2(5f, 0f));
            message.lineSpacing = 1.25f;
            BuildEnter(card.transform, font);

            var x = NewImage(card.transform, "Close", Picture("Close"), new Vector2(82f, 82f));
            x.preserveAspect = true;
            x.rectTransform.anchoredPosition = new Vector2(w / 2f - 34f, h / 2f - 45f);
            x.raycastTarget = true;
            var closeButton = x.gameObject.AddComponent<Button>();         // a normal button, so it grows and clicks like the Settings one
            closeButton.targetGraphic = x;
            closeButton.onClick.AddListener(Close);
            page.SetActive(false);
        }

        // the button at the bottom of the paper
        void BuildEnter(Transform board, Font font)
        {
            var picture = Picture("Btn_Green");
            float w = 270f, h = picture != null ? 270f * picture.rect.height / picture.rect.width : 100f;
            var image = NewImage(board, "Enter", picture, new Vector2(w, h));
            image.rectTransform.anchoredPosition = new Vector2(5f, -215f);
            var word = NewText(image.transform, "Label", "Enter", font, 46, Color.white, new Vector2(0f, 3f));
            var edge = word.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0.20f, 0.42f, 0.12f);
            edge.effectDistance = new Vector2(2f, -2f);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() =>
            {
                if (opening || LoadingScreen.Busy) return;
                opening = true;
                StoryFade.OpenFromBlack(NewYearStoryDirector.SceneName, 0.4f);
            });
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
