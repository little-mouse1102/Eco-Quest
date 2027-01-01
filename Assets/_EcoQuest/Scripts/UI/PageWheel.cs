using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EcoQuest
{
    // ScrollRect handles the viewport itself. Forward wheel events over the rest
    // of the page to the same list, without applying a second scroll inside it.
    public sealed class PageWheel : MonoBehaviour, IScrollHandler
    {
        ScrollRect list;
        RectTransform track, thumb;
        float length;

        public static void Attach(GameObject page, ScrollRect list, float gap, Color color)
        {
            var wheel = page.AddComponent<PageWheel>();
            wheel.list = list;
            var view = list.viewport;
            wheel.length = view.rect.height - 40;
            wheel.track = Bar(view.parent, "Scroll track", new Color(color.r, color.g, color.b, .17f));
            wheel.track.anchorMin = wheel.track.anchorMax = view.anchorMin;
            wheel.track.sizeDelta = new Vector2(12, wheel.length);
            wheel.track.anchoredPosition = view.anchoredPosition + new Vector2(
                view.rect.xMax + gap, view.rect.center.y);
            wheel.thumb = Bar(wheel.track, "Position", color);
            wheel.thumb.anchorMin = wheel.thumb.anchorMax = wheel.thumb.pivot = new Vector2(.5f,1);
            list.onValueChanged.AddListener(_ => wheel.UpdateThumb());
            wheel.UpdateThumb();
        }

        static RectTransform Bar(Transform parent, string name, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image.rectTransform;
        }

        void UpdateThumb()
        {
            float range = list.content.rect.height - list.viewport.rect.height;
            track.gameObject.SetActive(range > 1);
            if (range <= 1) return;
            float height = Mathf.Max(34, length * list.viewport.rect.height / list.content.rect.height);
            thumb.sizeDelta = new Vector2(12, height);
            thumb.anchoredPosition = Vector2.down * ((length-height) * Mathf.Clamp01(list.content.anchoredPosition.y / range));
        }

        public void OnScroll(PointerEventData e)
        {
            if (list && list.vertical && list.isActiveAndEnabled) list.OnScroll(e);
        }
    }
}
