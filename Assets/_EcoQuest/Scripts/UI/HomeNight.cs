using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The night on Home. It is there only when the player uses the Night Sky from the Garden Shop (see HomeGarden.cs).
    //   - the Home picture changes slowly into the same garden at night, with a moon
    //   - the stars twinkle, and now and then one falls
    //   - Tayin, Ashi and the decorations get a little darker, and fireflies come out on the lawn
    // To change the picture, replace Resources/HomeGarden/Garden_Night.png with one of the same size (1920 x 1080).
    public class HomeNight : MonoBehaviour
    {
        const int Stars = 42, Flies = 18;
        static readonly Vector2 Moon = new Vector2(-130f, 395f);      // the empty sky between the name and the medal
        static readonly Color ShadeBlue = new Color32(22, 30, 86, 255);

        Image home, picture, moon, shade;    // the picture of the page, the night over it, the moon, and the shade over the lawn
        Sprite day, night;
        SparkSheet stars, flies;
        float amount, target, time = 1f;     // amount: 0 = day, 1 = night

        public bool IsDark { get { return amount > .5f; } }

        // garden: everything up to here gets the shade; the buttons of the page stay bright
        public static HomeNight Create(Transform garden)
        {
            var page = garden.parent;
            var go = new GameObject("Night", typeof(RectTransform));
            go.transform.SetParent(page, false);
            var me = go.AddComponent<HomeNight>();
            var found = page.Find("Background");
            me.home = found != null ? found.GetComponent<Image>() : null;
            me.night = Resources.Load<Sprite>("HomeGarden/Garden_Night");
            if (me.home == null || me.night == null) { Debug.LogWarning("Home night picture missing"); return me; }
            me.day = me.home.sprite;

            int place = me.home.transform.GetSiblingIndex();
            me.picture = NewImage(page, "Night Picture", me.night);
            var from = me.home.rectTransform;
            var rt = me.picture.rectTransform;
            rt.anchorMin = from.anchorMin; rt.anchorMax = from.anchorMax; rt.pivot = from.pivot;
            rt.sizeDelta = from.sizeDelta;
            rt.anchoredPosition = from.anchoredPosition;
            me.picture.transform.SetSiblingIndex(place + 1);
            // not a part of the big picture, because that one gets narrower on some screens and the moon has to stay round
            me.moon = NewImage(page, "Moon", Resources.Load<Sprite>("HomeGarden/Garden_FullMoon"));
            me.moon.rectTransform.anchoredPosition = Moon;
            me.moon.rectTransform.sizeDelta = new Vector2(480f, 480f);      // with its glow; the moon itself is 124
            me.moon.transform.SetSiblingIndex(place + 2);
            me.stars = NewSheet(page, "Night Stars");
            me.stars.transform.SetSiblingIndex(place + 3);

            me.shade = NewImage(page, "Night Shade", Ramp());
            rt = me.shade.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-40f, 0f); rt.offsetMax = new Vector2(40f, 0f);
            me.shade.transform.SetSiblingIndex(garden.GetSiblingIndex() + 1);
            me.flies = NewSheet(page, "Fireflies");
            me.flies.transform.SetSiblingIndex(garden.GetSiblingIndex() + 2);
            me.Apply();
            return me;
        }

        // at once
        public void Set(bool on)
        {
            amount = target = on ? 1f : 0f;
            Apply();
        }

        // slowly
        public void Go(bool on, float seconds)
        {
            target = on ? 1f : 0f;
            time = Mathf.Max(.01f, seconds);
        }

        void Update()
        {
            if (picture == null) return;
            if (!Mathf.Approximately(amount, target))
            {
                amount = Mathf.MoveTowards(amount, target, Time.unscaledDeltaTime / time);
                Apply();
            }
            if (amount <= 0f) return;
            DrawStars(Time.unscaledTime);
            DrawFlies(Time.unscaledTime);
        }

        void Apply()
        {
            if (picture == null) return;
            float k = Mathf.SmoothStep(0f, 1f, amount);
            bool on = k > 0f;
            picture.gameObject.SetActive(on);
            moon.gameObject.SetActive(on);
            stars.gameObject.SetActive(on);
            shade.gameObject.SetActive(on);
            flies.gameObject.SetActive(on);
            picture.color = moon.color = new Color(1f, 1f, 1f, k);
            shade.color = new Color(ShadeBlue.r, ShadeBlue.g, ShadeBlue.b, .32f * k);
            home.sprite = amount >= 1f ? night : day;          // the other pages of Home copy this picture
        }

        void DrawStars(float t)
        {
            var dots = stars.Begin();
            float show = Mathf.Clamp01(amount * 2f - 1f);      // they come out when the sky is dark
            for (int i = 0; i < Stars; i++)
            {
                var at = new Vector2(Mathf.Lerp(-590f, 590f, FireworkLook.Noise(i + 300)), Mathf.Lerp(215f, 528f, FireworkLook.Noise(i + 500)));
                if ((at - Moon).magnitude < 105f) continue;
                float beat = .5f + .5f * Mathf.Sin(t * (1.1f + 1.7f * FireworkLook.Noise(i)) + i * 2.3f);
                float size = 2.6f + 2.6f * FireworkLook.Noise(i + 70);
                var c = new Color(1f, .97f, .86f, show * (.2f + .8f * beat));
                dots.Add(new SparkSheet.Dot(at, size * (.8f + .35f * beat), c));
                c.a *= .22f;
                dots.Add(new SparkSheet.Dot(at, size * 3.4f, c));
            }

            // a falling star every eleven seconds, each time at another place
            const float every = 11f, flight = .9f;
            int n = Mathf.FloorToInt(t / every);
            float now = (t - n * every) / flight;
            if (now < 1f)
            {
                var start = new Vector2(Mathf.Lerp(-420f, 60f, FireworkLook.Noise(n + 9)), Mathf.Lerp(430f, 510f, FireworkLook.Noise(n + 21)));
                for (int i = 0; i < 18; i++)
                {
                    float k = now - i * .014f;
                    if (k < 0f) continue;
                    var c = new Color(1f, .98f, .88f, show * (1f - i / 18f) * Mathf.Sin(Mathf.Clamp01(now) * Mathf.PI));
                    dots.Add(new SparkSheet.Dot(start + new Vector2(300f, -125f) * k, 6.5f - .28f * i, c));
                }
            }
            stars.End();
        }

        void DrawFlies(float t)
        {
            var dots = flies.Begin();
            float show = Mathf.Clamp01(amount * 2f - 1f);
            for (int i = 0; i < Flies; i++)
            {
                float a = FireworkLook.Noise(i + 40), b = FireworkLook.Noise(i + 90), speed = .25f + .3f * FireworkLook.Noise(i + 130);
                var at = new Vector2(Mathf.Lerp(-860f, 860f, (i + a) / Flies), Mathf.Lerp(-400f, 20f, b));
                at += new Vector2(70f * Mathf.Sin(t * speed + i * 1.9f) + 24f * Mathf.Sin(t * speed * 2.3f + i), 38f * Mathf.Sin(t * speed * 1.4f + i * 2.7f));
                float glow = Mathf.Clamp01(.35f + .9f * Mathf.Sin(t * (1.1f + .8f * a) + i * 4.1f));
                if (glow <= 0f) continue;
                dots.Add(new SparkSheet.Dot(at, 30f, new Color(.93f, 1f, .45f, .22f * glow * show)));
                dots.Add(new SparkSheet.Dot(at, 7f, new Color(1f, .97f, .6f, glow * show)));
            }
            flies.End();
        }

        // ---------- helpers ----------
        // clear at the sky, full on the lawn
        static Sprite Ramp()
        {
            const int n = 64;
            var tex = new Texture2D(1, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
                tex.SetPixel(0, y, new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, ((y + .5f) / n - .43f) / .2f)));
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, 1f, n), new Vector2(.5f, .5f), 100f);
        }

        static Image NewImage(Transform parent, string name, Sprite sprite)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        static SparkSheet NewSheet(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = new Vector2(1920f, 1080f);
            var sheet = go.AddComponent<SparkSheet>();
            sheet.raycastTarget = false;
            return sheet;
        }
    }
}
