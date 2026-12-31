using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    // Small helper that draws rounded boxes in code, so the shop pages do not need extra pictures.
    // Every box is a white-or-coloured 9-slice sprite (round corners + optional outline), cached by its look.
    public static class UiShapes
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        // radius: corner radius in pixels; fill: inside colour; border: outline colour (only used when borderWidth > 0)
        public static Sprite Box(int radius, Color fill, Color border, float borderWidth)
        {
            radius = Mathf.Max(2, radius);
            string key = radius + "|" + ColorUtility.ToHtmlStringRGBA(fill) + "|" + ColorUtility.ToHtmlStringRGBA(border) + "|" + borderWidth.ToString("0.##");
            Sprite sprite;
            if (cache.TryGetValue(key, out sprite) && sprite != null) return sprite;

            int size = radius * 2 + 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float half = size * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // signed distance to a rounded box: negative inside, 0 on the edge
                    float px = x + 0.5f - half, py = y + 0.5f - half;
                    float qx = Mathf.Abs(px) - (half - radius), qy = Mathf.Abs(py) - (half - radius);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                    float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
                    float d = outside + inside - radius;
                    float alpha = Mathf.Clamp01(0.5f - d);
                    Color c = borderWidth > 0f
                        ? Color.Lerp(border, fill, Mathf.Clamp01(0.5f - (d + borderWidth)))
                        : fill;
                    c.a *= alpha;
                    pixels[y * size + x] = c;
                }
            tex.SetPixels32(pixels);
            tex.Apply();

            sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(.5f, .5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius + 2, radius + 2, radius + 2, radius + 2));
            cache[key] = sprite;
            return sprite;
        }

        public static Sprite Box(int radius, Color fill)
        {
            return Box(radius, fill, fill, 0f);
        }
    }
}
