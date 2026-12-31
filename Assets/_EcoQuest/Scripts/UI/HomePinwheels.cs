using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // A small group of three toy pinwheels in the lawn on the right side of Home. They are there only when
    // the player uses the Pinwheel from the Garden Shop (see HomeGarden.cs). Their states:
    //   0 = grey and still      1 = in colour, still      2 = in colour and spinning
    // The speed goes up and down like real wind, and each pinwheel has its own speed.
    public class HomePinwheels : MonoBehaviour
    {
        public const int Grey = 0, Coloured = 1, Spinning = 2;
        const float ColourTime = 1.1f;     // seconds from grey to colour
        const float SpinUpTime = 2.2f;     // seconds from still to full speed

        class Wheel
        {
            public RectTransform root, head;
            public Image greyHead, greyStick;      // lie on top of the coloured pictures and fade away
            public float angle, speed, seed;
            public bool colouring;                 // the colours are coming in now
        }

        readonly List<Wheel> wheels = new List<Wheel>();
        float spin, spinTarget;            // 0 = still, 1 = full speed

        public static HomePinwheels Create(Transform parent)
        {
            var go = new GameObject("Pinwheels", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            return go.AddComponent<HomePinwheels>();
        }

        void Awake()
        {
            // picture, foot of the stick, stick length, head size, degrees per second (back to front)
            Add(1, 424f, -326f, 132f, 130f, 85f);
            Add(2, 494f, -368f, 92f, 106f, 120f);
            Add(3, 352f, -376f, 86f, 102f, 145f);
        }

        static Sprite Art(string picture)
        {
            var s = Resources.Load<Sprite>("HomeGarden/Garden_" + picture);
            if (s == null) Debug.LogWarning("Pinwheel picture missing: " + picture);
            return s;
        }

        void Add(int picture, float x, float y, float length, float size, float speed)
        {
            var w = new Wheel();
            var shadow = Part(transform, "Shadow", Art("Shadow"), new Vector2(58f, 20f));
            shadow.rectTransform.anchoredPosition = new Vector2(x, y + 2f);
            shadow.color = new Color(1f, 1f, 1f, 0.55f);

            var go = new GameObject("Pinwheel" + wheels.Count, typeof(RectTransform));
            w.root = (RectTransform)go.transform;
            w.root.SetParent(transform, false);
            w.root.anchorMin = w.root.anchorMax = new Vector2(0.5f, 0.5f);
            w.root.pivot = new Vector2(0.5f, 0f);
            w.root.sizeDelta = Vector2.zero;
            w.root.anchoredPosition = new Vector2(x, y);       // everything bends from the foot of the stick

            var stickSize = new Vector2(18f, length);
            var stick = Part(w.root, "Stick", Art("PinwheelStick_" + picture), stickSize);
            stick.rectTransform.pivot = new Vector2(0.5f, 0f);
            stick.rectTransform.anchoredPosition = Vector2.zero;
            w.greyStick = Part(stick.transform, "Grey", Art("PinwheelStick_" + picture + "_Grey"), stickSize);

            var headSize = new Vector2(size, size);
            var head = Part(w.root, "Head", Art("Pinwheel_" + picture), headSize);
            w.head = head.rectTransform;
            w.head.anchoredPosition = new Vector2(0f, length - 5f);
            w.greyHead = Part(w.head, "Grey", Art("Pinwheel_" + picture + "_Grey"), headSize);

            w.speed = speed;
            w.seed = wheels.Count * 3.7f + 0.6f;
            w.angle = wheels.Count * 31f;
            wheels.Add(w);
        }

        static Image Part(Transform parent, string name, Sprite sprite, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        // show a state at once
        public void Show(int state)
        {
            StopAllCoroutines();
            for (int i = 0; i < wheels.Count; i++)
            {
                wheels[i].colouring = false;
                SetGrey(wheels[i], state == Grey ? 1f : 0f);
                wheels[i].root.localScale = Vector3.one;
            }
            spin = spinTarget = state == Spinning ? 1f : 0f;
        }

        // The pinwheels were just put on Home: they pop up one after another, grey and still.
        // HomeGarden then calls ChangeTo twice: first the colours come, then they start to turn.
        public void Arrive()
        {
            Show(Grey);
            for (int i = 0; i < wheels.Count; i++) StartCoroutine(PopUp(wheels[i], i * 0.18f));
        }

        IEnumerator PopUp(Wheel w, float delay)
        {
            w.root.localScale = Vector3.zero;
            yield return new WaitForSecondsRealtime(delay);
            for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.5f - 1f;
                w.root.localScale = Vector3.one * (1f + 2.7f * k * k * k + 1.7f * k * k);
                yield return null;
            }
            w.root.localScale = Vector3.one;
        }

        // change to a state softly (used right after a level is cleared)
        public void ChangeTo(int state)
        {
            for (int i = 0; i < wheels.Count; i++)
                if (state != Grey && !wheels[i].colouring && wheels[i].greyHead.color.a > 0f) StartCoroutine(Colour(wheels[i], i * 0.25f));
            spinTarget = state == Spinning ? 1f : 0f;
        }

        static void SetGrey(Wheel w, float amount)
        {
            w.greyHead.color = w.greyStick.color = new Color(1f, 1f, 1f, amount);
        }

        IEnumerator Colour(Wheel w, float delay)
        {
            w.colouring = true;                // so that it never starts again from grey
            for (float t = -delay; t < ColourTime; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / ColourTime);
                SetGrey(w, 1f - Mathf.SmoothStep(0f, 1f, k));
                w.root.localScale = Vector3.one * (1f + 0.07f * Mathf.Sin(k * Mathf.PI));      // a small happy bounce
                yield return null;
            }
            SetGrey(w, 0f);
            w.root.localScale = Vector3.one;
            w.colouring = false;
        }

        void Update()
        {
            float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            spin = Mathf.MoveTowards(spin, spinTarget, dt / SpinUpTime);
            for (int i = 0; i < wheels.Count; i++)
            {
                var w = wheels[i];
                float gust = Mathf.Lerp(0.45f, 1.9f, Mathf.PerlinNoise(t * 0.22f, w.seed));     // changes slowly
                w.angle = Mathf.Repeat(w.angle - w.speed * gust * spin * dt, 360f);
                w.head.localRotation = Quaternion.Euler(0f, 0f, w.angle);
                w.root.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.3f - i * 0.6f) * 1.6f * spin);
            }
        }
    }
}
