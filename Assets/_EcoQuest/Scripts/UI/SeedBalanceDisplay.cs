using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The seed wallet pill shown inside the shop pages: a seed picture and "N Seeds".
    // It follows the player's saved balance and gives a small happy pulse whenever the number changes
    // (when seeds are spent in the Garden Shop, or when a reward arrives).
    public sealed class SeedBalanceDisplay : MonoBehaviour
    {
        static readonly Color PillFill = new Color32(255, 236, 190, 255);
        static readonly Color PillBorder = new Color32(236, 205, 150, 255);
        static readonly Color Gold = new Color32(109, 77, 36, 255);

        Text amount;
        RectTransform pill;
        int displayed = -1;
        float pulse;

        public static SeedBalanceDisplay Create(Transform shopPage)
        {
            return Create(shopPage, new Vector2(0f, 200f), new Vector2(238f, 65f), 28);
        }

        // position and size are in the parent's centred coordinates (the shop card is 1440 x 920)
        public static SeedBalanceDisplay Create(Transform shopPage, Vector2 position, Vector2 size, int fontSize)
        {
            if (shopPage == null) return null;

            var go = new GameObject("SeedBalance", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(shopPage, false);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            var picture = go.GetComponent<Image>();
            picture.sprite = UiShapes.Box(Mathf.RoundToInt(size.y * 0.5f), PillFill, PillBorder, 2.5f);
            picture.type = Image.Type.Sliced;
            picture.raycastTarget = false;
            var display = go.AddComponent<SeedBalanceDisplay>();
            display.pill = rt;

            float icon = Mathf.Round(size.y * 0.66f);
            float iconX = -size.x * 0.5f + 10f + icon * 0.5f;
            var seedGo = new GameObject("Seed", typeof(RectTransform), typeof(Image));
            seedGo.transform.SetParent(rt, false);
            var seedImage = seedGo.GetComponent<Image>();
            seedImage.sprite = Resources.Load<Sprite>("Victory/Seed");
            seedImage.preserveAspect = true;
            seedImage.raycastTarget = false;
            seedImage.rectTransform.anchoredPosition = new Vector2(iconX, 0f);
            seedImage.rectTransform.sizeDelta = new Vector2(icon, icon);

            var textGo = new GameObject("Balance", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(rt, false);
            display.amount = textGo.GetComponent<Text>();
            display.amount.font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            if (display.amount.font == null) display.amount.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            display.amount.fontSize = fontSize;
            display.amount.color = Gold;
            display.amount.alignment = TextAnchor.MiddleCenter;
            display.amount.raycastTarget = false;
            float left = iconX + icon * 0.5f;
            display.amount.rectTransform.anchoredPosition = new Vector2((left + size.x * 0.5f) * 0.5f - 2f, 1f);
            display.amount.rectTransform.sizeDelta = new Vector2(size.x * 0.5f - left, size.y);
            display.Update();
            return display;
        }

        // call after spending or receiving seeds for an extra bounce
        public void Pulse()
        {
            pulse = 1f;
        }

        void Update()
        {
            if (amount == null) return;
            int balance = Mathf.Max(0, PlayerProfile.Current.seeds);
            if (balance != displayed)
            {
                if (displayed >= 0) pulse = 1f;
                displayed = balance;
                amount.text = balance + " Seeds";
            }
            if (pill != null && pulse > 0f)
            {
                pulse = Mathf.MoveTowards(pulse, 0f, Time.unscaledDeltaTime * 4.2f);
                pill.localScale = Vector3.one * (1f + Mathf.Sin(pulse * Mathf.PI) * .09f);
            }
        }
    }
}
