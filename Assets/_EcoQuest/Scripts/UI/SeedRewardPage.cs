using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    public sealed class SeedRewardPage : MonoBehaviour
    {
        static readonly Color Ink = new Color32(70, 100, 46, 255);
        static readonly Color Gold = new Color32(133, 87, 38, 255);
        readonly List<GameObject> rows = new List<GameObject>();
        VictoryScene victory;
        Sprite seed;
        Font font;
        Text balance;
        Text total;
        RectTransform wallet;
        float pulse;
        int shown;
        int before;
        int after;
        int trophyMask;

        public static void Show(VictoryScene source)
        {
            var go = new GameObject("SeedRewards", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(source.transform, false);
            var root = (RectTransform)go.transform;
            root.anchorMin = root.anchorMax = new Vector2(.5f, .5f);
            root.sizeDelta = new Vector2(760f, 1000f);
            var page = go.AddComponent<SeedRewardPage>();
            page.victory = source;
            page.Build();
        }

        void Build()
        {
            seed = Resources.Load<Sprite>("Victory/Seed");
            font = victory.rewardTitle != null ? victory.rewardTitle.font : null;
            if (font == null) font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            before = VictoryState.SeedsBeforeReward;
            after = VictoryState.SeedsAfterReward;
            shown = before;
            trophyMask = VictoryState.NewTrophyMask;
            VictoryState.SeedRewardsAvailable = false;

            var originalPanel = victory.transform.Find("Shade/Panel");
            if (originalPanel == null) originalPanel = victory.transform.Find("Panel");
            if (originalPanel != null) originalPanel.gameObject.SetActive(false);
            Picture(transform, "Panel", Resources.Load<Sprite>("Victory/Panel"),
                Vector2.zero, new Vector2(760f, 1000f)).preserveAspect = false;
            Label(transform, "Heading", "Seeds earned!", new Vector2(0f, 382f),
                new Vector2(650f, 85f), 62, Ink);
            Picture(transform, "Seed", seed, new Vector2(0f, 265f), new Vector2(156f, 156f));

            wallet = Box(transform, "Wallet", new Vector2(0f, 143f),
                new Vector2(330f, 87f), new Color32(255, 236, 190, 255));
            Picture(wallet, "Seed", seed, new Vector2(-108f, 0f), new Vector2(53f, 53f));
            balance = Label(wallet, "Balance", shown.ToString(), new Vector2(7f, 0f),
                new Vector2(165f, 74f), 49, Gold);
            Label(wallet, "Unit", "Seeds", new Vector2(111f, 0f), new Vector2(72f, 52f), 23, Gold);

            int count = 1;
            for (int i = 0; i < 3; i++)
                if ((trophyMask & (1 << i)) != 0) count++;
            float height = count * 68f + 24f;
            var details = Box(transform, "Breakdown", new Vector2(0f, 45f - height * .5f),
                new Vector2(606f, height), new Color32(255, 252, 234, 245));
            MakeRow(details, "Level completed", seed, 10, 0, height);
            string[] names = { "Level Clear", "Perfect Sort", "No Respawn" };
            string[] art = { "Ach_Clear", "Ach_PerfectSort", "Ach_NoFail" };
            for (int i = 0; i < 3; i++)
            {
                if ((trophyMask & (1 << i)) == 0) continue;
                MakeRow(details, names[i], Resources.Load<Sprite>("Victory/" + art[i]), 5, rows.Count, height);
            }
            total = Label(transform, "Total", "Gathering your rewards…",
                new Vector2(0f, -279f), new Vector2(650f, 62f), 29, Ink);
            Label(transform, "Hint", "Spend seeds in the Garden Shop.",
                new Vector2(0f, -416f), new Vector2(620f, 44f), 23, Ink);
            StartCoroutine(Reveal());
        }

        void MakeRow(RectTransform parent, string text, Sprite icon, int amount, int index, float height)
        {
            var go = new GameObject("Reward" + index, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = new Vector2(0f, height * .5f - 46f - index * 68f);
            rt.sizeDelta = new Vector2(580f, 64f);
            Picture(rt, "Icon", icon, new Vector2(-248f, 0f), new Vector2(47f, 47f));
            var label = Label(rt, "Name", text, new Vector2(-33f, 0f), new Vector2(350f, 57f), 27, Ink);
            label.alignment = TextAnchor.MiddleLeft;
            Label(rt, "Amount", "+" + amount, new Vector2(211f, 0f), new Vector2(73f, 55f), 33, Gold);
            Picture(rt, "Seed", seed, new Vector2(268f, 0f), new Vector2(33f, 37f));
            rows.Add(go);
        }

        IEnumerator Reveal()
        {
            var group = GetComponent<CanvasGroup>();
            var root = (RectTransform)transform;
            for (float t = 0f; t < .4f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / .4f);
                group.alpha = k;
                root.localScale = Vector3.one * Mathf.Lerp(.95f, 1f, k);
                yield return null;
            }
            root.localScale = Vector3.one;
            group.alpha = 1f;
            yield return new WaitForSecondsRealtime(.3f);
            for (int i = 0; i < rows.Count; i++)
            {
                int amount = i == 0 ? 10 : 5;
                var row = rows[i].transform as RectTransform;
                Vector3 start = transform.InverseTransformPoint(row.TransformPoint(new Vector3(268f, 0f)));
                for (int j = 0; j < 5; j++)
                {
                    int credit = amount / 5;
                    StartCoroutine(FlySeed(start, credit));
                    yield return new WaitForSecondsRealtime(.115f);
                }
                yield return new WaitForSecondsRealtime(.72f);
            }
            shown = after;
            balance.text = shown.ToString();
            total.text = "+" + (after - before) + " seeds added to your collection";
            AddNavigation();
        }

        IEnumerator FlySeed(Vector2 start, int credit)
        {
            var flying = Picture(transform, "FlyingSeed", seed, start, new Vector2(43f, 43f));
            Vector2 end = new Vector2(-108f, 143f);
            for (float t = 0f; t < .65f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / .65f);
                float arc = Mathf.Sin(k * Mathf.PI);
                flying.rectTransform.anchoredPosition = Vector2.Lerp(start, end, k) +
                    new Vector2(-54f * arc, 85f * arc);
                flying.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-18f, 15f, k));
                yield return null;
            }
            Destroy(flying.gameObject);
            shown = Mathf.Min(after, shown + credit);
            balance.text = shown.ToString();
            pulse = 1f;
        }

        void Update()
        {
            if (wallet == null) return;
            pulse = Mathf.MoveTowards(pulse, 0f, Time.unscaledDeltaTime * 4.5f);
            wallet.localScale = Vector3.one * (1f + Mathf.Sin(pulse * Mathf.PI) * .065f);
        }

        void AddNavigation()
        {
            bool home = VictoryState.Level < 4 && victory.homeButton != null && victory.homeButton.gameObject.activeSelf;
            AddButton(victory.nextButton, home ? 148f : 0f, VictoryState.Level >= 4 ? "End" : "Next Level");
            if (home) AddButton(victory.homeButton, -148f, "Home");
        }

        void AddButton(Button original, float x, string caption)
        {
            if (original == null) return;
            var picture = Picture(transform, caption, Resources.Load<Sprite>("Victory/Btn_Green"),
                new Vector2(x, -354f), new Vector2(260f, 83f));
            picture.raycastTarget = true;
            var button = picture.gameObject.AddComponent<Button>();
            button.targetGraphic = picture;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            button.onClick.AddListener(() =>
            {
                foreach (var b in GetComponentsInChildren<Button>()) b.interactable = false;
                original.onClick.Invoke();
            });
            Label(picture.transform, "Label", caption, Vector2.zero, new Vector2(238f, 70f), 31, Ink);
            picture.gameObject.AddComponent<UiMouseClickSound>();
        }

        public static Image Picture(Transform parent, string name, Sprite sprite, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = size;
            return image;
        }

        public static RectTransform Box(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var image = Picture(parent, name, Rounded, position, size);
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
            image.color = color;
            return image.rectTransform;
        }

        Text Label(Transform parent, string name, string text, Vector2 position, Vector2 size, int fontSize, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var label = go.GetComponent<Text>();
            label.font = font;
            label.fontSize = fontSize;
            label.text = text;
            label.color = color;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.rectTransform.anchoredPosition = position;
            label.rectTransform.sizeDelta = size;
            return label;
        }

        static Sprite rounded;
        static Sprite Rounded
        {
            get
            {
                if (rounded != null) return rounded;
                var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 32; x++)
                    {
                        float dx = Mathf.Max(9f - x, 0f, x - 22f);
                        float dy = Mathf.Max(9f - y, 0f, y - 22f);
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(9f - Mathf.Sqrt(dx * dx + dy * dy))));
                    }
                texture.Apply();
                rounded = Sprite.Create(texture, new Rect(0f, 0f, 32f, 32f),
                    new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10f, 10f, 10f, 10f));
                return rounded;
            }
        }
    }
}
