using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The garden on the Home lawn. It comes back to life with the player's progress, like the map:
    //   start   -> small sprouts, and three grey pinwheels that do not move
    //   Level 1 -> green leaves, and the pinwheels get their colours
    //   Level 2 -> flower buds, and the pinwheels start to spin
    //   Level 3 -> all tulips are open, and butterflies come to the right side
    //   Level 4 -> butterflies come to the left side, and a rainbow appears
    // A decoration bought in the Garden Shop (see GardenDecor.cs) also comes to the lawn:
    // flowers bloom, the pinwheels turn, butterflies fly in and the rainbow appears, even before its level.
    // Every plant sways softly in the wind. The first time Home opens after a level is cleared,
    // the plants grow into the new stage one after another.
    // HomeMenu adds this at runtime, so the Home scene file does not change.
    public class HomeGarden : MonoBehaviour
    {
        const float SwayAngle = 2.6f;      // degrees left / right, tulips on the right side
        const float SwayAngleLeft = 5.5f;  // the tulips on the left side move more
        const float SwaySpeed = 1.3f;      // radians per second
        const float WaitBeforeGrow = 0.7f; // seconds after the page is visible
        const float GrowTime = 0.45f;      // one plant
        const float GrowStep = 0.08f;      // delay between two plants
        const int LastStage = 4;

        // where each plant stands (from the middle of the screen, 1080 units high): 7 on the left,
        // then 4 around the pinwheels on the right
        static readonly Vector2[] Spots =
        {
            new Vector2(-596f, -240f), new Vector2(-478f, -258f),
            new Vector2(-548f, -338f), new Vector2(-424f, -348f), new Vector2(-312f, -312f),
            new Vector2(-490f, -434f), new Vector2(-342f, -432f),
            new Vector2(606f, -272f), new Vector2(262f, -334f),
            new Vector2(414f, -456f), new Vector2(548f, -440f)
        };
        static readonly string[] Colours =
        {
            "Yellow", "Purple", "Pink", "Red", "Blue", "Orange", "Yellow",
            "Purple", "Pink", "Blue", "Red"
        };

        class Plant
        {
            public RectTransform root;      // stands on the lawn, turns with the wind
            public Image art;
            public RectTransform shadow;
            public float size = 1f;
        }

        readonly List<Plant> plants = new List<Plant>();
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        Image rainbow;
        HomeButterflies butterflies;
        HomePinwheels pinwheels;
        Coroutine growing;
        bool shownLeft, shownRight, shownRainbow;

        // Put the garden on the lawn, just in front of the picnic mat. The rainbow goes behind Tayin and Ashi.
        public static void Ensure()
        {
            if (FindObjectOfType<HomeGarden>() != null) return;
            var picnic = FindObjectOfType<PicnicAnim>();
            if (picnic == null) return;
            var go = new GameObject("HomeGarden", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(picnic.transform.parent, false);
            rt.SetSiblingIndex(picnic.transform.GetSiblingIndex() + 1);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            go.AddComponent<HomeGarden>();
        }

        void Awake()
        {
            Build();
        }

        void OnEnable()
        {
            GardenDecor.Changed += OnDecorChanged;      // the Garden Shop reports every new decoration
        }

        void OnDisable()
        {
            GardenDecor.Changed -= OnDecorChanged;
        }

        static int Stage()
        {
            return Mathf.Clamp(PlayerProfile.Current.levelsCleared, 0, LastStage);
        }

        void Start()
        {
            var p = PlayerProfile.Current;
            int stage = Stage();
            int seen = Mathf.Clamp(p.homeGardenSeen, 0, stage);
            Show(seen);
            if (stage > seen) growing = StartCoroutine(GrowFrom(seen, stage));
        }

        // ---------------- pictures ----------------
        void Build()
        {
            rainbow = NewImage(transform.parent, "Rainbow", Art("Rainbow"));
            var picnic = FindObjectOfType<PicnicAnim>();
            if (picnic != null) rainbow.transform.SetSiblingIndex(picnic.transform.GetSiblingIndex());
            var rr = rainbow.rectTransform;
            rr.pivot = new Vector2(0.5f, 0f);
            rr.anchoredPosition = new Vector2(-155f, 124f);
            rr.sizeDelta = new Vector2(600f, 310f);

            for (int i = 0; i < Spots.Length; i++)
            {
                var plant = new Plant();
                plant.size = 1f + 0.05f * ((i * 7) % 3 - 1);         // not all the same height

                plant.shadow = NewImage(transform, "Shadow" + i, Art("Shadow")).rectTransform;
                plant.shadow.anchoredPosition = Spots[i] + new Vector2(0f, 2f);
                plant.shadow.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.6f);

                plant.art = NewImage(transform, "Tulip" + i, null);
                plant.root = plant.art.rectTransform;
                plant.root.pivot = new Vector2(0.5f, 0f);            // turns around the foot of the plant
                plant.root.anchoredPosition = Spots[i];
                plants.Add(plant);
            }
            pinwheels = HomePinwheels.Create(transform);
            butterflies = HomeButterflies.Create(transform);     // above the tulips
        }

        Sprite Art(string picture)
        {
            Sprite s;
            if (sprites.TryGetValue(picture, out s)) return s;
            s = Resources.Load<Sprite>("HomeGarden/Garden_" + picture);
            if (s == null) Debug.LogWarning("Home garden picture missing: " + picture);
            sprites[picture] = s;
            return s;
        }

        static Image NewImage(Transform parent, string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;       // the garden never blocks clicks on Tayin, Ashi or the buttons
            return image;
        }

        static void Fit(Image image, float height)
        {
            if (image.sprite == null) return;
            Rect r = image.sprite.rect;
            image.rectTransform.sizeDelta = new Vector2(height * r.width / r.height, height);
        }

        // ---------------- stages ----------------
        bool Grows(int i, int stage)
        {
            if (GardenDecor.Owned(GardenDecor.Flower)) return true;    // a bought flower makes every tulip bloom
            return stage >= 1 || i % 2 == 0;          // only some sprouts at the start
        }

        // which picture plant i uses at this stage
        string Picture(int i, int stage)
        {
            if (GardenDecor.Owned(GardenDecor.Flower)) return "Bloom_" + Colours[i];
            if (stage == 0) return "Sprout_" + (i % 2 + 1);
            if (stage == 1) return "Leaf_" + (i % 2 + 1);
            return (stage == 2 ? "Bud_" : "Bloom_") + Colours[i];
        }

        // tulips that are already open do not grow again: nothing on the lawn moves after Level 4
        bool Same(int i, int from, int to)
        {
            return Grows(i, from) && Grows(i, to) && Picture(i, from) == Picture(i, to);
        }

        void Dress(int i, int stage)
        {
            var plant = plants[i];
            bool on = Grows(i, stage);
            plant.art.gameObject.SetActive(on);
            plant.shadow.gameObject.SetActive(on);
            if (!on) return;

            string picture = Picture(i, stage);
            bool bloom = picture.StartsWith("Bloom_");
            float height = bloom ? 122f : stage == 0 ? 44f : stage == 1 ? 78f : 108f;
            plant.art.sprite = Art(picture);
            plant.art.enabled = plant.art.sprite != null;
            Fit(plant.art, height * plant.size);
            plant.shadow.sizeDelta = stage <= 1 && !bloom ? new Vector2(50f, 19f) : new Vector2(68f, 26f);
            plant.root.localScale = Scale(i, 1f);
        }

        // every third plant is mirrored, so they do not look copied
        static Vector3 Scale(int i, float s)
        {
            return new Vector3(i % 3 == 1 ? -s : s, s, 1f);
        }

        static int Wind(int stage)
        {
            if (GardenDecor.Owned(GardenDecor.Pinwheel)) return HomePinwheels.Spinning;
            return stage == 0 ? HomePinwheels.Grey : stage == 1 ? HomePinwheels.Coloured : HomePinwheels.Spinning;
        }

        void Show(int stage)
        {
            for (int i = 0; i < plants.Count; i++) Dress(i, stage);
            pinwheels.Show(Wind(stage));
            bool bought = GardenDecor.Owned(GardenDecor.Butterfly);
            bool left = stage >= 4 || bought;
            bool right = stage >= 3 || bought;
            butterflies.Show(left, right);
            shownLeft = left; shownRight = right;
            bool bow = stage >= LastStage || GardenDecor.Owned(GardenDecor.Rainbow);
            rainbow.gameObject.SetActive(bow);
            rainbow.color = Color.white;
            shownRainbow = bow;
        }

        IEnumerator GrowFrom(int from, int to)
        {
            while (LoadingScreen.Busy) yield return null;             // wait until the player can see Home
            yield return new WaitForSecondsRealtime(WaitBeforeGrow);

            var p = PlayerProfile.Current;
            p.homeGardenSeen = to;
            p.Save();

            yield return Grow(from, to);
            growing = null;
        }

        IEnumerator Grow(int from, int to)
        {
            for (int i = 0; i < plants.Count; i++)
            {
                if (Same(i, from, to)) continue;
                if (!Grows(i, to)) { Dress(i, to); continue; }
                StartCoroutine(GrowOne(i, Grows(i, from), to));
                yield return new WaitForSecondsRealtime(GrowStep);
            }
            if (Wind(to) != Wind(from)) pinwheels.ChangeTo(Wind(to));
            yield return new WaitForSecondsRealtime(GrowTime);
            bool bought = GardenDecor.Owned(GardenDecor.Butterfly);
            if (!bought && from < 3 && to >= 3) { butterflies.FlyIn(false); shownRight = true; }     // right side
            if (from < 4 && to >= 4)
            {
                if (!bought) { butterflies.FlyIn(true); shownLeft = true; }                        // left side
                if (!shownRainbow) { yield return FadeInRainbow(); shownRainbow = true; }
            }
        }

        // A decoration was bought in the Garden Shop (or the fireworks reward arrived):
        // bring the new piece to the lawn at once, with the same little entrance as after a level.
        void OnDecorChanged()
        {
            if (plants.Count == 0 || rainbow == null) return;
            if (growing != null) { StopCoroutine(growing); growing = null; }
            StopAllCoroutines();
            int stage = Stage();
            bool bought = GardenDecor.Owned(GardenDecor.Butterfly);
            bool wantBow = stage >= LastStage || GardenDecor.Owned(GardenDecor.Rainbow);
            bool wantLeft = stage >= 4 || bought;
            bool wantRight = stage >= 3 || bought;
            bool newBow = wantBow && !shownRainbow;
            bool newLeft = wantLeft && !shownLeft;
            bool newRight = wantRight && !shownRight;
            Show(stage);
            if (newRight) butterflies.FlyIn(false);
            if (newLeft) butterflies.FlyIn(true);
            if (newBow)
            {
                rainbow.gameObject.SetActive(false);
                StartCoroutine(FadeInRainbow());
            }
            if (plants.Count > 0) StartCoroutine(WakeUp());
        }

        // the whole lawn gives a small happy bounce when a new decoration arrives
        IEnumerator WakeUp()
        {
            for (float t = 0f; t < .45f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / .45f);
                float s = 1f + 0.10f * Mathf.Sin(k * Mathf.PI) * (1f - k * .3f);
                for (int i = 0; i < plants.Count; i++)
                    if (plants[i].art.gameObject.activeSelf) plants[i].root.localScale = Scale(i, s);
                yield return null;
            }
            for (int i = 0; i < plants.Count; i++)
                if (plants[i].art.gameObject.activeSelf) plants[i].root.localScale = Scale(i, 1f);
        }

        IEnumerator GrowOne(int i, bool hadPlant, int to)
        {
            var root = plants[i].root;
            if (hadPlant)
            {
                for (float t = 0f; t < 0.12f; t += Time.unscaledDeltaTime)      // duck down first
                {
                    float k = t / 0.12f;
                    root.localScale = Vector3.Scale(Scale(i, 1f), new Vector3(1f + 0.1f * k, 1f - 0.35f * k, 1f));
                    yield return null;
                }
            }
            Dress(i, to);
            float start = hadPlant ? 0.6f : 0f;
            for (float t = 0f; t < GrowTime; t += Time.unscaledDeltaTime)
            {
                root.localScale = Scale(i, Mathf.LerpUnclamped(start, 1f, Overshoot(t / GrowTime)));
                yield return null;
            }
            root.localScale = Scale(i, 1f);
        }

        IEnumerator FadeInRainbow()
        {
            rainbow.gameObject.SetActive(true);
            for (float t = 0f; t < 1.6f; t += Time.unscaledDeltaTime)
            {
                rainbow.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, t / 1.6f));
                yield return null;
            }
            rainbow.color = Color.white;
        }

        // 0 -> 1, going a little past 1 before it settles
        static float Overshoot(float k)
        {
            k = Mathf.Clamp01(k) - 1f;
            return 1f + 2.7f * k * k * k + 1.7f * k * k;
        }

        // ---------------- wind ----------------
        void LateUpdate()
        {
            float t = Time.unscaledTime;
            for (int i = 0; i < plants.Count; i++)
            {
                // a slow wave runs over the garden from left to right, plus a small movement of its own
                float wave = Mathf.Sin(t * SwaySpeed - Spots[i].x * 0.012f) * 0.7f + Mathf.Sin(t * 2.1f + i * 1.7f) * 0.3f;
                plants[i].root.localRotation = Quaternion.Euler(0f, 0f, wave * (Spots[i].x < 0f ? SwayAngleLeft : SwayAngle));
            }
#if UNITY_EDITOR
            // only for testing inside Unity: F1 = start, F2-F5 = after Level 1-4 (nothing is saved)
            for (int s = 0; s <= LastStage; s++)
                if (Input.GetKeyDown(KeyCode.F1 + s))
                {
                    StopAllCoroutines();
                    if (s == 0) Show(0);
                    else { Show(s - 1); StartCoroutine(Grow(s - 1, s)); }
                }
#endif
        }
    }
}
