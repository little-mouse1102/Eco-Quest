using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace EcoQuest
{
    // Opens and closes a big page on Home the same way as the Garden Shop (see ShopShowcase.cs):
    // behind the page there is only the Home background picture, without the icons and the garden,
    // the page fades in while it settles to its size, and the shop's Back button is in the top-left corner. Used by Achievements, the Garbage Book, the notice board and the profile card.
    public class PageShow : MonoBehaviour
    {
        const float OpenTime = .28f, CloseTime = .18f;       // the same as the shop
        const float StartSize = 1.05f;

        public RectTransform Room { get; private set; }      // everything on the page goes in here
        public bool IsOpen { get { return gameObject.activeSelf && !closing; } }

        float size = 1f;
        CanvasGroup group;
        Image garden;
        bool closing;

        // close: what the Back button does. Only Back closes the page: a click beside it does nothing.
        //        null = the page has its own buttons and gets no Back button
        // size and down: a page that would touch the Back button is made a little smaller and moved down
        public static PageShow Create(Transform parent, string name, UnityAction close, float size = 1f, float down = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            var show = go.AddComponent<PageShow>();
            show.group = go.GetComponent<CanvasGroup>();

            var back = new GameObject("Garden", typeof(RectTransform), typeof(Image));
            back.transform.SetParent(go.transform, false);
            show.garden = back.GetComponent<Image>();
            Stretch(show.garden.rectTransform);
            show.garden.raycastTarget = true;                // nothing behind the page can be clicked

            show.Room = (RectTransform)new GameObject("Room", typeof(RectTransform)).transform;
            show.Room.SetParent(go.transform, false);
            Stretch(show.Room);
            show.Room.anchoredPosition = new Vector2(0f, -down);
            show.size = size;
            if (close != null) AddBack(go.transform, close);
            go.SetActive(false);
            return show;
        }

        // the same picture, size, place, sound and mouse effect as the Back button of the shop
        static void AddBack(Transform page, UnityAction close)
        {
            var go = new GameObject("Back", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(page, false);
            var image = go.GetComponent<Image>();
            image.sprite = Resources.Load<Sprite>("HomeShop/Shop_BackButton");
            if (image.sprite == null) Debug.LogWarning("Back button picture missing");
            var rt = image.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(230f, 84.7f);
            rt.anchoredPosition = new Vector2(145f, -78.35f);
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            button.onClick.AddListener(close);
            go.AddComponent<ButtonJuice>().art = rt;
            go.AddComponent<UiMouseClickSound>();
        }

        public void Open()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            var canvas = GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 3500;            // above Home and the settings gear (3000), like the shop
            CopyGarden();
            StopAllCoroutines();
            closing = false;
            StartCoroutine(Fade(true));
        }

        public void Close()
        {
            if (!IsOpen) return;
            closing = true;
            StopAllCoroutines();
            StartCoroutine(Fade(false));
        }

        IEnumerator Fade(bool open)
        {
            float time = open ? OpenTime : CloseTime;
            for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / time);
                if (!open) k = 1f - k;
                k = 1f - (1f - k) * (1f - k);
                group.alpha = k;
                Room.localScale = Vector3.one * (size * Mathf.Lerp(StartSize, 1f, k));
                yield return null;
            }
            group.alpha = open ? 1f : 0f;
            Room.localScale = Vector3.one * size;
            if (!open) gameObject.SetActive(false);
        }

        // the Home background: the same picture, at the same size and place
        void CopyGarden()
        {
            Image home = null;
            for (var t = transform.parent; t != null && home == null; t = t.parent)
            {
                var found = t.Find("Background");
                if (found != null) home = found.GetComponent<Image>();
            }
            if (home == null)
            {
                Debug.LogWarning("Home background not found for " + name);
                garden.color = new Color32(196, 226, 130, 255);
                return;
            }
            garden.sprite = home.sprite;
            garden.color = home.color;
            var from = home.rectTransform;
            var rt = garden.rectTransform;
            rt.anchorMin = from.anchorMin; rt.anchorMax = from.anchorMax; rt.pivot = from.pivot;
            rt.sizeDelta = from.sizeDelta;
            rt.anchoredPosition = from.anchoredPosition;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }
    }
}
