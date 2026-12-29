using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Two small groups of butterflies on Home: one on Tayin's left, one on Ashi's right.
    // A butterfly is made of a body and two wings. Only the wings open and close, so the body keeps its shape.
    // The right group comes after Level 3 and the left group after Level 4. The first time, they fly in from the side.
    public class HomeButterflies : MonoBehaviour
    {
        const float FlyInTime = 3f;
        const float ClosedWing = 0.16f;     // how narrow a wing looks when it is folded up

        class Fly
        {
            public RectTransform root, left, right, body;
            public Vector2 home;            // the middle of its flight
            public float seed, wingPhase, tilt;
            public Vector2 last;
            public float arrive = 1f;       // 0 = still outside the screen, 1 = at home
            public bool Left { get { return home.x < 0f; } }
        }

        readonly List<Fly> flies = new List<Fly>();

        public static HomeButterflies Create(Transform parent)
        {
            var go = new GameObject("Butterflies", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            return go.AddComponent<HomeButterflies>();
        }

        void Awake()
        {
            // left of Tayin
            Add("Yellow", -392f, 24f, 58f);
            Add("Pink", -322f, 70f, 50f);
            Add("Purple", -352f, -34f, 54f);
            Add("Yellow", -300f, 6f, 42f);
            // right of Ashi
            Add("Pink", 112f, 62f, 56f);
            Add("Purple", 206f, 122f, 52f);
            Add("Yellow", 268f, 48f, 46f);
            Add("Pink", 352f, 104f, 42f);
        }

        void Add(string colour, float x, float y, float width)
        {
            var wing = Resources.Load<Sprite>("HomeGarden/Garden_Butterfly_" + colour + "_Wing");
            var body = Resources.Load<Sprite>("HomeGarden/Garden_Butterfly_" + colour + "_Body");
            if (wing == null || body == null) { Debug.LogWarning("Butterfly picture missing: " + colour); return; }

            var fly = new Fly();
            var go = new GameObject("Butterfly" + flies.Count, typeof(RectTransform));
            fly.root = (RectTransform)go.transform;
            fly.root.SetParent(transform, false);
            fly.root.anchorMin = fly.root.anchorMax = fly.root.pivot = new Vector2(0.5f, 0.5f);

            float k = width * 0.5f / wing.rect.width;
            fly.left = Part(fly.root, "LeftWing", wing, k, 1f);
            fly.right = Part(fly.root, "RightWing", wing, k, 1f);       // same picture, mirrored
            fly.body = Part(fly.root, "Body", body, k, 0.5f);
            fly.home = new Vector2(x, y);
            fly.seed = flies.Count * 2.37f + 1f;
            fly.wingPhase = fly.seed * 1.9f;
            fly.last = fly.home;
            flies.Add(fly);
        }

        static RectTransform Part(Transform parent, string name, Sprite sprite, float k, float pivotX)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(pivotX, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(sprite.rect.width * k, sprite.rect.height * k);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return rt;
        }

        // show the groups at once
        public void Show(bool left, bool right)
        {
            for (int i = 0; i < flies.Count; i++)
            {
                flies[i].arrive = 1f;
                flies[i].root.gameObject.SetActive(flies[i].Left ? left : right);
            }
            Move(0f);
        }

        // one group comes flying in from its side of the screen
        public void FlyIn(bool left)
        {
            for (int i = 0; i < flies.Count; i++)
            {
                if (flies[i].Left != left) continue;
                flies[i].arrive = 0f;
                flies[i].root.gameObject.SetActive(true);
            }
            Move(0f);
        }

        void Update()
        {
            Move(Time.unscaledDeltaTime);
        }

        void Move(float dt)
        {
            float t = Time.unscaledTime;
            for (int i = 0; i < flies.Count; i++)
            {
                var f = flies[i];
                if (f.arrive < 1f) f.arrive = Mathf.Min(1f, f.arrive + dt / FlyInTime);

                // soft wandering around its home
                Vector2 pos = f.home + new Vector2(
                    Mathf.Sin(t * 0.55f + f.seed) * 30f + Mathf.Sin(t * 1.10f + f.seed * 2.1f) * 11f,
                    Mathf.Sin(t * 0.80f + f.seed * 1.7f) * 20f + Mathf.Sin(t * 1.70f + f.seed) * 7f);

                // the first visit: come in from the side, one a little later than the other
                float k = Mathf.Clamp01(f.arrive * 1.45f - (i % 4) * 0.15f);
                float away = (1f - k) * (1f - k);
                pos += new Vector2((f.Left ? -760f : 760f) * away, 210f * away);

                // wings: fast beats, with slower moments in between
                float speed = Mathf.Lerp(9f, 21f, Mathf.PerlinNoise(t * 0.45f, f.seed * 3.1f));
                f.wingPhase += speed * dt;
                float open = 0.5f + 0.5f * Mathf.Cos(f.wingPhase);
                float wing = Mathf.Lerp(ClosedWing, 1f, open);
                f.left.localScale = new Vector3(wing, 1f, 1f);
                f.right.localScale = new Vector3(-wing, 1f, 1f);

                // lean into the direction of flight, and lift a little with every beat
                if (dt > 0f)
                {
                    float vx = (pos.x - f.last.x) / dt;
                    float lean = Mathf.Clamp(-vx * 0.75f, -34f, 34f);
                    f.tilt = Mathf.Lerp(f.tilt, lean, 1f - Mathf.Exp(-4f * dt));
                }
                f.last = pos;
                f.root.anchoredPosition = pos + new Vector2(0f, (1f - open) * 2.5f);
                f.root.localRotation = Quaternion.Euler(0f, 0f, f.tilt + Mathf.Sin(t * 1.3f + f.seed) * 5f);
            }
        }
    }
}
