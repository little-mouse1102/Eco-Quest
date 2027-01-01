using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The slider of the Garden Shop for another list (the notice board on Home): the same cream knob with a brown edge
    // that can be dragged, and the same slow and soft mouse wheel.
    public sealed class ShopSlider : MonoBehaviour
    {
        const float Smooth = 5f;             // how quickly it follows the wheel, as in the shop (smaller = softer)
        const float KnobHeight = 100f;

        ScrollRect list;
        RectTransform track, knob;
        float step, half, wheelLeft;

        // page: the wheel works everywhere on it, gap: from the right edge of the list, step: how far one turn of the wheel goes
        public static void Attach(GameObject page, ScrollRect list, float gap, float step)
        {
            Attach(page, list, gap, step, new Color32(255, 250, 234, 255), new Color32(96, 56, 34, 255), new Color32(120, 72, 36, 90));
        }

        // the same slider in other colours
        public static void Attach(GameObject page, ScrollRect list, float gap, float step, Color fill, Color edge, Color line)
        {
            var slider = page.AddComponent<ShopSlider>();
            slider.list = list;
            slider.step = step;
            list.movementType = ScrollRect.MovementType.Elastic;
            list.elasticity = .08f;
            list.decelerationRate = .05f;
            list.scrollSensitivity = 0f;                         // the wheel is handled below
            page.AddComponent<ShopWheel>().turned = slider.Turn;
            list.gameObject.AddComponent<ShopWheel>().turned = slider.Turn;

            var view = list.viewport;
            float tall = view.rect.height;
            slider.half = (tall - KnobHeight) * .5f;
            slider.track = Box(view.parent, "SliderTrack", UiShapes.Box(8, line, Color.clear, 0f), new Vector2(16f, tall));
            slider.track.anchoredPosition = view.anchoredPosition + new Vector2(view.rect.width * .5f + gap, 0f);
            slider.knob = Box(slider.track, "SliderKnob", UiShapes.Box(14, fill, edge, 4f), new Vector2(28f, KnobHeight));
            slider.knob.GetComponent<Image>().raycastTarget = true;
            slider.knob.gameObject.AddComponent<ShopSliderKnob>().moved = slider.Drag;
        }

        static RectTransform Box(Transform parent, string name, Sprite shape, Vector2 size)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = shape;
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = size;
            return image.rectTransform;
        }

        void Turn(float lines)
        {
            wheelLeft = Mathf.Clamp(wheelLeft - lines * step, -step * 5f, step * 5f);
        }

        void Drag(float delta)
        {
            wheelLeft = 0f;
            list.velocity = Vector2.zero;
            float size = Mathf.Max(.01f, knob.lossyScale.y);
            list.verticalNormalizedPosition = Mathf.Clamp01(list.verticalNormalizedPosition + delta / size / (half * 2f));
        }

        void OnDisable()
        {
            wheelLeft = 0f;
        }

        void Update()
        {
            if (list == null || list.content == null) return;
            var content = list.content;
            float end = Mathf.Max(0f, content.rect.height - list.viewport.rect.height);
            track.gameObject.SetActive(end > 1f);
            if (Mathf.Abs(wheelLeft) > .05f)
            {
                float move = wheelLeft * (1f - Mathf.Exp(-Smooth * Time.unscaledDeltaTime));
                wheelLeft -= move;
                float next = Mathf.Clamp(content.anchoredPosition.y + move, 0f, end);
                if ((next <= 0f && move < 0f) || (next >= end && move > 0f)) wheelLeft = 0f;      // already at the end
                list.velocity = Vector2.zero;
                content.anchoredPosition = new Vector2(content.anchoredPosition.x, next);
            }
            float place = end > 1f ? Mathf.Clamp01(list.verticalNormalizedPosition) : 1f;
            knob.anchoredPosition = new Vector2(0f, Mathf.Lerp(-half, half, place));
        }
    }
}
