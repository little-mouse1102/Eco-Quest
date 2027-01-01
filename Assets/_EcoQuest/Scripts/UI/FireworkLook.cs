using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    // The one look of every firework in the game: lines of small lights with a bright end that open quickly, fall a
    // little and go out one by one. Used by NewYear_Victory, the leaderboard, Home, the Garden Shop and the ending.
    // It only fills a list of lights. SparkSheet (UI) or FireworkShow (ending) draws them.
    public static class FireworkLook
    {
        public const float Life = 2.1f;      // seconds from the opening until the last light is gone

        // strong colours for a bright sky: { outside, inside }
        static readonly Color32[,] Day =
        {
            { new Color32(255, 138, 0, 255), new Color32(240, 40, 110, 255) },       // orange, pink
            { new Color32(20, 110, 235, 255), new Color32(140, 60, 225, 255) },      // blue, purple
            { new Color32(20, 160, 60, 255), new Color32(255, 150, 0, 255) },        // green, orange
            { new Color32(238, 40, 120, 255), new Color32(255, 150, 0, 255) },       // pink, orange
            { new Color32(130, 60, 220, 255), new Color32(20, 130, 240, 255) },      // purple, blue
            { new Color32(240, 70, 30, 255), new Color32(255, 170, 0, 255) },        // red-orange, yellow
            { new Color32(0, 150, 160, 255), new Color32(40, 170, 60, 255) },        // teal, green
            { new Color32(225, 30, 50, 255), new Color32(255, 140, 0, 255) }         // red, orange
        };

        public static int Colors { get { return Day.GetLength(0); } }
        public static Color Outside(int n) { return Day[n % Colors, 0]; }
        public static Color Inside(int n) { return Day[n % Colors, 1]; }

        // soft colours for a night sky
        static readonly Color32[,] Dark =
        {
            { new Color32(255, 206, 92, 255), new Color32(255, 128, 176, 255) },     // gold, pink
            { new Color32(112, 214, 255, 255), new Color32(196, 150, 255, 255) },    // blue, purple
            { new Color32(150, 232, 120, 255), new Color32(255, 206, 92, 255) },     // green, gold
            { new Color32(255, 128, 176, 255), new Color32(255, 206, 92, 255) },     // pink, gold
            { new Color32(196, 150, 255, 255), new Color32(112, 214, 255, 255) },    // purple, blue
            { new Color32(255, 150, 90, 255), new Color32(255, 226, 130, 255) }      // orange, yellow
        };

        public static Color NightOutside(int n) { return Dark[n % Dark.GetLength(0), 0]; }
        public static Color NightInside(int n) { return Dark[n % Dark.GetLength(0), 1]; }

        static Texture2D light;

        // a round light: a solid middle and a soft edge, made once in code
        public static Texture2D Light
        {
            get
            {
                if (light != null) return light;
                const int n = 64;
                light = new Texture2D(n, n, TextureFormat.RGBA32, false);
                light.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 32f, soft = Mathf.Clamp01(1f - d);
                        light.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Clamp01((.46f - d) / .1f) + .42f * soft * soft)));
                    }
                light.Apply();
                return light;
            }
        }

        public static float Noise(int i)
        {
            return Mathf.Repeat(Mathf.Sin(i * 17.717f) * 1371.8f, 1f);
        }

        // one open firework. bright = the sky behind it is bright (Home, ending), so the lights are stronger and less white
        public static void Burst(List<SparkSheet.Dot> dots, Vector2 at, float radius, float age, Color outside, Color inside, bool bright)
        {
            if (age < 0f || age > Life) return;
            if (age < .3f && !bright)
            {
                var flash = Color.Lerp(outside, Color.white, .6f);
                flash.a = .6f * (1f - age / .3f);
                dots.Add(new SparkSheet.Dot(at, radius * (.5f + 1.4f * age), flash));
            }
            Ring(dots, at, radius, age, 26, 0f, outside, bright);
            Ring(dots, at, radius * .62f, age, 17, .5f, inside, bright);
        }

        // lines of light: quick at first, then slower, at the end they fall a little and go out one by one
        public static void Ring(List<SparkSheet.Dot> dots, Vector2 at, float radius, float age, int lines, float turn, Color color, bool bright = false)
        {
            float open = (1f - Mathf.Exp(-4.2f * age)) * 1.02f;
            for (int i = 0; i < lines; i++)
            {
                float angle = Mathf.PI * 2f * (i + turn) / lines + .08f * (Noise(i + lines) - .5f);
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float length = radius * open * (.9f + .15f * Noise(i + 7 * lines));
                float gone = 1f - Mathf.SmoothStep(0f, 1f, (age - 1.05f - .45f * Noise(i + 31)) / .55f);
                if (gone <= 0f) continue;
                for (int j = 0; j < 11; j++)
                {
                    float f = .3f + .07f * j;
                    Vector2 p = at + dir * (length * f) + Vector2.down * (radius * (.16f * f * f * open + .1f * age * age * f));
                    bool tip = j == 10;
                    var c = tip ? Color.Lerp(color, Color.white, bright ? .18f : .55f) : color;
                    float inner = Mathf.Clamp01(1f - (age - .7f) * (1.1f - f));          // the middle goes out first
                    c.a = gone * (.25f + .75f * f) * inner;
                    if (age > 1f) c.a *= .7f + .3f * Mathf.Sin(age * 26f + i * 3f + j);
                    float size = (Mathf.Min(1.5f, radius * .01f) + radius * .0172f * f) * (tip ? 3.4f : 2.2f);
                    dots.Add(new SparkSheet.Dot(p, bright ? size * 1.15f : size, c));
                    if (j < 4 || j % 2 != 0) continue;
                    c.a *= (tip ? .34f : .2f) * (bright ? .5f : 1f);                     // a soft glow
                    dots.Add(new SparkSheet.Dot(p, radius * (tip ? .13f : .1f), c));
                }
            }
        }

        // the light that flies up to the place where the firework opens: k = 0 at the start, 1 at the top
        public static void Rocket(List<SparkSheet.Dot> dots, Vector2 start, Vector2 at, float now, Color color, float size = 1f, float head = 0f)
        {
            for (int i = 0; i < 26; i++)
            {
                float k = now - i * .0175f;
                if (k < 0f || k > 1f) continue;
                Vector2 p = Vector2.Lerp(start, at, k);
                p.y = Mathf.Lerp(start.y, at.y, 1f - Mathf.Pow(1f - k, 1.7f));
                p.x += Mathf.Sin(k * 5f) * 6f * size * (1f - k);
                var c = Color.Lerp(Color.white, color, Mathf.Max(head, i / 6f));
                c.a = (1f - i / 26f) * Mathf.Clamp01(k * 6f);
                dots.Add(new SparkSheet.Dot(p, size * (i == 0 ? 13f : 8f - .2f * i), c));
            }
        }

        // falling snow: every flake has its own speed and goes a little to the left and the right
        public static void Snow(List<SparkSheet.Dot> dots, Rect r, float clock, int count, int layer, float speed, float more, float size, float bigger, float alpha, bool turn = false)
        {
            for (int i = 0; i < count; i++)
            {
                int n = i + layer * 1000;
                float tall = r.height + 80f;
                float y = r.yMax + 40f - Mathf.Repeat(Noise(n + 200) * tall + (speed + more * Noise(n + 11)) * clock, tall);
                float sway = (12f + 26f * Noise(n + 7)) * Mathf.Sin(clock * (.6f + .9f * Noise(n)) + n);
                float x = r.xMin - 40f + Mathf.Repeat(Noise(n + 400) * (r.width + 80f) + 9f * layer * clock, r.width + 80f) + sway;
                var c = new Color(1f, 1f, 1f, alpha * (.6f + .4f * Noise(n + 50)));
                dots.Add(new SparkSheet.Dot(new Vector2(x, y), size + bigger * Noise(n + 300), c,
                    turn ? n + clock * (Noise(n + 90) - .5f) * 1.6f : 0f));
            }
        }
    }
}
