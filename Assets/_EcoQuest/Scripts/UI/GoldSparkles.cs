using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Small gold sparkles that twinkle and float up. Used on Home when a decoration is taken away.
    // The object removes itself when the last sparkle is gone.
    public class GoldSparkles : MonoBehaviour
    {
        class Spark
        {
            public Image image;
            public Vector2 from, drift;
            public float wait, life, size, turn;
        }

        readonly List<Spark> sparks = new List<Spark>();
        float age, end;

        // points: where they start (from the middle of the screen); each point gets "count" sparkles around it
        public static GoldSparkles Create(Transform parent, List<Vector2> points, int count, float spread, float spreadTime)
        {
            var go = new GameObject("GoldSparkles", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = Vector2.zero;
            var all = go.AddComponent<GoldSparkles>();
            var picture = Resources.Load<Sprite>("HomeGarden/Gold_Sparkle");
            foreach (var p in points)
                for (int i = 0; i < count; i++)
                {
                    var s = new Spark();
                    s.image = new GameObject("Spark", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    s.image.rectTransform.SetParent(rt, false);
                    s.image.sprite = picture;
                    s.image.raycastTarget = false;
                    s.image.color = Color.clear;
                    s.from = p + Random.insideUnitCircle * spread;
                    s.drift = new Vector2(Random.Range(-18f, 18f), Random.Range(45f, 105f));
                    s.wait = Random.Range(0f, spreadTime);
                    s.life = Random.Range(.8f, 1.4f);
                    s.size = Random.Range(14f, 34f);
                    s.turn = Random.Range(-60f, 60f);
                    all.end = Mathf.Max(all.end, s.wait + s.life);
                    all.sparks.Add(s);
                }
            return all;
        }

        void Update()
        {
            age += Time.unscaledDeltaTime;
            if (age > end) { Destroy(gameObject); return; }
            for (int i = 0; i < sparks.Count; i++)
            {
                var s = sparks[i];
                float k = (age - s.wait) / s.life;
                bool on = k > 0f && k < 1f;
                if (!on) { s.image.color = Color.clear; continue; }
                float twinkle = .72f + .28f * Mathf.Sin((age + i) * 13f);
                s.image.color = new Color(1f, 1f, 1f, Mathf.Sin(k * Mathf.PI) * twinkle);
                var rt = s.image.rectTransform;
                rt.anchoredPosition = s.from + s.drift * (1f - (1f - k) * (1f - k));
                rt.sizeDelta = Vector2.one * (s.size * (.6f + .4f * Mathf.Sin(k * Mathf.PI)) * twinkle);
                rt.localRotation = Quaternion.Euler(0f, 0f, s.turn * k);
            }
        }
    }
}
