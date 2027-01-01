using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The rainbow on the shelf of the Garden Shop. It is pale while it is locked. When the lock is open, its colours
    // come slowly from left to right. After the exchange a light flashes over it every few seconds.
    public class ShopRainbow : MonoBehaviour
    {
        const float ColourTime = 1.8f;     // seconds until all the colours are there
        const float FlashEvery = 3.5f;     // seconds between two flashes
        const float FlashTime = .75f;      // how long one flash takes to cross the rainbow

        Image faint, grey, colour;         // faint: the colours that shine through the grey while it is locked
        RectTransform band, shine;         // the light: a white rainbow seen through a narrow moving window
        float width, age;
        bool bright, owned;

        public static ShopRainbow Create(Transform parent, Vector2 at, float width)
        {
            var go = new GameObject("Rainbow", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = at;
            var rainbow = go.AddComponent<ShopRainbow>();
            rainbow.width = width;
            rainbow.Build();
            return rainbow;
        }

        void Build()
        {
            var size = new Vector2(width, width * 620f / 1200f);
            faint = Layer(transform, "Faint", "HomeGarden/Garden_Rainbow", size);
            grey = Layer(transform, "Grey", "HomeShop/Grey_Rainbow", size);
            colour = Layer(transform, "Colours", "HomeGarden/Garden_Rainbow", size);
            colour.type = Image.Type.Filled;
            colour.fillMethod = Image.FillMethod.Radial180;
            colour.fillOrigin = (int)Image.Origin180.Bottom;
            colour.fillClockwise = true;

            band = (RectTransform)new GameObject("Light", typeof(RectTransform), typeof(RectMask2D)).transform;
            band.SetParent(transform, false);
            band.sizeDelta = new Vector2(width * .17f, size.y + 20f);
            band.GetComponent<RectMask2D>().softness = new Vector2Int(Mathf.RoundToInt(width * .065f), 0);
            shine = Layer(band, "Shine", "HomeShop/Rainbow_Shine", size).rectTransform;
            Draw();
        }

        static Image Layer(Transform parent, string name, string picture, Vector2 size)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.sizeDelta = size;
            image.sprite = Resources.Load<Sprite>(picture);
            image.raycastTarget = false;
            return image;
        }

        public void Set(bool inColour, bool isOwned)
        {
            if (inColour && !bright) age = 0f;         // just unlocked: the colours come in
            else if (isOwned && !owned) age = Mathf.Max(age, ColourTime);      // just exchanged: soon the first flash
            bright = inColour;
            owned = isOwned;
            Draw();
        }

        // the shop was opened again: show the colours coming in once more
        public void Restart()
        {
            age = 0f;
            Draw();
        }

        void Update()
        {
            if (!bright) return;
            age += Time.unscaledDeltaTime;
            Draw();
        }

        void Draw()
        {
            float k = bright ? Mathf.SmoothStep(0f, 1f, age / ColourTime) : 0f;
            colour.fillAmount = k;
            grey.color = new Color(1f, 1f, 1f, ShopShowcase.Pale * (1f - k));
            faint.color = new Color(1f, 1f, 1f, (1f - ShopShowcase.Pale) * 1.3f * (1f - k));

            float flash = age - ColourTime - .3f;
            bool on = owned && flash >= 0f && Mathf.Repeat(flash, FlashEvery) < FlashTime;
            if (band.gameObject.activeSelf != on) band.gameObject.SetActive(on);
            if (!on) return;
            float far = width * .5f + band.sizeDelta.x * .5f;
            float x = Mathf.Lerp(-far, far, Mathf.Repeat(flash, FlashEvery) / FlashTime);
            band.anchoredPosition = new Vector2(x, 0f);
            shine.anchoredPosition = new Vector2(-x, 0f);       // the white rainbow itself stays in its place
        }
    }
}
