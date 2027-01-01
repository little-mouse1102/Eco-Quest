using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The garden on the Home lawn. At the start the lawn is empty. The player exchanges
    // seeds for decorations in the Garden Shop, chooses which ones to use, and saves (see GardenDecor.cs):
    //   Tulip     -> tulips grow: sprout, leaves, bud, flower
    //   Pinwheel  -> three pinwheels turn on the right side
    //   Butterfly -> butterflies fly in on both sides
    //   Rainbow   -> a rainbow behind Tayin and Ashi
    //   Fireworks -> fireworks open in the sky every few seconds
    //   Night Sky -> the day turns into night, with a moon, stars and fireflies (see HomeNight.cs)
    // A decoration that is taken away fades slowly, with small gold sparkles.
    // Clearing a level gives seeds; it does not change the garden by itself.
    // Every plant sways softly in the wind.
    // HomeMenu adds this at runtime, so the Home scene file does not change.
    public class HomeGarden : MonoBehaviour
    {
        const float SwayAngle = 2.6f;      // degrees left / right, tulips on the right side
        const float SwayAngleLeft = 5.5f;  // the tulips on the left side move more
        const float SwaySpeed = 1.3f;      // radians per second
        const float WaitForShop = 0.7f;    // seconds, so the player sees Home before the garden changes
        const float VanishTime = 1.8f;     // seconds until a decoration is gone
        const float GrowTime = 0.45f;      // one plant
        const float GrowStep = 0.08f;      // delay between two plants
        const float GrowPause = 0.45f;     // rest between two steps (sprout, leaves, bud, flower)
        const int Nothing = 0, Sprout = 1, Leaves = 2, Bud = 3, Flower = 4;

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
        HomeFireworks fireworks;
        HomeNight night;
        CanvasGroup windFade, flyFade, fireFade;
        int shown;                         // the decorations on the lawn now, one bit for each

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

        void Start()
        {
            Show(GardenDecor.UsedMask);
        }

        static bool Has(int mask, int item)
        {
            return (mask & (1 << item)) != 0;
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
            fireworks = HomeFireworks.Create(transform.parent);
            fireFade = Fader(fireworks);
            fireworks.transform.SetSiblingIndex(rainbow.transform.GetSiblingIndex() + 1);      // in the sky, behind Tayin and Ashi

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
            night = HomeNight.Create(transform);
            fireworks.sky = night;
            windFade = Fader(pinwheels);
            flyFade = Fader(butterflies);
        }

        static CanvasGroup Fader(Component group)
        {
            var fade = group.gameObject.AddComponent<CanvasGroup>();
            fade.blocksRaycasts = false;
            return fade;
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

        // ---------------- what is on the lawn ----------------
        void Dress(int i, int step)
        {
            var plant = plants[i];
            bool on = step != Nothing;
            plant.art.gameObject.SetActive(on);
            plant.shadow.gameObject.SetActive(on);
            plant.art.color = Color.white;
            plant.shadow.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.6f);
            if (!on) return;
            string picture = step == Sprout ? "Sprout_" + (i % 2 + 1)
                : step == Leaves ? "Leaf_" + (i % 2 + 1)
                : (step == Bud ? "Bud_" : "Bloom_") + Colours[i];
            float height = step == Sprout ? 44f : step == Leaves ? 78f : step == Bud ? 108f : 122f;
            plant.art.sprite = Art(picture);
            plant.art.enabled = plant.art.sprite != null;
            Fit(plant.art, height * plant.size);
            plant.shadow.sizeDelta = step <= Leaves ? new Vector2(50f, 19f) : new Vector2(68f, 26f);
            plant.root.localScale = Scale(i, 1f);
        }

        // every third plant is mirrored, so they do not look copied
        static Vector3 Scale(int i, float s)
        {
            return new Vector3(i % 3 == 1 ? -s : s, s, 1f);
        }

        // show these decorations at once
        void Show(int mask)
        {
            windFade.alpha = flyFade.alpha = fireFade.alpha = 1f;
            for (int i = 0; i < plants.Count; i++) Dress(i, Has(mask, GardenDecor.Flower) ? Flower : Nothing);
            pinwheels.gameObject.SetActive(Has(mask, GardenDecor.Pinwheel));
            if (Has(mask, GardenDecor.Pinwheel)) pinwheels.Show(HomePinwheels.Spinning);
            bool fly = Has(mask, GardenDecor.Butterfly);
            butterflies.Show(fly, fly);
            rainbow.gameObject.SetActive(Has(mask, GardenDecor.Rainbow));
            rainbow.color = Color.white;
            fireworks.gameObject.SetActive(Has(mask, GardenDecor.Fireworks));
            night.Set(Has(mask, GardenDecor.Night));
            shown = mask;
        }

        // The player saved the garden in the shop: first the old decorations fade away, then the new ones come in.
        void OnDecorChanged()
        {
            if (plants.Count == 0 || rainbow == null) return;
            int now = GardenDecor.UsedMask;
            if (now == shown) return;
            StopAllCoroutines();
            int before = shown;
            Show(before);
            shown = now;
            StartCoroutine(Change(before, now));
        }

        IEnumerator Change(int before, int now)
        {
            yield return new WaitForSecondsRealtime(WaitForShop);
            if ((before & ~now) != 0)
            {
                yield return Vanish(before & ~now);
                Show(before & now);                    // what stays
                shown = now;
            }
            yield return Arrive(now & ~before);        // what is new
        }

        // Taken away: everything fades slowly in the same way, with gold sparkles around it.
        IEnumerator Vanish(int gone)
        {
            if (Has(gone, GardenDecor.Night)) night.Go(false, VanishTime);      // the morning comes
            var front = new List<Vector2>();
            if (Has(gone, GardenDecor.Flower)) foreach (var spot in Spots) front.Add(spot + new Vector2(0f, 62f));
            if (Has(gone, GardenDecor.Pinwheel))
            {
                // the three pinwheels are big, so they get more sparkles: on the wheels and down the sticks
                var wind = new List<Vector2>
                {
                    new Vector2(424f, -230f), new Vector2(494f, -300f), new Vector2(352f, -315f), new Vector2(424f, -280f),
                    new Vector2(424f, -335f), new Vector2(494f, -360f), new Vector2(352f, -370f)
                };
                GoldSparkles.Create(transform, wind, 8, 58f, VanishTime * .6f);
            }
            if (Has(gone, GardenDecor.Butterfly))
                foreach (Transform fly in butterflies.transform) front.Add(((RectTransform)fly).anchoredPosition);
            if (front.Count > 0) GoldSparkles.Create(transform, front, 4, 46f, VanishTime * .6f);

            var sky = new List<Vector2>();             // behind Tayin and Ashi, like the rainbow and the fireworks
            if (Has(gone, GardenDecor.Rainbow))
                for (int i = 0; i <= 16; i++)
                {
                    float a = Mathf.PI * i / 16f;
                    sky.Add(new Vector2(-155f - Mathf.Cos(a) * 268f, 124f + Mathf.Sin(a) * 276f));
                }
            if (Has(gone, GardenDecor.Fireworks)) { sky.Add(new Vector2(-330f, 340f)); sky.Add(new Vector2(-120f, 400f)); sky.Add(new Vector2(70f, 370f)); sky.Add(new Vector2(190f, 270f)); }
            if (sky.Count > 0)
                GoldSparkles.Create(transform.parent, sky, 3, 34f, VanishTime * .6f).transform.SetSiblingIndex(fireworks.transform.GetSiblingIndex() + 1);

            for (float t = 0f; t < VanishTime; t += Time.unscaledDeltaTime)
            {
                float left = 1f - Mathf.SmoothStep(0f, 1f, t / VanishTime);
                if (Has(gone, GardenDecor.Flower))
                    foreach (var plant in plants)
                    {
                        plant.art.color = new Color(1f, 1f, 1f, left);
                        plant.shadow.GetComponent<Image>().color = new Color(1f, 1f, 1f, .6f * left);
                    }
                if (Has(gone, GardenDecor.Pinwheel)) windFade.alpha = left;
                if (Has(gone, GardenDecor.Butterfly)) flyFade.alpha = left;
                if (Has(gone, GardenDecor.Fireworks)) fireFade.alpha = left;
                if (Has(gone, GardenDecor.Rainbow)) rainbow.color = new Color(1f, 1f, 1f, left);
                yield return null;
            }
        }

        // The new decorations come in one after another, in the same order as on the shelves of the shop.
        // Each one keeps the entrance of the first design of the garden.
        IEnumerator Arrive(int fresh)
        {
            if (Has(fresh, GardenDecor.Flower))            // sprouts, leaves, buds, flowers
                for (int step = Sprout; step <= Flower; step++)
                {
                    for (int i = 0; i < plants.Count; i++)
                    {
                        if (step == Sprout && i % 2 == 1) continue;        // only some sprouts first
                        StartCoroutine(GrowOne(i, step));
                        yield return new WaitForSecondsRealtime(GrowStep);
                    }
                    yield return new WaitForSecondsRealtime(GrowPause);
                }

            if (Has(fresh, GardenDecor.Butterfly))         // from the right side, then from the left side
            {
                butterflies.FlyIn(false);
                yield return new WaitForSecondsRealtime(1f);
                butterflies.FlyIn(true);
                yield return new WaitForSecondsRealtime(2.2f);
            }

            if (Has(fresh, GardenDecor.Pinwheel))          // grey, then in colour, then they turn
            {
                pinwheels.gameObject.SetActive(true);
                pinwheels.Arrive();
                yield return new WaitForSecondsRealtime(1f);
                pinwheels.ChangeTo(HomePinwheels.Coloured);
                yield return new WaitForSecondsRealtime(1.4f);
                pinwheels.ChangeTo(HomePinwheels.Spinning);
                yield return new WaitForSecondsRealtime(1f);
            }

            if (Has(fresh, GardenDecor.Rainbow)) yield return FadeInRainbow();
            if (Has(fresh, GardenDecor.Night))             // it gets dark before the fireworks start
            {
                night.Go(true, 2.8f);
                yield return new WaitForSecondsRealtime(3f);
            }
            if (Has(fresh, GardenDecor.Fireworks)) fireworks.gameObject.SetActive(true);
        }

        IEnumerator GrowOne(int i, int step)
        {
            bool hadPlant = step > Leaves || (step == Leaves && i % 2 == 0);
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
            Dress(i, step);
            root.localScale = Vector3.zero;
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
            rainbow.color = new Color(1f, 1f, 1f, 0f);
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

#if UNITY_EDITOR
        void Test(int now, int bits)
        {
            StopAllCoroutines();
            Show(now);
            shown = now ^ bits;
            StartCoroutine(Change(now, shown));
        }
#endif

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
            // only for testing inside Unity (nothing is saved): F1 = empty lawn, F2-F7 = rainbow, pinwheel,
            // butterfly, tulip, fireworks, night come in (press again and it fades away), F11 = all of them together.
            // F8 = 50 seeds for this player, and this one IS saved (not for account 555, which is kept for the trailer)
            if (Input.GetKeyDown(KeyCode.F1)) { StopAllCoroutines(); Show(0); }
            for (int i = 0; i < GardenDecor.Count; i++) if (Input.GetKeyDown(KeyCode.F2 + i)) Test(shown, 1 << i);
            if (Input.GetKeyDown(KeyCode.F8) && PlayerProfile.AccountName != "555")
            {
                PlayerProfile.Current.seeds += 50;
                PlayerProfile.Current.Save();
                Debug.Log("Test: " + PlayerProfile.AccountName + " has " + PlayerProfile.Current.seeds + " seeds now.");
            }
            if (Input.GetKeyDown(KeyCode.F11)) Test(0, (1 << GardenDecor.Count) - 1);
#endif
        }
    }
}
