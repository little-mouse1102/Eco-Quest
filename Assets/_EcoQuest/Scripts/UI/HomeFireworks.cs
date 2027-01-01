using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Fireworks in the sky of Home, behind Tayin and Ashi. They are there only when the player uses the
    // Fireworks from the Garden Shop (see HomeGarden.cs). Every few seconds some small lights
    // fly up from the hills one after the other, and two to four fireworks are open together.
    public class HomeFireworks : MonoBehaviour
    {
        static readonly int[] Groups = { 3, 2, 4, 2 };      // how many go up together, again and again
        const float Gap = .34f;            // seconds between two of one group
        const float Rest = 2.3f;           // seconds until the next group

        const float Hills = 120f;          // the height where they start

        // where they open (from the middle of the screen, 1080 units high) and how big they are
        static readonly Vector3[] Sky =
        {
            new Vector3(-330f, 350f, 210f), new Vector3(70f, 385f, 230f),
            new Vector3(-120f, 420f, 190f), new Vector3(190f, 270f, 180f), new Vector3(-420f, 250f, 180f),
            new Vector3(-20f, 290f, 150f), new Vector3(-240f, 430f, 150f)
        };

        readonly FireworkBurst[] bursts = new FireworkBurst[8];      // enough for two groups, so one can fade while the next opens
        float wait = .3f;
        int next, group, left = Groups[0];
        public HomeNight sky;              // at night the lights are softer and glow more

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
            left--;
            if (left > 0) wait = Gap * (.7f + .8f * FireworkLook.Noise(next));
            else
            {
                wait = Rest;
                group = (group + 1) % Groups.Length;
                left = Groups[group];
            }
            Vector3 place = Sky[next % Sky.Length];
            bursts[next % bursts.Length].night = sky != null && sky.IsDark;
            bursts[next % bursts.Length].Open(next, new Vector2(place.x, place.y), place.z, place.y - Hills, .95f);
            next++;
        }
    }

    // One firework: a small light flies up, then it opens quickly, falls a little and goes out.
    // Used on Home and on the shelf of the Garden Shop. The look is in FireworkLook.
    public class FireworkBurst : MonoBehaviour
    {
        SparkSheet sheet;
        Vector2 start;
        public bool night;                 // the sky behind it is dark
        float size, climbTime, age = 100f;
        int color;

        public bool Done { get { return age > FireworkLook.Life; } }

        public static FireworkBurst Create(Transform parent)
        {
            var go = new GameObject("Burst", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(1600f, 1600f);
            var burst = go.AddComponent<FireworkBurst>();
            burst.sheet = go.AddComponent<SparkSheet>();
            burst.sheet.raycastTarget = false;
            return burst;
        }

        // color: which colours (any number), at: where it opens, size: how wide, flyUp: how far the light flies up before
        public void Open(int color, Vector2 at, float size, float flyUp, float flyTime)
        {
            this.color = color;
            this.size = size;
            ((RectTransform)transform).anchoredPosition = at;
            start = new Vector2(0f, -flyUp);
            climbTime = Mathf.Max(.01f, flyTime);
            age = -climbTime;
            Draw();
        }

        public void Hide()
        {
            age = 100f;
            Draw();
        }

        void Update()
        {
            if (Done) return;
            age += Time.unscaledDeltaTime;
            Draw();
        }

        void Draw()
        {
            var dots = sheet.Begin();
            if (!Done)
            {
                Color outside = night ? FireworkLook.NightOutside(color) : FireworkLook.Outside(color);
                Color inside = night ? FireworkLook.NightInside(color) : FireworkLook.Inside(color);
                FireworkLook.Rocket(dots, start, Vector2.zero, (age + climbTime) / climbTime, outside, size / 330f, .5f);
                FireworkLook.Burst(dots, Vector2.zero, size * .5f, age, outside, inside, !night);
            }
            sheet.End();
        }
    }
}
