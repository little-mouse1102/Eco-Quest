using UnityEngine;

namespace EcoQuest
{
    public sealed class Level5BackgroundMotion : MonoBehaviour
    {
        [Header("Stars")]
        [SerializeField] private Transform[] stars = new Transform[0];
        [SerializeField] private SpriteRenderer[] starRenderers = new SpriteRenderer[0];
        [SerializeField] private float[] starBaseScales = new float[0];
        [SerializeField] private float[] starBaseAlphas = new float[0];

        [Header("Moon Halo")]
        [SerializeField] private Transform moonHalo;
        [SerializeField] private SpriteRenderer moonHaloRenderer;
        [SerializeField] private float haloBaseAlpha = 0.72f;
        [SerializeField] private float haloAlphaPulse = 0.16f;
        [SerializeField] private float haloScalePulse = 0.05f;
        [SerializeField] private float haloCycleSeconds = 8f;

        [Header("Snow")]
        [SerializeField] private Transform[] snowflakes = new Transform[0];
        [SerializeField] private float[] snowFallSpeeds = new float[0];
        [SerializeField] private float[] snowSwayAmplitudes = new float[0];
        [SerializeField] private float[] snowSwaySpeeds = new float[0];
        [SerializeField] private float[] snowDriftSpeeds = new float[0];
        [SerializeField] private float[] snowSpinSpeeds = new float[0];
        [SerializeField] private float snowMinX = -8f;
        [SerializeField] private float snowMaxX = 8f;
        [SerializeField] private float snowMinY = -5.8f;
        [SerializeField] private float snowMaxY = 5.8f;

        private float[] starPhases;
        private float[] starTwinkleSpeeds;
        private Vector3[] snowHomes;
        private float[] snowPhases;
        private Vector3 haloBaseScale;
        private Color haloBaseColor;
        private bool initialized;

        private void Awake()
        {
            int starCount = stars.Length;
            starPhases = new float[starCount];
            starTwinkleSpeeds = new float[starCount];
            for (int i = 0; i < starCount; i++)
            {
                starPhases[i] = Mathf.Repeat(i * 2.39996323f, Mathf.PI * 2f);
                starTwinkleSpeeds[i] = 1.35f + Hash01(i, 4.7f) * 1.35f;
            }

            int snowCount = snowflakes.Length;
            snowHomes = new Vector3[snowCount];
            snowPhases = new float[snowCount];
            for (int i = 0; i < snowCount; i++)
            {
                if (snowflakes[i] != null) snowHomes[i] = snowflakes[i].localPosition;
                snowPhases[i] = Hash01(i, 7.1f) * Mathf.PI * 2f;
            }

            if (moonHalo != null) haloBaseScale = moonHalo.localScale;
            if (moonHaloRenderer != null) haloBaseColor = moonHaloRenderer.color;
            initialized = true;
        }

        private void Update()
        {
            if (!initialized) return;
            float clock = Time.time;
            AnimateStars(clock);
            AnimateHalo(clock);
            AnimateSnow(clock);
        }

        private void AnimateStars(float clock)
        {
            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] == null) continue;
                float phase = starPhases[i];
                float speed = starTwinkleSpeeds[i];
                float depth = 0.48f + Hash01(i, 2.3f) * 0.34f;
                float wave = 0.5f + 0.5f * Mathf.Sin(clock * speed + phase);
                float pulse = Mathf.Pow(wave, 1.5f);
                float scaleShrink = 0.08f + Hash01(i, 6.7f) * 0.10f;
                float scaleMul = Mathf.Lerp(1f - scaleShrink, 1.06f, pulse);
                stars[i].localScale = Vector3.one * (starBaseScales[i] * scaleMul);
                stars[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(clock * speed * 0.62f + phase) * 6f);
                if (i < starRenderers.Length && starRenderers[i] != null)
                {
                    Color color = starRenderers[i].color;
                    color.a = Mathf.Clamp01(starBaseAlphas[i] * Mathf.Lerp(1f - depth, 1f, pulse));
                    starRenderers[i].color = color;
                }
            }
        }

        private void AnimateHalo(float clock)
        {
            float cycle = clock * (Mathf.PI * 2f / Mathf.Max(0.1f, haloCycleSeconds));
            if (moonHaloRenderer != null)
            {
                Color color = haloBaseColor;
                color.a = Mathf.Clamp01(haloBaseAlpha + haloAlphaPulse * Mathf.Sin(cycle));
                moonHaloRenderer.color = color;
            }
            if (moonHalo != null)
            {
                moonHalo.localScale = haloBaseScale * (1f + haloScalePulse * Mathf.Sin(cycle + 0.6f));
            }
        }

        private void AnimateSnow(float clock)
        {
            float rangeX = Mathf.Max(0.01f, snowMaxX - snowMinX);
            float rangeY = Mathf.Max(0.01f, snowMaxY - snowMinY);
            for (int i = 0; i < snowflakes.Length; i++)
            {
                if (snowflakes[i] == null) continue;
                Vector3 home = snowHomes[i];
                float fall = i < snowFallSpeeds.Length ? snowFallSpeeds[i] : 0.4f;
                float sway = i < snowSwayAmplitudes.Length ? snowSwayAmplitudes[i] : 0.15f;
                float swaySpeed = i < snowSwaySpeeds.Length ? snowSwaySpeeds[i] : 1f;
                float drift = i < snowDriftSpeeds.Length ? snowDriftSpeeds[i] : 0f;
                float spin = i < snowSpinSpeeds.Length ? snowSpinSpeeds[i] : 0f;
                float phase = snowPhases[i];
                float y = Mathf.Repeat(home.y - snowMinY - fall * clock, rangeY) + snowMinY;
                float x = Mathf.Repeat(home.x - snowMinX + drift * clock + sway * Mathf.Sin(clock * swaySpeed + phase), rangeX) + snowMinX;
                snowflakes[i].localPosition = new Vector3(x, y, home.z);
                if (Mathf.Abs(spin) > 0.001f)
                {
                    snowflakes[i].localRotation = Quaternion.Euler(0f, 0f, spin * clock + phase * Mathf.Rad2Deg);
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
