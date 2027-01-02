using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The seed page: the second step of the Victory page. The board stays where it is and only
    // its content changes. The rewards come out one by one, then Continue goes back to the first step.
    public sealed class SeedRewardPage : MonoBehaviour
    {
        static readonly Color Ink = new Color32(92, 51, 31, 255);
        static readonly Color Gold = new Color32(133, 87, 38, 255);
        const float RowStep = 77f;
        static readonly Vector2 WalletPlace = new Vector2(0f, 232f);
        const float WalletSeedX = -67f;
        readonly List<CanvasGroup> firstStep = new List<CanvasGroup>();     // what the panel showed before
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

        // the sound of a seed that lands on the sign: the five seeds of one reward go up in pitch
        const float PopVolume = .93f;
        static readonly float[] Notes = { 1f, 1.122f, 1.26f, 1.498f, 1.682f };
        readonly AudioSource[] pops = new AudioSource[5];

        public static void Show(VictoryScene source)
        {
            Transform panel = source.transform.Find("Shade/Panel");
            if (panel == null) panel = source.transform.Find("Panel");
            if (panel == null) panel = source.transform;
            var go = new GameObject("SeedRewards", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(panel, false);
            var root = (RectTransform)go.transform;
            root.anchorMin = root.anchorMax = new Vector2(.5f, .5f);
            root.sizeDelta = new Vector2(1020f, 992f);
            var page = go.AddComponent<SeedRewardPage>();
            page.victory = source;
            page.Build();
        }

        void Build()
        {
            seed = Resources.Load<Sprite>("Victory/Seed");
            var pop = Resources.Load<AudioClip>("Victory/SeedPop");
            for (int i = 0; i < pops.Length; i++)
            {
                pops[i] = gameObject.AddComponent<AudioSource>();
                pops[i].playOnAwake = false;
                pops[i].spatialBlend = 0f;
                pops[i].clip = pop;
                pops[i].pitch = Notes[i];
                pops[i].volume = PopVolume;
            }
            font = victory.rewardTitle != null ? victory.rewardTitle.font : null;
            if (font == null) font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            before = VictoryState.SeedsBeforeReward;
            after = VictoryState.SeedsAfterReward;
            shown = before;
            trophyMask = VictoryState.NewTrophyMask;
            VictoryState.SeedRewardsAvailable = false;

            foreach (Transform child in transform.parent)
            {
                if (child == transform || !child.gameObject.activeSelf) continue;
                var part = child.GetComponent<CanvasGroup>();
                if (part == null) part = child.gameObject.AddComponent<CanvasGroup>();
                firstStep.Add(part);
            }
            GetComponent<CanvasGroup>().alpha = 0f;
            Picture(transform, "Seed", seed, new Vector2(0f, 372f), new Vector2(160f, 160f));        // on the upper edge, like the word Victory

            // the seeds of the player, on the same sign as in the shop
            wallet = Picture(transform, "Wallet", Resources.Load<Sprite>("HomeShop/Shop_Badge"), WalletPlace, new Vector2(236f, 101.5f)).rectTransform;
            Picture(wallet, "Seed", seed, new Vector2(WalletSeedX, 0f), new Vector2(64f, 64f));
            balance = Label(wallet, "Balance", shown.ToString(), new Vector2(34f, 0f), new Vector2(130f, 70f), 48, Color.white);
            var edge = balance.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color32(92, 42, 28, 255);
            edge.effectDistance = new Vector2(2.5f, -2.5f);

            int count = 1;
            for (int i = 0; i < 3; i++)
                if ((trophyMask & (1 << i)) != 0) count++;
            float top = 128f - (4 - count) * 28f;      // fewer rewards: keep them in the middle
            // a pale yellow panel behind the white rows, like on the Victory page
            var pad = Picture(transform, "Pad", UiShapes.Box(28, new Color32(255, 240, 200, 255)),
                new Vector2(0f, top - (count - 1) * RowStep * .5f), new Vector2(776f, (count - 1) * RowStep + 92f));
            pad.type = Image.Type.Sliced;
            pad.preserveAspect = false;
            MakeRow("Level completed", seed, 10, top);
            string[] names = { "Level Clear", "Perfect Sort", "No Respawn" };
            string[] art = { "Ach_Clear", "Ach_PerfectSort", "Ach_NoFail" };
            for (int i = 0; i < 3; i++)
            {
                if ((trophyMask & (1 << i)) == 0) continue;
                MakeRow(names[i], Resources.Load<Sprite>("Victory/" + art[i]), 5, top - rows.Count * RowStep);
            }
            total = Label(transform, "Total", "Gathering your rewards…",
                new Vector2(0f, top - (count - 1) * RowStep - 72f), new Vector2(860f, 50f), 34, new Color32(200, 104, 24, 255));
            Label(transform, "Hint", "Spend seeds in the Garden Shop.",
                new Vector2(0f, -307f), new Vector2(620f, 40f), 23, Ink);
            StartCoroutine(Reveal());
        }

        void MakeRow(string text, Sprite icon, int amount, float y)
        {
            var card = Picture(transform, "Reward" + rows.Count, UiShapes.Box(24, Color.white), new Vector2(0f, y), new Vector2(740f, 67f));
            card.type = Image.Type.Sliced;
            card.preserveAspect = false;
            var rt = card.rectTransform;
            rt.gameObject.AddComponent<CanvasGroup>().alpha = 0f;     // it comes out later, see Reveal
            Picture(rt, "Icon", icon, new Vector2(-300f, 0f), new Vector2(60f, 60f));
            var label = Label(rt, "Name", text, new Vector2(-30f, 0f), new Vector2(450f, 68f), 36, Ink);
            label.alignment = TextAnchor.MiddleLeft;
            Label(rt, "Amount", "+" + amount, new Vector2(238f, 0f), new Vector2(100f, 68f), 42, Gold);
            Picture(rt, "Seed", seed, new Vector2(306f, 0f), new Vector2(46f, 48f));
            rows.Add(rt.gameObject);
        }

        IEnumerator Reveal()
        {
            yield return Swap(true);
            yield return new WaitForSecondsRealtime(.3f);
            for (int i = 0; i < rows.Count; i++)
            {
                int amount = i == 0 ? 10 : 5;
                var row = rows[i].transform as RectTransform;
                yield return Pop(row);
                Vector3 start = transform.InverseTransformPoint(row.TransformPoint(new Vector3(306f, 0f)));
                for (int j = 0; j < 5; j++)
                {
                    int credit = amount / 5;
                    StartCoroutine(FlySeed(start, credit, j));
                    yield return new WaitForSecondsRealtime(.115f);
                }
                yield return new WaitForSecondsRealtime(.72f);
            }
            shown = after;
            balance.text = shown.ToString();
            if (victory.trophyChime != null) pops[0].PlayOneShot(victory.trophyChime, .7f);
            total.text = "+" + (after - before) + " seeds added to your collection";
            AddContinue();
        }

        // One reward comes out: it fades in and grows to its full size.
        static IEnumerator Pop(RectTransform row)
        {
            var group = row.GetComponent<CanvasGroup>();
            for (float t = 0f; t < .28f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / .28f);
                group.alpha = k;
                row.localScale = Vector3.one * (Mathf.Lerp(.8f, 1f, k) + Mathf.Sin(k * Mathf.PI) * .05f);
                yield return null;
            }
            group.alpha = 1f;
            row.localScale = Vector3.one;
        }

        // The panel does not move: the old content fades out, then the new content fades in.
        IEnumerator Swap(bool toSeeds)
        {
            var seeds = GetComponent<CanvasGroup>();
            for (float t = 0f; t < .25f; t += Time.unscaledDeltaTime)
            {
                float k = 1f - Mathf.Clamp01(t / .25f);
                if (toSeeds) foreach (var part in firstStep) part.alpha = k;
                else seeds.alpha = k;
                yield return null;
            }
            foreach (var part in firstStep)
            {
                part.alpha = 0f;
                part.gameObject.SetActive(!toSeeds);
            }
            if (!toSeeds) seeds.alpha = 0f;
            for (float t = 0f; t < .3f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / .3f);
                if (toSeeds) seeds.alpha = k;
                else foreach (var part in firstStep) part.alpha = k;
                yield return null;
            }
            if (toSeeds) seeds.alpha = 1f;
            else foreach (var part in firstStep) part.alpha = 1f;
        }

        IEnumerator BackToVictory()
        {
            yield return Swap(false);
            victory.ShowButtons();
            Destroy(gameObject);
        }

        IEnumerator FlySeed(Vector2 start, int credit, int note)
        {
            var flying = Picture(transform, "FlyingSeed", seed, start, new Vector2(43f, 43f));
            Vector2 end = WalletPlace + new Vector2(WalletSeedX, 0f);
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
            if (pops[note].clip != null) pops[note].Play();
        }

        void Update()
        {
            if (wallet == null) return;
            pulse = Mathf.MoveTowards(pulse, 0f, Time.unscaledDeltaTime * 4.5f);
            wallet.localScale = Vector3.one * (1f + Mathf.Sin(pulse * Mathf.PI) * .065f);
        }

        // The same Continue picture as the pause page in the levels.
        void AddContinue()
        {
            var texture = Resources.Load<Texture2D>("Settings/PauseContinue");
            var picture = Picture(transform, "Continue", texture == null ? null : Sprite.Create(texture,
                new Rect(0f, 0f, texture.width, texture.height), new Vector2(.5f, .5f), 100f),
                new Vector2(0f, -238f), new Vector2(260f, 92f));
            picture.preserveAspect = false;
            picture.raycastTarget = true;
            var button = picture.gameObject.AddComponent<Button>();
            button.targetGraphic = picture;
            button.transition = Selectable.Transition.None;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            button.onClick.AddListener(() =>
            {
                button.enabled = false;               // one click only
                StartCoroutine(BackToVictory());
            });
            picture.rectTransform.localScale = Vector3.one * .7f;                               // it grows to full size
            picture.gameObject.AddComponent<ButtonJuice>().art = picture.rectTransform;         // and grows under the mouse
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
