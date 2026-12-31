using UnityEngine;

namespace EcoQuest
{
    public sealed class WaterFlowMotion : MonoBehaviour
    {
        [SerializeField] private Transform[] movers = new Transform[0];
        [SerializeField] private SpriteRenderer[] moverRenderers = new SpriteRenderer[0];
        [SerializeField] private float[] speeds = new float[0];
        [SerializeField] private float[] minXs = new float[0];
        [SerializeField] private float[] maxXs = new float[0];
        [SerializeField] private float edgeFade = 0.4f;
        [SerializeField] private float speedScale = 1f;
        [SerializeField] private float alphaScale = 1f;

        private Vector3[] homes;
        private Color[] baseColors;
        private float[] baseAlphas;
        private float[] phases;
        private float[] bobAmplitudes;
        private float[] bobSpeeds;

        private void Awake()
        {
            int count = movers.Length;
            homes = new Vector3[count];
            baseColors = new Color[count];
            baseAlphas = new float[count];
            phases = new float[count];
            bobAmplitudes = new float[count];
            bobSpeeds = new float[count];
            for (int i = 0; i < count; i++)
            {
                if (movers[i] != null) homes[i] = movers[i].localPosition;
                if (i < moverRenderers.Length && moverRenderers[i] != null)
                {
                    baseColors[i] = moverRenderers[i].color;
                    baseAlphas[i] = moverRenderers[i].color.a;
                }
                phases[i] = Hash01(i, 1.9f) * Mathf.PI * 2f;
                bobAmplitudes[i] = 0.012f + Hash01(i, 2.7f) * 0.032f;
                bobSpeeds[i] = 0.55f + Hash01(i, 5.1f) * 1.05f;
            }
        }

        public void SetPace(float speedMultiplier, float alphaMultiplier)
        {
            speedScale = speedMultiplier;
            alphaScale = alphaMultiplier;
        }

        private void Update()
        {
            float clock = Time.time;
            for (int i = 0; i < movers.Length; i++)
            {
                if (movers[i] == null) continue;
                float minX = i < minXs.Length ? minXs[i] : -7.6f;
                float maxX = i < maxXs.Length ? maxXs[i] : 7.6f;
                float range = maxX - minX;
                if (range <= 0.01f) continue;
                float speed = (i < speeds.Length ? speeds[i] : 0.1f) * speedScale;
                float x = Mathf.Repeat(homes[i].x + speed * clock - minX, range) + minX;
                float y = homes[i].y + bobAmplitudes[i] * Mathf.Sin(clock * bobSpeeds[i] + phases[i]);
                movers[i].localPosition = new Vector3(x, y, homes[i].z);
                if (i < moverRenderers.Length && moverRenderers[i] != null)
                {
                    float edge = Mathf.Clamp01(Mathf.Min(x - minX, maxX - x) / Mathf.Max(0.01f, edgeFade));
                    float fade = edge * edge * (3f - 2f * edge);
                    Color color = baseColors[i];
                    color.a = Mathf.Clamp01(baseAlphas[i] * fade * alphaScale);
                    moverRenderers[i].color = color;
                }
            }
        }

        private static float Hash01(int index, float salt)
        {
            float v = Mathf.Sin((index + 1) * 12.9898f + salt) * 43758.5453f;
            return v - Mathf.Floor(v);
        }
    }
}
