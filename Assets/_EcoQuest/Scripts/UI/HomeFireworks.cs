using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Fireworks in the sky of Home, behind Tayin and Ashi. They are there only when the player uses the
    // Fireworks from the Garden Shop (see HomeGarden.cs). Every few seconds a small light
    // flies up from the hills and opens at a new place.
    public class HomeFireworks : MonoBehaviour
    {
        const float Every = 3.2f;          // seconds between two fireworks

        const float Hills = 120f;          // the height where they start

        // where they open (from the middle of the screen, 1080 units high) and how big they are
        static readonly Vector3[] Sky =
        {
            new Vector3(-330f, 350f, 210f), new Vector3(70f, 385f, 230f),
            new Vector3(-120f, 420f, 190f), new Vector3(190f, 270f, 180f), new Vector3(-420f, 250f, 180f)
        };

        readonly FireworkBurst[] bursts = new FireworkBurst[2];      // two, so one can fade while the next opens
        float wait = .3f;
        int next;

        public static HomeFireworks Create(Transform parent)
        {
            var go = new GameObject("Fireworks", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = Vector2.zero;
            return go.AddComponent<HomeFireworks>();
        }

        void Awake()
        {
            for (int i = 0; i < bursts.Length; i++) bursts[i] = FireworkBurst.Create(transform);
        }

        void OnEnable()
        {
            wait = .3f;
        }

        void Update()
        {
            wait -= Time.unscaledDeltaTime;
            if (wait > 0f) return;
            wait = Every;
            Vector3 place = Sky[next % Sky.Length];
            bursts[next % bursts.Length].Open(next % 3, new Vector2(place.x, place.y), place.z, place.y - Hills, .95f);
            next++;
        }
    }

    // One firework: a small light flies up, then it opens quickly, stays a moment, then falls a little and fades away.
    // Used on Home and on the shelf of the Garden Shop.
    public class FireworkBurst : MonoBehaviour
    {
        const float OpenTime = .55f, StayTime = 1f, FadeTime = .8f;

        static readonly Color[] Lights = { new Color32(255, 196, 80, 255), new Color32(120, 205, 110, 255), new Color32(70, 160, 240, 255) };

        static Sprite[] pictures;
        Image image, rocket;
        float climb, climbTime;            // how far and how long it flies up
        Vector2 home;
        float age = 100f;

        public bool Done { get { return age > OpenTime + StayTime + FadeTime; } }

        public static FireworkBurst Create(Transform parent)
        {
            var go = new GameObject("Burst", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            var burst = go.AddComponent<FireworkBurst>();
            burst.image = go.GetComponent<Image>();
            burst.image.raycastTarget = false;
            burst.image.preserveAspect = true;
            burst.image.color = Color.clear;

            var light = new GameObject("Rocket", typeof(RectTransform), typeof(Image));
            light.transform.SetParent(parent, false);
            burst.rocket = light.GetComponent<Image>();
            burst.rocket.sprite = Resources.Load<Sprite>("HomeShop/Firework_Rocket");
            burst.rocket.raycastTarget = false;
            burst.rocket.color = Color.clear;
            burst.rocket.rectTransform.pivot = new Vector2(.5f, .88f);       // the light itself, the tail hangs below
            return burst;
        }

        public void Open(int picture, Vector2 at, float size, float flyUp, float flyTime)
        {
            if (pictures == null || pictures[0] == null)
                pictures = new[]
                {
                    Resources.Load<Sprite>("HomeShop/Fireworks_01"),
                    Resources.Load<Sprite>("HomeShop/Fireworks_02"),
                    Resources.Load<Sprite>("HomeShop/Fireworks_03")
                };
            image.sprite = pictures[picture % pictures.Length];
            image.rectTransform.sizeDelta = new Vector2(size, size);
            home = at;
            climb = flyUp;
            climbTime = Mathf.Max(.01f, flyTime);
            float width = size * .11f;
            rocket.rectTransform.sizeDelta = new Vector2(width, width * 4.5f);
            rocket.color = Lights[picture % Lights.Length];
            age = -climbTime;
            Draw();
        }

        public void Hide()
        {
            age = 100f;
            image.color = Color.clear;
            rocket.color = Color.clear;
        }

        void Update()
        {
            if (Done) return;
            age += Time.unscaledDeltaTime;
            Draw();
        }

        void Draw()
        {
            Color light = rocket.color;
            if (age < 0f)                  // flying up: fast at first, slower near the top, with a very small swing
            {
                float k = 1f + age / climbTime, up = 1f - (1f - k) * (1f - k);
                rocket.rectTransform.anchoredPosition = home + new Vector2(Mathf.Sin(k * 9f) * 3f * (1f - k), -climb * (1f - up));
                rocket.rectTransform.localScale = new Vector3(1f, Mathf.Lerp(1.15f, .45f, k), 1f);
                light.a = Mathf.Clamp01(k * 7f);
                rocket.color = light;
                image.color = Color.clear;
                return;
            }
            light.a = 1f - Mathf.Clamp01(age / .12f);
            rocket.color = light;

            float open = Mathf.Clamp01(age / OpenTime), fade = Mathf.Clamp01((age - OpenTime - StayTime) / FadeTime);
            float grow = 1f - Mathf.Pow(1f - open, 3f);
            image.rectTransform.localScale = Vector3.one * (Mathf.Lerp(.08f, 1f, grow) + .05f * Mathf.Clamp01(age / (OpenTime + StayTime)));
            image.rectTransform.anchoredPosition = home + new Vector2(0f, -14f * fade * fade);
            image.color = new Color(1f, 1f, 1f, Mathf.Clamp01(open * 4f) * (1f - fade));
        }
    }
}
